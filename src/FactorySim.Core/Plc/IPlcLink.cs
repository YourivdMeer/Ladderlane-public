namespace FactorySim.Core.Plc;

public enum LinkStatus
{
    Disconnected,
    Connecting,
    Connected,
}

/// <summary>Counters of a running link, for the connection panel and the latency measurement.</summary>
/// <param name="LastExchangeMs">Duration of the last write+read round trip or, for a lockstep link, of the last scan.</param>
/// <param name="AverageExchangeMs">Running average of the round-trip duration.</param>
/// <param name="MaxExchangeMs">Longest round trip since the link started.</param>
/// <param name="LastError">Most recent error message, or null.</param>
public sealed record LinkStatistics(
    long Exchanges,
    long Errors,
    long Reconnects,
    double LastExchangeMs,
    double AverageExchangeMs,
    double MaxExchangeMs,
    string? LastError);

/// <summary>
/// A connection between the tag store and something that plays the PLC.
/// Most links run on their own thread and the simulation never waits for them; a lockstep link
/// (<see cref="ILockstepPlcLink"/>, the built-in PLC) has no thread and is scanned by the simulation itself.
/// </summary>
public interface IPlcLink : IDisposable
{
    LinkStatus Status { get; }

    LinkStatistics Statistics { get; }

    /// <summary>Starts exchanging tags. Keeps trying to (re)connect until stopped.</summary>
    void Start();

    /// <summary>Stops the exchange and closes the connection.</summary>
    void Stop();
}
