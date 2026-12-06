using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Plan 68: the program file next to the scene, seen from the editor. Saving writes it with the scene; when the file at the target is
/// there but cannot be read, saving asks first whether it may be replaced, and says no with nothing written when the answer is no.
/// </summary>
public partial class SceneEditor
{
    private ConfirmationDialog? _brokenPlcDialog;
    private string? _brokenPlcPath;

    /// <summary>The scene file whose broken program file the open question is about, or null while there is no question (for the self-test).</summary>
    public string? PendingBrokenProgramPath => _brokenPlcDialog is { Visible: true } ? _brokenPlcPath : null;

    /// <summary>The dialog <em>replace the program file?</em>, or null while it was never needed (for the self-test).</summary>
    public ConfirmationDialog? BrokenProgramDialog => _brokenPlcDialog;

    /// <summary>
    /// Saving would overwrite a program file that cannot be read. Nothing is saved; the question is asked (never in a self-test, which
    /// calls <see cref="SaveTo"/> with <c>replaceBrokenProgram</c> itself). Returns the text that says why nothing was saved.
    /// </summary>
    private string RefuseBrokenProgram(string scenePath, string? reason)
    {
        string file = System.IO.Path.GetFileName(PlcProjectFile.PathFor(scenePath));
        string text = T("plcfile.save.broken", file, reason ?? string.Empty);
        if (_main.SelfTestRun)
        {
            return text;
        }

        if (_brokenPlcDialog is null)
        {
            _brokenPlcDialog = new ConfirmationDialog
            {
                Name = "BrokenProgramDialog",
                Title = T("plcfile.save.title"),
                OkButtonText = T("plcfile.save.replace"),
                CancelButtonText = T("common.cancel"),
            };
            _brokenPlcDialog.Confirmed += () =>
            {
                if (_brokenPlcPath is { } path)
                {
                    SaveTo(path, replaceBrokenProgram: true);
                }
            };
            _brokenPlcDialog.Canceled += () => ShowStatus(T("plcfile.save.cancelled"));
            AddChild(_brokenPlcDialog);
        }

        _brokenPlcPath = scenePath;
        _brokenPlcDialog.DialogText = text + "\n\n" + T("plcfile.save.ask", file);
        _brokenPlcDialog.PopupCentered();
        return text;
    }
}
