using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 79: <c>R_TRIG</c>, <c>F_TRIG</c>, <c>SR</c> and <c>RS</c> scan by scan.</summary>
public class StandardTriggerAndLatchTests
{
    private static PlcProgram RTrig() => StandardBlockRig.Instance("R_TRIG", "t(CLK := bA);");

    private static PlcProgram FTrig() => StandardBlockRig.Instance("F_TRIG", "t(CLK := bA);");

    private static PlcProgram Sr() => StandardBlockRig.Instance("SR", "t(S1 := bA, R := bB);");

    private static PlcProgram Rs() => StandardBlockRig.Instance("RS", "t(S := bA, R1 := bB);");

    // ------------------------------------------------------------------ R_TRIG

    [Fact]
    public void R_TRIG_is_TRUE_for_one_scan_at_a_rising_edge()
    {
        PlcProgram p = RTrig();
        p.Scans(3);
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
        p.Scans(50);
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", false);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));                   // a falling edge is nothing to it
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void R_TRIG_with_CLK_TRUE_in_the_first_scan_gives_an_edge()
    {
        PlcProgram p = RTrig();
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void R_TRIG_gives_an_edge_again_after_a_cold_start_with_CLK_TRUE()
    {
        PlcProgram p = RTrig();
        p.Put("bA", true);
        p.Scans(5);
        p.ColdStart();
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void Two_R_TRIGs_on_the_same_signal_each_see_the_edge()
    {
        PlcProgram p = StandardBlockRig.Compile(
            "VAR\n  a : R_TRIG;\n  b : R_TRIG;\n  bIn : BOOL;\nEND_VAR",
            "a(CLK := bIn);\nb(CLK := bIn);");
        p.Put("bIn", true);
        p.Scans(1);
        Assert.True(p.Bool("a.Q"));
        Assert.True(p.Bool("b.Q"));
    }

    // ------------------------------------------------------------------ F_TRIG

    [Fact]
    public void F_TRIG_is_TRUE_for_one_scan_at_a_falling_edge()
    {
        PlcProgram p = FTrig();
        p.Scans(3);
        Assert.False(p.Bool("t.Q"));                   // CLK FALSE from the start is no edge
        p.Put("bA", true);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));                   // a rising edge is nothing to it
        p.Scans(5);
        p.Put("bA", false);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void F_TRIG_does_not_see_an_edge_in_the_first_scan()
    {
        PlcProgram p = FTrig();
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    // ------------------------------------------------------------------ SR and RS

    [Fact]
    public void SR_sets_keeps_and_resets()
    {
        PlcProgram p = Sr();
        p.Scans(2);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
        p.Put("bA", false);
        p.Scans(10);
        Assert.True(p.Bool("t.Q1"));                   // it keeps its value
        p.Put("bB", true);
        p.Scans(1);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bB", false);
        p.Scans(10);
        Assert.False(p.Bool("t.Q1"));
    }

    [Fact]
    public void SR_with_both_inputs_TRUE_is_set()
    {
        PlcProgram p = Sr();
        p.Put("bA", true);
        p.Put("bB", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
        p.Put("bA", false);                            // reset only: off
        p.Scans(1);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bA", true);                             // both again: on again
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
    }

    [Fact]
    public void RS_sets_keeps_and_resets()
    {
        PlcProgram p = Rs();
        p.Scans(2);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
        p.Put("bA", false);
        p.Scans(10);
        Assert.True(p.Bool("t.Q1"));
        p.Put("bB", true);
        p.Scans(1);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bB", false);
        p.Scans(10);
        Assert.False(p.Bool("t.Q1"));
    }

    [Fact]
    public void RS_with_both_inputs_TRUE_is_reset()
    {
        PlcProgram p = Rs();
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
        p.Put("bB", true);                             // set is still TRUE: reset wins
        p.Scans(1);
        Assert.False(p.Bool("t.Q1"));
        p.Put("bB", false);                            // set only: on again
        p.Scans(1);
        Assert.True(p.Bool("t.Q1"));
    }

    [Fact]
    public void A_latch_goes_back_to_FALSE_with_a_cold_start()
    {
        PlcProgram sr = Sr();
        sr.Put("bA", true);
        sr.Scans(1);
        Assert.True(sr.Bool("t.Q1"));
        sr.ColdStart();
        Assert.False(sr.Bool("t.Q1"));
        PlcProgram rs = Rs();
        rs.Put("bA", true);
        rs.Scans(1);
        rs.ColdStart();
        Assert.False(rs.Bool("t.Q1"));
    }

    [Fact]
    public void A_latch_Q1_can_be_used_as_a_condition_in_the_same_scan()
    {
        PlcProgram p = StandardBlockRig.Compile(
            "VAR\n  l : SR;\n  bSet : BOOL;\n  bReset : BOOL;\n  bLamp : BOOL;\nEND_VAR",
            "l(S1 := bSet, R := bReset);\nbLamp := l.Q1;");
        p.Put("bSet", true);
        p.Scans(1);
        Assert.True(p.Bool("bLamp"));
        p.Put("bSet", false);
        p.Put("bReset", true);
        p.Scans(1);
        Assert.False(p.Bool("bLamp"));
    }
}
