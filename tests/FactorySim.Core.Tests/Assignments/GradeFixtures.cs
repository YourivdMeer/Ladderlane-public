using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>
/// Plan 84: the test assignment and the six programs of <c>testdata/grade</c>, which the self-test <c>grade</c> hands to the grading run.
/// The programs are written here as ST and turned into <c>.fsplc.json</c> the way the app writes them, with the I/O of the MVP scene as
/// the last <em>Laden</em> would have left it; <see cref="GradeFixtureTests"/> checks that the files are what this class makes. To
/// write them again after a change: set the environment variable <c>FS_WRITE_GRADE_FIXTURES=1</c> and run those tests.
/// </summary>
internal static class GradeFixtures
{
    public const string WriteVariable = "FS_WRITE_GRADE_FIXTURES";

    /// <summary>The solution looks like the example <c>sorteren.st</c> of the app: a high box goes into the side lane, a low one rides on.</summary>
    public const string Good = """
        PROGRAM PLC_PRG
        VAR
            bRun    : BOOL;         (* in operation *)
            nStep   : INT := 0;     (* 0 = transport, 10 = push, 20 = back *)
            nSorted : UDINT;        (* boxes sorted into the lane *)
        END_VAR

        (* Start and stop: stop wins, and only while the simulation runs *)
        IF IO.iStop OR NOT IO.iSimRunning THEN
            bRun := FALSE;
        ELSIF IO.iStart THEN
            bRun := TRUE;
        END_IF

        CASE nStep OF
            0:  (* transport: a high box in front of the pusher *)
                IF bRun AND IO.iAtPusher AND IO.iHighBox AND IO.iPusherBack THEN
                    nStep := 10;
                END_IF

            10: (* belt still, pusher out *)
                IF IO.iPusherFront THEN
                    nSorted := nSorted + 1;
                    nStep := 20;
                END_IF

            20: (* pusher back *)
                IF IO.iPusherBack THEN
                    nStep := 0;
                END_IF
        END_CASE

        IO.oConveyor := bRun AND (nStep = 0);
        IO.oPusher   := (nStep = 10);
        IO.oEmitter  := bRun;
        IO.oRunLamp  := bRun;
        """;

    /// <summary>Pushes every box that comes by, high or low: the lane gets low boxes and the end gets too few.</summary>
    public static readonly string PushesEverything = Good.Replace("IO.iAtPusher AND IO.iHighBox AND", "IO.iAtPusher AND");

    /// <summary>Leaves the belt on while the pusher is out: the interlock of belt and pusher is broken.</summary>
    public static readonly string NoInterlock = Good.Replace("IO.oConveyor := bRun AND (nStep = 0);", "IO.oConveyor := bRun;");

    /// <summary>An empty program: nothing starts.</summary>
    public const string Empty = """
        PROGRAM PLC_PRG
        VAR

        END_VAR
        """;

    /// <summary>A program that does not compile: the IF is never closed.</summary>
    public const string Broken = """
        PROGRAM PLC_PRG
        VAR
            bRun : BOOL;
        END_VAR

        IF IO.iStart THEN
            bRun := TRUE;
        IO.oConveyor := bRun;
        """;

    /// <summary>The programs by file name (without <c>.fsplc.json</c>), as ST. <c>past-niet</c> is the good program for a scene in which the start variable has another name.</summary>
    public static readonly IReadOnlyList<(string Name, string St)> Programs = new[]
    {
        ("goed", Good),
        ("alles-duwen", PushesEverything),
        ("niets", Empty),
        ("vergrendeling", NoInterlock),
        ("past-niet", Good.Replace("IO.iStart", "IO.iGo")),
        ("fout", Broken),
    };

    public static AssetCatalog Catalog() => AssignmentFixtures.Catalog();

    /// <summary>The I/O variables of the MVP scene, as a program that was loaded in it knows them.</summary>
    public static IReadOnlyList<IoVariable> SceneIo()
    {
        Scene scene = AssignmentFixtures.Mvp();
        return IoVariables.Build(IoList.Build(scene, Catalog(), SceneTags.Build(scene, Catalog())));
    }

    /// <summary>The variables the file of this program carries: those of the scene, but in <c>past-niet</c> the start variable has another name.</summary>
    public static IReadOnlyList<IoVariable> IoOf(string name) =>
        SceneIo().Select(variable => name == "past-niet" && variable.Name == "iStart" ? variable with { Name = "iGo" } : variable).ToArray();

    /// <summary>The text of the file of a program, as the app writes it.</summary>
    public static string FileText(string name, string st)
    {
        StFileContent content = StFile.Import(st);
        var project = new PlcProject();
        project.Main.Declaration = content.Declaration;
        project.Main.Body = content.Body;
        project.LoadedIo = IoOf(name);
        return PlcProjectFile.ToJson(project);
    }

    public static string Normalized(string text) => text.Replace("\r\n", "\n");

    /// <summary>The folder <c>testdata/grade</c> in the repository (the tests run from a folder below the solution).</summary>
    public static string Folder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "FactorySim.sln")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return Path.Combine(folder ?? throw new DirectoryNotFoundException("FactorySim.sln not found above the test folder."), "testdata", "grade");
    }
}
