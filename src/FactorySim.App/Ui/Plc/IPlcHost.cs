using System;
using System.Collections.Generic;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 64: what the programming window needs from the main window: the session of the built-in PLC, the simulation, loading and
/// stopping, and the operator panel of the scene. <see cref="Main"/> answers; the window never reaches into the scene itself.
/// </summary>
public interface IPlcHost
{
    /// <summary>The loop: what is loaded, and the state of the PLC.</summary>
    PlcSession Session { get; }

    /// <summary>The same simulation controls as the toolbar of the main window.</summary>
    SimController Sim { get; }

    /// <summary>True while the scene is being designed: the simulation buttons do nothing then.</summary>
    bool InDesignMode { get; }

    /// <summary>The link of the scene now (the built-in PLC, a Modbus link or the test PLC), or null.</summary>
    IPlcLink? Link { get; }

    /// <summary>Plan 65: the I/O variables of the scene as its tags are now; the window compares them with the I/O of the last load.</summary>
    IReadOnlyList<IoVariable> IoVariablesNow { get; }

    /// <summary>Plan 65: raised after a scene was applied and the loaded program was bound to it again (or stopped).</summary>
    event Action? SceneChanged;

    /// <summary>Plan 65: the status text while the loaded program no longer fits the changed scene; empty otherwise.</summary>
    string SceneFault { get; }

    /// <summary>The name of a connection that is not the built-in PLC and is open now, or null; loading must ask before it breaks it.</summary>
    string? OtherLinkName { get; }

    /// <summary>Switches to simulating when needed, resets the simulation, loads the program with a cold start, sets the PLC to RUN and starts the simulation.</summary>
    PlcLoadResult LoadAndStart();

    /// <summary>The PLC goes to STOP and the outputs go off; the simulation stays as it is.</summary>
    void StopPlc();

    /// <summary>The operator panel of the scene: true while Start, Stop and the run lamp of the fixed panel show.</summary>
    bool FixedPanelVisible { get; }

    /// <summary>Start (or Stop) is held down or let go, as in the toolbar of the main window.</summary>
    void HoldStart(bool pressed);

    void HoldStop(bool pressed);

    /// <summary>The panel of the scene and the state its controls act on; the state is a new object for every scene.</summary>
    (ScenePanel Panel, PanelState State) Panel { get; }

    /// <summary>The tags now, for the lamps and displays of the panel.</summary>
    IReadOnlyList<TagState> Tags();
}
