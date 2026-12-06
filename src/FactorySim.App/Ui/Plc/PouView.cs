using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>Plan 62: one POU as a tab: the declaration above and the body below, with a bar between them that moves.</summary>
public partial class PouView : VSplitContainer
{
    private readonly Func<IReadOnlyList<ExternalSymbol>>? _io;

    /// <param name="io">The I/O variables of the scene, for the completion; null for none.</param>
    public PouView(PlcPou pou, Func<IReadOnlyList<ExternalSymbol>>? io = null)
    {
        Pou = pou;
        _io = io;
        Name = pou.Name;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        Declaration = Part("plcwin.part.declaration", "DeclarationEdit", pou.Declaration, text => pou.Declaration = text, 0.28f);
        Body = Part("plcwin.part.body", "BodyEdit", pou.Body, text => pou.Body = text, 0.72f);
    }

    public PlcPou Pou { get; }

    public StEditor Declaration { get; }

    public StEditor Body { get; }

    /// <summary>Raised when the text of one of the two editors changed (typing).</summary>
    public event Action? Edited;

    /// <summary>Raised when the cursor of one of the two editors moves.</summary>
    public event Action<StEditor>? CaretMoved;

    /// <summary>The editor of a part of the POU.</summary>
    public StEditor Editor(IecPart part) => part == IecPart.Declaration ? Declaration : Body;

    /// <summary>The local variables of the declaration and the I/O variables: what the completion offers.</summary>
    public IReadOnlyList<ExternalSymbol> CompletionSymbols() =>
        StCompletion.LocalSymbols(Declaration.Text).Concat(_io?.Invoke() ?? Array.Empty<ExternalSymbol>()).ToList();

    private StEditor Part(string captionKey, string nodeName, string text, Action<string> store, float weight)
    {
        var box = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = weight };
        box.AddChild(Shell.Heading(T(captionKey)));
        var editor = new StEditor { Name = nodeName };
        editor.SetSource(text);
        editor.CompletionSymbols = CompletionSymbols;
        editor.TextChanged += () =>
        {
            store(editor.Text);
            Edited?.Invoke();
        };
        editor.CaretChanged += () => CaretMoved?.Invoke(editor);
        box.AddChild(editor);
        AddChild(box);
        return editor;
    }
}
