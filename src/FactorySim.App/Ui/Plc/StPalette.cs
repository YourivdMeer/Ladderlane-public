using FactorySim.Core.Iec;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>Plan 62: the colours of the ST editor, made from the colours of <see cref="Shell"/>.</summary>
public static class StPalette
{
    public static readonly Color Background = new(0.085f, 0.095f, 0.115f);
    public static readonly Color Text = new(0.86f, 0.88f, 0.92f);
    public static readonly Color CurrentLine = new(0.14f, 0.16f, 0.20f);
    public static readonly Color LineNumber = Shell.Muted with { A = 0.7f };
    public static readonly Color Selection = Shell.Accent with { A = 0.30f };

    /// <summary>The colour of a kind of piece.</summary>
    public static Color Of(StHighlightKind kind) => kind switch
    {
        StHighlightKind.Keyword => Shell.Accent,
        StHighlightKind.Type => new Color(0.45f, 0.85f, 0.85f),
        StHighlightKind.Number => Shell.Warn,
        StHighlightKind.String => Shell.Good,
        StHighlightKind.Comment => Shell.Muted,
        StHighlightKind.IoVariable => new Color(0.85f, 0.60f, 0.95f),
        StHighlightKind.Error => new Color(1.0f, 0.40f, 0.40f),
        _ => Text,
    };
}
