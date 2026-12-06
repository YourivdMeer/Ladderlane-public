using System.Text.RegularExpressions;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 43: choosing the address and the variable name of a tag.</summary>
public class IoAssignmentTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static Scene Load(string file) =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));

    // ---- the guard: an existing scene file does not change at all

    [Theory]
    [InlineData("mvp_sorting.fsscene.json")]
    [InlineData("assembly_line.fsscene.json")]
    public void An_example_scene_gives_exactly_the_tags_it_was_saved_with(string file)
    {
        Scene scene = Load(file);

        IReadOnlyList<TagMapEntry> built = SceneTags.Build(scene, Catalog);

        Assert.Equal(scene.Tags.ToArray(), built.ToArray());
    }

    [Theory]
    [InlineData("mvp_sorting.fsscene.json")]
    [InlineData("assembly_line.fsscene.json")]
    public void An_example_scene_saves_without_the_new_fields_and_keeps_every_address_and_name(string file)
    {
        Scene scene = Load(file);
        IReadOnlyList<TagMapEntry> built = SceneTags.Build(scene, Catalog);
        scene.Tags.Clear();
        scene.Tags.AddRange(built);

        string json = scene.ToJson();
        Scene again = Scene.FromJson(json);

        Assert.DoesNotContain("ownAddress", json);
        Assert.DoesNotContain("ownVariable", json);
        Assert.Equal(Load(file).Tags.ToArray(), again.Tags.ToArray());
        Assert.Equal(again.Tags.ToArray(), SceneTags.Build(again, Catalog).ToArray());
    }

    // ---- a scene with a few parts, and the tags it settled on

    private static Scene Line(out SceneItem belt, out SceneItem pusher, out SceneItem sensor)
    {
        var scene = new Scene();
        belt = scene.Add(Catalog.Get("belt_conveyor_2m"), 0, 0);
        pusher = scene.Add(Catalog.Get("pusher"), 2, 0);
        sensor = scene.Add(Catalog.Get("diffuse_sensor"), 4, 0);
        Settle(scene);
        return scene;
    }

    private static void Settle(Scene scene)
    {
        IReadOnlyList<TagMapEntry> built = SceneTags.Build(scene, Catalog);
        scene.Tags.Clear();
        scene.Tags.AddRange(built);
    }

    private static TagMapEntry Tag(Scene scene, string name) => scene.Tags.Single(tag => tag.Name == name);

    /// <summary>Puts a tag of the scene at an address of its own, as the editor will.</summary>
    private static void Own(Scene scene, string name, int offset)
    {
        int index = scene.Tags.FindIndex(tag => tag.Name == name);
        TagMapEntry tag = scene.Tags[index];
        string bit = (tag.Direction == TagDirection.Sensor ? "%IX" : "%QX") + (offset / 8) + "." + (offset % 8);
        string word = (tag.Direction == TagDirection.Sensor ? "%IW" : "%QW") + offset;
        scene.Tags[index] = tag with { Offset = offset, IecAddress = tag.IsAnalog ? word : bit, OwnAddress = true };
    }

    [Fact]
    public void An_own_address_stays_when_parts_come_and_go()
    {
        Scene scene = Line(out SceneItem belt, out _, out SceneItem sensor);
        Own(scene, belt.Name, 9);

        scene.Add(Catalog.Get("emitter_gantry"), 6, 0);
        scene.Remove(sensor.Id);
        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        TagMapEntry kept = tags.Single(tag => tag.Name == belt.Name);
        Assert.Equal((ModbusArea.DiscreteInput, 9, true), (kept.Area, kept.Offset, kept.OwnAddress == true));
        Assert.Equal(tags.Count, tags.Select(tag => (tag.Area, tag.Offset)).Distinct().Count());
    }

    [Fact]
    public void An_own_address_goes_before_an_automatic_one_on_the_same_place()
    {
        Scene scene = Line(out SceneItem belt, out SceneItem pusher, out _);
        int pusherOffset = Tag(scene, pusher.Name).Offset;
        Own(scene, belt.Name, pusherOffset);        // the belt wants the place the pusher has

        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        Assert.Equal(pusherOffset, tags.Single(tag => tag.Name == belt.Name).Offset);
        Assert.NotEqual(pusherOffset, tags.Single(tag => tag.Name == pusher.Name).Offset);
        Assert.Null(tags.Single(tag => tag.Name == pusher.Name).OwnAddress);
    }

    [Fact]
    public void A_broken_file_gives_notes_and_not_an_exception()
    {
        Scene scene = Line(out SceneItem belt, out SceneItem pusher, out SceneItem sensor);
        Own(scene, belt.Name, 7);
        Own(scene, pusher.Name, 7);                                                       // two on the same place
        Own(scene, sensor.Name, 5000);                                                    // outside the range

        TagAssignment result = SceneTags.BuildWithNotes(scene, Catalog);

        _ = new TagMap(result.Entries);                                                   // no exception
        Assert.Equal(7, result.Entries.Single(tag => tag.Name == belt.Name).Offset);
        Assert.Null(result.Entries.Single(tag => tag.Name == pusher.Name).OwnAddress);
        Assert.Null(result.Entries.Single(tag => tag.Name == sensor.Name).OwnAddress);
        Assert.Equal(new[] { pusher.Name, sensor.Name }.OrderBy(name => name), result.AddressesLost.OrderBy(name => name));
    }

    [Fact]
    public void An_own_address_in_a_wrong_area_becomes_automatic()
    {
        Scene scene = Line(out _, out _, out SceneItem sensor);
        int index = scene.Tags.FindIndex(tag => tag.Name == sensor.Name);
        scene.Tags[index] = scene.Tags[index] with { Area = ModbusArea.DiscreteInput, Offset = 3, OwnAddress = true };

        TagAssignment result = SceneTags.BuildWithNotes(scene, Catalog);

        Assert.Equal(ModbusArea.Coil, result.Entries.Single(tag => tag.Name == sensor.Name).Area);
        Assert.Contains(sensor.Name, result.AddressesLost);
    }

    [Theory]
    [InlineData(ModbusArea.Coil, 1967)]
    [InlineData(ModbusArea.DiscreteInput, 1999)]
    [InlineData(ModbusArea.HoldingRegister, 122)]
    [InlineData(ModbusArea.InputRegister, 124)]
    public void The_range_of_an_area_is_what_fits_in_one_modbus_request(ModbusArea area, int highest)
    {
        Assert.Equal(highest, TagMap.MaxOffset(area));
    }

    [Fact]
    public void The_iec_address_always_follows_the_offset()
    {
        Scene scene = Line(out SceneItem belt, out _, out SceneItem sensor);
        int sensorIndex = scene.Tags.FindIndex(tag => tag.Name == sensor.Name);
        scene.Tags[sensorIndex] = scene.Tags[sensorIndex] with { Offset = 11, IecAddress = "%IX0.0", OwnAddress = true };
        int beltIndex = scene.Tags.FindIndex(tag => tag.Name == belt.Name);
        scene.Tags[beltIndex] = scene.Tags[beltIndex] with { IecAddress = null };

        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        Assert.Equal("%IX1.3", tags.Single(tag => tag.Name == sensor.Name).IecAddress);
        Assert.StartsWith("%QX", tags.Single(tag => tag.Name == belt.Name).IecAddress);
    }

    [Fact]
    public void A_word_tag_gets_a_word_address()
    {
        var scene = new Scene();
        SceneItem pot = scene.Add(Catalog.Get("potentiometer"), 0, 0);
        Settle(scene);
        Own(scene, pot.Name, 3);

        TagMapEntry tag = SceneTags.Build(scene, Catalog).Single(t => t.Name == pot.Name);

        Assert.Equal((ModbusArea.HoldingRegister, 3, "%IW3"), (tag.Area, tag.Offset, tag.IecAddress));
    }

    private static Scene TwoSensorsWithTheSameVariable()
    {
        var scene = new Scene();
        SceneItem a = scene.Add(Catalog.Get("diffuse_sensor"), 0, 0);
        SceneItem b = scene.Add(Catalog.Get("diffuse_sensor"), 2, 0);
        scene.Rename(a.Id, "At pusher");
        scene.Rename(b.Id, "At-pusher");
        Settle(scene);
        return scene;
    }

    [Fact]
    public void Variable_names_are_unique_whatever_the_case_and_the_gvl_has_the_same_names()
    {
        Scene scene = TwoSensorsWithTheSameVariable();

        string[] names = scene.Tags.Select(tag => tag.Variable!).ToArray();

        Assert.Contains("IO.iAtPusher", names);
        Assert.Contains("IO.iAtPusher2", names);
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        string gvl = Regex.Replace(GvlExport.ToSt(IoList.Build(scene, Catalog, scene.Tags), "Test"), @"\s+:", " :");
        foreach (string name in names)
        {
            Assert.Contains(name["IO.".Length..] + " :", gvl);
        }

        Assert.DoesNotContain("iAtPusher3", gvl);
    }

    [Fact]
    public void A_saved_variable_name_stays_even_when_the_address_cannot()
    {
        Scene scene = Line(out SceneItem belt, out SceneItem pusher, out _);
        int index = scene.Tags.FindIndex(tag => tag.Name == pusher.Name);
        int pusherOffset = scene.Tags[index].Offset;
        scene.Tags[index] = scene.Tags[index] with { Variable = "IO.oMyRam", Description = "Mijn pusher" };
        Own(scene, belt.Name, pusherOffset);                 // the belt takes the pusher's place

        TagMapEntry moved = SceneTags.Build(scene, Catalog).Single(tag => tag.Name == pusher.Name);

        Assert.NotEqual(pusherOffset, moved.Offset);
        Assert.Equal(("IO.oMyRam", "Mijn pusher"), (moved.Variable, moved.Description));
    }

    [Fact]
    public void A_duplicate_variable_name_in_a_hand_edited_file_gets_a_new_one_with_a_note()
    {
        Scene scene = Line(out SceneItem belt, out SceneItem pusher, out _);
        int index = scene.Tags.FindIndex(tag => tag.Name == pusher.Name);
        scene.Tags[index] = scene.Tags[index] with { Variable = Tag(scene, belt.Name).Variable!.ToUpperInvariant() };

        TagAssignment result = SceneTags.BuildWithNotes(scene, Catalog);

        string[] names = result.Entries.Select(tag => tag.Variable!).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(pusher.Name, result.VariablesChanged);
    }

    [Fact]
    public void Renaming_a_part_keeps_the_addresses_of_its_tags_and_follows_the_automatic_names()
    {
        Scene scene = Line(out _, out SceneItem pusher, out _);
        Own(scene, pusher.Name + " back", 12);
        Own(scene, pusher.Name + " front", 14);
        int frontIndex = scene.Tags.FindIndex(tag => tag.Name == pusher.Name + " front");
        scene.Tags[frontIndex] = scene.Tags[frontIndex] with { Variable = "IO.iMyFront" };
        TagMapEntry before = Tag(scene, pusher.Name);

        SceneTags.Rename(scene, Catalog, pusher.Id, "Ram");
        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        TagMapEntry ram = tags.Single(tag => tag.Name == "Ram");
        TagMapEntry back = tags.Single(tag => tag.Name == "Ram back");
        TagMapEntry front = tags.Single(tag => tag.Name == "Ram front");
        Assert.Equal((before.Area, before.Offset), (ram.Area, ram.Offset));
        Assert.Equal(12, back.Offset);
        Assert.Equal(14, front.Offset);
        Assert.True(back.OwnAddress);
        Assert.Equal("IO.oRam", ram.Variable);
        Assert.Equal("IO.iRamBack", back.Variable);
        Assert.Equal("IO.iMyFront", front.Variable);                              // a chosen name stays
        Assert.DoesNotContain(tags, tag => tag.Name.StartsWith("Pusher", StringComparison.Ordinal));
    }

    [Fact]
    public void Renaming_to_a_name_that_is_taken_changes_nothing()
    {
        Scene scene = Line(out SceneItem belt, out SceneItem pusher, out _);
        TagMapEntry[] before = scene.Tags.ToArray();
        string name = scene.Find(pusher.Id)!.Name;

        Assert.Throws<SceneException>(() => SceneTags.Rename(scene, Catalog, pusher.Id, belt.Name));

        Assert.Equal(before, scene.Tags.ToArray());
        Assert.Equal(name, scene.Find(pusher.Id)!.Name);
    }

    [Fact]
    public void The_own_flags_go_through_the_file_and_are_only_written_when_true()
    {
        Scene scene = Line(out SceneItem belt, out _, out _);
        Own(scene, belt.Name, 9);
        int index = scene.Tags.FindIndex(tag => tag.Name == belt.Name);
        scene.Tags[index] = scene.Tags[index] with { OwnVariable = true, Variable = "IO.oBand" };

        string json = scene.ToJson();
        Scene again = Scene.FromJson(json);

        Assert.Equal(1, Regex.Matches(json, "\"ownAddress\": true").Count);
        Assert.Equal(1, Regex.Matches(json, "\"ownVariable\": true").Count);
        Assert.DoesNotContain("\"ownAddress\": null", json);
        Assert.DoesNotContain("\"ownAddress\": false", json);
        Assert.Equal(scene.Tags.ToArray(), again.Tags.ToArray());
    }
}
