using System;
using FactorySim.App.Ui;
using FactorySim.Core.Scenes;

namespace FactorySim.App;

/// <summary>Plan 42: editing the operator panel of the scene; each change is one step for undo.</summary>
public partial class SceneEditor
{
    /// <summary>
    /// Runs one change to the panel of the scene (an operation of <see cref="Scene"/>, which gives an error text or
    /// null) as one undo step, and builds the scene again. An error changes nothing and shows in the status bar.
    /// </summary>
    public string? EditPanel(Func<Scene, string?> change)
    {
        _history.Record(_main.Scene);
        string? error = change(_main.Scene);
        if (error is not null)
        {
            _history.DropLast();
            ShowStatus(error, isError: true);
            return error;
        }

        return Rebuild();
    }

    /// <summary>The window Bedieningspaneel ontwerpen (Scène ▾), for the self-test.</summary>
    public PanelDesigner PanelDesigner { get; private set; } = null!;

    private void BuildPanelDesigner()
    {
        PanelDesigner = new PanelDesigner(() => _main.Scene, EditPanel, SetPanelFixedChecked)
        {
            Name = "PanelDesigner",
            CatalogGetter = () => _main.Catalog,
        };
        AddChild(PanelDesigner);
        _main.SceneChanged += PanelDesigner.RefreshLater;
    }

    private void AskPanel() => PanelDesigner.Open();

    /// <summary>The check mark of the fixed tags (Start button, Stop button, Run lamp), as one undo step.</summary>
    public string? SetPanelFixedChecked(bool value) =>
        _main.Scene.PanelFixed == value ? null : EditPanel(scene => scene.SetPanelFixed(value, _main.Catalog));
}
