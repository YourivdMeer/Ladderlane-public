using FactorySim.Core.Settings;

namespace FactorySim.Core.Tests;

/// <summary>
/// Plan 86: the app has its own user data folder. At the first start everything of the old folder is copied there,
/// once; the old folder stays, and a file that is already there is never overwritten.
/// </summary>
public sealed class UserDataMigrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "fs_userdata_" + Guid.NewGuid().ToString("N"));
    private readonly string _old;
    private readonly string _new;

    public UserDataMigrationTests()
    {
        _old = UserDataMigration.OldFolder(_root);
        _new = Path.Combine(_root, "Ladderlane");
        Directory.CreateDirectory(_root);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static void Put(string folder, string relative, string content)
    {
        string path = Path.Combine(folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private string Read(string folder, string relative) => File.ReadAllText(Path.Combine(folder, relative));

    private bool Marked => File.Exists(Path.Combine(_new, UserDataMigration.MigratedMarker));

    [Fact]
    public void The_old_folder_is_where_Godot_kept_the_data_under_the_old_name()
    {
        Assert.Equal(Path.Combine(_root, "Godot", "app_userdata", "FactorySim"), UserDataMigration.OldFolder(_root));
    }

    [Fact]
    public void Everything_is_copied_with_its_subfolders_and_the_old_folder_stays()
    {
        Put(_old, "settings.cfg", "settings");
        Put(_old, "scenes/mine.fsscene.json", "scene");
        Put(_old, "scenes/mine.fsplc.json", "program");
        Put(_old, "autosave/mine_1.fsscene.json", "autosave");
        Put(_old, "blocks/block.fsblock.json", "block");

        UserDataCopy copy = UserDataMigration.Migrate(_old, _new);

        Assert.Equal(5, copy.Copied);
        Assert.Empty(copy.Failed);
        Assert.Equal("settings", Read(_new, "settings.cfg"));
        Assert.Equal("scene", Read(_new, "scenes/mine.fsscene.json"));
        Assert.Equal("program", Read(_new, "scenes/mine.fsplc.json"));
        Assert.Equal("autosave", Read(_new, "autosave/mine_1.fsscene.json"));
        Assert.Equal("block", Read(_new, "blocks/block.fsblock.json"));
        Assert.True(Marked);
        Assert.Equal("scene", Read(_old, "scenes/mine.fsscene.json"));
        Assert.False(File.Exists(Path.Combine(_old, UserDataMigration.MigratedMarker)));
    }

    [Fact]
    public void A_new_folder_that_exists_without_the_marker_still_gets_the_copy()
    {
        Put(_old, "settings.cfg", "settings");
        Put(_old, "logs/godot.log", "old log");
        Put(_new, "logs/godot.log", "new log");            // Godot opens its log before the app runs
        Put(_new, "selftest/editor_test.fsscene.json", "x"); // and a self-test leaves its files

        UserDataCopy copy = UserDataMigration.Migrate(_old, _new);

        Assert.Equal(1, copy.Copied);
        Assert.Equal("settings", Read(_new, "settings.cfg"));
        Assert.Equal("new log", Read(_new, "logs/godot.log"));
        Assert.True(Marked);
    }

    [Fact]
    public void A_file_that_is_already_there_is_not_overwritten()
    {
        Put(_old, "settings.cfg", "old settings");
        Put(_old, "scenes/mine.fsscene.json", "old scene");
        Put(_new, "scenes/mine.fsscene.json", "new scene");

        UserDataMigration.Migrate(_old, _new);

        Assert.Equal("new scene", Read(_new, "scenes/mine.fsscene.json"));
        Assert.Equal("old settings", Read(_new, "settings.cfg"));
    }

    [Fact]
    public void It_happens_once_so_a_removed_file_does_not_come_back()
    {
        Put(_old, "scenes/mine.fsscene.json", "scene");
        UserDataMigration.Migrate(_old, _new);
        File.Delete(Path.Combine(_new, "scenes", "mine.fsscene.json"));

        UserDataCopy again = UserDataMigration.Migrate(_old, _new);

        Assert.Equal(0, again.Copied);
        Assert.False(File.Exists(Path.Combine(_new, "scenes", "mine.fsscene.json")));
    }

    [Fact]
    public void Without_an_old_folder_nothing_happens()
    {
        UserDataCopy copy = UserDataMigration.Migrate(_old, _new);

        Assert.Equal(0, copy.Copied);
        Assert.Empty(copy.Failed);
        Assert.False(Directory.Exists(_new));
    }

    [Fact]
    public void A_file_that_cannot_be_copied_leaves_the_others_and_no_marker_so_the_next_start_tries_again()
    {
        Put(_old, "scenes/a.fsscene.json", "a");
        Put(_old, "scenes/b.fsscene.json", "b");
        Put(_old, "settings.cfg", "settings");

        UserDataCopy copy;
        using (new FileStream(Path.Combine(_old, "scenes", "a.fsscene.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            copy = UserDataMigration.Migrate(_old, _new);
        }

        Assert.Equal(2, copy.Copied);
        Assert.Single(copy.Failed);
        Assert.Contains("a.fsscene.json", copy.Failed[0]);
        Assert.False(Marked);

        UserDataCopy again = UserDataMigration.Migrate(_old, _new);

        Assert.Equal(1, again.Copied);
        Assert.Equal("a", Read(_new, "scenes/a.fsscene.json"));
        Assert.True(Marked);
    }

    [Fact]
    public void Paths_into_the_old_folder_in_the_copied_settings_point_at_the_copy()
    {
        string inside = _old.Replace('\\', '/') + "/scenes/mine.fsscene.json";
        Put(_old, "scenes/mine.fsscene.json", "scene");
        Put(_old, "settings.cfg", $"[factorysim]\n\nscene.path=\"{inside}\"\nrecent.0=\"{inside.ToUpperInvariant()}\"\nrecent.1=\"D:/elsewhere/other.fsscene.json\"\n");

        UserDataMigration.Migrate(_old, _new);

        string settings = Read(_new, "settings.cfg");
        Assert.Contains("scene.path=\"user://scenes/mine.fsscene.json\"", settings);
        Assert.Contains("recent.0=\"user://SCENES/MINE.FSSCENE.JSON\"", settings);
        Assert.Contains("recent.1=\"D:/elsewhere/other.fsscene.json\"", settings);
        Assert.Contains(inside, Read(_old, "settings.cfg"));
    }

    [Fact]
    public void A_settings_file_that_was_already_in_the_new_folder_is_left_as_it_is()
    {
        string inside = _old.Replace('\\', '/') + "/scenes/mine.fsscene.json";
        Put(_old, "settings.cfg", "old");
        Put(_new, "settings.cfg", $"scene.path=\"{inside}\"\n");

        UserDataMigration.Migrate(_old, _new);

        Assert.Equal($"scene.path=\"{inside}\"\n", Read(_new, "settings.cfg"));
    }
}
