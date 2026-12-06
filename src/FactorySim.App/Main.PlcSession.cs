using System;
using System.Collections.Generic;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>Plan 64: loading, starting and stopping the program of the built-in PLC, for the programming window.</summary>
public partial class Main
{
    public Main()
    {
        _plcSession = new PlcSession(_plcProject);
        _plcHost = new PlcHost(this);
    }

    /// <summary>The loop of the built-in PLC: what is loaded and the state.</summary>
    public PlcSession PlcSession => _plcSession;

    /// <summary>The state of the built-in PLC now (STOP, RUN or FOUT).</summary>
    public PlcRunState PlcState => _plcSession.StateOf(_link);

    /// <summary>The name of a connection that is open and is not the built-in PLC, or null.</summary>
    public string? OtherLinkName =>
        _link is null || ReferenceEquals(_link, _plcSession.Link) ? null : _testPlc is not null ? T("plcwin.link.test") : T("plcwin.link.modbus");

    /// <summary>
    /// <em>Laden en starten</em> (plan 64): from designing to simulating when needed (as the button does), then compile and load the program
    /// with a cold start, set the PLC to RUN, reset the simulation and start it. With errors, or when the scene cannot run, nothing
    /// changes. The question about another connection is asked by the window before it calls this.
    /// </summary>
    public PlcLoadResult LoadAndStartPlc()
    {
        if (_editor.DesignMode)
        {
            _editor.SetDesignMode(false);          // ApplyScene: new tags, the link is dropped
            if (_editor.DesignMode)
            {
                return new PlcLoadResult(new List<IecDiagnostic>(), false);
            }
        }

        // The symbols and the variables are taken after the switch: ApplyScene made new tags.
        (IReadOnlyList<ExternalSymbol> symbols, IReadOnlyList<IecDiagnostic> ioMessages) = PlcIoSource();
        PlcLoadResult result = _plcSession.Load(symbols, ioMessages, PlcIoVariables(), _tags);
        if (!result.Loaded)
        {
            return result;
        }

        DisconnectPlc();                           // another link goes (the test PLC stops with it); the new link is the session's
        _link = _plcSession.Link;
        _linkOptions = null;
        PlcSceneFault = string.Empty;
        _sim.Reset();                              // a cold start; the PLC stays in RUN
        _sim.Run();
        return result;
    }

    /// <summary>
    /// The text <em>PLC: fout na wijziging van de scène</em> while the scene changed and the loaded program no longer fits it (plan 65); empty
    /// otherwise. It stays until a successful <em>Laden</em> or another scene (<see cref="ForgetPlcRun"/>); a stop does not clear it, because
    /// the failed rebind already stopped the PLC. The programming window shows the messages (it checks again after every scene change).
    /// </summary>
    public string PlcSceneFault { get; private set; } = string.Empty;

    /// <summary>
    /// After <see cref="ApplyScene"/> made new tags: binds the loaded program to the new I/O (plan 65). It stays in RUN with a cold start,
    /// or, when it no longer compiles, goes to STOP and <see cref="PlcSceneFault"/> says so in the status bar.
    /// </summary>
    private void RebindPlc()
    {
        (IReadOnlyList<ExternalSymbol> symbols, IReadOnlyList<IecDiagnostic> ioMessages) = PlcIoSource();
        PlcLoadResult result = _plcSession.Rebind(symbols, ioMessages, PlcIoVariables(), _tags);
        _link = _plcSession.Link;
        _linkOptions = null;
        PlcSceneFault = result.Loaded ? string.Empty : T("plcwin.fault.scene");
    }

    /// <summary>Another program or another scene: the PLC of the old one stops and its fault from a scene change is forgotten (plan 65).</summary>
    private void ForgetPlcRun()
    {
        StopPlc();
        PlcSceneFault = string.Empty;
    }

    /// <summary>The PLC goes to STOP and the outputs go off. The simulation stays as it is.</summary>
    public void StopPlc()
    {
        if (_plcSession.Link is null || !ReferenceEquals(_link, _plcSession.Link))
        {
            return;
        }

        bool ours = ReferenceEquals(_link, _plcSession.Link);
        _plcSession.Stop(_tags);
        if (ours)
        {
            _link = null;
            _linkOptions = null;
        }
    }

    private sealed partial class PlcHost : IPlcHost
    {
        private readonly Main _main;

        public PlcHost(Main main) => _main = main;

        public PlcSession Session => _main._plcSession;

        public SimController Sim => _main._sim;

        public bool InDesignMode => _main._editor.DesignMode;

        public IPlcLink? Link => _main._link;

        public IReadOnlyList<IoVariable> IoVariablesNow => _main.PlcIoVariables();

        public event Action? SceneChanged
        {
            add => _main.SceneChanged += value;
            remove => _main.SceneChanged -= value;
        }

        public string SceneFault => _main.PlcSceneFault;

        public string? OtherLinkName => _main.OtherLinkName;

        public PlcLoadResult LoadAndStart() => _main.LoadAndStartPlc();

        public void StopPlc() => _main.StopPlc();

        public bool FixedPanelVisible => _main._hud.FixedButtonsVisible;

        public void HoldStart(bool pressed) => _main._hud.HoldStart(pressed);

        public void HoldStop(bool pressed) => _main._hud.HoldStop(pressed);

        public (ScenePanel Panel, PanelState State) Panel => (_main._scene.Panel, _main._hud.PanelState);

        public IReadOnlyList<TagState> Tags() => _main._tags.Snapshot();
    }
}
