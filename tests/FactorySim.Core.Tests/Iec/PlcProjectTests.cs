using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 62: the program of the built-in PLC, in memory.</summary>
public class PlcProjectTests
{
    [Fact]
    public void A_new_project_has_one_empty_PLC_PRG_in_ST()
    {
        var project = new PlcProject();
        PlcPou pou = Assert.Single(project.Pous);
        Assert.Equal("PLC_PRG", pou.Name);
        Assert.Equal(PlcPouKind.Program, pou.Kind);
        Assert.Equal(PlcLanguage.St, pou.Language);
        Assert.Equal(string.Empty, pou.Body);
        Assert.Same(pou, project.Main);
    }

    [Fact]
    public void The_empty_declaration_and_body_parse_without_messages()
    {
        PlcPou pou = new PlcProject().Main;
        Assert.Empty(StParser.ParseDeclarations(pou.Declaration, pou.Name).Diagnostics);
        Assert.Empty(StParser.ParseBody(pou.Body, pou.Name).Diagnostics);
    }

    [Fact]
    public void Changing_the_text_marks_the_project_changed_and_raises_the_event()
    {
        var project = new PlcProject();
        int raised = 0;
        project.Changed += () => raised++;
        Assert.False(project.IsChanged);
        project.Main.Body = "x := 1;";
        Assert.True(project.IsChanged);
        Assert.Equal(1, raised);
        project.Main.Body = "x := 1;";          // same text: nothing changes
        Assert.Equal(1, raised);
        project.MarkSaved();
        Assert.False(project.IsChanged);
    }
}
