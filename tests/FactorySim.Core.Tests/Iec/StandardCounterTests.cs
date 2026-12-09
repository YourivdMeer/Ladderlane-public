using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 79: <c>CTU</c>, <c>CTD</c> and <c>CTUD</c> scan by scan. A counter counts rising edges, not the time an input is TRUE, and stays inside the range of <c>INT</c>.</summary>
public class StandardCounterTests
{
    private static PlcProgram Ctu() => StandardBlockRig.Instance("CTU", "t(CU := bA, RESET := bB, PV := nPv);");

    private static PlcProgram Ctd() => StandardBlockRig.Instance("CTD", "t(CD := bA, LOAD := bB, PV := nPv);");

    private static PlcProgram Ctud() => StandardBlockRig.Instance("CTUD", "t(CU := bA, CD := bB, RESET := bC, LOAD := bD, PV := nPv);");

    /// <summary>One pulse on an input: TRUE for one scan, then FALSE for one scan.</summary>
    private static void Pulse(PlcProgram p, string input)
    {
        p.Put(input, true);
        p.Scans(1);
        p.Put(input, false);
        p.Scans(1);
    }

    // ------------------------------------------------------------------ CTU

    [Fact]
    public void A_CTU_starts_at_zero_and_counts_every_rising_edge()
    {
        PlcProgram p = Ctu();
        p.Scans(3);
        Assert.Equal(0L, p.Number("t.CV"));
        Assert.False(p.Bool("t.Q"));
        Pulse(p, "bA");
        Assert.Equal(1L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(2L, p.Number("t.CV"));
        Assert.False(p.Bool("t.Q"));
        Pulse(p, "bA");
        Assert.Equal(3L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));                    // CV >= PV (3)
    }

    [Fact]
    public void A_CTU_input_that_stays_TRUE_counts_once()
    {
        PlcProgram p = Ctu();
        p.Put("bA", true);
        p.Scans(500);
        Assert.Equal(1L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CTU_counts_a_pulse_of_one_scan_and_nothing_between_the_edges()
    {
        PlcProgram p = Ctu();
        p.Put("bA", true);
        p.Scans(1);
        Assert.Equal(1L, p.Number("t.CV"));
        p.Scans(1);
        Assert.Equal(1L, p.Number("t.CV"));
        p.Put("bA", false);
        p.Scans(5);
        Assert.Equal(1L, p.Number("t.CV"));
    }

    [Fact]
    public void RESET_holds_a_CTU_at_zero_and_wins_over_a_count()
    {
        PlcProgram p = Ctu();
        Pulse(p, "bA");
        Pulse(p, "bA");
        Assert.Equal(2L, p.Number("t.CV"));
        p.Put("bB", true);
        p.Scans(1);
        Assert.Equal(0L, p.Number("t.CV"));
        Pulse(p, "bA");                                // an edge while RESET is TRUE is not counted
        Assert.Equal(0L, p.Number("t.CV"));
        Assert.False(p.Bool("t.Q"));
        p.Put("bB", false);
        Pulse(p, "bA");
        Assert.Equal(1L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CU_that_is_TRUE_when_RESET_ends_is_no_edge()
    {
        PlcProgram p = Ctu();
        p.Put("bB", true);
        p.Put("bA", true);
        p.Scans(3);
        p.Put("bB", false);
        p.Scans(3);
        Assert.Equal(0L, p.Number("t.CV"));
    }

    [Fact]
    public void Q_of_a_CTU_follows_a_change_of_PV()
    {
        PlcProgram p = Ctu();
        Pulse(p, "bA");
        Pulse(p, "bA");
        Assert.False(p.Bool("t.Q"));
        p.Put("nPv", 2L);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Put("nPv", 10L);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void A_CTU_with_a_PV_of_zero_or_less_has_Q_from_the_first_scan()
    {
        PlcProgram p = Ctu();
        p.Put("nPv", 0L);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void A_CTU_stops_at_the_largest_INT_and_does_not_wrap()
    {
        PlcProgram p = Ctu();
        p.Put("t.CV", 32766L);
        p.Scans(1);
        Assert.Equal(32766L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(32767L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(32767L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(32767L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void A_CTU_does_not_stop_a_scan_or_leave_a_message_when_it_is_full()
    {
        PlcProgram p = Ctu();
        p.Put("t.CV", 32767L);
        p.Put("bA", true);
        ScanResult result = p.Scan();
        Assert.True(result.Completed);
        Assert.Null(p.Fault);
    }

    [Fact]
    public void Two_counters_each_have_their_own_value()
    {
        PlcProgram p = StandardBlockRig.Compile(
            "VAR\n  a : CTU;\n  b : CTU;\n  bFirst : BOOL;\n  bSecond : BOOL;\nEND_VAR",
            "a(CU := bFirst, RESET := FALSE, PV := 5);\nb(CU := bSecond, RESET := FALSE, PV := 5);");
        for (int i = 0; i < 3; i++)
        {
            Pulse(p, "bFirst");
        }

        Pulse(p, "bSecond");
        Assert.Equal(3L, p.Number("a.CV"));
        Assert.Equal(1L, p.Number("b.CV"));
    }

    [Fact]
    public void A_CTU_goes_back_to_zero_with_a_cold_start()
    {
        PlcProgram p = Ctu();
        Pulse(p, "bA");
        Pulse(p, "bA");
        p.ColdStart();
        Assert.Equal(0L, p.Number("t.CV"));
        p.Put("bA", true);                             // an input that is TRUE again after the start is an edge again
        p.Scans(1);
        Assert.Equal(1L, p.Number("t.CV"));
    }

    // ------------------------------------------------------------------ CTD

    [Fact]
    public void A_CTD_loads_PV_and_counts_down_on_every_rising_edge()
    {
        PlcProgram p = Ctd();
        p.Put("bB", true);
        p.Scans(1);
        Assert.Equal(3L, p.Number("t.CV"));
        Assert.False(p.Bool("t.Q"));
        p.Put("bB", false);
        Pulse(p, "bA");
        Assert.Equal(2L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(1L, p.Number("t.CV"));
        Assert.False(p.Bool("t.Q"));
        Pulse(p, "bA");
        Assert.Equal(0L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));                    // CV <= 0
        Pulse(p, "bA");
        Assert.Equal(-1L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void A_CTD_that_is_not_loaded_yet_starts_at_zero_with_Q_TRUE()
    {
        PlcProgram p = Ctd();
        p.Scans(2);
        Assert.Equal(0L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void LOAD_holds_a_CTD_at_PV_and_wins_over_a_count()
    {
        PlcProgram p = Ctd();
        p.Put("bB", true);
        p.Put("bA", true);
        p.Scans(1);
        Assert.Equal(3L, p.Number("t.CV"));
        p.Put("bA", false);
        Pulse(p, "bA");
        Assert.Equal(3L, p.Number("t.CV"));
        p.Put("nPv", 7L);
        p.Scans(1);
        Assert.Equal(7L, p.Number("t.CV"));            // the load is done again in every scan in which LOAD is TRUE
    }

    [Fact]
    public void A_CD_that_is_TRUE_when_LOAD_ends_is_no_edge()
    {
        PlcProgram p = Ctd();
        p.Put("bB", true);
        p.Put("bA", true);
        p.Scans(3);
        p.Put("bB", false);
        p.Scans(3);
        Assert.Equal(3L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CTD_input_that_stays_TRUE_counts_once()
    {
        PlcProgram p = Ctd();
        p.Put("bB", true);
        p.Scans(1);
        p.Put("bB", false);
        p.Put("bA", true);
        p.Scans(300);
        Assert.Equal(2L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CTD_stops_at_the_smallest_INT_and_does_not_wrap()
    {
        PlcProgram p = Ctd();
        p.Put("t.CV", -32767L);
        p.Scans(1);
        Pulse(p, "bA");
        Assert.Equal(-32768L, p.Number("t.CV"));
        Pulse(p, "bA");
        Assert.Equal(-32768L, p.Number("t.CV"));
        Assert.True(p.Bool("t.Q"));
    }

    // ------------------------------------------------------------------ CTUD

    [Fact]
    public void A_CTUD_counts_up_and_down_and_has_two_outputs()
    {
        PlcProgram p = Ctud();
        Pulse(p, "bA");
        Pulse(p, "bA");
        Pulse(p, "bA");
        Assert.Equal(3L, p.Number("t.CV"));
        Assert.True(p.Bool("t.QU"));
        Assert.False(p.Bool("t.QD"));
        Pulse(p, "bB");
        Assert.Equal(2L, p.Number("t.CV"));
        Assert.False(p.Bool("t.QU"));
        Pulse(p, "bB");
        Pulse(p, "bB");
        Assert.Equal(0L, p.Number("t.CV"));
        Assert.True(p.Bool("t.QD"));
        Pulse(p, "bB");
        Assert.Equal(-1L, p.Number("t.CV"));           // it does not stop at 0
        Assert.True(p.Bool("t.QD"));
    }

    [Fact]
    public void A_CTUD_has_QD_from_the_start()
    {
        PlcProgram p = Ctud();
        p.Scans(1);
        Assert.True(p.Bool("t.QD"));
        Assert.False(p.Bool("t.QU"));
    }

    [Fact]
    public void An_up_edge_and_a_down_edge_in_the_same_scan_cancel()
    {
        PlcProgram p = Ctud();
        Pulse(p, "bA");
        Assert.Equal(1L, p.Number("t.CV"));
        p.Put("bA", true);
        p.Put("bB", true);
        p.Scans(1);
        Assert.Equal(1L, p.Number("t.CV"));
        p.Put("bA", false);
        p.Put("bB", false);
        p.Scans(1);
        Assert.Equal(1L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CTUD_with_RESET_and_LOAD_gives_RESET_the_last_word()
    {
        PlcProgram p = Ctud();
        p.Put("bD", true);
        p.Scans(1);
        Assert.Equal(3L, p.Number("t.CV"));
        p.Put("bC", true);
        p.Scans(1);
        Assert.Equal(0L, p.Number("t.CV"));            // both TRUE: reset wins
        p.Put("bC", false);
        p.Scans(1);
        Assert.Equal(3L, p.Number("t.CV"));            // only LOAD: loaded again
    }

    [Fact]
    public void RESET_and_LOAD_of_a_CTUD_win_over_a_count()
    {
        PlcProgram p = Ctud();
        p.Put("bC", true);
        Pulse(p, "bA");
        Pulse(p, "bB");
        Assert.Equal(0L, p.Number("t.CV"));
        p.Put("bC", false);
        p.Put("bD", true);
        Pulse(p, "bA");
        Assert.Equal(3L, p.Number("t.CV"));
    }

    [Fact]
    public void A_CTUD_stops_at_both_ends_of_INT()
    {
        PlcProgram p = Ctud();
        p.Put("t.CV", 32767L);
        p.Scans(1);
        Pulse(p, "bA");
        Assert.Equal(32767L, p.Number("t.CV"));
        p.Put("t.CV", -32768L);
        p.Scans(1);
        Pulse(p, "bB");
        Assert.Equal(-32768L, p.Number("t.CV"));
    }

    [Fact]
    public void An_edge_that_was_TRUE_during_RESET_is_no_count_afterwards()
    {
        PlcProgram p = Ctud();
        p.Put("bC", true);
        p.Put("bA", true);
        p.Put("bB", true);
        p.Scans(3);
        p.Put("bC", false);
        p.Scans(3);
        Assert.Equal(0L, p.Number("t.CV"));
    }
}
