using System.Text.RegularExpressions;

namespace FactorySim.Core.Tests;

/// <summary>Plan 86: where the app keeps its user data, and the tool that reads a file from there.</summary>
public class UserDataFolderTests
{
    private const string FolderName = AppInfo.Name;

    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void Project_godot_keeps_the_user_data_in_a_folder_of_its_own()
    {
        string project = File.ReadAllText(Path.Combine(RepoRoot, "src", "FactorySim.App", "project.godot"));

        Assert.Matches(new Regex("^config/use_custom_user_dir=true\\s*$", RegexOptions.Multiline), project);
        Assert.Matches(new Regex($"^config/custom_user_dir_name=\"{FolderName}\"\\s*$", RegexOptions.Multiline), project);
    }

    [Fact]
    public void The_api_test_tool_reads_the_token_from_that_folder()
    {
        string tool = File.ReadAllText(Path.Combine(RepoRoot, "tools", "api", "run_test.py"));

        Assert.Contains($"os.path.join(appdata, \"{FolderName}\", \"api_token.txt\")", tool);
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
