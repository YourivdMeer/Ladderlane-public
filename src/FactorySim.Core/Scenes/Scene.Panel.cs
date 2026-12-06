namespace FactorySim.Core.Scenes;

/// <summary>The operator panel of a scene (plan 42): elements with their own tags and no 3D part.</summary>
public sealed partial class Scene
{
    /// <summary>The panel elements in rows. Empty by default.</summary>
    public ScenePanel Panel { get; } = new();

    /// <summary>Default names of new elements, followed by a number.</summary>
    private static string DefaultName(PanelElementKind kind) => kind switch
    {
        PanelElementKind.Button => "Knop",
        PanelElementKind.Switch => "Schakelaar",
        PanelElementKind.Estop => "Noodstop",
        PanelElementKind.Lamp => "Lamp",
        PanelElementKind.Knob => "Draaiknop",
        _ => "Display",
    };

    /// <summary>
    /// Adds an element at (row, index); row = number of rows starts a new row. Returns an error text, or null and
    /// the new element in <paramref name="added"/>. Changes nothing on an error.
    /// </summary>
    public string? AddPanelElement(int row, int index, PanelElementKind kind, AssetCatalog catalog, out PanelElement? added)
    {
        added = null;
        string name = FreeName(DefaultName(kind), catalog);
        var element = new PanelElement(Panel.NextId(), kind, name);
        string? error = Change(catalog, () => Panel.Insert(row, index, element));
        if (error is null)
        {
            added = element;
        }

        return error;
    }

    /// <summary>Starts an empty row at the end; an empty row is not saved.</summary>
    public string? AddPanelRow() => Panel.AddRow();

    public string? MovePanelElement(string id, int row, int index, AssetCatalog catalog) =>
        Change(catalog, () => Panel.Move(id, row, index));

    public string? RemovePanelElement(string id, AssetCatalog catalog) => Change(catalog, () => Panel.Remove(id));

    public string? RenamePanelElement(string id, string name, AssetCatalog catalog)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return "The name cannot be empty.";
        }

        return Edit(id, catalog, element => element with { Name = name });
    }

    /// <summary>Sets the text on the panel; empty or equal to the name goes back to following the name.</summary>
    public string? SetPanelElementLabel(string id, string label, AssetCatalog catalog)
    {
        label = label.Trim();
        return Edit(id, catalog, element => element with { Label = label.Length == 0 || label == element.Name ? null : label });
    }

    public string? SetPanelElementColor(string id, string color, AssetCatalog catalog)
    {
        if (!PanelColors.All.Contains(color))
        {
            return $"'{color}' is not a panel colour.";
        }

        if (Panel.Find(id) is { HasColor: false })
        {
            return "This element has no colour setting.";
        }

        return Edit(id, catalog, element => element with { Color = color == PanelColors.DefaultFor(element.Kind) ? null : color });
    }

    public string? SetPanelElementStart(string id, int start, AssetCatalog catalog)
    {
        if (Panel.Find(id) is { Kind: not PanelElementKind.Knob })
        {
            return "Only a knob has a start value.";
        }

        return Edit(id, catalog, element => element with { Start = Math.Clamp(start, 0, KnobLogic.Maximum) });
    }

    public string? SetPanelElementDecimals(string id, int decimals, AssetCatalog catalog)
    {
        if (Panel.Find(id) is { Kind: not PanelElementKind.Display })
        {
            return "Only a display has decimals.";
        }

        return Edit(id, catalog, element => element with { Decimals = Math.Clamp(decimals, 0, DisplayText.MaxDecimals) });
    }

    private string? Edit(string id, AssetCatalog catalog, Func<PanelElement, PanelElement> change)
    {
        if (Panel.Find(id) is null)
        {
            return $"The panel has no element '{id}'.";
        }

        return Change(catalog, () =>
        {
            Panel.Replace(id, change);
            return null;
        });
    }

    /// <summary>Runs a change of the panel; when it fails or a tag name would exist twice, the panel is put back.</summary>
    private string? Change(AssetCatalog catalog, Func<string?> change)
    {
        List<List<PanelElement>> before = Panel.Snapshot();
        string? error = change();
        if (error is null)
        {
            error = NameProblem(catalog);
        }

        if (error is not null)
        {
            Panel.Restore(before);
        }

        return error;
    }

    private string? NameProblem(AssetCatalog catalog)
    {
        try
        {
            SceneTags.Build(this, catalog);
            return null;
        }
        catch (SceneException e)
        {
            System.Text.RegularExpressions.Match name = System.Text.RegularExpressions.Regex.Match(e.Message, "'([^']+)'");
            return name.Success ? $"The name '{name.Groups[1].Value}' is already used." : e.Message;
        }
    }

    private string FreeName(string stem, AssetCatalog catalog)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        if (PanelFixed)
        {
            taken.UnionWith(new[] { SceneTags.StartButton, SceneTags.StopButton, SceneTags.RunLamp });
        }

        taken.UnionWith(new[] { SceneTags.SimRunning, SceneTags.SimPaused, SceneTags.SimReset });
        foreach (SceneItem item in Items)
        {
            if (catalog.Find(item.Asset) is { } asset)
            {
                taken.UnionWith(SceneTags.TagsOf(item, asset).Select(tag => tag.Name));
            }
        }

        taken.UnionWith(Panel.Elements.Select(element => element.Name));
        int n = 1;
        while (taken.Contains($"{stem} {n}"))
        {
            n++;
        }

        return $"{stem} {n}";
    }
}
