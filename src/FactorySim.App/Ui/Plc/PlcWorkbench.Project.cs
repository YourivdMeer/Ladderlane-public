using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 69: a program on its own, in the menu <em>Project ▾</em>: <em>Programma openen…</em> (another program file into the scene that is
/// open), <em>Programma opslaan als…</em> (a copy; the link with the scene stays), <em>Exporteren als ST…</em>, <em>Importeren uit ST…</em>
/// and <em>Voorbeeld invoegen</em> (the example programs that fit the scene). Every action also exists as a method that takes a path, so the
/// self-test does what the dialogs do without a dialog. A question comes first when something would be lost; <c>confirmed: true</c> is the
/// answer yes.
/// </summary>
public partial class PlcWorkbench
{
    public const int ProjectMenuOpen = 3;
    public const int ProjectMenuSaveAs = 4;
    public const int ProjectMenuExportSt = 5;
    public const int ProjectMenuImportSt = 6;
    public const int ProjectMenuExample = 7;

    private FileDialog? _fileDialog;
    private ConfirmationDialog? _question;
    private PopupMenu? _examplesMenu;
    private Action<string>? _onFileChosen;
    private Action? _onYes;
    private IReadOnlyList<PlcExampleFile> _examples = Array.Empty<PlcExampleFile>();

    /// <summary>The main window's answers for the files; set by <see cref="Main"/> before the window opens.</summary>
    public IPlcFiles? Files { get; set; }

    /// <summary>The dialog to choose a file, while it was used (for the self-test).</summary>
    public FileDialog? FileChooser => _fileDialog;

    /// <summary>The question that comes before something is replaced, while it was needed (for the self-test).</summary>
    public ConfirmationDialog? Question => _question;

    /// <summary>The submenu with the examples that fit the scene (for the self-test); it is rebuilt every time <em>Project</em> opens.</summary>
    public PopupMenu? ExamplesMenu => _examplesMenu;

    /// <summary>The titles of the examples in the submenu now, in order; empty while none fits.</summary>
    public IReadOnlyList<string> ExampleTitles => _examples.Select(example => example.Title).ToList();

    /// <summary>
    /// The items after <em>Opslaan</em> in <em>Project ▾</em> and the separator that closes them; called by <see cref="BuildSaveMenu"/> in the
    /// place where it used to add the separator.
    /// </summary>
    private void BuildProgramMenu(PopupMenu popup)
    {
        popup.AddItem(T("plcwin.menu.open"), ProjectMenuOpen);
        popup.AddItem(T("plcwin.menu.saveas"), ProjectMenuSaveAs);
        popup.AddSeparator();
        popup.AddItem(T("plcwin.menu.exportst"), ProjectMenuExportSt);
        popup.AddItem(T("plcwin.menu.importst"), ProjectMenuImportSt);
        _examplesMenu = new PopupMenu { Name = "ExamplesMenu" };
        popup.AddChild(_examplesMenu);
        popup.AddSubmenuNodeItem(T("plcwin.menu.example"), _examplesMenu, ProjectMenuExample);
        _examplesMenu.IdPressed += id => InsertExample((int)id);
        popup.AboutToPopup += RefreshExamples;
        popup.AddSeparator();
        popup.IdPressed += id =>
        {
            switch ((int)id)
            {
                case ProjectMenuOpen:
                    ChooseFile(FileDialog.FileModeEnum.OpenFile, T("plcwin.open.title"), T("plcwin.filter.program", PlcProjectFile.Extension), string.Empty, path => OpenProgram(path));
                    break;
                case ProjectMenuSaveAs:
                    ChooseFile(FileDialog.FileModeEnum.SaveFile, T("plcwin.saveas.title"), T("plcwin.filter.program", PlcProjectFile.Extension), Files?.DefaultProgramName ?? string.Empty, path => SaveProgramCopy(path));
                    break;
                case ProjectMenuExportSt:
                    ChooseFile(FileDialog.FileModeEnum.SaveFile, T("plcwin.exportst.title"), T("plcwin.filter.st", StFile.Extension), Files?.DefaultStName ?? string.Empty, path => ExportSt(path));
                    break;
                case ProjectMenuImportSt:
                    ChooseFile(FileDialog.FileModeEnum.OpenFile, T("plcwin.importst.title"), T("plcwin.filter.st", StFile.Extension), string.Empty, path => ImportSt(path));
                    break;
            }
        };
    }

    /// <summary>Fills the submenu with the examples that fit the scene as it is now.</summary>
    public void RefreshExamples()
    {
        _examples = Files?.FittingExamples() ?? Array.Empty<PlcExampleFile>();
        if (_examplesMenu is null)
        {
            return;
        }

        _examplesMenu.Clear();
        for (int i = 0; i < _examples.Count; i++)
        {
            _examplesMenu.AddItem(_examples[i].Title, i);
        }

        if (_examples.Count == 0)
        {
            _examplesMenu.AddItem(T("plcwin.menu.example.none"), 0);
            _examplesMenu.SetItemDisabled(0, true);
        }
    }

    // ---------------------------------------------------------------- a program file

    /// <summary>
    /// <em>Programma openen…</em>: reads a program file and makes it the program of this scene. A file that cannot be read changes nothing.
    /// When the program in the window has changes that are not saved, the question comes first (the answer yes calls this again with
    /// <paramref name="confirmed"/>). The PLC stops; the I/O table and the bar then show what does not fit this scene. Nothing counts as
    /// saved: <em>Opslaan</em> writes the opened program as the program of this scene. Returns true when it was opened.
    /// </summary>
    public bool OpenProgram(string path, bool confirmed = false)
    {
        if (Files is null)
        {
            return false;
        }

        string name = Path.GetFileName(path);
        PlcProject? project = Files.ReadProgram(path, out string? error);
        if (project is null)
        {
            SetFileStatus(T("plcwin.open.failed", name, error ?? string.Empty), ok: false);
            return false;
        }

        if (!confirmed && Files.ProgramChangedSinceSave)
        {
            Ask(T("plcwin.ask.open.title"), T("plcwin.ask.open.text", name), () => OpenProgram(path, confirmed: true));
            return false;
        }

        Files.Install(project);
        SetFileStatus(T("plcwin.opened", name), ok: true, tip: T("plcwin.opened.tip"));
        return true;
    }

    /// <summary>
    /// <em>Programma opslaan als…</em>: writes a copy of the program to this path (<c>.fsplc.json</c> is added to a name without it). The
    /// program file of the scene and the state <em>saved</em> are not touched. Returns true when it was written.
    /// </summary>
    public bool SaveProgramCopy(string path)
    {
        if (Files is null || _project is null)
        {
            return false;
        }

        string target = PlcProjectFile.WithProgramExtension(path);
        string? error = Files.SaveCopy(target, _project);
        SetFileStatus(error is null ? T("plcwin.copied", Path.GetFileName(target)) : T("plcwin.copy.failed", error), ok: error is null, tip: error is null ? target : null);
        return error is null;
    }

    // ---------------------------------------------------------------- ST

    /// <summary>
    /// <em>Exporteren als ST…</em>: writes <c>PLC_PRG</c> in the form of the acceptance program (<see cref="StFile"/>) to this path (<c>.st</c> is
    /// added to a name without an extension). Returns true when it was written.
    /// </summary>
    public bool ExportSt(string path)
    {
        if (_project is null)
        {
            return false;
        }

        string target = StFile.WithExtension(path);
        (string declaration, string body) = CurrentTexts(_project.Main);
        try
        {
            string os = PlcFilePaths.ToOs(target);
            if (Path.GetDirectoryName(os) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(os, StFile.Export(declaration, body, Files?.SceneName ?? string.Empty), new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            SetFileStatus(T("plcwin.st.export.failed", e.Message), ok: false);
            return false;
        }

        SetFileStatus(T("plcwin.st.exported", Path.GetFileName(target)), ok: true, tip: target);
        return true;
    }

    /// <summary>
    /// <em>Importeren uit ST…</em>: reads an ST file into <c>PLC_PRG</c> (declaration and body), as one step that undo takes back. When
    /// <c>PLC_PRG</c> has code already the question comes first. A file that is not a program says why and changes nothing. Returns true when
    /// it was read.
    /// </summary>
    public bool ImportSt(string path, bool confirmed = false)
    {
        string text;
        try
        {
            text = File.ReadAllText(PlcFilePaths.ToOs(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            SetFileStatus(T("plcwin.st.import.failed", Path.GetFileName(path), e.Message), ok: false);
            return false;
        }

        return ApplySt(text, Path.GetFileName(path), confirmed);
    }

    /// <summary>
    /// <em>Voorbeeld invoegen</em>: the example at this place in <see cref="ExampleTitles"/> goes into <c>PLC_PRG</c>, the same way as
    /// <see cref="ImportSt"/> does it, with the same question when there is code already.
    /// </summary>
    public bool InsertExample(int index, bool confirmed = false)
    {
        if (index < 0 || index >= _examples.Count)
        {
            return false;
        }

        return ApplySt(_examples[index].Text, _examples[index].Title, confirmed);
    }

    private bool ApplySt(string text, string name, bool confirmed)
    {
        if (_project is null)
        {
            return false;
        }

        StFileContent content;
        try
        {
            content = StFile.Import(text);
        }
        catch (PlcProjectException e)
        {
            SetFileStatus(T("plcwin.st.import.failed", name, T(e.Key, e.Args)), ok: false);
            return false;
        }

        PlcPou pou = _project.Main;
        (string declaration, string body) = CurrentTexts(pou);
        bool replaces = StFile.HasCode(declaration, body) && (declaration != content.Declaration || body != content.Body);
        if (!confirmed && replaces)
        {
            Ask(T("plcwin.ask.st.title"), T("plcwin.ask.st.text", name), () => ApplySt(text, name, confirmed: true));
            return false;
        }

        PouView view = _views[pou];
        Retype(view.Declaration, content.Declaration, value => pou.Declaration = value);
        Retype(view.Body, content.Body, value => pou.Body = value);
        Check(refreshIo: true);
        SetFileStatus(T("plcwin.st.imported", name), ok: true);
        return true;
    }

    private (string Declaration, string Body) CurrentTexts(PlcPou pou) =>
        _views.TryGetValue(pou, out PouView? view) ? (view.Declaration.Text, view.Body.Text) : (pou.Declaration, pou.Body);

    // ---------------------------------------------------------------- dialogs and the status line

    private void ChooseFile(FileDialog.FileModeEnum mode, string title, string filter, string name, Action<string> then)
    {
        if (_fileDialog is null)
        {
            _fileDialog = new FileDialog { Name = "ProgramFileDialog", Access = FileDialog.AccessEnum.Filesystem, Size = new Vector2I(820, 520) };
            _fileDialog.FileSelected += path =>
            {
                Action<string>? action = _onFileChosen;
                _onFileChosen = null;
                action?.Invoke(path);
            };
            AddChild(_fileDialog);
        }

        _onFileChosen = then;
        _fileDialog.FileMode = mode;
        _fileDialog.Title = title;
        _fileDialog.Filters = new[] { filter };
        if (Files is not null)
        {
            _fileDialog.CurrentDir = Files.ProgramFolder;
        }

        _fileDialog.CurrentFile = name;
        _fileDialog.PopupCentered();
    }

    private void Ask(string title, string text, Action yes)
    {
        if (_question is null)
        {
            _question = new ConfirmationDialog { Name = "ProgramQuestion", OkButtonText = T("plcwin.ask.replace"), CancelButtonText = T("common.cancel") };
            _question.Confirmed += () =>
            {
                Action? action = _onYes;
                _onYes = null;
                action?.Invoke();
            };
            _question.Canceled += () => _onYes = null;
            AddChild(_question);
        }

        _onYes = yes;
        _question.Title = title;
        _question.DialogText = text;
        _question.PopupCentered();
    }

    /// <summary>Says how a file action went in the status bar: green when it worked, orange when not. The text is clipped; the tooltip has it whole.</summary>
    private void SetFileStatus(string text, bool ok, string? tip = null)
    {
        _saved.ClipText = true;
        _saved.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _saved.CustomMinimumSize = new Vector2(230, 0);
        _saved.MouseFilter = MouseFilterEnum.Pass;
        _saved.Text = text;
        _saved.TooltipText = tip ?? text;
        _saved.Modulate = ok ? Shell.Good : Shell.Warn;
    }
}
