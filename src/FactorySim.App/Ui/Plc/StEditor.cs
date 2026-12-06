using System;
using System.Collections.Generic;
using FactorySim.Core.Iec;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 62: a text editor for ST: line numbers, indenting with 4 spaces, brackets, undo (built into <see cref="CodeEdit"/>),
/// and the colours of <see cref="StHighlighter"/>. Plan 63 adds the marks of the messages (a sign in the gutter, a tint and an
/// underline, the text as a tooltip) and the completion. The editor draws the sign and the tint itself; the underline is drawn by a layer
/// over the editor (<see cref="StMarkLayer"/>, plan 74), because a drawing of the editor's own script is covered by its text.
/// </summary>
public partial class StEditor : CodeEdit
{
    private static readonly Color ErrorTint = new(1f, 0.30f, 0.30f, 0.16f);
    private static readonly Color WarningTint = new(1f, 0.75f, 0.25f, 0.12f);
    private static readonly Color InfoTint = new(0.45f, 0.70f, 1f, 0.10f);
    private static readonly Color FlashTint = new(1f, 0.92f, 0.45f, 0.45f);

    private readonly int _markGutter;
    private readonly Dictionary<int, StMark> _marks = new();
    private int _flashLine = -1;
    private StMarkLayer? _markLayer;

    public StEditor()
    {
        Highlighter = new StHighlighter();
        SyntaxHighlighter = Highlighter;
        GuttersDrawLineNumbers = true;
        IndentUseSpaces = true;
        IndentSize = 4;
        IndentAutomatic = true;
        AutoBraceCompletionEnabled = true;
        AutoBraceCompletionHighlightMatching = true;
        HighlightCurrentLine = true;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(240, 60);
        ScrollSmooth = false;

        AddThemeColorOverride("font_color", StPalette.Text);
        AddThemeColorOverride("background_color", StPalette.Background);
        AddThemeColorOverride("current_line_color", StPalette.CurrentLine);
        AddThemeColorOverride("line_number_color", StPalette.LineNumber);
        AddThemeColorOverride("caret_color", StPalette.Text);
        AddThemeColorOverride("selection_color", StPalette.Selection);
        if (DisplayServer.GetName() != "headless")
        {
            AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Consolas", "Cascadia Mono", "Courier New", "monospace" } });
        }

        // The gutter of the messages: a sign per line with a message.
        _markGutter = GetGutterCount();
        AddGutter();
        SetGutterType(_markGutter, TextEdit.GutterType.String);
        SetGutterWidth(_markGutter, 22);
        SetGutterName(_markGutter, "messages");
        SetGutterOverwritable(_markGutter, false);

        // Completion: asked for after every letter and after the dot, and with Ctrl+Space.
        CodeCompletionEnabled = true;
        var prefixes = new Godot.Collections.Array<string> { "." };
        for (char c = 'a'; c <= 'z'; c++)
        {
            prefixes.Add(c.ToString());
            prefixes.Add(char.ToUpperInvariant(c).ToString());
        }

        prefixes.Add("_");
        CodeCompletionPrefixes = prefixes;
        CodeCompletionRequested += OnCompletionRequested;

        TextChanged += () => Highlighter.Refresh(Text);
    }

    /// <summary>The colours of this editor.</summary>
    public StHighlighter Highlighter { get; }

    /// <summary>The names to offer: the local variables (no list name) and the I/O variables; set by the view of the POU.</summary>
    public Func<IReadOnlyList<ExternalSymbol>>? CompletionSymbols { get; set; }

    /// <summary>The marks now, line (0-based) to mark; for the self-test.</summary>
    public IReadOnlyDictionary<int, StMark> Marks => _marks;

    /// <summary>The layer over the editor that draws the underlines of the marks, or null while nothing was ever marked.</summary>
    public StMarkLayer? MarkLayer => _markLayer;

    /// <summary>The line (0-based) that lights up, or -1.</summary>
    public int FlashLine => _flashLine;

    /// <summary>Puts a text in the editor, without a change that counts as typing.</summary>
    public void SetSource(string text)
    {
        Text = text;
        Highlighter.Refresh(text);
        ClearUndoHistory();
    }

    /// <summary>Removes every mark of a message.</summary>
    public void ClearMarks()
    {
        foreach (int line in _marks.Keys)
        {
            if (line < GetLineCount())
            {
                SetLineGutterText(line, _markGutter, string.Empty);
                SetLineBackgroundColor(line, new Color(0, 0, 0, 0));
            }
        }

        _marks.Clear();
        _markLayer?.Refresh();
    }

    /// <summary>Marks a line (0-based) with a message: the worst one on a line wins, the texts of all of them are the tooltip.</summary>
    public void Mark(int line, int column, int length, IecSeverity severity, string text)
    {
        if (line < 0 || line >= GetLineCount())
        {
            return;
        }

        if (_marks.TryGetValue(line, out StMark? old))
        {
            old.Texts.Add(text);
            old.Spans.Add((column, length));
            if (severity < old.Severity)
            {
                _marks[line] = old with { Severity = severity };
            }
        }
        else
        {
            _marks[line] = new StMark(severity, new List<string> { text }, new List<(int, int)> { (column, length) });
        }

        StMark mark = _marks[line];
        SetLineGutterText(line, _markGutter, mark.Severity == IecSeverity.Error ? "●" : mark.Severity == IecSeverity.Warning ? "▲" : "i");
        SetLineGutterItemColor(line, _markGutter, SignColour(mark.Severity));
        SetLineBackgroundColor(line, TintOf(mark.Severity));
        if (_markLayer is null)
        {
            _markLayer = new StMarkLayer();
            AddChild(_markLayer);
        }

        _markLayer.Refresh();
    }

    /// <summary>Puts the cursor on a place (0-based) and lets the line light up for a moment.</summary>
    public void GoTo(int line, int column)
    {
        line = Math.Clamp(line, 0, GetLineCount() - 1);
        SetCaretLine(line);
        SetCaretColumn(Math.Clamp(column, 0, GetLine(line).Length));
        CenterViewportToCaret();
        GrabFocus();
        _flashLine = line;
        SetLineBackgroundColor(line, FlashTint);
        if (IsInsideTree())
        {
            GetTree().CreateTimer(0.7).Timeout += () => EndFlash(line);
        }
    }

    /// <summary>Ends the light of a line: the tint of its message comes back, or none.</summary>
    public void EndFlash(int line)
    {
        if (!IsInstanceValid(this))
        {
            return;          // the timer outlived the editor (a new scene made a new program)
        }

        if (_flashLine == line)
        {
            _flashLine = -1;
        }

        if (line >= 0 && line < GetLineCount())
        {
            SetLineBackgroundColor(line, _marks.TryGetValue(line, out StMark? mark) ? TintOf(mark.Severity) : new Color(0, 0, 0, 0));
        }
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        Vector2I place = GetLineColumnAtPos(new Vector2I((int)atPosition.X, (int)atPosition.Y), false);
        return place.Y >= 0 && _marks.TryGetValue(place.Y, out StMark? mark) ? string.Join("\n", mark.Texts) : string.Empty;
    }

    private static Color TintOf(IecSeverity severity) => severity switch
    {
        IecSeverity.Error => ErrorTint,
        IecSeverity.Warning => WarningTint,
        _ => InfoTint,
    };

    /// <summary>The colour of the sign in the gutter and of the underline (<see cref="StMarkLayer"/>) of a message.</summary>
    internal static Color SignColour(IecSeverity severity) => severity switch
    {
        IecSeverity.Error => new Color(1.0f, 0.40f, 0.40f),
        IecSeverity.Warning => Shell.Warn,
        _ => Shell.Accent,
    };

    private void OnCompletionRequested()
    {
        RequestCompletion();
    }

    /// <summary>Fills the list of the completion for the cursor; the engine shows it.</summary>
    public void RequestCompletion()
    {
        IReadOnlyList<ExternalSymbol> symbols = CompletionSymbols?.Invoke() ?? Array.Empty<ExternalSymbol>();
        foreach (StCompletionItem item in StCompletion.At(Text, GetCaretLine() + 1, GetCaretColumn() + 1, symbols))
        {
            CodeEdit.CodeCompletionKind kind = item.Kind switch
            {
                StCompletionKind.Variable => CodeEdit.CodeCompletionKind.Variable,
                StCompletionKind.Io => CodeEdit.CodeCompletionKind.Member,
                StCompletionKind.Function => CodeEdit.CodeCompletionKind.Function,
                _ => CodeEdit.CodeCompletionKind.PlainText,
            };
            AddCodeCompletionOption(kind, item.Detail.Length > 0 ? $"{item.Text}  {item.Detail}" : item.Text, item.Text);
        }

        UpdateCodeCompletionOptions(true);
    }
}

/// <summary>What is marked on a line: the worst severity, the texts and the places (column and length, 0-based).</summary>
public sealed record StMark(IecSeverity Severity, List<string> Texts, List<(int Column, int Length)> Spans);
