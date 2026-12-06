using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 67: the labels behind the lines of the body, <c>bRun = TRUE, nStep = 10</c>. They come from the program that was loaded, like the
/// labels behind the declaration (<see cref="UpdateDeclarationLabels"/>): the lines are those of the text that was loaded, so a body that was
/// changed since has no labels. Which variables stand on which line is read from the loaded text only when that text is another one.
/// </summary>
public partial class PlcWorkbench
{
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<string>> NoNames = new Dictionary<int, IReadOnlyList<string>>();

    private string? _watchedBody;
    private IReadOnlyDictionary<int, IReadOnlyList<string>> _watchedNames = NoNames;

    /// <summary>How often the variables per line were read from a text, for the self-test: once per loaded body, not once per refresh.</summary>
    public int WatchParses { get; private set; }

    /// <summary>The variables on each line (1-based) of the text that was loaded, read once per text.</summary>
    private IReadOnlyDictionary<int, IReadOnlyList<string>> NamesOf(string body)
    {
        if (_watchedBody != body)
        {
            _watchedNames = StWatch.VariablesPerLine(body);
            _watchedBody = body;
            WatchParses++;
        }

        return _watchedNames;
    }

    /// <summary>The labels behind the lines of the body of every POU whose body is still the one that was loaded; the others have none.</summary>
    private void UpdateBodyLabels(EmbeddedPlcLink link)
    {
        PlcProject? loaded = Host?.Session.Loaded;
        foreach (PouView view in _views.Values)
        {
            PlcPou? was = loaded?.Pous.FirstOrDefault(p => p.Name == view.Pou.Name);
            bool same = view.Pou.Name == link.Program.Name && was is not null && was.Body == view.Pou.Body;
            view.Body.SetLiveLabels(same ? LiveValues.BodyLabels(link.Program, NamesOf(was!.Body)) : null);
        }
    }
}
