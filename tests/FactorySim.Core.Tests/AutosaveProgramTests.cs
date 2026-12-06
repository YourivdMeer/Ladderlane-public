using System;
using System.Linq;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests;

/// <summary>Plan 68: the automatic copies of the program that goes with a scene (<c>&lt;name&gt;.&lt;hash&gt;.&lt;time&gt;.fsplc.json</c>).</summary>
public class AutosaveProgramTests
{
    private const string Own = "user://scenes/mijn_lijn.fsscene.json";
    private static readonly DateTime T0 = new(2026, 12, 1, 9, 5, 7);

    // ------------------------------------------------------------ what counts as a change

    [Fact]
    public void A_change_in_the_program_alone_is_a_change()
    {
        Assert.True(AutosavePolicy.IsChanged("scene", "scene", "program B", "program A"));
        Assert.True(AutosavePolicy.IsChanged("scene", "scene", "program", null));          // a program was made
        Assert.True(AutosavePolicy.IsChanged("scene", "scene", null, "program"));          // and emptied again
    }

    [Fact]
    public void A_change_in_the_scene_alone_is_a_change_and_nothing_changed_is_not()
    {
        Assert.True(AutosavePolicy.IsChanged("scene B", "scene A", "p", "p"));
        Assert.True(AutosavePolicy.IsChanged("scene B", "scene A", null, null));
        Assert.False(AutosavePolicy.IsChanged("scene", "scene", "p", "p"));
        Assert.False(AutosavePolicy.IsChanged("scene", "scene", null, null));
    }

    [Fact]
    public void Without_looking_at_the_scene_only_the_program_counts()
    {
        // While simulating the scene cannot change, so the editor does not compare it (and a scene text that differs does not matter).
        Assert.False(AutosavePolicy.IsChanged("other", "scene", "p", "p", sceneCounts: false));
        Assert.True(AutosavePolicy.IsChanged("other", "scene", "q", "p", sceneCounts: false));
    }

    // ------------------------------------------------------------ names

    [Fact]
    public void The_program_copy_has_the_name_of_the_scene_copy_with_the_program_extension()
    {
        string scene = AutosavePolicy.FileName(Own, T0);
        string program = AutosavePolicy.PlcFileName(Own, T0);

        Assert.Matches(@"^mijn_lijn\.[0-9a-f]{8}\.20261201-090507\.fsplc\.json$", program);
        Assert.Equal(program, AutosavePolicy.PlcCopyOf(scene));
        Assert.Equal(AutosavePolicy.PlcFileName(Own, T0), AutosavePolicy.PlcCopyOf(scene));
    }

    [Fact]
    public void A_program_copy_is_read_back_with_the_key_and_the_time_of_its_scene()
    {
        AutosaveCopy? copy = AutosavePolicy.ParsePlc(AutosavePolicy.PlcFileName(Own, T0));

        Assert.NotNull(copy);
        Assert.Equal(AutosavePolicy.Key(Own), copy!.Key);
        Assert.Equal(T0, copy.Time);
        Assert.Equal(AutosavePolicy.Parse(AutosavePolicy.FileName(Own, T0))!.Key, copy.Key);
    }

    [Fact]
    public void Other_files_are_not_program_copies()
    {
        Assert.Null(AutosavePolicy.ParsePlc(AutosavePolicy.FileName(Own, T0)));                 // a scene copy
        Assert.Null(AutosavePolicy.ParsePlc("mijn_lijn.fsplc.json"));                           // the program file itself
        Assert.Null(AutosavePolicy.ParsePlc(AutosavePolicy.PlcFileName(Own, T0) + ".tmp"));     // half written
        Assert.Null(AutosavePolicy.ParsePlc("a.nothex00.20261201-090507.fsplc.json"));
        Assert.Null(AutosavePolicy.ParsePlc("a.0123abcd.nonsense.fsplc.json"));
    }

    [Fact]
    public void A_program_copy_is_never_taken_for_a_scene_copy()
    {
        string[] files =
        {
            AutosavePolicy.FileName(Own, T0), AutosavePolicy.PlcFileName(Own, T0),
            AutosavePolicy.PlcFileName(Own, T0.AddMinutes(2)),
        };
        string key = AutosavePolicy.Key(Own);

        Assert.Null(AutosavePolicy.Parse(AutosavePolicy.PlcFileName(Own, T0)));
        Assert.Single(AutosavePolicy.CopiesOf(files, key));
        Assert.Empty(AutosavePolicy.ToDelete(files, key, keep: 0).Where(name => name.EndsWith(AutosavePolicy.PlcExtension, StringComparison.Ordinal)));
        Assert.Equal(AutosavePolicy.FileName(Own, T0), AutosavePolicy.NewestNewerThan(files, key, T0.AddMinutes(-1))!.FileName);
    }

    // ------------------------------------------------------------ restoring and tidying up

    [Fact]
    public void Restoring_finds_the_program_copy_of_the_scene_copy()
    {
        AutosaveCopy sceneCopy = AutosavePolicy.Parse(AutosavePolicy.FileName(Own, T0.AddMinutes(2)))!;
        string[] files =
        {
            AutosavePolicy.FileName(Own, T0), AutosavePolicy.PlcFileName(Own, T0),
            AutosavePolicy.FileName(Own, T0.AddMinutes(2)), AutosavePolicy.PlcFileName(Own, T0.AddMinutes(2)),
        };

        Assert.Equal(AutosavePolicy.PlcFileName(Own, T0.AddMinutes(2)), AutosavePolicy.PlcCopyFor(files, sceneCopy));
    }

    [Fact]
    public void A_scene_copy_without_a_program_copy_has_no_partner()
    {
        AutosaveCopy sceneCopy = AutosavePolicy.Parse(AutosavePolicy.FileName(Own, T0.AddMinutes(2)))!;
        string[] files = { AutosavePolicy.FileName(Own, T0.AddMinutes(2)), AutosavePolicy.PlcFileName(Own, T0) };

        Assert.Null(AutosavePolicy.PlcCopyFor(files, sceneCopy));      // the older program copy is not its partner
    }

    [Fact]
    public void Program_copies_go_with_their_scene_copies_and_the_newest_three_stay()
    {
        string key = AutosavePolicy.Key(Own);
        DateTime[] times = Enumerable.Range(0, 5).Select(i => T0.AddMinutes(2 * i)).ToArray();
        string[] files = times.SelectMany(t => new[] { AutosavePolicy.FileName(Own, t), AutosavePolicy.PlcFileName(Own, t) }).ToArray();

        string[] gone = AutosavePolicy.PlcToDelete(files, key).ToArray();

        Assert.Equal(
            new[] { AutosavePolicy.PlcFileName(Own, times[0]), AutosavePolicy.PlcFileName(Own, times[1]) }.OrderBy(n => n, StringComparer.Ordinal),
            gone.OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal(
            new[] { AutosavePolicy.FileName(Own, times[0]), AutosavePolicy.FileName(Own, times[1]) }.OrderBy(n => n, StringComparer.Ordinal),
            AutosavePolicy.ToDelete(files, key).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void A_program_copy_without_a_scene_copy_goes_too()
    {
        string key = AutosavePolicy.Key(Own);
        string[] files = { AutosavePolicy.FileName(Own, T0), AutosavePolicy.PlcFileName(Own, T0), AutosavePolicy.PlcFileName(Own, T0.AddMinutes(9)) };

        Assert.Equal(new[] { AutosavePolicy.PlcFileName(Own, T0.AddMinutes(9)) }, AutosavePolicy.PlcToDelete(files, key));
    }

    [Fact]
    public void A_normal_save_clears_every_program_copy_of_the_scene_but_not_of_another_scene()
    {
        string key = AutosavePolicy.Key(Own);
        string other = "user://scenes/andere.fsscene.json";
        string[] files =
        {
            AutosavePolicy.FileName(Own, T0), AutosavePolicy.PlcFileName(Own, T0),
            AutosavePolicy.FileName(other, T0), AutosavePolicy.PlcFileName(other, T0),
        };

        Assert.Equal(new[] { AutosavePolicy.PlcFileName(Own, T0) }, AutosavePolicy.PlcToDelete(files, key, keep: 0));
    }

    [Fact]
    public void A_stale_program_copy_of_an_older_scene_copy_is_not_kept_for_a_newer_scene_copy()
    {
        // Three scene copies with three program copies, then a fourth scene copy that has no program copy (the program was emptied).
        string key = AutosavePolicy.Key(Own);
        DateTime[] times = Enumerable.Range(0, 4).Select(i => T0.AddMinutes(2 * i)).ToArray();
        var files = times.Select(t => AutosavePolicy.FileName(Own, t)).ToList();
        files.AddRange(times.Take(3).Select(t => AutosavePolicy.PlcFileName(Own, t)));

        Assert.Equal(new[] { AutosavePolicy.PlcFileName(Own, times[0]) }, AutosavePolicy.PlcToDelete(files, key));
    }
}
