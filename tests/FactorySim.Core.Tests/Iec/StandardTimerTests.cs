using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 79: <c>TON</c>, <c>TOF</c> and <c>TP</c> tick by tick. The time is the clock of the PLC (ticks of 1/120 s): <c>T#3S</c> is over after exactly 360 ticks, whatever the
/// time scale, and a simulation that does not run does not scan, so a timer does not move.
/// </summary>
public class StandardTimerTests
{
    private static PlcProgram Ton() => StandardBlockRig.Instance("TON", "t(IN := bA, PT := tPt);");

    private static PlcProgram Tof() => StandardBlockRig.Instance("TOF", "t(IN := bA, PT := tPt);");

    private static PlcProgram Tp() => StandardBlockRig.Instance("TP", "t(IN := bA, PT := tPt);");

    // ------------------------------------------------------------------ TON

    [Fact]
    public void A_TON_of_T_3S_is_over_after_exactly_360_ticks()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(1);                                    // the scan that sees IN rise: no time has passed yet
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Scans(359);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(2991L, p.Number("t.ET"));         // 359 ticks = 2991.67 ms: whole milliseconds, rounded down
        p.Scans(1);                                    // tick 360
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
    }

    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 16)]
    [InlineData(3, 25)]
    [InlineData(12, 100)]
    [InlineData(60, 500)]
    [InlineData(119, 991)]
    public void ET_counts_whole_milliseconds_of_the_ticks_that_have_passed(int ticks, long milliseconds)
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(1 + ticks);
        Assert.Equal(milliseconds, p.Number("t.ET"));
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void ET_stops_at_PT_and_Q_stays_true_while_IN_stays_true()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(361);
        p.Scans(1000);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
    }

    [Fact]
    public void A_pulse_of_IN_shorter_than_PT_gives_no_Q_and_the_next_pulse_starts_from_zero()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(200);
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", false);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Scans(500);
        p.Put("bA", true);
        p.Scans(360);                                  // 360 scans in all: the rise and 359 ticks
        Assert.False(p.Bool("t.Q"));
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void IN_gone_one_tick_before_the_end_starts_the_time_all_over()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(360);                                  // elapsed 359 ticks, one short
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", false);
        p.Scans(1);                                    // the scan in which Q would have gone true
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", true);
        p.Scans(360);
        Assert.False(p.Bool("t.Q"));
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void IN_gone_makes_Q_and_ET_zero_in_that_same_scan()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(500);
        Assert.True(p.Bool("t.Q"));
        p.Put("bA", false);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
    }

    [Fact]
    public void A_shorter_PT_that_is_set_while_the_timer_runs_applies_at_once()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(100);                                  // elapsed 99 ticks
        p.Put("tPt", 1000L);                           // T#1S = 120 ticks
        p.Scans(20);                                   // elapsed 119
        Assert.False(p.Bool("t.Q"));
        p.Scans(1);                                    // elapsed 120
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(1000L, p.Number("t.ET"));
    }

    [Fact]
    public void A_PT_that_is_already_passed_when_it_is_set_gives_Q_in_the_next_scan()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(100);                                  // elapsed 99 ticks = 825 ms
        p.Put("tPt", 500L);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(500L, p.Number("t.ET"));
    }

    [Fact]
    public void A_longer_PT_that_is_set_after_Q_took_Q_away_again()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(361);
        Assert.True(p.Bool("t.Q"));
        p.Put("tPt", 10000L);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(3008L, p.Number("t.ET"));         // elapsed 361 ticks
    }

    [Fact]
    public void A_PT_of_zero_gives_Q_in_the_scan_in_which_IN_becomes_true()
    {
        PlcProgram p = Ton();
        p.Put("tPt", 0L);
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
    }

    [Fact]
    public void An_IN_that_is_true_from_the_first_scan_starts_the_time_in_that_scan()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(360);
        Assert.False(p.Bool("t.Q"));
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void Two_timers_each_keep_their_own_time()
    {
        PlcProgram p = StandardBlockRig.Compile(
            "VAR\n  a : TON;\n  b : TON;\n  bIn : BOOL;\nEND_VAR",
            "a(IN := bIn, PT := T#1S);\nb(IN := bIn, PT := T#2S);");
        p.Put("bIn", true);
        p.Scans(121);
        Assert.True(p.Bool("a.Q"));
        Assert.False(p.Bool("b.Q"));
        p.Scans(120);
        Assert.True(p.Bool("b.Q"));
    }

    [Fact]
    public void The_time_of_a_timer_goes_back_to_zero_with_a_cold_start()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(361);
        Assert.True(p.Bool("t.Q"));
        p.ColdStart();
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Put("bA", true);
        p.Scans(360);
        Assert.False(p.Bool("t.Q"));
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
    }

    [Fact]
    public void A_scan_that_covers_four_ticks_counts_four_ticks()
    {
        // The clock is the clock of the PLC: with a task interval of 4 ticks a scan stands for 4 ticks, so T#3S is over after 90 scans.
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scan(null, 4);                               // the rise
        for (int i = 0; i < 89; i++)
        {
            p.Scan(null, 4);
        }

        Assert.False(p.Bool("t.Q"));
        Assert.Equal(2966L, p.Number("t.ET"));         // 356 ticks
        p.Scan(null, 4);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
    }

    [Fact]
    public void A_timer_does_not_look_at_the_clock_of_the_pc()
    {
        PlcProgram p = Ton();
        p.Put("bA", true);
        p.Scans(361);                                  // 3 s of PLC time in a few microseconds of real time
        Assert.True(p.Bool("t.Q"));
    }

    // ------------------------------------------------------------------ TOF

    [Fact]
    public void A_TOF_whose_IN_is_false_from_the_start_does_not_run()
    {
        PlcProgram p = Tof();
        p.Scans(1000);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
    }

    [Fact]
    public void A_TOF_is_on_with_IN_and_stays_on_for_PT_after_IN_is_gone()
    {
        PlcProgram p = Tof();
        p.Put("bA", true);
        p.Scans(5);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Put("bA", false);
        p.Scans(1);                                    // the scan that sees IN fall
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Scans(359);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(2991L, p.Number("t.ET"));
        p.Scans(1);                                    // tick 360
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
    }

    [Fact]
    public void A_TOF_keeps_ET_at_PT_until_IN_is_true_again()
    {
        PlcProgram p = Tof();
        p.Put("bA", true);
        p.Scans(1);
        p.Put("bA", false);
        p.Scans(500);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
    }

    [Fact]
    public void IN_true_again_during_the_delay_ends_it_and_the_next_fall_starts_a_new_one()
    {
        PlcProgram p = Tof();
        p.Put("bA", true);
        p.Scans(1);
        p.Put("bA", false);
        p.Scans(200);
        Assert.True(p.Bool("t.Q"));
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Put("bA", false);
        p.Scans(360);
        Assert.True(p.Bool("t.Q"));                    // 360 scans: the fall and 359 ticks
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void A_TOF_with_a_PT_of_zero_goes_off_in_the_scan_in_which_IN_is_gone()
    {
        PlcProgram p = Tof();
        p.Put("tPt", 0L);
        p.Put("bA", true);
        p.Scans(3);
        Assert.True(p.Bool("t.Q"));
        p.Put("bA", false);
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void A_TOF_counts_the_delay_in_ticks_whatever_the_scan_in_which_PT_was_changed()
    {
        PlcProgram p = Tof();
        p.Put("bA", true);
        p.Scans(1);
        p.Put("bA", false);
        p.Scans(60);                                   // elapsed 59 ticks
        p.Put("tPt", 500L);                            // T#500MS = 60 ticks
        p.Scans(1);                                    // elapsed 60
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(500L, p.Number("t.ET"));
    }

    // ------------------------------------------------------------------ TP

    [Fact]
    public void A_TP_gives_a_pulse_of_exactly_PT()
    {
        PlcProgram p = Tp();
        p.Scans(10);
        Assert.False(p.Bool("t.Q"));
        p.Put("bA", true);
        p.Scans(1);                                    // the rising edge starts the pulse in this scan
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));
        p.Scans(359);
        Assert.True(p.Bool("t.Q"));
        Assert.Equal(2991L, p.Number("t.ET"));
        p.Scans(1);                                    // tick 360: the pulse is over, IN is still true
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));
        p.Scans(100);
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(3000L, p.Number("t.ET"));         // ET stays at PT while IN stays true
        p.Put("bA", false);
        p.Scans(1);
        Assert.Equal(0L, p.Number("t.ET"));
    }

    [Fact]
    public void A_second_pulse_of_IN_during_the_pulse_does_not_extend_it()
    {
        PlcProgram p = Tp();
        p.Put("bA", true);
        p.Scans(10);
        p.Put("bA", false);
        p.Scans(5);
        p.Put("bA", true);                             // a new rising edge, in scan 16
        p.Scans(345);                                  // 360 scans in all since the first edge
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));                   // over after 360 ticks, not 360 after the second edge
        p.Scans(200);
        Assert.False(p.Bool("t.Q"));                   // and IN, true all the time, starts nothing new
    }

    [Fact]
    public void IN_going_false_during_the_pulse_does_not_shorten_it()
    {
        PlcProgram p = Tp();
        p.Put("bA", true);
        p.Scans(1);
        p.Put("bA", false);
        p.Scans(358);
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);                                    // tick 359
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);                                    // tick 360
        Assert.False(p.Bool("t.Q"));
        Assert.Equal(0L, p.Number("t.ET"));            // IN is false, so ET is 0 once the pulse is over
    }

    [Fact]
    public void A_new_rising_edge_after_the_pulse_starts_a_new_pulse()
    {
        PlcProgram p = Tp();
        p.Put("bA", true);
        p.Scans(361);
        p.Put("bA", false);
        p.Scans(10);
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Scans(359);
        Assert.True(p.Bool("t.Q"));
        p.Scans(1);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void A_TP_with_IN_true_from_the_first_scan_gives_one_pulse()
    {
        PlcProgram p = Tp();
        p.Put("bA", true);
        p.Scans(1);
        Assert.True(p.Bool("t.Q"));
        p.Scans(360);
        Assert.False(p.Bool("t.Q"));
    }

    [Fact]
    public void A_TP_with_a_PT_of_zero_gives_no_pulse()
    {
        PlcProgram p = Tp();
        p.Put("tPt", 0L);
        p.Put("bA", true);
        p.Scans(5);
        Assert.False(p.Bool("t.Q"));
    }
}
