using System;
using System.Globalization;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 68: <em>Opslaan</em> in the programming window (<em>Project ▾ → Opslaan</em> and Ctrl+S). It does what <em>Opslaan</em> in the
/// main window does: the scene and its program are saved together, next to each other. The window only asks; <see cref="Main"/> saves.
/// </summary>
public partial class PlcWorkbench
{
    /// <summary>The id of the menu item <em>Opslaan</em> in <em>Project ▾</em>.</summary>
    public const int ProjectMenuSave = 2;

    private readonly Label _saved = new() { Name = "SavedLabel" };

    /// <summary>Saves the scene and the program together; set by <see cref="Main"/>. Returns an error text, or null.</summary>
    public Func<string?>? SaveHandler { get; set; }

    /// <summary>The text of the status bar about the last save, for the self-test.</summary>
    public string SavedText => _saved.Text;

    private void BuildSaveMenu(PopupMenu popup)
    {
        popup.AddItem(T("plcwin.menu.save"), ProjectMenuSave);
        BuildProgramMenu(popup);                  // plan 69: open, save as, ST and examples, and the separator after them
        popup.IdPressed += id =>
        {
            if (id == ProjectMenuSave)
            {
                Save();
            }
        };
    }

    private void BuildSaveStatus(HBoxContainer status)
    {
        _saved.Modulate = Shell.Muted;
        status.AddChild(_saved);
    }

    /// <summary>Saves the scene and the program (Ctrl+S and the menu). Says in the status bar how it went; true when it was saved.</summary>
    public bool Save()
    {
        if (SaveHandler is null)
        {
            return false;
        }

        string? error = SaveHandler();
        if (error is null)
        {
            _saved.Text = T("plcwin.saved", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
            _saved.TooltipText = string.Empty;
            _saved.Modulate = Shell.Good;
        }
        else
        {
            _saved.Text = T("plcwin.save.failed", error);
            _saved.Modulate = Shell.Warn;
        }

        return error is null;
    }

    private bool HandleSaveKey(InputEventKey key)
    {
        if (key is { Keycode: Key.S, CtrlPressed: true, ShiftPressed: false, AltPressed: false })
        {
            Save();
            return true;
        }

        return false;
    }
}
