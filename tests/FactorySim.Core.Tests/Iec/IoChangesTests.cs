using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 65: what the scene changed for the program: new, gone, renamed and other type variables, where a missing variable is used
/// (<em>gebruikt op regel …</em>), and replacing a renamed one in the text of the program.
/// </summary>
public class IoChangesTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static Scene Mvp() =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));

    private static IReadOnlyList<IoVariable> VariablesOf(Scene scene) =>
        IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));

    private static PlcProject Project(string body, string declaration = "VAR\n    nCount : INT;\nEND_VAR")
    {
        var project = new PlcProject();
        project.Main.Declaration = declaration;
        project.Main.Body = body;
        return project;
    }

    private static IoVariable Find(IReadOnlyList<IoVariable> variables, string fullName) =>
        variables.Single(v => v.FullName == fullName);

    // ---- Wat de scène veranderde

    [Fact]
    public void Before_the_first_load_nothing_is_marked()
    {
        IReadOnlyList<IoVariable> now = VariablesOf(Mvp());

        IoChangeSet changes = IoChanges.Build(Project("IO.oConveyor := TRUE;"), null, now);

        Assert.True(changes.IsEmpty);
        Assert.Empty(changes.Gone);
        Assert.True(changes.MarksOf(now[0]).IsNone);
    }

    [Fact]
    public void The_same_scene_marks_nothing()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());

        IoChangeSet changes = IoChanges.Build(Project("IO.oConveyor := TRUE;"), loaded, VariablesOf(Mvp()));

        Assert.True(changes.IsEmpty);
        Assert.Equal(11, loaded.Count);
    }

    [Fact]
    public void A_photo_eye_that_was_added_is_one_new_variable()
    {
        Scene scene = Mvp();
        IReadOnlyList<IoVariable> loaded = VariablesOf(scene);
        scene.Add(Catalog.Find("diffuse_sensor")!, -2.0, 3.0);
        IReadOnlyList<IoVariable> now = VariablesOf(scene);

        IoChangeSet changes = IoChanges.Build(Project("IO.oConveyor := TRUE;"), loaded, now);

        Assert.Equal((1, 0, 0, 0), (changes.NewCount, changes.GoneCount, changes.RenamedCount, changes.TypeChangedCount));
        IoVariable added = Assert.Single(changes.Diff.Added);
        Assert.True(changes.MarksOf(added).IsNew);
        Assert.False(changes.IsEmpty);
    }

    [Fact]
    public void Renaming_the_photo_eye_At_pusher_is_one_rename_and_not_one_new_plus_one_gone()
    {
        Scene scene = Mvp();
        IReadOnlyList<IoVariable> loaded = VariablesOf(scene);
        SceneTags.Rename(scene, Catalog, "eye-low", "At ram");
        IReadOnlyList<IoVariable> now = VariablesOf(scene);

        IoChangeSet changes = IoChanges.Build(Project("IF IO.iAtPusher THEN\n    IO.oPusher := TRUE;\nEND_IF;"), loaded, now);

        Assert.Equal((0, 0, 1, 0), (changes.NewCount, changes.GoneCount, changes.RenamedCount, changes.TypeChangedCount));
        (IoVariable old, IoVariable renamed) = Assert.Single(changes.Diff.Renamed);
        Assert.Equal("IO.iAtPusher", old.FullName);
        Assert.Equal("IO.iAtRam", renamed.FullName);
        Assert.Same(old, changes.MarksOf(renamed).RenamedFrom);
        Assert.Equal(new[] { 1 }, changes.UsesOfRenamed(renamed).Select(use => use.Line));    // the old name is still used on line 1
    }

    [Fact]
    public void A_part_that_was_deleted_is_gone_and_says_on_which_lines_the_program_uses_it()
    {
        Scene scene = Mvp();
        IReadOnlyList<IoVariable> loaded = VariablesOf(scene);
        scene.Remove("eye-high");
        IReadOnlyList<IoVariable> now = VariablesOf(scene);
        const string body = "(* IO.iHighBox in a comment *)\nIF IO.iHighBox THEN\n    nCount := 1;\nEND_IF;\n\nIF io.IHIGHBOX AND IO.iStart THEN\n    nCount := 2;\nEND_IF;";

        IoChangeSet changes = IoChanges.Build(Project(body), loaded, now);

        Assert.Equal((0, 1, 0, 0), (changes.NewCount, changes.GoneCount, changes.RenamedCount, changes.TypeChangedCount));
        IoGone gone = Assert.Single(changes.Gone);
        Assert.Equal("IO.iHighBox", gone.Variable.FullName);
        Assert.Equal(new[] { 2, 6 }, gone.Uses.Select(use => use.Line));                      // not line 1: that is a comment
        Assert.All(gone.Uses, use => Assert.Equal(("PLC_PRG", IecPart.Body), (use.Pou, use.Part)));
    }

    [Fact]
    public void A_gone_variable_that_the_program_does_not_use_has_no_uses()
    {
        Scene scene = Mvp();
        IReadOnlyList<IoVariable> loaded = VariablesOf(scene);
        scene.Remove("eye-high");

        IoChangeSet changes = IoChanges.Build(Project("IO.oConveyor := TRUE;"), loaded, VariablesOf(scene));

        Assert.Empty(Assert.Single(changes.Gone).Uses);
    }

    [Fact]
    public void A_bare_name_counts_as_a_use_unless_a_local_variable_has_that_name()
    {
        IoVariable variable = Find(VariablesOf(Mvp()), "IO.iHighBox");
        const string body = "IF iHighBox THEN\n    nCount := 1;\nEND_IF;\nIF IO.iHighBox THEN\n    nCount := 2;\nEND_IF;";

        IReadOnlyList<IoUse> free = IoChanges.UsesOf(Project(body), variable);
        IReadOnlyList<IoUse> shadowed = IoChanges.UsesOf(Project(body, "VAR\n    iHighBox : BOOL;\nEND_VAR"), variable);

        Assert.Equal(new[] { 1, 4 }, free.Select(use => use.Line));
        Assert.Equal(new[] { 4 }, shadowed.Select(use => use.Line));                         // line 1 is the local variable
    }

    [Fact]
    public void A_variable_of_another_type_is_marked_and_not_renamed()
    {
        IoVariable Variable(TagKind? kind) => IoVariables.Build(new[]
        {
            new IoPoint(new TagMapEntry("Speed", TagDirection.Actuator,
                kind == TagKind.Int ? ModbusArea.InputRegister : ModbusArea.DiscreteInput, 0, Variable: "IO.oSpeed", Kind: kind), "belt", "Belt", "speed", null),
        })[0];
        IoVariable before = Variable(null);
        IoVariable after = Variable(TagKind.Int);

        IoChangeSet changes = IoChanges.Build(Project("IO.oSpeed := 5;"), new[] { before }, new[] { after });

        Assert.Equal((0, 0, 0, 1), (changes.NewCount, changes.GoneCount, changes.RenamedCount, changes.TypeChangedCount));
        IoMarks marks = changes.MarksOf(after);
        Assert.Equal("BOOL", marks.TypeFrom!.Type);
        Assert.Null(marks.RenamedFrom);
        Assert.False(marks.IsNew);
    }

    // ---- Vervang in het programma

    [Fact]
    public void Replace_changes_the_qualified_and_the_bare_name_without_case_and_leaves_comments_alone()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        Scene scene = Mvp();
        SceneTags.Rename(scene, Catalog, "eye-low", "At ram");
        IReadOnlyList<IoVariable> now = VariablesOf(scene);
        (IoVariable old, IoVariable renamed) = (Find(loaded, "IO.iAtPusher"), Find(now, "IO.iAtRam"));
        const string body = "(* IO.iAtPusher *)\nIF io.IATPUSHER AND iAtPusher THEN\n    nCount := 1; // iAtPusher\nEND_IF;\nIO.iAtPusher2 := TRUE;";

        string replaced = IoChanges.ReplaceInBody(body, "VAR\n    nCount : INT;\nEND_VAR", new[] { (old, renamed) });

        Assert.Equal("(* IO.iAtPusher *)\nIF IO.iAtRam AND iAtRam THEN\n    nCount := 1; // iAtPusher\nEND_IF;\nIO.iAtPusher2 := TRUE;", replaced);
    }

    [Fact]
    public void Replace_leaves_a_bare_name_alone_when_a_local_variable_has_it()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        Scene scene = Mvp();
        SceneTags.Rename(scene, Catalog, "eye-low", "At ram");
        (IoVariable old, IoVariable renamed) = (Find(loaded, "IO.iAtPusher"), Find(VariablesOf(scene), "IO.iAtRam"));
        const string declaration = "VAR\n    iAtPusher : BOOL;\nEND_VAR";

        string replaced = IoChanges.ReplaceInBody("iAtPusher := IO.iAtPusher;", declaration, new[] { (old, renamed) });

        Assert.Equal("iAtPusher := IO.iAtRam;", replaced);
        Assert.Equal(declaration, IoChanges.ReplaceInDeclaration(declaration, new[] { (old, renamed) }));   // a declaration only has local names
    }

    [Fact]
    public void Replacing_two_names_that_swap_does_not_run_into_each_other()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        IoVariable a = Find(loaded, "IO.iAtPusher");
        IoVariable b = Find(loaded, "IO.iHighBox");
        IoVariable aNow = a with { Name = "iHighBox" };
        IoVariable bNow = b with { Name = "iAtPusher" };

        string replaced = IoChanges.ReplaceInBody("x := IO.iAtPusher AND IO.iHighBox;", "VAR\nEND_VAR", new[] { (a, aNow), (b, bNow) });

        Assert.Equal("x := IO.iHighBox AND IO.iAtPusher;", replaced);
    }

    [Fact]
    public void Replace_in_a_text_without_the_name_gives_the_same_text_back()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        string text = "IO.oConveyor := TRUE;";
        string replaced = IoChanges.ReplaceInBody(text, "VAR\nEND_VAR", new[] { (Find(loaded, "IO.iAtPusher"), Find(loaded, "IO.iHighBox")) });
        Assert.Same(text, replaced);
    }

    [Fact]
    public void After_a_replace_the_program_compiles_against_the_new_names_and_not_against_the_old_ones()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        Scene scene = Mvp();
        SceneTags.Rename(scene, Catalog, "eye-low", "At ram");
        IReadOnlyList<IoVariable> now = VariablesOf(scene);
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(now, new List<IecDiagnostic>());
        PlcProject project = Project("IO.oPusher := IO.iAtPusher;");

        IecDiagnostic broken = Assert.Single(PlcCheck.Run(project, symbols), d => d.Severity == IecSeverity.Error);
        Assert.Equal(IecCodes.UnknownName, broken.Code);                                     // T001, with the name
        Assert.Contains("iAtPusher", broken.Text);

        project.Main.Body = IoChanges.ReplaceInBody(project.Main.Body, project.Main.Declaration, new[] { (Find(loaded, "IO.iAtPusher"), Find(now, "IO.iAtRam")) });
        Assert.DoesNotContain(PlcCheck.Run(project, symbols), d => d.Severity == IecSeverity.Error);
    }
}
