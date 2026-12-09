using System.Linq;
using FactorySim.Core;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 35, part of the "ui" self-test: at a window of 1600, 1366 and 1280 px the toolbar fits in both modes, and in
/// design mode both side panels are in the window. Each size waits a few frames for the layout; afterwards the window
/// is 1600 x 900 again, in simulate mode.
/// </summary>
public partial class SelfTest
{
    private static readonly int[] ToolbarWidths = { 1600, 1366, 1280 };

    private int _toolbarStep;
    private int _toolbarFrames;

    /// <summary>One frame of the toolbar check; true when it is done.</summary>
    private bool RunUiToolbarFit()
    {
        int count = ToolbarWidths.Length * 2;
        if (_toolbarStep >= count)
        {
            if (_toolbarFrames++ == 0)
            {
                GetTree().Root.Size = new Vector2I(1600, 900);
                Editor.SetDesignMode(false);
            }

            return _toolbarFrames > 10;      // let the rebuilt scene settle before the test quits
        }

        int width = ToolbarWidths[_toolbarStep / 2];
        bool design = _toolbarStep % 2 == 1;
        if (_toolbarFrames == 0)
        {
            GetTree().Root.Size = new Vector2I(width, 800);
            Editor.SetDesignMode(design);
        }

        if (++_toolbarFrames < 4)
        {
            return false;      // layout is deferred: give it a few frames
        }

        Ui.Shell shell = Main.Shell;
        Vector2 window = GetViewport().GetVisibleRect().Size;
        Rect2 left = shell.LeftPanelRect;
        Rect2 right = shell.RightPanelRect;
        float need = shell.Toolbar.GetCombinedMinimumSize().X;
        bool fits = shell.LayoutWidth <= window.X + 0.5f;
        bool panels = !design || (left.Position.X >= 0.0f && right.End.X <= window.X + 0.5f && shell.FreeRect.Size.X > 500.0f);
        string mode = design ? "design" : "simulate";
        GD.Print($"SELFTEST ui toolbar at {width} px ({mode}): window={window} layout={shell.LayoutWidth} toolbar min width={need} left={left} right={right}");
        SortersCheck($"toolbar fits at {width} px in {mode} mode", fits && panels);

        _toolbarStep++;
        _toolbarFrames = 0;
        return false;
    }

    /// <summary>Plan 35: Help ▾ has Aan de slag, the shortcuts and Over, and each opens its window.</summary>
    private void RunUiHelpMenu()
    {
        Ui.Hud hud = Main.Hud;
        PopupMenu menu = hud.HelpMenu.GetPopup();
        // Plan 36: a fixed text per language, so a run with --lang=en checks that English is really used.
        bool english = FactorySim.Core.Localization.Strings.Current.Active == "en";
        bool items = menu.ItemCount == 4
            && menu.GetItemText(menu.GetItemIndex(Ui.Hud.HelpWelcome)) == (english ? "Getting started" : "Aan de slag")
            && menu.GetItemText(menu.GetItemIndex(Ui.Hud.HelpAbout)) == (english ? $"About {AppInfo.Name}" : $"Over {AppInfo.Name}")
            && menu.GetItemText(3) == (english ? "Language" : "Taal");
        RunUiLanguageMenu();
        menu.EmitSignal(PopupMenu.SignalName.IdPressed, (long)Ui.Hud.HelpWelcome);
        bool welcome = hud.WelcomeWindow.Visible;
        hud.WelcomeWindow.Hide();
        menu.EmitSignal(PopupMenu.SignalName.IdPressed, (long)Ui.Hud.HelpAbout);
        bool about = Main.About.Visible;
        Main.About.Hide();
        // Plan 70: the text of the shortcuts grew (the programming window); the window must still fit the smallest window of the toolbar test.
        Vector2I rootSize = GetTree().Root.Size;
        GetTree().Root.Size = new Vector2I(1280, 800);
        menu.EmitSignal(PopupMenu.SignalName.IdPressed, (long)Ui.Hud.HelpShortcuts);
        Vector2I help = hud.HelpDialog.Size;
        bool shortcuts = hud.HelpDialog.Visible && help.Y <= 800 && help.X <= 1280;
        GD.Print($"SELFTEST ui help shortcuts window: size={help} fits 1280 x 800={shortcuts}");
        hud.HelpDialog.Hide();
        GetTree().Root.Size = rootSize;
        SortersCheck("the shortcuts window fits a window of 1280 x 800", shortcuts);
        GD.Print($"SELFTEST ui help menu: items={items} welcome={welcome} about={about}");
        SortersCheck("Help menu opens Aan de slag and Over", items && welcome && about);
    }

    /// <summary>Plan 36: the submenu Taal lists the language files, marks the active one, and a choice gives a message in that language.</summary>
    private void RunUiLanguageMenu()
    {
        Ui.Hud hud = Main.Hud;
        PopupMenu languages = hud.LanguageMenu;
        string active = FactorySim.Core.Localization.Strings.Current.Active;
        var codes = new System.Collections.Generic.List<string>();
        string? checkedCode = null;
        for (int i = 0; i < languages.ItemCount; i++)
        {
            string code = (string)languages.GetItemMetadata(i);
            codes.Add(code);
            if (languages.IsItemChecked(i))
            {
                checkedCode = code;
            }
        }

        string other = active == "en" ? "nl" : "en";
        string toOther = hud.PickLanguage(other);
        string back = hud.PickLanguage(active);
        bool messages = toOther == (other == "en" ? $"The language will be English after {AppInfo.Name} restarts." : $"De taal is Nederlands na een herstart van {AppInfo.Name}.")
            && back == T("language.same");
        GD.Print($"SELFTEST ui languages: {string.Join(",", codes)} checked={checkedCode} active={active} toOther='{toOther}'");
        SortersCheck("language menu lists nl and en and marks the active one", codes.Contains("nl") && codes.Contains("en") && checkedCode == active);
        SortersCheck("choosing a language answers in that language", messages);

        // The example programs of the PLC window come from the folder of the UI language (plc/voorbeelden/<code>).
        string examples = Main.PlcExamplesLanguageFolder();
        string[] files = DirAccess.GetFilesAt(examples).Where(name => name.EndsWith(".st", System.StringComparison.OrdinalIgnoreCase)).ToArray();
        SortersCheck($"PLC examples in the language of the UI: {examples} ({string.Join(", ", files)})",
            examples == $"{Main.PlcExamplesFolder}/{active}" && files.Length > 0);
    }
}
