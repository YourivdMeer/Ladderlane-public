using FactorySim.Core.Plc.TestPlc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 43, step 2: choosing the address of a tag, swapping, refusing, going back to automatic and numbering again.</summary>
public class IoAddressTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static Scene Mvp() =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));

    /// <summary>The MVP scene: Conveyor is discrete input 0, Pusher 1, Emitter 2, Run lamp 3; At pusher is coil 2.</summary>
    private static IReadOnlyList<TagMapEntry> MvpTags() => SceneTags.Build(Mvp(), Catalog);

    private static TagMapEntry Find(IEnumerable<TagMapEntry> tags, string name) => tags.Single(tag => tag.Name == name);

    [Fact]
    public void A_free_address_is_taken_and_becomes_an_own_address()
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), "Conveyor", "20");

        Assert.True(result.Ok);
        Assert.True(result.Changed);
        TagMapEntry conveyor = Find(result.Tags, "Conveyor");
        Assert.Equal((ModbusArea.DiscreteInput, 20, "%QX2.4", true), (conveyor.Area, conveyor.Offset, conveyor.IecAddress, conveyor.OwnAddress));
        Assert.Equal(MvpTags().Count, result.Tags.Count);
    }

    [Theory]
    [InlineData("Conveyor", "%QX2.5", 21)]
    [InlineData("Conveyor", "%qx2.5", 21)]
    [InlineData("At pusher", "%IX1.3", 11)]
    [InlineData("Conveyor", " 7 ", 7)]
    public void An_address_can_be_typed_as_a_number_or_as_an_iec_address(string tag, string text, int offset)
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), tag, text);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(offset, Find(result.Tags, tag).Offset);
    }

    [Fact]
    public void The_same_address_changes_nothing()
    {
        IReadOnlyList<TagMapEntry> tags = MvpTags();
        int offset = Find(tags, "Conveyor").Offset;

        IoResult result = IoAssignment.SetAddress(tags, "Conveyor", offset.ToString());

        Assert.True(result.Ok);
        Assert.False(result.Changed);
        Assert.Equal(tags.ToArray(), result.Tags.ToArray());
    }

    [Fact]
    public void An_address_of_an_automatic_tag_is_swapped_and_the_other_stays_automatic()
    {
        IReadOnlyList<TagMapEntry> tags = MvpTags();
        TagMapEntry conveyor = Find(tags, "Conveyor");
        TagMapEntry emitter = Find(tags, "Emitter");

        IoResult result = IoAssignment.SetAddress(tags, "Conveyor", emitter.Offset.ToString());

        Assert.True(result.Ok);
        Assert.Equal(emitter.Offset, Find(result.Tags, "Conveyor").Offset);
        TagMapEntry swapped = Find(result.Tags, "Emitter");
        Assert.Equal(conveyor.Offset, swapped.Offset);
        Assert.Equal($"%QX{conveyor.Offset / 8}.{conveyor.Offset % 8}", swapped.IecAddress);
        Assert.Null(swapped.OwnAddress);
        Assert.Contains("Emitter", result.Message);
        Assert.Equal(tags.Count, result.Tags.Select(tag => (tag.Area, tag.Offset)).Distinct().Count());
    }

    [Fact]
    public void The_own_address_of_another_tag_is_refused_and_names_that_tag()
    {
        IoResult first = IoAssignment.SetAddress(MvpTags(), "Conveyor", "9");

        IoResult second = IoAssignment.SetAddress(first.Tags, "Emitter", "9");

        Assert.False(second.Ok);
        Assert.False(second.Changed);
        Assert.Contains("Conveyor", second.Error);
        Assert.Equal(first.Tags.ToArray(), second.Tags.ToArray());
    }

    [Theory]
    [InlineData("At pusher", "1968")]               // coil: 0 to 1967
    [InlineData("Conveyor", "2000")]                // discrete input: 0 to 1999
    [InlineData("Conveyor", "-1")]
    public void An_address_outside_the_range_is_refused(string tag, string text)
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), tag, text);

        Assert.False(result.Ok);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void The_range_of_a_register_is_the_one_of_a_register()
    {
        var scene = new Scene();
        SceneItem pot = scene.Add(Catalog.Get("potentiometer"), 0, 0);
        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        Assert.True(IoAssignment.SetAddress(tags, pot.Name, "122").Ok);
        IoResult over = IoAssignment.SetAddress(tags, pot.Name, "123");
        Assert.False(over.Ok);
        Assert.Contains("122", over.Error);
        Assert.True(IoAssignment.SetAddress(tags, pot.Name, "%IW5").Ok);
    }

    [Theory]
    [InlineData("At pusher", "%QX0.1")]             // a sensor on an output
    [InlineData("Conveyor", "%IX0.1")]              // an actuator on an input
    [InlineData("At pusher", "%IW0")]               // a bit tag on a word
    public void An_iec_address_of_the_wrong_kind_is_refused(string tag, string text)
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), tag, text);

        Assert.False(result.Ok);
        Assert.False(result.Changed);
    }

    [Fact]
    public void A_word_tag_needs_a_word_address()
    {
        var scene = new Scene();
        SceneItem pot = scene.Add(Catalog.Get("potentiometer"), 0, 0);
        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        Assert.False(IoAssignment.SetAddress(tags, pot.Name, "%IX0.0").Ok);
        Assert.False(IoAssignment.SetAddress(tags, pot.Name, "%QW0").Ok);
    }

    [Theory]
    [InlineData("%IX1.9")]
    [InlineData("abc")]
    [InlineData("%IX")]
    [InlineData("%IX1")]
    [InlineData("1.5")]
    [InlineData("%IW3.1")]
    public void Something_that_is_not_an_address_is_refused_with_a_hint(string text)
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), "At pusher", text);

        Assert.False(result.Ok);
        Assert.Contains("%IX1.3", result.Error);
    }

    [Fact]
    public void An_unknown_tag_is_refused()
    {
        Assert.False(IoAssignment.SetAddress(MvpTags(), "Nothing", "5").Ok);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void An_empty_address_goes_back_to_automatic(string? text)
    {
        IoResult own = IoAssignment.SetAddress(MvpTags(), "Conveyor", "9");

        IoResult back = IoAssignment.SetAddress(own.Tags, "Conveyor", text);

        Assert.True(back.Ok);
        Assert.True(back.Changed);
        TagMapEntry conveyor = Find(back.Tags, "Conveyor");
        Assert.Null(conveyor.OwnAddress);
        Assert.Equal(0, conveyor.Offset);                  // the lowest free place
    }

    [Fact]
    public void Automatic_takes_the_lowest_free_place_and_does_nothing_for_an_automatic_tag()
    {
        IReadOnlyList<TagMapEntry> tags = MvpTags();

        IoResult untouched = IoAssignment.ResetAddress(tags, "Pusher");

        Assert.True(untouched.Ok);
        Assert.False(untouched.Changed);
        IoResult own = IoAssignment.SetAddress(tags, "Pusher", "30");
        IoResult back = IoAssignment.ResetAddress(own.Tags, "Pusher");
        Assert.True(back.Changed);
        Assert.Equal(Find(tags, "Pusher").Offset, Find(back.Tags, "Pusher").Offset);
        Assert.Null(Find(back.Tags, "Pusher").OwnAddress);
    }

    [Fact]
    public void Numbering_again_starts_at_zero_in_the_order_of_the_scene_and_keeps_the_names()
    {
        Scene scene = Mvp();
        scene.Tags.Clear();
        scene.Tags.AddRange(IoAssignment.SetAddress(SceneTags.Build(Mvp(), Catalog), "Conveyor", "40").Tags);
        string[] variables = scene.Tags.Select(tag => tag.Variable!).OrderBy(v => v).ToArray();

        SceneTags.Renumber(scene, Catalog);

        Assert.All(scene.Tags, tag => Assert.Null(tag.OwnAddress));
        Assert.Equal(variables, scene.Tags.Select(tag => tag.Variable!).OrderBy(v => v).ToArray());
        Assert.Contains(scene.Tags, tag => tag.Variable == "IO.iStart");
        foreach (var area in scene.Tags.GroupBy(tag => (tag.Direction, tag.Area)))
        {
            Assert.Equal(Enumerable.Range(0, area.Count()), area.Select(tag => tag.Offset).OrderBy(offset => offset));
        }

        // The four sensors of the project move: Pusher back and front come before At pusher and High box.
        Assert.Equal(2, Find(scene.Tags, "Pusher back").Offset);
        Assert.Equal(4, Find(scene.Tags, "At pusher").Offset);
    }

    [Fact]
    public void An_area_with_more_than_64_addresses_is_reported()
    {
        IoResult result = IoAssignment.SetAddress(MvpTags(), "Conveyor", "64");

        Assert.True(result.Ok);
        Assert.Contains("64", result.Message);
        Assert.Single(IoAssignment.Oversized(result.Tags));
        Assert.Empty(IoAssignment.Oversized(MvpTags()));
    }

    [Fact]
    public void An_address_change_and_a_swap_are_one_step_to_undo()
    {
        Scene scene = Mvp();
        var history = new SceneHistory();
        string before = scene.ToJson();

        history.Record(scene);
        scene.Tags.Clear();
        scene.Tags.AddRange(IoAssignment.SetAddress(SceneTags.Build(scene, Catalog), "Conveyor", "2").Tags);   // a swap with Emitter
        string after = scene.ToJson();
        Scene? undone = history.Undo(scene);
        Scene? redone = undone is null ? null : history.Redo(undone);

        Assert.NotEqual(before, after);
        Assert.Equal(before, undone!.ToJson());
        Assert.Equal(after, redone!.ToJson());
    }

    // ---- the test PLC

    [Fact]
    public void The_mvp_scene_with_the_conveyor_on_another_address_does_not_fit_the_test_plc()
    {
        IReadOnlyList<TagMapEntry> moved = IoAssignment.SetAddress(MvpTags(), "Conveyor", "5").Tags;

        TestPlcFit fit = TestPlcFit.Check(moved);

        Assert.False(fit.Fits);
        Assert.Contains(fit.Problems, problem => problem.Contains("Conveyor"));
        Assert.True(TestPlcFit.Check(IoAssignment.SetAddress(moved, "Conveyor", "0").Tags).Fits);
    }

    [Fact]
    public void An_area_with_more_than_64_addresses_does_not_fit_the_test_plc()
    {
        // Every required tag is where the sorter wants it; only an extra lamp reaches address 64.
        TagMapEntry[] big = MvpTags().Append(new TagMapEntry("Extra lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 64)).ToArray();

        TestPlcFit fit = TestPlcFit.Check(big);

        Assert.False(fit.Fits);
        string problem = Assert.Single(fit.Problems);
        Assert.Contains("64", problem);
    }
}
