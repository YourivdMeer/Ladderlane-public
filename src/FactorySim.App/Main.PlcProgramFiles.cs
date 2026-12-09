using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Plan 69: a program on its own. What the programming window needs to open a program file in the scene that is open, to save a copy,
/// to name an ST file, and to list the example programs that fit the scene (<c>res://plc/voorbeelden/&lt;language&gt;/*.st</c>).
/// </summary>
public partial class Main
{
    /// <summary>The folder of the example programs, with a folder per language; <c>*.st</c> is in the <c>include_filter</c> of the export, so they are in the pck.</summary>
    public const string PlcExamplesFolder = "res://plc/voorbeelden";

    private IPlcFiles? _plcFilesHost;

    /// <summary>The files of the programming window; made when the window opens.</summary>
    private IPlcFiles PlcFilesHost => _plcFilesHost ??= new PlcFiles(this);

    /// <summary>
    /// The folder of the examples for the UI language: <c>res://plc/voorbeelden/&lt;code&gt;</c>, or that of English when the language has
    /// none (<see cref="PlcExamples.LanguageOf"/>). An example is one file per language; a file loose in the folder itself is not shown.
    /// </summary>
    public string PlcExamplesLanguageFolder()
    {
        string? code = PlcExamples.LanguageOf(DirAccess.GetDirectoriesAt(PlcExamplesFolder), FactorySim.Core.Localization.Strings.Current.Active);
        return code is null ? PlcExamplesFolder : $"{PlcExamplesFolder}/{code}";
    }

    /// <summary>The example programs whose <c>IO.</c> names all exist in the scene, by file name (plan 69).</summary>
    public IReadOnlyList<PlcExampleFile> PlcFittingExamples()
    {
        var found = new List<PlcExampleFile>();
        string examples = PlcExamplesLanguageFolder();
        using DirAccess? folder = DirAccess.Open(examples);
        if (folder is null)
        {
            return found;
        }

        IReadOnlyList<IoVariable> variables = PlcIoVariables();
        foreach (string name in folder.GetFiles().Where(file => file.EndsWith(StFile.Extension, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase))
        {
            string path = examples + "/" + name;
            string text = FileAccess.GetFileAsString(path);
            if (text.Length > 0 && PlcExamples.Fits(text, variables))
            {
                found.Add(new PlcExampleFile(path, PlcExamples.TitleOf(name, text), text));
            }
        }

        return found;
    }

    private sealed class PlcFiles : IPlcFiles
    {
        private readonly Main _main;

        public PlcFiles(Main main) => _main = main;

        public string SceneName => _main._scene.Name;

        public string ProgramFolder
        {
            get
            {
                string folder = ProjectSettings.GlobalizePath(ScenePaths.OwnFolder);
                System.IO.Directory.CreateDirectory(folder);
                return folder;
            }
        }

        public string DefaultProgramName => System.IO.Path.GetFileName(PlcProjectFile.PathFor(_main._editor.DefaultSavePath()));

        public string DefaultStName => AutosavePolicy.SafeName(_main._scene.Name) + StFile.Extension;

        public bool ProgramChangedSinceSave => _main._editor.ProgramChangedSinceSave;

        public PlcProject? ReadProgram(string path, out string? error)
        {
            try
            {
                error = null;
                return PlcProjectFile.FromJson(System.IO.File.ReadAllText(PlcFilePaths.ToOs(path)));
            }
            catch (PlcProjectException e)
            {
                error = PlcReason(e);
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or NotSupportedException)
            {
                error = e.Message;
            }

            return null;
        }

        public void Install(PlcProject project) => _main.InstallPlcProject(project);

        public string? SaveCopy(string path, PlcProject project)
        {
            try
            {
                PlcProjectFile.SaveCopy(PlcFilePaths.ToOs(path), project);
                return null;
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return e.Message;
            }
        }

        public IReadOnlyList<PlcExampleFile> FittingExamples() => _main.PlcFittingExamples();
    }
}
