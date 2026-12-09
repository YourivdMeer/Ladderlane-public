using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 79: the standard blocks in the binder and in a project. An instance is laid out like an instance of a block of the project, a unit of the project cannot take
/// the name of a standard block, and the places where an instance of a block is not supported (a list of global variables, an array, a structure) say the same for a
/// standard block as for a block of the project.
/// </summary>
public class StandardBlockBindTests
{
    public static readonly string[] Names = { "TON", "TOF", "TP", "CTU", "CTD", "CTUD", "R_TRIG", "F_TRIG", "SR", "RS" };

    public static IEnumerable<object[]> AllNames() => Names.Select(n => new object[] { n });

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
    };

    private const string Counter =
        "FUNCTION_BLOCK Counter\n"
        + "VAR_INPUT nStep : INT := 1; END_VAR\n"
        + "VAR_OUTPUT nValue : INT; END_VAR\n"
        + "VAR nTotal : INT; END_VAR\n"
        + "nTotal := nTotal + nStep;\n"
        + "nValue := nTotal;\n"
        + "END_FUNCTION_BLOCK\n";

    private static BindResult Bind(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value, externals);
    }

    private static PlcPou MainProgram(string declaration, string body) => new(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, declaration, body);

    private static PlcPou Block(string name, string declaration, string body) => new(name, PlcPouKind.FunctionBlock, PlcLanguage.St, declaration, body);

    private static PlcProject Project(params PlcPou[] pous) => PlcProject.FromPous(pous, null);

    // ---------------------------------------------------------------- the layout of an instance

    [Fact]
    public void An_instance_of_TON_has_a_place_its_four_parameters_and_its_own_state_in_the_slots()
    {
        BindResult result = Bind("PROGRAM P\nVAR t : TON; END_VAR\nt(IN := IO.iStart, PT := T#3S);\nIO.oLamp := t.Q;\nEND_PROGRAM", Io);
        Assert.Empty(result.Diagnostics);
        BoundProgram program = Assert.Single(result.Programs);
        Assert.Equal(new[] { "IO.iStart", "IO.oLamp", "t", "t.IN", "t.PT", "t.Q", "t.ET", "t.lastIN", "t.startTick" }, program.Slots.Select(s => s.FullName));
        Assert.Equal(Enumerable.Range(0, program.Slots.Count), program.Slots.Select(s => s.Index));
        Assert.Equal(IecTypeKind.FunctionBlock, program.Slots[2].Type.Kind);
        Assert.Equal("TON", program.Slots[2].Type.Name);
    }

    [Theory]
    [MemberData(nameof(AllNames))]
    public void Every_standard_block_has_its_slots_in_the_order_of_its_description(string name)
    {
        StandardBlock block = StandardBlocks.Find(name)!;
        BindResult result = Bind("PROGRAM P\nVAR t : " + name + "; END_VAR\nt();\nEND_PROGRAM");
        Assert.Empty(result.Diagnostics);
        BoundProgram program = Assert.Single(result.Programs);
        Assert.Equal(new[] { "t" }.Concat(block.Members.Select(m => "t." + m.Name)), program.Slots.Select(s => s.FullName));
    }

    private static string ReadInto(StandardMember member) => member.Type.Kind switch
    {
        IecTypeKind.Bool => "b := t." + member.Name + ";",
        IecTypeKind.Time => "tm := t." + member.Name + ";",
        _ => "i := t." + member.Name + ";",
    };

    private static IReadOnlyList<IecDiagnostic> Errors(string statements, string name) =>
        Bind("PROGRAM P\nVAR t : " + name + "; b : BOOL; tm : TIME; i : INT; END_VAR\nt();\n" + statements + "\nEND_PROGRAM").Diagnostics.Where(d => d.Severity == IecSeverity.Error).ToList();

    [Theory]
    [MemberData(nameof(AllNames))]
    public void The_outputs_of_a_standard_block_can_be_read_and_its_state_cannot(string name)
    {
        StandardBlock block = StandardBlocks.Find(name)!;
        foreach (StandardMember output in block.Members.Where(m => m.Kind == VarKind.Output))
        {
            Assert.Empty(Errors(ReadInto(output), name));
        }

        StandardMember? state = block.Members.FirstOrDefault(m => !m.IsInterface);
        if (state is null)
        {
            Assert.True(name is "SR" or "RS", name + " has no state of its own");      // the latches keep their value in Q1
            return;
        }

        Assert.Contains(Errors(ReadInto(state), name), d => d.Code == IecCodes.BlockMemberPrivate);
    }

    [Fact]
    public void An_unknown_parameter_of_a_standard_block_is_reported_like_one_of_a_block_of_the_project()
    {
        BindResult result = Bind("PROGRAM P\nVAR t : TON; END_VAR\nt(IN := TRUE, Time := T#1S);\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.BlockNoSuchParameter, message.Code);
    }

    [Fact]
    public void An_output_of_a_standard_block_cannot_be_written_from_outside()
    {
        BindResult result = Bind("PROGRAM P\nVAR t : TON; END_VAR\nt(IN := TRUE, PT := T#1S);\nt.Q := TRUE;\nEND_PROGRAM");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.BlockOutputWritten);
    }

    [Fact]
    public void The_input_of_a_standard_block_gets_the_type_it_is_declared_with()
    {
        BindResult result = Bind("PROGRAM P\nVAR t : TON; END_VAR\nt(IN := TRUE, PT := 5);\nEND_PROGRAM");
        Assert.NotEmpty(result.Diagnostics);           // PT is a TIME, 5 is a number
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void A_standard_block_is_found_whatever_the_case_of_its_name()
    {
        BindResult result = Bind("PROGRAM P\nVAR a : ton; b : R_Trig; END_VAR\na(IN := TRUE, PT := T#1S);\nb(CLK := a.Q);\nEND_PROGRAM");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void A_binder_without_a_project_knows_the_standard_blocks_too()
    {
        // The program of a .exp file is bound on its own (IecBinder.BindPou): its timers are bound as well.
        StParseResult<IReadOnlyList<VariableBlock>> declarations = StParser.ParseDeclarations("VAR\n  t : TON;\n  bOut : BOOL;\nEND_VAR", "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> body = StParser.ParseBody("t(IN := TRUE, PT := T#1S);\nbOut := t.Q;", "PLC_PRG");
        BindResult result = IecBinder.BindPou("PLC_PRG", declarations.Value, body.Value, null);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void The_ten_standard_blocks_are_the_ones_the_design_names_and_RTC_and_SEMA_are_not_built_in()
    {
        Assert.Equal(Names.OrderBy(n => n), StandardBlocks.All.Select(b => b.Name).OrderBy(n => n));
        Assert.All(Names, n => Assert.True(StandardBlocks.Contains(n)));
        Assert.True(StandardBlocks.Contains("ton"));
        Assert.False(StandardBlocks.Contains("RTC"));
        Assert.Equal(new[] { "RTC", "SEMA" }, StandardBlocks.NotAvailable.OrderBy(n => n));
    }

    // ---------------------------------------------------------------- the name of a unit

    private static PlcPou Unit(string name, PlcPouKind kind) => kind switch
    {
        PlcPouKind.FunctionBlock => Block(name, "VAR\n    n : INT;\nEND_VAR", "n := n + 1;"),
        PlcPouKind.Function => new PlcPou(name, PlcPouKind.Function, PlcLanguage.St, "VAR_INPUT\n    n : INT;\nEND_VAR", name + " := n;", "INT"),
        PlcPouKind.GlobalList => new PlcPou(name, PlcPouKind.GlobalList, PlcLanguage.St, "VAR_GLOBAL\n    nG : INT;\nEND_VAR", string.Empty),
        PlcPouKind.DataType => new PlcPou(name, PlcPouKind.DataType, PlcLanguage.St, "(Slow, Fast)", string.Empty),
        _ => new PlcPou(name, PlcPouKind.Program, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := 1;"),
    };

    [Theory]
    [MemberData(nameof(AllNames))]
    public void A_unit_of_the_project_with_the_name_of_a_standard_block_is_an_error(string name)
    {
        foreach (PlcPouKind kind in new[] { PlcPouKind.FunctionBlock, PlcPouKind.Function, PlcPouKind.Program, PlcPouKind.GlobalList, PlcPouKind.DataType })
        {
            PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), Unit(name, kind));
            IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);
            IecDiagnostic message = messages.First(m => m.Code == IecCodes.StandardBlockName);
            Assert.Equal(name, message.Args[0]);
            Assert.Equal(IecSeverity.Error, message.Severity);
            Assert.Equal(name, message.Origin.Pou);
            Assert.Contains(name, message.Text);
        }
    }

    [Fact]
    public void The_name_of_a_standard_block_is_not_case_sensitive_and_the_message_names_the_unit_as_written()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), Block("Ton", "VAR\n    n : INT;\nEND_VAR", "n := n + 1;"));
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io), m => m.Code == IecCodes.StandardBlockName);
        Assert.Equal("Ton", message.Args[0]);
    }

    [Fact]
    public void A_unit_with_the_name_of_a_standard_block_in_a_text_is_reported_too()
    {
        BindResult result = Bind("FUNCTION_BLOCK TON\nVAR n : INT; END_VAR\nn := n + 1;\nEND_FUNCTION_BLOCK\nPROGRAM P\nVAR t : TON; END_VAR\nt();\nEND_PROGRAM");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.StandardBlockName && Equals(d.Args[0], "TON"));
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void A_project_unit_with_another_name_that_only_looks_like_one_is_fine()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    a : TONE;\n    b : MyTON;\nEND_VAR", "a();\nb();"),
            Block("TONE", "VAR\n    n : INT;\nEND_VAR", "n := n + 1;"),
            Block("MyTON", "VAR\n    t : TON;\nEND_VAR", "t(IN := TRUE, PT := T#1S);"));
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    // ---------------------------------------------------------------- the block as a name

    [Theory]
    [MemberData(nameof(AllNames))]
    public void The_name_of_a_standard_block_called_as_a_function_says_that_an_instance_is_needed(string name)
    {
        BindResult result = Bind("PROGRAM P\nVAR b : BOOL; END_VAR\nb := TRUE;\n" + name + "(IN := b);\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.BlockNeedsInstance, message.Code);
        Assert.Equal(name, message.Args[0]);
        Assert.Contains("VAR", message.Text);
    }

    [Fact]
    public void The_name_of_a_block_of_the_project_called_as_a_function_says_the_same()
    {
        BindResult result = Bind(Counter + "PROGRAM P\nVAR n : INT; END_VAR\nn := 1;\nCounter(nStep := 1);\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.BlockNeedsInstance, message.Code);
        Assert.Equal("Counter", message.Args[0]);
    }

    // ---------------------------------------------------------------- the places that do not work

    public static IEnumerable<object[]> Places() => new[]
    {
        new object[] { "an array", "PROGRAM P\nVAR a : ARRAY[0..1] OF {0}; END_VAR\nEND_PROGRAM" },
        new object[] { "a structure", "TYPE S : STRUCT t : {0}; END_STRUCT END_TYPE\nPROGRAM P\nVAR n : INT; END_VAR\nn := 1;\nEND_PROGRAM" },
        new object[] { "a function", "FUNCTION F : INT\nVAR t : {0}; END_VAR\nF := 1;\nEND_FUNCTION\nPROGRAM P\nVAR n : INT; END_VAR\nn := F();\nEND_PROGRAM" },
        new object[] { "VAR_TEMP", "PROGRAM P\nVAR_TEMP t : {0}; END_VAR\nEND_PROGRAM" },
        new object[] { "the value of a function", "FUNCTION F : {0}\nEND_FUNCTION\nPROGRAM P\nVAR n : INT; END_VAR\nn := 1;\nEND_PROGRAM" },
    };

    [Theory]
    [MemberData(nameof(Places))]
    public void A_place_that_does_not_take_an_instance_says_the_same_for_a_standard_block_as_for_a_block_of_the_project(string place, string template)
    {
        BindResult own = Bind(Counter + string.Format(template, "Counter"));
        BindResult standard = Bind(string.Format(template, "TON"));

        Assert.True(own.HasErrors, place + ": a block of the project");
        Assert.True(standard.HasErrors, place + ": a standard block");
        Assert.Equal(own.Diagnostics.Select(d => d.Code), standard.Diagnostics.Select(d => d.Code));
        Assert.DoesNotContain(standard.Diagnostics, d => d.Code == IecCodes.StandardBlockLater);
        Assert.All(standard.Diagnostics, d => Assert.False(string.IsNullOrWhiteSpace(d.Text)));
    }

    [Fact]
    public void An_instance_in_a_list_of_global_variables_is_reported_where_it_is_declared_for_a_standard_block_as_for_one_of_the_project()
    {
        PlcPou main = MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;");
        PlcPou counter = Block("Counter", "VAR\n    n : INT;\nEND_VAR", "n := n + 1;");
        PlcPou ownList = new("Globaal", PlcPouKind.GlobalList, PlcLanguage.St, "VAR_GLOBAL\n    g : Counter;\nEND_VAR", string.Empty);
        PlcPou standardList = new("Globaal", PlcPouKind.GlobalList, PlcLanguage.St, "VAR_GLOBAL\n    g : TON;\nEND_VAR", string.Empty);

        IecDiagnostic own = Assert.Single(PlcCheck.Run(Project(main, counter, ownList), Io));
        IecDiagnostic standard = Assert.Single(PlcCheck.Run(Project(main, standardList), Io));
        Assert.Equal(IecCodes.NotYetSupported, own.Code);
        Assert.Equal(own.Code, standard.Code);
        Assert.Equal(own.Args[0], standard.Args[0]);
        Assert.Equal("Globaal", standard.Origin.Pou);
    }

    // ---------------------------------------------------------------- inside a block of the project

    private const string Delay =
        "FUNCTION_BLOCK Delay\n"
        + "VAR_INPUT bIn : BOOL; END_VAR\n"
        + "VAR_OUTPUT bOut : BOOL; END_VAR\n"
        + "VAR tOn : TON; END_VAR\n"
        + "tOn(IN := bIn, PT := T#1S);\n"
        + "bOut := tOn.Q;\n"
        + "END_FUNCTION_BLOCK\n";

    [Fact]
    public void A_standard_block_inside_a_block_of_the_project_is_laid_out_in_every_instance_of_that_block()
    {
        BindResult result = Bind(Delay + "PROGRAM P\nVAR d1 : Delay; d2 : Delay; END_VAR\nd1(bIn := TRUE);\nd2(bIn := FALSE);\nEND_PROGRAM");
        Assert.Empty(result.Diagnostics);
        BoundProgram program = Assert.Single(result.Programs);
        string[] tonSlots = { "tOn", "tOn.IN", "tOn.PT", "tOn.Q", "tOn.ET", "tOn.lastIN", "tOn.startTick" };
        Assert.Equal(
            new[] { "d1", "d1.bIn", "d1.bOut" }.Concat(tonSlots.Select(s => "d1." + s)).Concat(new[] { "d2", "d2.bIn", "d2.bOut" }).Concat(tonSlots.Select(s => "d2." + s)),
            program.Slots.Select(s => s.FullName));
    }

    [Fact]
    public void Two_instances_of_a_block_with_a_timer_inside_keep_their_own_time()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    d1 : Delay;\n    d2 : Delay;\n    bOn : BOOL;\nEND_VAR", "d1(bIn := TRUE);\nd2(bIn := bOn);"),
            Block("Delay", "VAR_INPUT\n    bIn : BOOL;\nEND_VAR\nVAR_OUTPUT\n    bOut : BOOL;\nEND_VAR\nVAR\n    tOn : TON;\nEND_VAR", "tOn(IN := bIn, PT := T#1S);\nbOut := tOn.Q;"));
        PlcCompileResult compiled = PlcCheck.Compile(project, Io);
        Assert.Empty(compiled.Diagnostics);
        PlcProgram program = compiled.Program!;

        program.Scans(61);                            // d1: the rise and 60 ticks; d2 does not run
        program.Put("bOn", true);
        program.Scans(59);                            // 120 scans in all: d1 has 119 ticks, d2 the rise and 58 ticks
        Assert.False(program.Bool("d1.bOut"));
        Assert.False(program.Bool("d2.bOut"));
        program.Scans(1);                             // d1: 120 ticks = T#1S
        Assert.True(program.Bool("d1.bOut"));
        Assert.False(program.Bool("d2.bOut"));
        program.Scans(60);                            // d2: 119 ticks
        Assert.False(program.Bool("d2.bOut"));
        program.Scans(1);
        Assert.True(program.Bool("d2.bOut"));
    }

    [Fact]
    public void A_standard_block_two_blocks_deep_works()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    o : Outer;\nEND_VAR", "o(bIn := TRUE);"),
            Block("Inner", "VAR_INPUT\n    bIn : BOOL;\nEND_VAR\nVAR_OUTPUT\n    bOut : BOOL;\nEND_VAR\nVAR\n    c : CTU;\nEND_VAR", "c(CU := bIn, RESET := FALSE, PV := 1);\nbOut := c.Q;"),
            Block("Outer", "VAR_INPUT\n    bIn : BOOL;\nEND_VAR\nVAR\n    i : Inner;\nEND_VAR", "i(bIn := bIn);"));
        PlcCompileResult compiled = PlcCheck.Compile(project, Io);
        Assert.Empty(compiled.Diagnostics);
        PlcProgram program = compiled.Program!;
        program.Scans(1);
        Assert.Equal(1L, program.Number("o.i.c.CV"));
        Assert.True(program.Bool("o.i.bOut"));
    }

    [Fact]
    public void A_standard_block_that_is_called_in_a_branch_only_runs_when_it_is_called()
    {
        // A call that does not happen in a scan is a scan in which nothing of the block moves; its time is the time of the PLC, so it does not stand still.
        PlcProject project = Project(
            MainProgram("VAR\n    t : TON;\n    bGo : BOOL;\nEND_VAR", "IF bGo THEN\n    t(IN := TRUE, PT := T#1S);\nEND_IF"));
        PlcProgram program = PlcCheck.Compile(project, Io).Program!;
        program.Scans(500);
        Assert.False(program.Bool("t.Q"));            // never called
        program.Put("bGo", true);
        program.Scans(1);
        program.Scans(120);
        Assert.True(program.Bool("t.Q"));
    }
}
