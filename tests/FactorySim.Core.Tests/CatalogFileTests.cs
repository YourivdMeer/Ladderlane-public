using System.Text.Json;

namespace FactorySim.Core.Tests;

/// <summary>
/// The two copies of library/catalog.json the generator writes: the one in assets/ and the one the app
/// imports. Plan 37: an asset carries only the keys the app reads, nothing kept for an inventory.
/// </summary>
public class CatalogFileTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    private static readonly string[] KnownKeys =
    {
        "id", "name", "category", "behaviour", "internal", "file", "thumbnail", "originHeight",
        "boundsMin", "boundsMax", "size", "parts", "triangles", "params", "emits", "colliders",
    };

    private static string AssetsCopy => Path.Combine(RepoRoot, "assets", "library", "catalog.json");

    private static string AppCopy => Path.Combine(RepoRoot, "src", "FactorySim.App", "library", "catalog.json");

    [Fact]
    public void Both_copies_of_the_catalogue_are_the_same()
    {
        string Normalized(string path) => File.ReadAllText(path).Replace("\r\n", "\n");

        Assert.Equal(Normalized(AssetsCopy), Normalized(AppCopy));
    }

    [Fact]
    public void The_two_bends_list_the_parts_the_app_animates_and_the_roller_bend_names_its_roller_radius()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(AppCopy));
        JsonElement Find(string id) => document.RootElement.GetProperty("assets").EnumerateArray()
            .Single(asset => asset.GetProperty("id").GetString() == id);

        string[] Parts(JsonElement asset) => asset.GetProperty("parts").EnumerateArray().Select(part => part.GetString()!).ToArray();

        JsonElement belt = Find("belt_conveyor_curved");
        Assert.Contains("Belt", Parts(belt));
        Assert.Contains("Curve_Static", Parts(belt));
        Assert.False(belt.GetProperty("params").TryGetProperty("rollerRadius", out _));

        JsonElement rollers = Find("roller_conveyor_curved");
        string[] rollerParts = Parts(rollers);
        Assert.Contains("Curve_Static", rollerParts);
        Assert.Equal(33, rollerParts.Count(part => part.StartsWith("Roller_", StringComparison.Ordinal)));
        Assert.True(rollers.GetProperty("params").GetProperty("rollerRadius").GetDouble() > 0.0);
    }

    [Fact]
    public void Every_asset_has_only_keys_the_app_reads()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(AppCopy));
        var unknown = document.RootElement.GetProperty("assets").EnumerateArray()
            .SelectMany(asset => asset.EnumerateObject()
                .Where(property => !KnownKeys.Contains(property.Name))
                .Select(property => $"{asset.GetProperty("id").GetString()}.{property.Name}"))
            .ToList();

        Assert.True(unknown.Count == 0, "unknown keys: " + string.Join(", ", unknown.Take(5)));
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("FactorySim.sln not found above the test directory.");
    }
}
