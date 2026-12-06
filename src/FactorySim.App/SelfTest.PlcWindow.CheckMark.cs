using FactorySim.App.Ui.Plc;
using FactorySim.Core.Iec;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 74: the underline of the message that <em>Controleren</em> gives. The check step (phase 8) marks and repairs within
/// one frame, and a drawing needs at least one, so this takes two phases of its own: 121 types the missing semicolon again and presses the button,
/// and 122, a few frames later, looks at the layer and at the picture of the window (<c>_plcwin_check</c>) and repairs the text. The phases of the
/// other parts of this test are below 121; 110 to 119 belong to the labels of the body (plan 67), and this part is dispatched before them.
/// </summary>
public partial class SelfTest
{
    /// <summary>The first phase of this part; it has two.</summary>
    private const int PlcWinCheckMarkFirst = 121;

    private void RunPlcWinCheckMarkFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinCheckMarkFirst:
                PlcWinCheckMarkType();
                break;
            case PlcWinCheckMarkFirst + 1:
                PlcWinCheckMarkSeen();
                break;
        }
    }

    private void PlcWinCheckMarkType()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinType(view.Declaration, PlcWinDeclaration);
        PlcWinType(view.Body, PlcWinWrong);
        bench.CheckButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("Controleren gives the 'missing closing token' error once more, now to be looked at",
            bench.Diagnostics.Count == 1 && bench.Diagnostics[0].Code == IecCodes.ClosingTokenMissing && view.Body.Marks.ContainsKey(1));
        PlcWinGo(PlcWinCheckMarkFirst + 1, 6);          // a few frames: the layer draws, and the picture of the window has it
    }

    private void PlcWinCheckMarkSeen()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinUnderlines(view.Body, bench.Diagnostics.Count == 1 ? bench.Diagnostics[0].Code : "no message", "_plcwin_check");
        PlcWinCheck("the underline of a missing semicolon is one character, the last one of line 2 (\"bRun\" has no semicolon behind it)",
            PlcWinHeadless || (view.Body.MarkLayer is { } layer && layer.Underlines.Count == 1 && layer.Underlines[0].Line == 1
                && layer.Underlines[0].From == view.Body.GetLine(1).Length - 1 && layer.Underlines[0].To == view.Body.GetLine(1).Length));

        // Repaired, as the phases that follow expect it.
        PlcWinType(view.Body, PlcWinRight);
        bench.Check();
        PlcWinCheck("repaired: no messages and no marks", bench.Diagnostics.Count == 0 && view.Body.Marks.Count == 0);
        PlcWinGo(10, 1);
    }
}
