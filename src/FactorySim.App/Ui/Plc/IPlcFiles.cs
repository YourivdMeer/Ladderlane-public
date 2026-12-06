using System.Collections.Generic;
using FactorySim.Core.Plc;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>One example program that fits the scene: where it is, the name for the menu, and its text.</summary>
public sealed record PlcExampleFile(string Path, string Title, string Text);

/// <summary>
/// Plan 69: what the files of the programming window need from the main window: where the file dialogs start, the names they propose,
/// reading and installing a program of another file, saving a copy, and the example programs that fit the scene. <see cref="Main"/>
/// answers. Kept apart from <see cref="IPlcHost"/>, which does not change.
/// </summary>
public interface IPlcFiles
{
    /// <summary>The name of the scene, for the header of an ST file.</summary>
    string SceneName { get; }

    /// <summary>The folder (a file system path) where the dialogs of <em>Programma openen…</em> and <em>Programma opslaan als…</em> start.</summary>
    string ProgramFolder { get; }

    /// <summary>The file name proposed for a copy of the program: the one of the program file of the scene.</summary>
    string DefaultProgramName { get; }

    /// <summary>The file name proposed for an ST export.</summary>
    string DefaultStName { get; }

    /// <summary>True when the program differs from what was last saved or loaded: opening another program would lose that.</summary>
    bool ProgramChangedSinceSave { get; }

    /// <summary>Reads and checks a program file; null with <paramref name="error"/> (in the language of the UI) when it cannot be used. Nothing changes.</summary>
    PlcProject? ReadProgram(string path, out string? error);

    /// <summary>Makes this program the one of the scene: the PLC stops, the window shows it, and the next save writes it.</summary>
    void Install(PlcProject project);

    /// <summary>Writes a copy of the program to this path (the program file of the scene is not touched). Returns an error text, or null.</summary>
    string? SaveCopy(string path, PlcProject project);

    /// <summary>The example programs whose <c>IO.</c> names all exist in the scene, read now.</summary>
    IReadOnlyList<PlcExampleFile> FittingExamples();
}

/// <summary>A path of a file dialog or of the project (<c>user://</c>, <c>res://</c>) as a path of the operating system.</summary>
public static class PlcFilePaths
{
    public static string ToOs(string path) =>
        path.StartsWith("user://", System.StringComparison.Ordinal) || path.StartsWith("res://", System.StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
}
