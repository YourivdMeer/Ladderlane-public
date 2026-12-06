using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Plc;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 66: small labels behind the lines of an editor, such as <c>= 42</c> after a declaration, the live value of a variable. They are drawn
/// by a layer (<see cref="StLiveLayer"/>) that lies over the editor: a script's own drawing in a <see cref="CodeEdit"/> comes before the text
/// and its background, so it would be painted over. Plan 67 puts the labels of the body here, too.
/// </summary>
public partial class StEditor
{
    private static readonly IReadOnlyDictionary<int, LiveLabel> NoLabels = new Dictionary<int, LiveLabel>();

    private IReadOnlyDictionary<int, LiveLabel> _liveLabels = NoLabels;
    private StLiveLayer? _liveLayer;

    /// <summary>The labels now, by line (0-based), for the self-test.</summary>
    public IReadOnlyDictionary<int, LiveLabel> LiveLabels => _liveLabels;

    /// <summary>The layer over the editor that draws the labels, or null while there never were any.</summary>
    public StLiveLayer? LiveLayer => _liveLayer;

    /// <summary>Shows these labels (null: none). Draws again only when something changed.</summary>
    public void SetLiveLabels(IReadOnlyDictionary<int, LiveLabel>? labels)
    {
        labels ??= NoLabels;
        if (labels.Count == _liveLabels.Count && labels.All(pair => _liveLabels.TryGetValue(pair.Key, out LiveLabel? old) && old == pair.Value))
        {
            return;
        }

        _liveLabels = labels;
        if (_liveLayer is null && labels.Count > 0)
        {
            _liveLayer = new StLiveLayer();
            AddChild(_liveLayer);
        }

        _liveLayer?.SetLabels(labels);
    }
}
