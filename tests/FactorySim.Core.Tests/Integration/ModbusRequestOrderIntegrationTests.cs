using System.Net;
using System.Net.Sockets;
using FactorySim.Core.Plc;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Integration;

/// <summary>
/// Plan 44: on the line the bits (FC02) are read before the numbers (FC04), so a number is at least as new as the go next to it.
/// A tiny Modbus TCP server logs the function code of every request and answers with zeros.
/// </summary>
[Trait("Category", "Integration")]
public class ModbusRequestOrderIntegrationTests
{
    private sealed class LoggingServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<byte> _codes = new();
        private readonly Thread _thread;
        private volatile bool _stop;

        public LoggingServer()
        {
            _listener.Start();
            _thread = new Thread(Serve) { IsBackground = true };
            _thread.Start();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public byte[] Codes
        {
            get
            {
                lock (_codes)
                {
                    return _codes.ToArray();
                }
            }
        }

        private void Serve()
        {
            try
            {
                using TcpClient client = _listener.AcceptTcpClient();
                using NetworkStream stream = client.GetStream();
                var header = new byte[7];
                while (!_stop && ReadFully(stream, header, 7))
                {
                    int length = (header[4] << 8) | header[5];
                    var pdu = new byte[length - 1];
                    if (!ReadFully(stream, pdu, pdu.Length))
                    {
                        return;
                    }

                    byte code = pdu[0];
                    lock (_codes)
                    {
                        _codes.Add(code);
                    }

                    int quantity = (pdu[3] << 8) | pdu[4];
                    byte[] reply = code switch
                    {
                        2 => new byte[] { 2, (byte)((quantity + 7) / 8) }.Concat(new byte[(quantity + 7) / 8]).ToArray(),
                        4 => new byte[] { 4, (byte)(quantity * 2) }.Concat(new byte[quantity * 2]).ToArray(),
                        _ => new byte[] { code, pdu[1], pdu[2], pdu[3], pdu[4] },
                    };
                    var frame = new byte[7 + reply.Length];
                    header.AsSpan(0, 4).CopyTo(frame);
                    frame[4] = (byte)((reply.Length + 1) >> 8);
                    frame[5] = (byte)((reply.Length + 1) & 0xFF);
                    frame[6] = header[6];
                    reply.CopyTo(frame, 7);
                    stream.Write(frame, 0, frame.Length);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
            {
                // The test ended.
            }
        }

        private static bool ReadFully(NetworkStream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n == 0)
                {
                    return false;
                }

                read += n;
            }

            return true;
        }

        public void Dispose()
        {
            _stop = true;
            _listener.Stop();
        }
    }

    [Fact]
    public void The_bits_are_read_before_the_numbers_in_every_exchange()
    {
        var map = new TagMap(new[]
        {
            new TagMapEntry("Go", TagDirection.Actuator, ModbusArea.DiscreteInput, 0),
            new TagMapEntry("Target", TagDirection.Actuator, ModbusArea.InputRegister, 0, Kind: TagKind.Int),
            new TagMapEntry("Ready", TagDirection.Sensor, ModbusArea.Coil, 0),
        });
        var store = new TagStore(map.ToDefinitions());
        using var server = new LoggingServer();
        using var link = new ModbusTcpLink(store, map, new ModbusLinkOptions { Port = server.Port, PollIntervalMs = 2, ReconnectDelayMs = 100 });
        link.Start();

        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 3000 && server.Codes.Count(code => code == 4) < 5)
        {
            store.EndTick();
            Thread.Sleep(5);
        }

        byte[] codes = server.Codes;
        Assert.True(codes.Count(code => code == 4) >= 5, "the link did not exchange often enough");
        byte? lastRead = null;
        foreach (byte code in codes.Where(code => code is 2 or 4))
        {
            if (code == 4)
            {
                Assert.Equal((byte?)2, lastRead);
            }

            lastRead = code;
        }
    }
}
