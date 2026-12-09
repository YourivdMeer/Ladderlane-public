using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 78: bit access (<c>w.3</c>) on BYTE, WORD, DWORD and the whole numbers, read and write, bound and run from ST text. A bit is not a
/// variable of its own: reading it picks a bit out of the value, writing it changes that bit and leaves the rest.
/// </summary>
public class BitAccessTests
{
    private static BindResult Bind(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value, externals);
    }

    private static PlcProgram Compile(string source, params ExternalSymbol[] externals)
    {
        BindResult result = Bind(source, externals);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result);
    }

    private static IReadOnlyList<string> Codes(string source, params ExternalSymbol[] externals) =>
        Bind(source, externals).Diagnostics.Select(d => d.Code).ToList();

    private static string Program(string declaration, string body) => "PROGRAM P\nVAR\n" + declaration + "\nEND_VAR\n" + body + "\nEND_PROGRAM\n";

    private static PlcProgram Scans(PlcProgram program, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ScanResult scan = program.Scan();
            Assert.True(scan.Completed, scan.Error?.Text);
        }

        return program;
    }

    [Fact]
    public void A_bit_of_a_word_reads_and_writes()
    {
        PlcProgram program = Scans(Compile(Program("w : WORD := 16#0005; b0 : BOOL; b1 : BOOL; d : DWORD; y : BYTE;", "b0 := w.0;\nb1 := w.1;\nw.1 := TRUE;\nw.0 := FALSE;\nd.31 := TRUE;\ny.7 := TRUE;")), 1);
        Assert.Equal(true, program.Get("b0"));
        Assert.Equal(false, program.Get("b1"));
        Assert.Equal(6L, program.Get("w"));
        Assert.Equal(0x80000000L, program.Get("d"));
        Assert.Equal(128L, program.Get("y"));
    }

    [Fact]
    public void Clearing_a_bit_leaves_the_other_bits_alone()
    {
        PlcProgram program = Scans(Compile(Program("w : WORD := 16#FFFF; y : BYTE := 16#FF; u : UINT := 65535;", "w.4 := FALSE;\ny.0 := FALSE;\nu.15 := FALSE;")), 1);
        Assert.Equal(0xFFEFL, program.Get("w"));
        Assert.Equal(0xFEL, program.Get("y"));
        Assert.Equal(0x7FFFL, program.Get("u"));
    }

    [Fact]
    public void A_bit_of_a_signed_number_keeps_its_sign_and_a_bit_of_an_element_works()
    {
        PlcProgram program = Scans(Compile(Program("n : INT; a : ARRAY [0..1] OF WORD; i : INT; t : BOOL;", "n.15 := TRUE;\ni := 1;\na[i].3 := TRUE;\nt := a[1].3 AND NOT a[0].3;")), 1);
        Assert.Equal(-32768L, program.Get("n"));
        Assert.Equal(8L, program.Get("a[1]"));
        Assert.Equal(true, program.Get("t"));
    }

    [Fact]
    public void The_bits_of_a_negative_number_are_its_twos_complement()
    {
        PlcProgram program = Scans(Compile(Program("n : INT := -1; s : SINT := -128; b0 : BOOL; b7 : BOOL; b14 : BOOL; d : DINT := -2; b31 : BOOL; b1 : BOOL;", "b0 := n.0;\nb7 := s.7;\nb14 := s.6;\nb31 := d.31;\nb1 := d.0;")), 1);
        Assert.Equal(true, program.Get("b0"));
        Assert.Equal(true, program.Get("b7"));
        Assert.Equal(false, program.Get("b14"));
        Assert.Equal(true, program.Get("b31"));
        Assert.Equal(false, program.Get("b1"));
    }

    [Fact]
    public void A_bit_can_be_used_where_a_BOOL_goes_and_in_a_condition()
    {
        PlcProgram program = Scans(Compile(Program("w : WORD := 2; r : INT;", "IF w.1 AND NOT w.0 THEN r := 1; END_IF;\nw.0 := w.1;")), 1);
        Assert.Equal(1L, program.Get("r"));
        Assert.Equal(3L, program.Get("w"));
    }

    [Fact]
    public void Bit_access_is_checked_on_type_and_number_and_does_not_hide_a_field()
    {
        Assert.Contains(IecCodes.BitOutOfRange, Codes(Program("y : BYTE;", "y.8 := TRUE;")));
        Assert.Contains(IecCodes.BitOutOfRange, Codes(Program("n : INT; b : BOOL;", "b := n.16;")));
        Assert.Contains(IecCodes.BitOutOfRange, Codes(Program("d : DWORD; b : BOOL;", "b := d.32;")));
        Assert.DoesNotContain(IecCodes.BitOutOfRange, Codes(Program("d : DWORD; b : BOOL;", "b := d.31;")));
        Assert.Contains(IecCodes.BitAccessType, Codes(Program("b : BOOL; c : BOOL;", "c := b.0;")));
        Assert.Contains(IecCodes.BitAccessType, Codes(Program("r : REAL; c : BOOL;", "c := r.1;")));
        Assert.Contains(IecCodes.BitAccessType, Codes(Program("t : TIME; c : BOOL;", "c := t.1;")));
        Assert.Contains(IecCodes.ConstantWritten, Codes("PROGRAM P\nVAR CONSTANT\nw : WORD := 1;\nEND_VAR\nw.0 := TRUE;\nEND_PROGRAM\n"));
        IecDiagnostic range = Assert.Single(Bind(Program("y : BYTE;", "y.9 := TRUE;")).Diagnostics, d => d.Code == IecCodes.BitOutOfRange);
        Assert.Equal(9L, Convert.ToInt64(range.Args[0]));
    }

    [Fact]
    public void A_bit_of_a_field_of_a_structure_works_and_a_field_is_not_taken_for_a_bit()
    {
        PlcProgram program = Scans(Compile("TYPE S : STRUCT w : WORD; n : INT; END_STRUCT END_TYPE\n" + Program("s : S; b : BOOL;", "s.w.2 := TRUE;\nb := s.w.2;\ns.n := 7;")), 1);
        Assert.Equal(4L, program.Get("s.w"));
        Assert.Equal(true, program.Get("b"));
        Assert.Equal(7L, program.Get("s.n"));
    }

    [Fact]
    public void A_bit_of_an_output_of_a_block_instance_can_be_read_but_not_written_from_outside()
    {
        string block = "FUNCTION_BLOCK B\nVAR_OUTPUT q : WORD; END_VAR\nq := 5;\nEND_FUNCTION_BLOCK\n";
        PlcProgram program = Scans(Compile(block + Program("b : B; t : BOOL;", "b();\nt := b.q.2;")), 1);
        Assert.Equal(true, program.Get("t"));
        Assert.Contains(IecCodes.BlockOutputWritten, Codes(block + Program("b : B;", "b();\nb.q.0 := TRUE;")));
    }

    [Fact]
    public void A_bit_of_an_input_of_the_scene_cannot_be_written()
    {
        var io = new ExternalSymbol[] { new("IO", "nIn", IecType.Int, false, null, true), new("IO", "nOut", IecType.Int) };
        Assert.Contains(IecCodes.InputWritten, Codes(Program("b : BOOL;", "IO.nIn.0 := TRUE;"), io));
        PlcProgram program = Compile(Program("b : BOOL;", "IO.nOut.2 := IO.nIn.0;"), io);
        program.Set("IO.nIn", 1L);
        Scans(program, 1);
        Assert.Equal(4L, program.Get("IO.nOut"));
    }
}

