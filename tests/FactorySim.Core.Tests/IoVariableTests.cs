using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 43, step 5: choosing the name of the PLC variable of a tag.</summary>
public class IoVariableTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static IReadOnlyList<TagMapEntry> MvpTags() =>
        SceneTags.Build(Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json"))), Catalog);

    private static TagMapEntry Find(IEnumerable<TagMapEntry> tags, string name) => tags.Single(tag => tag.Name == name);

    [Theory]
    [InlineData("oBand")]
    [InlineData("IO.oBand")]
    [InlineData("io.oBand")]
    [InlineData("  oBand  ")]
    public void A_valid_name_is_taken_with_or_without_the_list_name(string text)
    {
        IoResult result = IoAssignment.SetVariable(MvpTags(), "Conveyor", text);

        Assert.True(result.Ok, result.Error);
        Assert.True(result.Changed);
        TagMapEntry conveyor = Find(result.Tags, "Conveyor");
        Assert.Equal("IO.oBand", conveyor.Variable);
        Assert.True(conveyor.OwnVariable);
    }

    [Theory]
    [InlineData("IF")]
    [InlineData("bool")]
    [InlineData("TRUE")]
    [InlineData("Var_Global")]
    [InlineData("INT")]
    public void A_reserved_word_of_structured_text_is_refused(string text)
    {
        IoResult result = IoAssignment.SetVariable(MvpTags(), "Conveyor", text);

        Assert.False(result.Ok);
        Assert.False(result.Changed);
        Assert.Contains(text.ToUpperInvariant(), result.Error!.ToUpperInvariant());
    }

    [Theory]
    [InlineData("1abc")]
    [InlineData("a b")]
    [InlineData("a-b")]
    [InlineData("a__b")]
    [InlineData("abc_")]
    [InlineData("é")]
    [InlineData("IO.")]
    public void A_name_that_is_not_an_iec_identifier_is_refused(string text)
    {
        IoResult result = IoAssignment.SetVariable(MvpTags(), "Conveyor", text);

        Assert.False(result.Ok);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void A_name_is_at_most_60_characters()
    {
        Assert.True(IoAssignment.SetVariable(MvpTags(), "Conveyor", new string('a', 60)).Ok);
        Assert.False(IoAssignment.SetVariable(MvpTags(), "Conveyor", new string('a', 61)).Ok);
    }

    [Fact]
    public void A_name_that_another_tag_has_is_refused_whatever_the_case_and_names_that_tag()
    {
        IReadOnlyList<TagMapEntry> tags = MvpTags();
        string pusher = Find(tags, "Pusher").Variable!;

        IoResult result = IoAssignment.SetVariable(tags, "Conveyor", pusher.ToUpperInvariant());

        Assert.False(result.Ok);
        Assert.Contains("Pusher", result.Error);
        Assert.Equal(tags.ToArray(), result.Tags.ToArray());
    }

    [Fact]
    public void The_same_name_changes_nothing()
    {
        IReadOnlyList<TagMapEntry> tags = MvpTags();

        IoResult result = IoAssignment.SetVariable(tags, "Conveyor", Find(tags, "Conveyor").Variable);

        Assert.True(result.Ok);
        Assert.False(result.Changed);
    }

    [Fact]
    public void An_empty_name_goes_back_to_the_name_made_from_the_tag()
    {
        IoResult own = IoAssignment.SetVariable(MvpTags(), "Conveyor", "oBand");

        IoResult back = IoAssignment.SetVariable(own.Tags, "Conveyor", string.Empty);

        Assert.True(back.Ok);
        Assert.True(back.Changed);
        TagMapEntry conveyor = Find(back.Tags, "Conveyor");
        Assert.Equal("IO.oConveyor", conveyor.Variable);
        Assert.Null(conveyor.OwnVariable);
    }

    [Fact]
    public void The_name_made_from_the_tag_is_made_unique_when_it_is_taken()
    {
        IReadOnlyList<TagMapEntry> tags = IoAssignment.SetVariable(MvpTags(), "Pusher", "oConveyor").Tags;
        IoResult own = IoAssignment.SetVariable(tags, "Conveyor", "oBand");

        IoResult back = IoAssignment.SetVariable(own.Tags, "Pusher", string.Empty);       // its own name was IO.oPusher
        IoResult takes = IoAssignment.SetVariable(back.Tags, "Conveyor", string.Empty);   // IO.oConveyor is free again

        string[] names = takes.Tags.Select(tag => tag.Variable!).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void A_chosen_name_stays_through_a_rebuild_and_an_unknown_tag_is_refused()
    {
        var scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        scene.Tags.Clear();
        scene.Tags.AddRange(IoAssignment.SetVariable(MvpTags(), "Conveyor", "oBand").Tags);

        TagMapEntry kept = Find(SceneTags.Build(scene, Catalog), "Conveyor");

        Assert.Equal(("IO.oBand", true), (kept.Variable, kept.OwnVariable));
        Assert.False(IoAssignment.SetVariable(MvpTags(), "Nothing", "x").Ok);
    }

    [Fact]
    public void A_chosen_name_that_is_a_duplicate_or_invalid_in_a_file_becomes_automatic_with_a_note()
    {
        var scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        IReadOnlyList<TagMapEntry> tags = MvpTags();
        string pusher = Find(tags, "Pusher").Variable!;
        scene.Tags.Clear();
        scene.Tags.AddRange(tags.Select(tag => tag.Name switch
        {
            "Conveyor" => tag with { Variable = pusher, OwnVariable = true },        // the name of Pusher
            "Emitter" => tag with { Variable = "IO.IF", OwnVariable = true },        // a reserved word
            "Run lamp" => tag with { Variable = "IO.1bad", OwnVariable = true },     // not an identifier
            _ => tag,
        }));

        TagAssignment result = SceneTags.BuildWithNotes(scene, Catalog);

        Assert.Equal(new[] { "Conveyor", "Emitter", "Run lamp" }.OrderBy(name => name), result.VariablesChanged.OrderBy(name => name));
        string[] names = result.Entries.Select(tag => tag.Variable!).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(new[] { "Conveyor", "Emitter", "Run lamp" }, name => Assert.Null(Find(result.Entries, name).OwnVariable));
        Assert.Equal("IO.oEmitter", Find(result.Entries, "Emitter").Variable);
    }

    [Fact]
    public void A_name_the_user_chose_stays_when_the_part_is_renamed()
    {
        var scene = new Scene();
        SceneItem pusher = scene.Add(Catalog.Get("pusher"), 0, 0);
        IReadOnlyList<TagMapEntry> built = SceneTags.Build(scene, Catalog);
        scene.Tags.AddRange(IoAssignment.SetVariable(built, "Pusher back", "oMyBack").Tags);

        SceneTags.Rename(scene, Catalog, pusher.Id, "Ram");
        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        Assert.Equal("IO.oMyBack", Find(tags, "Ram back").Variable);
        Assert.True(Find(tags, "Ram back").OwnVariable);
        Assert.Equal("IO.oRam", Find(tags, "Ram").Variable);
    }
}
