using System.Diagnostics;
using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc;

/// <summary>
/// The built-in PLC as a link: no port and no thread. The simulation calls <see cref="Scan"/> once per tick (see
/// <see cref="TickOrder"/>). <see cref="LinkStatistics.Exchanges"/> counts the scans that ran, <see cref="LinkStatistics.LastExchangeMs"/>
/// is the duration of the last one, and <see cref="LinkStatistics.Errors"/> counts runtime faults (a division by zero, the watchdog).
/// An INT output outside the range of its tag is clipped and listed in <see cref="Clipped"/>; that is not an error.
/// </summary>
public sealed class EmbeddedPlcLink : ILockstepPlcLink
{
    private readonly PlcProgram _program;
    private readonly IoProcessImage _image;
    private LinkStatus _status = LinkStatus.Disconnected;
    private long _exchanges;
    private long _errors;
    private double _lastMs;
    private double _totalMs;
    private double _maxMs;
    private string? _lastError;
    private bool _faultCounted;

    public EmbeddedPlcLink(PlcProgram program, IoProcessImage image)
    {
        _program = program;
        _image = image;
    }

    public PlcProgram Program => _program;

    /// <summary>The I/O variables this link was made with (the list the scene gave), for the live values: which tag a variable stands for.</summary>
    public IReadOnlyList<IoVariable> Variables => _image.Variables;

    /// <summary>The INT outputs that the last scan wrote outside the range of their tag.</summary>
    public IReadOnlyCollection<string> Clipped => _image.Clipped;

    public LinkStatus Status => _status;

    public LinkStatistics Statistics => new(
        _exchanges, _errors, 0, _lastMs, _exchanges == 0 ? 0 : _totalMs / _exchanges, _maxMs, _lastError);

    public void Start() => _status = LinkStatus.Connected;

    public void Stop() => _status = LinkStatus.Disconnected;

    public void Scan()
    {
        if (_status != LinkStatus.Connected || _program.IsFaulted)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        ScanResult result = _program.Scan(_image);
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _exchanges++;
        _lastMs = ms;
        _totalMs += ms;
        _maxMs = Math.Max(_maxMs, ms);
        if (!result.Completed && !_faultCounted)
        {
            _faultCounted = true;
            _errors++;
            _lastError = result.Error is null ? null : IecMessages.Text(result.Error);
        }
    }

    public void ColdStart()
    {
        _program.ColdStart();
        _faultCounted = false;
        _lastError = null;
    }

    public void Dispose() => Stop();
}
