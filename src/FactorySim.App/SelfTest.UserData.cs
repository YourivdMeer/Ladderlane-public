using System.IO;
using FactorySim.Core;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 86, part of the "ui" self-test: <c>user://</c> is the app's own folder (%APPDATA%\Ladderlane), also in the
/// exported exe. A self-test copies nothing from the old folder.
/// </summary>
public partial class SelfTest
{
    private void RunUiUserData()
    {
        string expected = Path.GetFullPath(Path.Combine(OS.GetDataDir(), AppInfo.Name));
        string actual = Path.GetFullPath(OS.GetUserDataDir());
        SortersCheck($"user data are in the app's own folder ({actual})", string.Equals(actual, expected, System.StringComparison.OrdinalIgnoreCase));
    }
}
