using System;
using System.Linq;
using System.Text.RegularExpressions;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 43, part of the "ui" self-test: choosing the address of a tag with the operations of the editor. In the MVP scene
/// the conveyor goes to discrete input 5 (the I/O list, the properties and the GVL follow, in the colour of an own address,
/// and the test PLC button is off with a reason); it is swapped with the emitter; three refusals change nothing; undo puts
/// everything back and redo does it again; save and open keep the own address; renaming the pusher keeps the addresses of its
/// tags; ↺ and renumbering put the tags on automatic; the name of the PLC variable (step 5): an own name, three refusals, ↺;
/// the cells are not editable while simulating. The scene of before is put back afterwards.
/// </summary>
public partial class SelfTest
{
    private void RunUiIoAssign()
    {
        string before = Main.Scene.ToJson();
        Ui.Hud hud = Main.Hud;
        Editor.SetDesignMode(true);
        bool opened = Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null;
        TagMapEntry[] original = Main.Scene.Tags.ToArray();
        SortersCheck("io: the MVP scene opens in design mode, the cell Adres can be typed in",
            opened && Editor.DesignMode && hud.IoCellEditable("Conveyor", 0));

        // 1. Conveyor to discrete input 5.
        SceneItem? conveyor = Main.Scene.Items.FirstOrDefault(item => item.Name == "Conveyor");
        if (conveyor is not null)
        {
            Editor.Select(conveyor.Id);
        }

        string? error = Editor.SetTagAddress("Conveyor", "5");
        TagMapEntry moved = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        string cell = hud.IoCellText("Conveyor", 0);
        (string Tag, string Text, bool Own) field = Editor.PortFields.FirstOrDefault(f => f.Tag == "Conveyor");
        string gvl = GvlExport.ToSt(IoList.Build(Main.Scene, Main.Catalog, Main.TagMap.Entries), "ui");
        bool inGvl = Regex.Matches(gvl, @"(\w+)\s*:\s*BOOL;\s*\(\*\s*Discrete Input\s+(\d+)").Any(m => m.Groups[1].Value == "oConveyor" && m.Groups[2].Value == "5");
        Godot.Button plc = Main.Hud.TestPlcButton;
        GD.Print($"SELFTEST ui io: conveyor at {moved.Area} {moved.Offset} ({moved.IecAddress}), cell \"{cell}\", properties \"{field.Text}\", own={moved.OwnAddress}");
        SortersCheck("io: the conveyor on discrete input 5 shows in the list, the properties and the GVL, in the own colour",
            error is null && moved is { Offset: 5, IecAddress: "%QX0.5", OwnAddress: true } && cell == "%QX0.5"
            && hud.IoCellColor("Conveyor", 0) == Ui.Shell.Accent && field is { Text: "%QX0.5", Own: true } && inGvl);
        SortersCheck("io: the test PLC button is off, with a reason about the conveyor",
            plc.Disabled && plc.TooltipText.Contains("Conveyor", StringComparison.Ordinal));

        // 2. Conveyor to the automatic address of the emitter: they swap, with a message.
        int emitterBefore = Main.TagMap.Entries.First(entry => entry.Name == "Emitter").Offset;
        error = Editor.SetTagAddress("Conveyor", emitterBefore.ToString());
        TagMapEntry swappedEmitter = Main.TagMap.Entries.First(entry => entry.Name == "Emitter");
        SortersCheck($"io: the conveyor swaps with the emitter (emitter now at {swappedEmitter.Offset}), status \"{Main.Shell.StatusMessage.Text}\"",
            error is null && Main.TagMap.Entries.First(entry => entry.Name == "Conveyor").Offset == emitterBefore
            && swappedEmitter.Offset == 5 && swappedEmitter.OwnAddress is null && Main.Shell.StatusMessage.Text.Contains("Emitter", StringComparison.Ordinal));

        // 3. Three refusals change nothing.
        string afterSwap = Main.Scene.ToJson();
        string? tooHigh = Editor.SetTagAddress("At pusher", "5000");
        string? wrongKind = Editor.SetTagAddress("At pusher", "%QX0.0");
        string? ownedByOther = Editor.SetTagAddress("Emitter", emitterBefore.ToString());
        SortersCheck($"io: coil 5000, %QX0.0 for a sensor and another tag's own address are refused (\"{ownedByOther}\")",
            tooHigh is not null && wrongKind is not null && ownedByOther is not null
            && ownedByOther.Contains("Conveyor", StringComparison.Ordinal) && Main.Scene.ToJson() == afterSwap);

        // 4. Undo twice: the addresses of the file, and the test PLC button is on again; redo twice: moved again.
        Editor.Undo();
        Editor.Undo();
        bool original2 = Main.Scene.Tags.SequenceEqual(original) && !plc.Disabled;
        Editor.Redo();
        Editor.Redo();
        TagMapEntry again = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        SortersCheck("io: two undo steps give the addresses of the file again, redo gives the swap again",
            original2 && again.Offset == emitterBefore && again.OwnAddress == true);

        // 5. Save and open: the own address is still there.
        string file = "user://selftest/io_assign_test" + SceneEditor.FileExtension;
        bool saved = Editor.SaveTo(file) is null;
        Editor.NewScene();
        bool reopened = Editor.LoadFrom(file) is null;
        TagMapEntry kept = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        SortersCheck("io: the own address survives save and open", saved && reopened && kept.OwnAddress == true && kept.Offset == emitterBefore);

        // 6. Rename the pusher: the tags keep their addresses.
        SceneItem? pusher = Main.Scene.Items.FirstOrDefault(item => item.Name == "Pusher");
        int back = Main.TagMap.Entries.First(entry => entry.Name == "Pusher back").Offset;
        int front = Main.TagMap.Entries.First(entry => entry.Name == "Pusher front").Offset;
        if (pusher is not null)
        {
            Editor.Select(pusher.Id);
        }

        string? renamed = Editor.RenameSelected("Ram");
        bool kept2 = Main.TagMap.Entries.Any(entry => entry.Name == "Ram back" && entry.Offset == back)
            && Main.TagMap.Entries.Any(entry => entry.Name == "Ram front" && entry.Offset == front)
            && Main.TagMap.Entries.All(entry => !entry.Name.StartsWith("Pusher", StringComparison.Ordinal));
        SortersCheck($"io: renaming the pusher keeps the addresses (back {back}, front {front})", renamed is null && kept2);
        Editor.Undo();

        // 7. Automatic again, and numbering again.
        string? reset = Editor.ResetTagAddress("Conveyor");
        TagMapEntry auto = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        SortersCheck("io: the arrow gives the conveyor the lowest free address, not an own one again",
            reset is null && auto.OwnAddress is null && auto.Offset == 0);
        string? numbered = Editor.RenumberAddresses();
        TagMapEntry numberedBack = Main.TagMap.Entries.First(entry => entry.Name == "Pusher back");
        SortersCheck("io: renumbering starts at 0 in the order of the scene, keeps the names and drops the own addresses",
            numbered is null && Main.TagMap.Entries.All(entry => entry.OwnAddress is null) && numberedBack.Offset == 2
            && Main.TagMap.Entries.Any(entry => entry.Variable == "IO.iStart"));

        // 9. The name of the variable: an own name shows everywhere, three refusals change nothing, the arrow makes it automatic.
        if (Main.Scene.Items.FirstOrDefault(item => item.Name == "Conveyor") is { } belt)
        {
            Editor.Select(belt.Id);                       // the properties show the tags of the selected part
        }

        string? named = Editor.SetTagVariable("Conveyor", "oBand");
        TagMapEntry band = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        string gvlNamed = GvlExport.ToSt(IoList.Build(Main.Scene, Main.Catalog, Main.TagMap.Entries), "ui");
        bool variableInGvl = Regex.IsMatch(gvlNamed, @"\boBand\s*:\s*BOOL;");
        (string Tag, string Text, bool Own) variableField = Editor.PortVariables.FirstOrDefault(f => f.Tag == "Conveyor");
        SortersCheck("io: an own variable name IO.oBand shows in the list, the properties and the GVL, in the own colour",
            named is null && band is { Variable: "IO.oBand", OwnVariable: true } && hud.IoCellText("Conveyor", 2) == "IO.oBand"
            && hud.IoCellColor("Conveyor", 2) == Ui.Shell.Accent && hud.IoCellEditable("Conveyor", 2)
            && variableField is { Text: "IO.oBand", Own: true } && variableInGvl);
        string afterName = Main.Scene.ToJson();
        string? reservedWord = Editor.SetTagVariable("Conveyor", "IF");
        string? takenName = Editor.SetTagVariable("Conveyor", "io.OPUSHER");
        string? badName = Editor.SetTagVariable("Conveyor", "a__b");
        SortersCheck($"io: a reserved word, a name another tag has (other case) and a bad name are refused (\"{takenName}\")",
            reservedWord is not null && takenName is not null && badName is not null
            && takenName.Contains("Pusher", StringComparison.Ordinal) && Main.Scene.ToJson() == afterName);
        string? nameReset = Editor.ResetTagVariable("Conveyor");
        TagMapEntry derived = Main.TagMap.Entries.First(entry => entry.Name == "Conveyor");
        SortersCheck("io: the arrow gives the variable the name made from the tag name again",
            nameReset is null && derived is { Variable: "IO.oConveyor", OwnVariable: null });

        // 8. While simulating the cell cannot be typed in, and the operations refuse.
        Editor.SetDesignMode(false);
        string? whileSimulating = Editor.SetTagAddress("Conveyor", "9");
        SortersCheck("io: the cell Adres is read-only while simulating, and the operation refuses",
            !hud.IoCellEditable("Conveyor", 0) && whileSimulating is not null);

        Main.ApplyScene(Scene.FromJson(before));
    }
}
