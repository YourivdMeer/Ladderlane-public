using FactorySim.App.Ui.Plc;
using FactorySim.Core.Plc;
using FactorySim.Core.Iec;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 70 (step 9 of the design): the button <em>PLC-programma</em> in the main window, the third row of the PLC window, the
/// text of the PLC button while the own program runs, and the line <em>Ingebouwde PLC: RUN · 1.234 scans · scan 0,04 ms gem.</em>. The button
/// that opens the window is in phase 0 (<see cref="PlcWinOpen"/>); these are the phases 95 and 96, after the plans 68 and 69 and before the
/// last phase, which reports the result.
/// </summary>
public partial class SelfTest
{
    private EmbeddedPlcLink? _pwButtonLink;

    private void PlcWinButtonLink()
    {
        Ui.Hud hud = Main.Hud;
        Button button = hud.PlcProgramButton;
        PlcWinCheck("the button has the tooltip 'PLC-programma' and an icon, not a text", button.TooltipText == T("plc.program.tooltip") && button.Text.Length <= 2);
        PlcWinCheck("the button is in the toolbar, or next to the other view buttons when the toolbar is full", button.IsVisibleInTree());

        Editor.SetDesignMode(true);
        Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json");
        PlcProgram program = PlcCheck.Compile(new PlcProject(), Main.PlcIoSource().Symbols).Program!;
        Main.ConnectEmbeddedPlc(program);
        _pwButtonLink = (EmbeddedPlcLink)Main.Link!;
        for (int i = 0; i < 1234; i++)
        {
            _pwButtonLink.Scan();
        }

        PlcWinGo(PlcWinStFirstPhase + 6, 3);
    }

    private void PlcWinButtonRow()
    {
        Ui.Hud hud = Main.Hud;
        LinkStatistics stats = _pwButtonLink!.Statistics;
        PlcWinCheck($"the PLC button says the own program runs ('{hud.PlcButtonText}')", hud.PlcButtonText == T("plc.embedded.state"));
        PlcWinCheck($"the line under the buttons: state, scans and scan time ('{hud.LinkStatusText}')",
            stats.Exchanges == 1234 && hud.LinkStatusText == T("plc.state.embedded", "RUN", stats.Exchanges, stats.AverageExchangeMs)
            && hud.LinkStatusText.Contains(string.Format(Core.Localization.Strings.Current.Culture, "{0:N0}", 1234L), System.StringComparison.Ordinal)
            && !hud.LinkStatusText.Contains(T("plc.state.connected"), System.StringComparison.Ordinal));
        PlcWinCheck("the PLC window has a third row, 'Eigen programma (ingebouwde PLC)'", hud.PlcProgramRow.Text == T("plc.program.row"));
        PlcWinCheck("the popup is as high as its content needs", hud.PlcPopupFits);

        // The row opens the programming window, or brings it forward.
        Main.ClosePlcWindow();
        PlcWinCheck("the window is closed", Main.PlcWindowNode is { Visible: false });
        hud.PlcProgramRow.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("the row opens the programming window again", Main.PlcWindowNode is { Visible: true });
        Main.ClosePlcWindow();
        hud.PlcProgramButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("the toolbar button opens it again, and the PLC was not started by that", Main.PlcWindowNode is { Visible: true } && ReferenceEquals(Main.Link, _pwButtonLink));

        Main.DisconnectPlc();
        PlcWinGo(PlcWinStFirstPhase + 7, 3);
    }
}
