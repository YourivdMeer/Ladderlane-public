using System;
using System.Collections.Generic;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 60: the option <c>--st-plc[=path]</c> of the "plc" mode. The line is sorted by an ST program that runs in the built-in PLC,
/// in lockstep with the simulation (no port, no thread). On top of the checks of "plc" it checks: the PLC counter equals the high
/// boxes in the side lane, no scans in pause, one Step is one scan, and Stop halts the belt in the very tick the PLC sees it.
/// </summary>
public partial class SelfTest
{
    public const string DefaultStPlcPath = "res://plc/voorbeelden/sorteren.st";

    private const int StPauseTicks = 120;       // 1 s at 120 ticks per second
    private const int StDrainTicks = 1200;

    private int _stpPhase;
    private bool _stpDone;
    private int _stpTicks;
    private long _stpScans;
    private bool _stpStopOk;
    private bool _stpCountOk;
    private bool _stpPauseOk;
    private bool _stpStepOk;
    private string? _stpError;

    /// <summary>The ST file for the "plc" mode, or null when the option is absent.</summary>
    public string? StPlcPath { get; init; }

    public static string? ParseStPlc(string[] args)
    {
        foreach (string arg in args)
        {
            if (arg == "--st-plc")
            {
                return DefaultStPlcPath;
            }

            if (arg.StartsWith("--st-plc=", StringComparison.Ordinal))
            {
                return arg["--st-plc=".Length..];
            }
        }

        return null;
    }

    private EmbeddedPlcLink? StLink => Main.Link as EmbeddedPlcLink;

    /// <summary>Reads, parses and binds the file on the I/O variables of the scene, and starts it as the built-in PLC.</summary>
    private void StartStPlc()
    {
        using FileAccess? file = FileAccess.Open(StPlcPath, FileAccess.ModeFlags.Read);
        if (file is null)
        {
            _stpError = $"cannot read {StPlcPath}";
            GD.PrintErr($"SELFTEST ST PLC: {_stpError}");
            return;
        }

        var diagnostics = new List<IecDiagnostic>();
        IReadOnlyList<IoVariable> variables = IoVariables.Build(IoList.Build(Main.Scene, Main.Catalog, Main.TagMap.Entries));
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(variables, diagnostics);
        StParseResult<StUnit> parsed = StParser.ParseUnit(file.GetAsText());
        diagnostics.AddRange(parsed.Diagnostics);
        BindResult bound = IecBinder.Bind(parsed.Value, symbols);
        diagnostics.AddRange(bound.Diagnostics);
        foreach (IecDiagnostic diagnostic in diagnostics)
        {
            GD.Print($"SELFTEST ST PLC message: {diagnostic.Code} {IecMessages.Text(diagnostic)}");
        }

        if (bound.HasErrors || diagnostics.Exists(d => d.Severity == IecSeverity.Error))
        {
            _stpError = "the program has errors";
            return;
        }

        Main.ConnectEmbeddedPlc(PlcProgram.From(bound));
        GD.Print($"SELFTEST ST PLC: {StPlcPath} runs in the built-in PLC ({bound.Programs[0].Slots.Count} variables)");
    }

    /// <summary>
    /// Called from RunPlc once enough boxes are done, while the belt runs: sets Stop. Returns true when every check has run.
    /// </summary>
    private bool RunStAfterSort()
    {
        if (_stpDone)
        {
            return true;
        }

        if (_stpPhase == 0)
        {
            // The belt must be on, or "stops in the same tick" proves nothing.
            if (!Main.Tags.GetActuator("Conveyor"))
            {
                return false;
            }

            Main.StartOverride = false;
            Main.StopOverride = true;
            _stpPhase = 1;
        }

        return false;
    }

    /// <summary>The phases after Stop; they also run while the simulation is paused, so this is called before the early return.</summary>
    private void RunStPhases()
    {
        EmbeddedPlcLink? link = StLink;
        if (link is null)
        {
            _stpError ??= "the built-in PLC is gone";
            _stpDone = true;
            return;
        }

        switch (_stpPhase)
        {
            case 1:
                // Main has ended the tick in which it read Stop: belt, emitter and lamp must already be off.
                _stpStopOk = !Main.Tags.GetActuator("Conveyor") && !Main.Tags.GetActuator("Emitter") && !Main.Tags.GetActuator("Run lamp");
                _stpTicks = 0;
                _stpPhase = 2;
                break;
            case 2:
                // A box pushed just before Stop may still be on its way: wait until the lane has counted it, or give up.
                long sorted = Convert.ToInt64(link.Program.Get("nSorted"));
                _stpTicks++;
                if (sorted == LaneRemover.HighCount || _stpTicks > StDrainTicks)
                {
                    _stpCountOk = sorted == LaneRemover.HighCount && sorted > 0;
                    GD.Print($"SELFTEST ST PLC: counter={sorted} lane high={LaneRemover.HighCount}");
                    Main.Sim.Pause();
                    _stpTicks = 0;
                    _stpPhase = 3;
                }

                break;
            case 3:
                _stpTicks++;
                if (_stpTicks == 3)
                {
                    _stpScans = link.Program.Scans;      // the same counter before and after, never two different ones
                }
                else if (_stpTicks == 3 + StPauseTicks)
                {
                    _stpPauseOk = Main.Sim.State == SimState.Paused && link.Program.Scans == _stpScans;
                    GD.Print($"SELFTEST ST PLC: scans {_stpScans} -> {link.Program.Scans} in 1 s of pause");
                    _stpScans = link.Program.Scans;
                    Main.Sim.Step();
                    _stpTicks = 0;
                    _stpPhase = 4;
                }

                break;
            case 4:
                _stpTicks++;
                if (_stpTicks == 8)
                {
                    _stpStepOk = Main.Sim.State == SimState.Paused && link.Program.Scans == _stpScans + 1;
                    GD.Print($"SELFTEST ST PLC: one Step: scans {_stpScans} -> {link.Program.Scans}");
                    Main.Sim.Run();
                    _stpPhase = 5;
                    _stpDone = true;
                }

                break;
        }
    }

    private bool StChecksPass(out string summary)
    {
        EmbeddedPlcLink? link = StLink;
        bool ran = link is { Program: { Scans: > 0, IsFaulted: false } };
        summary = $"scans={link?.Program.Scans} faulted={link?.Program.IsFaulted} stop-same-tick={_stpStopOk} count={_stpCountOk} "
            + $"pause={_stpPauseOk} step={_stpStepOk} error={_stpError ?? "none"}";
        return ran && _stpError is null && _stpStopOk && _stpCountOk && _stpPauseOk && _stpStepOk;
    }
}
