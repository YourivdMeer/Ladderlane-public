using System;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Iec;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", part of plan 63: Controleren (button and F7), the marks, the list of messages, a click on a message,
/// the check while typing and the completion. A tooltip and an underline can only be looked at, not measured, headless.
/// </summary>
public partial class SelfTest
{
    private const string PlcWinDeclaration = "VAR\n    bRun : BOOL;\nEND_VAR";
    private const string PlcWinWrong = "bRun := IO.iStart;\nIO.oConveyor := bRun\nIO.oRunLamp := bRun;";
    private const string PlcWinRight = "bRun := IO.iStart;\nIO.oConveyor := bRun;\nIO.oRunLamp := bRun;";
    private ulong _pwTypedAt;

    private static void PlcWinType(StEditor editor, string text)
    {
        editor.Text = text;
        editor.EmitSignal(TextEdit.SignalName.TextChanged);
    }

    private void PlcWinCheckPhase()
    {
        Editor.SetDesignMode(true);
        PlcWinCheck("MVP scene opened for the check", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        PlcWindow window = Main.OpenPlcWindow();
        PlcWorkbench bench = window.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("the title of the list says there are no messages yet", bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", 0));

        // The button: a missing semicolon on line 2 is reported once, on line 2 of the body, just after the last token (plan 73).
        PlcWinType(view.Declaration, PlcWinDeclaration);
        PlcWinType(view.Body, PlcWinWrong);
        bench.CheckButton.EmitSignal(BaseButton.SignalName.Pressed);
        IecDiagnostic? message = bench.Diagnostics.Count == 1 ? bench.Diagnostics[0] : null;
        PlcWinCheck($"Controleren gives one message ({bench.Diagnostics.Count})", message is not null);
        PlcWinCheck("the message is the 'missing closing token' error in the body, on line 2 (just after the \"bRun\", column 21, length 1), of PLC_PRG",
            message is not null && message.Code == IecCodes.ClosingTokenMissing && message.Severity == IecSeverity.Error
            && message.Origin.Part == IecPart.Body && message.Origin.Line == 2 && message.Origin.Column == 21 && message.Origin.Length == 1
            && message.Origin.Pou == "PLC_PRG");
        PlcWinCheck("the title shows the count", bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", 1));
        PlcWinCheck("the list has one row, with the place (line 2, column 21) and the text of the message",
            bench.MessagesTree.GetRoot().GetChildCount() == 1 && message is not null
            && bench.MessagesTree.GetRoot().GetChild(0).GetText(2).EndsWith(" 2:21", StringComparison.Ordinal)
            && bench.MessagesTree.GetRoot().GetChild(0).GetText(3) == message.Text);
        PlcWinCheck("line 2 of the body is marked (sign, tint, tooltip text), line 3 is not; the declaration is not",
            view.Body.Marks.ContainsKey(1) && !view.Body.Marks.ContainsKey(2) && message is not null && view.Body.Marks[1].Texts.Contains(message.Text)
            && view.Declaration.Marks.Count == 0);
        PlcWinCheck("the status bar says what was found", bench.CheckedText == T("plcwin.status.counts", 1, 0, 0));

        // A click on the message: cursor on line 2 (0-based 1), at its end, where the semicolon goes; the line lights up for a moment.
        view.Body.SetCaretLine(0);
        bool jumped = bench.OpenMessage(0);
        PlcWinCheck("a click puts the cursor at the end of line 2 of the body and lights the line",
            jumped && view.Body.GetCaretLine() == 1 && view.Body.GetCaretColumn() == message!.Origin.Column - 1
            && view.Body.GetCaretColumn() == view.Body.GetLine(1).Length && view.Body.FlashLine == 1);
        view.Body.EndFlash(1);
        PlcWinCheck("the light goes out and the tint of the message stays", view.Body.FlashLine == -1 && view.Body.Marks.ContainsKey(1));

        // The same through the list, with the selection signal.
        view.Body.SetCaretLine(0);
        bench.MessagesTree.GetRoot().GetChild(0).Select(0);
        PlcWinCheck("selecting the row in the list does the same", view.Body.GetCaretLine() == 1);
        view.Body.EndFlash(1);

        // A mistake in the declaration: the message belongs to the declaration, and the click goes there.
        PlcWinType(view.Declaration, "VAR\n    bRun : ;\nEND_VAR");
        PlcWinType(view.Body, PlcWinRight);
        bench.Check();
        PlcWinCheck("an error in the declaration is marked in the declaration only",
            bench.Diagnostics.Count >= 1 && bench.Diagnostics[0].Origin.Part == IecPart.Declaration && bench.Diagnostics[0].Origin.Line == 2
            && view.Declaration.Marks.ContainsKey(1) && view.Body.Marks.Count == 0);
        bool jumpedDeclaration = bench.OpenMessage(0);
        PlcWinCheck("a click goes to the declaration, line 2", jumpedDeclaration && view.Declaration.GetCaretLine() == 1);
        view.Declaration.EndFlash(1);

        // Repaired: no messages.
        PlcWinType(view.Declaration, PlcWinDeclaration);
        bench.Check();
        PlcWinCheck("after the repair Controleren gives no messages, no marks and a title with 0",
            bench.Diagnostics.Count == 0 && view.Declaration.Marks.Count == 0 && view.Body.Marks.Count == 0
            && bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", 0) && bench.CheckedText == T("plcwin.status.ok")
            && bench.MessagesTree.GetRoot().GetChildCount() == 0);
        PlcWinCheck("a message that does not exist does not jump", !bench.OpenMessage(0) && !bench.OpenMessage(-1));

        // F7 in the window checks; it does not reach the main window (no tick).
        Main.PlcProject.Main.Body = PlcWinWrong;      // the project only; no signal, so only F7 can find it
        double ticksBefore = Main.Sim.SimTime;
        var f7 = new InputEventKey { Keycode = Key.F7, PhysicalKeycode = Key.F7, Pressed = true };
        PlcWinSend(window, f7);
        PlcWinCheck("F7 in the window runs the check", bench.Diagnostics.Count == 1);
        PlcWinCheck("F7 did not reach the main window (no simulation tick)", Main.Sim.SimTime == ticksBefore);

        // While typing: after half a second without typing the check runs by itself.
        PlcWinType(view.Body, PlcWinRight);
        PlcWinCheck("directly after typing nothing has been checked yet", bench.Diagnostics.Count == 1);
        _pwTypedAt = Time.GetTicksMsec();
        PlcWinGo(9, 1);
    }

    private void PlcWinLivePhase()
    {
        ulong waited = Time.GetTicksMsec() - _pwTypedAt;
        PlcWorkbench bench = PlcWin.Workbench;
        if (waited < (ulong)(PlcWorkbench.CheckDelay * 1000) + 1500 && bench.Diagnostics.Count != 0)
        {
            return;
        }

        PlcWinCheck($"half a second after the last key the check ran by itself ({waited} ms)", bench.Diagnostics.Count == 0 && waited >= 400);
        PlcWinGo(PlcWinCheckMarkFirst, 1);          // plan 74: the underline of the message of Controleren, then phase 10
    }

    private void PlcWinCompletionPhase()
    {
        PlcWindow window = PlcWin;
        PlcWorkbench bench = window.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinType(view.Declaration, PlcWinDeclaration);

        PlcWinType(view.Body, "IO.");
        view.Body.SetCaretLine(0);
        view.Body.SetCaretColumn(3);
        view.Body.RequestCompletion();
        string[] inserts = view.Body.GetCodeCompletionOptions().Select(o => o["insert_text"].AsString()).ToArray();
        PlcWinCheck($"after IO. the I/O variables are offered, without the list name ({inserts.Length})",
            inserts.Contains("iStart") && inserts.Contains("oConveyor") && inserts.All(i => !i.StartsWith("IO", StringComparison.OrdinalIgnoreCase)) && !inserts.Contains("bRun"));
        view.Body.CancelCodeCompletion();

        PlcWinType(view.Body, "bR");
        view.Body.SetCaretLine(0);
        view.Body.SetCaretColumn(2);
        view.Body.RequestCompletion();
        inserts = view.Body.GetCodeCompletionOptions().Select(o => o["insert_text"].AsString()).ToArray();
        PlcWinCheck("a local variable of the declaration is offered in the body", inserts.Contains("bRun"));
        view.Body.CancelCodeCompletion();

        PlcWinType(view.Body, string.Empty);
        PlcWinGo(11, 2);
    }
}
