using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 78: the lists of global variables of a project (<see cref="PlcPouKind.GlobalList"/>), next to the <c>IO</c> of the scene. A variable of a list is reached
/// with the name of its list and without it, keeps its value between scans, and can be a constant, an array or a structure; a list cannot be called <c>IO</c>.
/// </summary>
public class GlobalListTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
    };

    private static PlcPou MainProgram(string declaration, string body) => new(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, declaration, body);

    private static PlcPou List(string name, string declaration) => new(name, PlcPouKind.GlobalList, PlcLanguage.St, declaration, string.Empty);

    private static PlcPou Block(string name, string declaration, string body) => new(name, PlcPouKind.FunctionBlock, PlcLanguage.St, declaration, body);

    private static PlcPou Function(string name, string returnType, string declaration, string body) => new(name, PlcPouKind.Function, PlcLanguage.St, declaration, body, returnType);

    private static PlcPou DataType(string name, string text) => new(name, PlcPouKind.DataType, PlcLanguage.St, text, string.Empty);

    private static PlcProject Project(params PlcPou[] pous) => PlcProject.FromPous(pous, null);

    private static IReadOnlyList<string> Codes(PlcProject project) => PlcCheck.Run(project, Io).Select(m => m.Code).ToList();

    private static PlcProgram Run(PlcProject project, int scans = 1)
    {
        PlcCompileResult result = PlcCheck.Compile(project, Io);
        Assert.True(result.Program is not null, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        for (int i = 0; i < scans; i++)
        {
            ScanResult scan = result.Program!.Scan();
            Assert.True(scan.Completed, scan.Error?.Text);
        }

        return result.Program!;
    }

    private const string Counter = "VAR_GLOBAL\n    nCount : INT := 5;\n    bOn : BOOL := TRUE;\nEND_VAR";

    // ---- reaching a variable of a list ----

    [Fact]
    public void A_variable_of_a_list_is_reached_with_and_without_the_name_of_the_list_and_keeps_its_value()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    nSeen : INT;\n    bBig : BOOL;\nEND_VAR", "Globaal.nCount := Globaal.nCount + 1;\nnSeen := nCount;\nbBig := Globaal.bOn;"),
            List("Globaal", Counter));
        Assert.Empty(PlcCheck.Run(project, Io));

        PlcProgram program = Run(project, 2);

        Assert.Equal(7L, program.Get("Globaal.nCount"));
        Assert.Equal(7L, program.Get("nSeen"));
        Assert.Equal(true, program.Get("bBig"));
        program.ColdStart();
        Assert.Equal(5L, program.Get("Globaal.nCount"));
    }

    [Fact]
    public void A_list_can_have_any_name_and_a_project_can_have_several_lists()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    n : INT;\nEND_VAR", "n := Motor.nSpeed + Belt.nSpeed + nSteps;"),
            List("Motor", "VAR_GLOBAL\n    nSpeed : INT := 3;\nEND_VAR"),
            List("Belt", "VAR_GLOBAL\n    nSpeed : INT := 4;\n    nSteps : INT := 10;\nEND_VAR"));
        Assert.Empty(PlcCheck.Run(project, Io));
        Assert.Equal(17L, Run(project).Get("n"));
    }

    [Fact]
    public void A_name_that_two_lists_have_is_ambiguous_without_the_name_of_the_list()
    {
        PlcPou a = List("A", "VAR_GLOBAL\n    x : INT := 1;\nEND_VAR");
        PlcPou b = List("B", "VAR_GLOBAL\n    x : INT := 2;\nEND_VAR");
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := x;"), a, b);

        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);

        IecDiagnostic message = Assert.Single(messages);
        Assert.Equal(IecCodes.GlobalAmbiguous, message.Code);
        Assert.Equal("x", message.Args[0]);
        Assert.Equal("A, B", message.Args[1]);
        Assert.Equal("A.x", message.Args[2]);
        Assert.Equal(PlcProject.MainName, message.Origin.Pou);
        Assert.Equal(IecPart.Body, message.Origin.Part);
        Assert.Null(PlcCheck.Compile(project, Io).Program);

        // Writing is the same, and with the name of the list it is fine.
        Assert.Equal(new[] { IecCodes.GlobalAmbiguous }, Codes(Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "x := 3;\nn := A.x;"), a, b)));
        PlcProject named = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := A.x + B.x;\nB.x := 7;"), a, b);
        Assert.Empty(PlcCheck.Run(named, Io));
        PlcProgram program = Run(named);
        Assert.Equal(3L, program.Get("n"));
        Assert.Equal(7L, program.Get("B.x"));
        Assert.Equal(1L, program.Get("A.x"));
    }

    [Fact]
    public void A_local_variable_wins_over_a_global_of_the_same_name_and_the_list_is_still_reached_with_its_name()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    nCount : INT;\nEND_VAR", "nCount := 100;\nGlobaal.nCount := Globaal.nCount + 1;"),
            List("Globaal", Counter));

        Assert.Equal(new[] { IecCodes.ShadowsGlobal }, Codes(project));
        PlcProgram program = Run(project);
        Assert.Equal(100L, program.Get("nCount"));
        Assert.Equal(6L, program.Get("Globaal.nCount"));
    }

    [Fact]
    public void A_global_is_known_to_a_function_block_and_a_function_of_the_project_and_the_function_block_keeps_working_on_it()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    c : Tick;\n    n : INT;\nEND_VAR", "c();\nc();\nn := Twice(3);"),
            Block("Tick", "VAR\n    nLocal : INT;\nEND_VAR", "nLocal := nLocal + 1;\nGlobaal.nCount := Globaal.nCount + nLocal;"),
            Function("Twice", "INT", "VAR_INPUT\n    x : INT;\nEND_VAR", "Twice := x * nCount;"),
            List("Globaal", Counter));

        Assert.Empty(PlcCheck.Run(project, Io));
        PlcProgram program = Run(project);

        Assert.Equal(8L, program.Get("Globaal.nCount"));          // 5 + 1 + 2
        Assert.Equal(24L, program.Get("n"));                      // the function sees the value of the global at that moment
        Assert.Equal(2L, program.Get("c.nLocal"));
    }

    [Fact]
    public void A_list_does_not_take_the_variables_of_the_scene_away_and_the_scene_variables_are_reached_as_before()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "IO.oLamp := bOn;\nn := nCount;"), List("Globaal", Counter));
        Assert.Empty(PlcCheck.Run(project, Io));
        PlcProgram program = Run(project);
        Assert.Equal(true, program.Get("IO.oLamp"));
        Assert.Equal(5L, program.Get("n"));
    }

    // ---- the name of a list ----

    [Theory]
    [InlineData("IO")]
    [InlineData("io")]
    public void A_list_cannot_be_called_IO(string name)
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;\nIO.oLamp := TRUE;"), List(name, "VAR_GLOBAL\n    nX : INT;\nEND_VAR"));

        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);

        IecDiagnostic message = Assert.Single(messages);
        Assert.Equal(IecCodes.GlobalListReserved, message.Code);
        Assert.Equal(name, message.Args[0]);
        Assert.Equal(name, message.Origin.Pou);
        Assert.Equal(IecPart.Declaration, message.Origin.Part);
        Assert.Null(PlcCheck.Compile(project, Io).Program);
    }

    [Fact]
    public void A_list_cannot_have_the_name_of_a_variable_of_the_scene_or_of_another_list()
    {
        PlcPou main = MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;");
        PlcPou other = List("Other", "VAR_GLOBAL\n    Motor : INT;\nEND_VAR");

        Assert.Equal(new[] { IecCodes.GlobalListNameTaken }, Codes(Project(main, List("Motor", "VAR_GLOBAL\n    nX : INT;\nEND_VAR"), other)));
        Assert.Equal(new[] { IecCodes.GlobalListNameTaken }, Codes(Project(main, List("iStart", "VAR_GLOBAL\n    nX : INT;\nEND_VAR"))));
        Assert.Empty(Codes(Project(main, List("Motors", "VAR_GLOBAL\n    nX : INT;\nEND_VAR"), other)));
    }

    private static IReadOnlyList<IecDiagnostic> Bind(params PouSource[] sources) => IecBinder.BindProject(sources, Io).Diagnostics;

    private static PouSource ListSource(string name, string declaration) =>
        new(name, PouKind.GlobalList, IecOrigin.At(1, 1, 1) with { Pou = name }, StParser.ParseDeclarations(declaration, name).Value, Array.Empty<Statement>());

    private static PouSource ProgramSource(string name, string declaration, string body) =>
        new(name, PouKind.Program, IecOrigin.At(1, 1, 1) with { Pou = name }, StParser.ParseDeclarations(declaration, name).Value, StParser.ParseBody(body, name).Value);

    private static PouSource BlockSource(string name, string declaration, string body) =>
        new(name, PouKind.FunctionBlock, IecOrigin.At(1, 1, 1) with { Pou = name }, StParser.ParseDeclarations(declaration, name).Value, StParser.ParseBody(body, name).Value);

    private static PouSource TypeSource(string name, string text) =>
        new(name, PouKind.DataType, IecOrigin.At(1, 1, 1) with { Pou = name }, Array.Empty<VariableBlock>(), Array.Empty<Statement>()) { Types = new[] { StParser.ParseTypeSpec(text, name).Value } };

    [Fact]
    public void A_list_cannot_have_the_name_of_a_function_block_a_data_type_a_built_in_type_or_another_list()
    {
        const string Body = "VAR_GLOBAL\n    nX : INT;\nEND_VAR";
        PouSource main = ProgramSource("PLC_PRG", "VAR\n    n : INT;\nEND_VAR", "n := 1;");

        IecDiagnostic block = Assert.Single(Bind(main, BlockSource("Tick", "VAR\n    x : INT;\nEND_VAR", "x := 1;"), ListSource("Tick", Body)));
        Assert.Equal(IecCodes.GlobalListNameTaken, block.Code);
        Assert.Equal("Tick", block.Origin.Pou);

        Assert.Equal(new[] { IecCodes.GlobalListNameTaken }, Bind(main, ListSource("Pair", Body), TypeSource("Pair", "STRUCT\n    lo : INT;\nEND_STRUCT")).Select(d => d.Code));
        Assert.Equal(new[] { IecCodes.GlobalListNameTaken }, Bind(main, ListSource("PLC_PRG", Body)).Select(d => d.Code));
        Assert.Equal(new[] { IecCodes.TypeNameReserved }, Bind(main, ListSource("INT", Body)).Select(d => d.Code));

        IecDiagnostic twice = Assert.Single(Bind(main, ListSource("L", Body), ListSource("l", "VAR_GLOBAL\n    nY : INT;\nEND_VAR")));
        Assert.Equal(IecCodes.GlobalListNameTaken, twice.Code);
        Assert.Equal("l", twice.Origin.Pou);
    }

    // ---- what is in a list ----

    [Fact]
    public void A_list_holds_only_VAR_GLOBAL_blocks()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), List("L", "VAR_GLOBAL\n    nA : INT;\nEND_VAR\nVAR\n    nB : INT;\nEND_VAR\nVAR_INPUT\n    nC : INT;\nEND_VAR"));

        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);

        Assert.Equal(new[] { IecCodes.GlobalListBlock, IecCodes.GlobalListBlock }, messages.Select(m => m.Code));
        Assert.Equal("VAR", messages[0].Args[0]);
        Assert.Equal("VAR_INPUT", messages[1].Args[0]);
        Assert.All(messages, m => Assert.Equal("L", m.Origin.Pou));
        Assert.All(messages, m => Assert.Equal(IecPart.Declaration, m.Origin.Part));
    }

    [Fact]
    public void A_variable_that_is_declared_twice_in_a_list_is_reported_where_the_second_one_stands()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), List("L", "VAR_GLOBAL\n    nA : INT;\n    nA : BOOL;\nEND_VAR"));
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal(IecCodes.DuplicateName, message.Code);
        Assert.Equal(3, message.Origin.Line);
    }

    [Fact]
    public void A_type_that_does_not_exist_and_a_start_value_that_does_not_fit_are_reported_in_the_list()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), List("L", "VAR_GLOBAL\n    a : Nope;\n    s : SINT := 300;\n    r : STRING;\nEND_VAR"));
        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);
        Assert.Equal(new[] { IecCodes.UnknownType, IecCodes.LiteralOutOfRange, IecCodes.NotPlanned }, messages.Select(m => m.Code));
        Assert.All(messages, m => Assert.Equal("L", m.Origin.Pou));
    }

    [Fact]
    public void RETAIN_in_a_list_is_a_warning_like_everywhere_and_the_variable_is_an_ordinary_one()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := nKept;"), List("L", "VAR_GLOBAL RETAIN\n    nKept : INT := 4;\nEND_VAR"));
        Assert.Equal(new[] { IecCodes.RetainIgnored }, Codes(project));
        Assert.Equal(4L, Run(project).Get("n"));
    }

    [Fact]
    public void A_function_block_cannot_be_declared_in_a_list_and_a_list_with_a_syntax_error_still_gives_its_other_variables()
    {
        PlcProject blocks = Project(
            MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"),
            Block("Tick", "VAR\n    x : INT;\nEND_VAR", "x := 1;"),
            List("L", "VAR_GLOBAL\n    t : Tick;\nEND_VAR"));
        Assert.Equal(new[] { IecCodes.NotYetSupported }, Codes(blocks));

        PlcProject broken = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := nA + nB;"), List("L", "VAR_GLOBAL\n    nA : INT := 1;\n    nX : ;\n    nB : INT := 2;\nEND_VAR"));
        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(broken, Io);
        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.Equal("L", m.Origin.Pou));          // nothing follows from the broken list in the program
    }

    // ---- constants ----

    [Fact]
    public void A_constant_of_a_list_is_worked_out_where_it_is_used_and_cannot_be_written()
    {
        PlcPou constants = List("K", "VAR_GLOBAL CONSTANT\n    cMax : INT := 10;\nEND_VAR\nVAR_GLOBAL\n    nLimit : INT := cMax;\nEND_VAR");
        PlcProject read = Project(MainProgram("VAR\n    n : INT;\n    a : ARRAY [0..cMax] OF INT;\nEND_VAR", "n := cMax * 2 + K.cMax;\na[cMax] := nLimit;"), constants);
        Assert.Empty(PlcCheck.Run(read, Io));
        PlcProgram program = Run(read);
        Assert.Equal(30L, program.Get("n"));
        Assert.Equal(10L, program.Get("a[10]"));            // the bound and the start value of another global both came from the constant

        IecDiagnostic bare = Assert.Single(PlcCheck.Run(Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;\ncMax := 2;"), constants), Io));
        Assert.Equal(IecCodes.ConstantWritten, bare.Code);
        IecDiagnostic named = Assert.Single(PlcCheck.Run(Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;\nK.cMax := 2;"), constants), Io));
        Assert.Equal(IecCodes.ConstantWritten, named.Code);
        Assert.Equal(new[] { IecCodes.NotConstant }, Codes(Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), List("K", "VAR_GLOBAL CONSTANT\n    cNone : INT;\nEND_VAR"))));
    }

    [Fact]
    public void A_list_can_use_a_constant_of_a_list_that_comes_before_it_in_the_project_and_not_one_that_comes_after_it()
    {
        PlcPou constants = List("K", "VAR_GLOBAL CONSTANT\n    cMax : INT := 3;\nEND_VAR");
        PlcPou user = List("L", "VAR_GLOBAL\n    aTb : ARRAY [0..cMax] OF INT;\n    nLimit : INT := K.cMax + 1;\nEND_VAR");
        PlcPou main = MainProgram("VAR\n    n : INT;\nEND_VAR", "n := nLimit;\naTb[3] := n;");

        PlcProject forward = Project(main, constants, user);
        Assert.Empty(PlcCheck.Run(forward, Io));
        PlcProgram program = Run(forward);
        Assert.Equal(4L, program.Get("n"));
        Assert.Equal(4L, program.Get("L.aTb[3]"));

        // The lists are made in the order of the project: a constant of a list further down is not known yet.
        IReadOnlyList<string> backward = Codes(Project(main, user, constants));
        Assert.Contains(backward, code => code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion);
    }

    // ---- arrays and structures in a list ----

    [Fact]
    public void An_array_in_a_list_has_a_place_for_every_element_and_is_reached_with_a_fixed_and_a_worked_out_index()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    i : INT := 2;\n    n : INT;\nEND_VAR", "aTab[i] := aTab[i] + 1;\nGlobaal.aTab[3] := 7;\nn := Globaal.aTab[1] + aTab[i];"),
            List("Globaal", "VAR_GLOBAL\n    aTab : ARRAY [1..3] OF INT := [10, 20, 30];\nEND_VAR"));
        Assert.Empty(PlcCheck.Run(project, Io));

        PlcProgram program = Run(project);

        Assert.Equal(21L, program.Get("Globaal.aTab[2]"));
        Assert.Equal(7L, program.Get("Globaal.aTab[3]"));
        Assert.Equal(31L, program.Get("n"));
        program.ColdStart();
        Assert.Equal(30L, program.Get("Globaal.aTab[3]"));
    }

    [Fact]
    public void An_index_outside_a_global_array_stops_the_PLC_and_a_fixed_one_is_reported_when_checking()
    {
        PlcPou list = List("Globaal", "VAR_GLOBAL\n    aTab : ARRAY [1..3] OF INT;\nEND_VAR");
        PlcProject project = Project(MainProgram("VAR\n    i : INT := 4;\n    n : INT;\nEND_VAR", "n := 5;\nn := aTab[i];"), list);
        PlcProgram program = Run(project, 0);

        Assert.False(program.Scan().Completed);

        IecDiagnostic fault = program.Fault!;
        Assert.Equal(IecCodes.IndexOutOfRange, fault.Code);
        Assert.Contains("aTab[1..3]", Assert.IsType<string>(fault.Args[0]));
        Assert.Equal(4L, fault.Args[1]);
        Assert.Equal(PlcProject.MainName, fault.Args[2]);
        Assert.Equal(2, fault.Args[3]);

        IecDiagnostic fixedIndex = Assert.Single(PlcCheck.Run(Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := aTab[9];"), list), Io));
        Assert.Equal(IecCodes.IndexOutOfBounds, fixedIndex.Code);
    }

    [Fact]
    public void A_structure_and_an_array_of_structures_in_a_list_lay_out_their_fields_and_use_the_types_of_the_project()
    {
        PlcProject project = Project(
            MainProgram(
                "VAR\n    i : INT := 1;\n    n : INT;\nEND_VAR",
                "p.x := 3;\nGlobaal.ap[1].y := 9;\nap[i].x := 5;\nn := ap[1].y + p.y + p.x;"),
            DataType("T_P", "STRUCT\n    x : INT;\n    y : INT := 4;\nEND_STRUCT"),
            List("Globaal", "VAR_GLOBAL\n    p : T_P;\n    ap : ARRAY [0..1] OF T_P;\nEND_VAR"));
        Assert.Empty(PlcCheck.Run(project, Io));

        PlcProgram program = Run(project);

        Assert.Equal(16L, program.Get("n"));                    // 9 + 4 + 3
        Assert.Equal(5L, program.Get("Globaal.ap[1].x"));
        Assert.Equal(4L, program.Get("Globaal.ap[0].y"));
        VariableSlot place = program.Slots.Single(s => s.FullName == "Globaal.p");
        Assert.True(place.Type.IsPlaceholder);
        Assert.Equal("p", program.Slots.Single(s => s.FullName == "Globaal.p.x").StructName);
        Assert.Equal("ap", program.Slots.Single(s => s.FullName == "Globaal.ap[1].x").StructName);
    }

    // ---- VAR_EXTERNAL ----

    [Fact]
    public void VAR_EXTERNAL_names_a_global_variable_and_it_is_the_same_variable()
    {
        PlcProject project = Project(
            MainProgram("VAR_EXTERNAL\n    nCount : INT;\nEND_VAR\nVAR\n    k : INT;\nEND_VAR", "nCount := nCount + 1;\nk := nCount;"),
            List("Globaal", Counter));
        Assert.Empty(PlcCheck.Run(project, Io));

        PlcProgram program = Run(project, 2);

        Assert.Equal(7L, program.Get("Globaal.nCount"));
        Assert.Equal(7L, program.Get("k"));
        Assert.DoesNotContain(program.Slots, s => !s.IsExternal && s.Name == "nCount");
    }

    [Fact]
    public void VAR_EXTERNAL_of_a_name_that_is_no_global_or_with_another_type_is_reported()
    {
        PlcPou list = List("Globaal", Counter);

        IecDiagnostic unknown = Assert.Single(PlcCheck.Run(Project(MainProgram("VAR_EXTERNAL\n    nNope : INT;\nEND_VAR\nVAR\n    k : INT;\nEND_VAR", "k := 1;"), list), Io));
        Assert.Equal(IecCodes.ExternalNotGlobal, unknown.Code);
        Assert.Equal("nNope", unknown.Args[0]);

        IecDiagnostic mismatch = Assert.Single(PlcCheck.Run(Project(MainProgram("VAR_EXTERNAL\n    nCount : BOOL;\nEND_VAR\nVAR\n    k : INT;\nEND_VAR", "k := 1;"), list), Io));
        Assert.Equal(IecCodes.ExternalTypeMismatch, mismatch.Code);
        Assert.Equal("nCount", mismatch.Args[0]);
        Assert.Equal("BOOL", mismatch.Args[1]);
        Assert.Equal("INT", mismatch.Args[2]);

        // A variable of the scene is no global variable of a list.
        Assert.Equal(new[] { IecCodes.ExternalNotGlobal }, Codes(Project(MainProgram("VAR_EXTERNAL\n    oLamp : BOOL;\nEND_VAR\nVAR\n    k : INT;\nEND_VAR", "k := 1;"), list)));
    }

    // ---- the rest of the application keeps working ----

    [Fact]
    public void A_global_can_be_written_by_the_window_and_is_not_an_IO_variable()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := nCount;"), List("Globaal", Counter + "\nVAR_GLOBAL CONSTANT\n    cK : INT := 1;\nEND_VAR"));
        PlcProgram program = Run(project, 0);

        VariableSlot count = program.Slots.Single(s => s.FullName == "Globaal.nCount");
        VariableSlot constant = program.Slots.Single(s => s.FullName == "Globaal.cK");
        VariableSlot lamp = program.Slots.Single(s => s.FullName == "IO.oLamp");

        Assert.True(count.FromList);
        Assert.True(count.IsExternal);
        Assert.False(lamp.FromList);
        Assert.True(program.CanWrite(count.Index));
        Assert.False(program.CanWrite(constant.Index));
        Assert.False(program.CanWrite(lamp.Index));
        Assert.True(program.Write(count.Index, 40L));
        Assert.True(program.Scan().Completed);
        Assert.Equal(40L, program.Get("n"));
    }
}
