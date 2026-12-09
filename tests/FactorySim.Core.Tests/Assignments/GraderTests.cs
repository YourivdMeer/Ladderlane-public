using FactorySim.Core.Assignments;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 83 (A3): the grader with made-up figures; each type of goal just passing and just failing.</summary>
public class GraderTests
{
    private static AssignmentGoal Removed(double min, params ItemClass[] kinds) =>
        new("removed", GoalKind.Removed, "t", "End remover", kinds, min);

    private static AssignmentGoal Wrong(double max, params ItemClass[] kinds) =>
        new("wrong", GoalKind.Wrong, "t", "End remover", kinds, max);

    private static AssignmentGoal Fallen(double max) => new("fallen", GoalKind.Fallen, "t", Limit: max);

    private static AssignmentGoal Throughput(double min) => new("speed", GoalKind.Throughput, "t", Limit: min);

    private static AssignmentGoal Never(params string[] tags) => new("lock", GoalKind.Never, "t", Tags: tags.Length == 0 ? new[] { "Forward", "Reverse" } : tags);

    private static NeverObservation Seen(long ticks, long violations = 0, double? first = null, params string[] on) =>
        new("lock", ticks, violations, first, on);

    /// <summary>A run with an end remover (low, high, other items) and a lane remover.</summary>
    private static RunOutcome Run(int low = 0, int high = 0, int other = 0, int fallen = 0, double runTime = 120.0,
        NeverObservation? never = null, string? fault = null, int laneLow = 0, int laneHigh = 0) =>
        new(
            new[] { new RemoverCounts("End remover", low, high, other), new RemoverCounts("Lane remover", laneLow, laneHigh, 0) },
            fallen,
            runTime,
            never is null ? new Dictionary<string, NeverObservation>() : new Dictionary<string, NeverObservation> { [never.GoalId] = never },
            fault);

    private static GoalResult Grade(AssignmentGoal goal, RunOutcome run, bool finished = true) => Grader.Grade(goal, run, finished);

    // removed

    [Fact]
    public void A_removed_goal_passes_with_exactly_the_minimum_and_fails_with_one_less()
    {
        GoalResult just = Grade(Removed(15, ItemClass.Low), Run(low: 15));
        GoalResult short1 = Grade(Removed(15, ItemClass.Low), Run(low: 14));

        Assert.Equal(GoalStatus.Passed, just.Status);
        Assert.Equal((15.0, 15.0), (just.Actual, just.Limit));
        Assert.Equal(GoalStatus.Failed, short1.Status);
        Assert.Equal((14.0, 15.0), (short1.Actual, short1.Limit));
        Assert.Equal("grade.removed.fail", short1.ReasonKey);
        Assert.Equal(new object?[] { "End remover", 14, "lage dozen", 15 }, short1.ReasonArgs);
    }

    [Fact]
    public void Without_kinds_a_removed_goal_counts_every_kind_of_item()
    {
        Assert.Equal(GoalStatus.Passed, Grade(Removed(10), Run(low: 4, high: 3, other: 3)).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Removed(10), Run(low: 4, high: 3, other: 2)).Status);
        Assert.Equal(10.0, Grade(Removed(10), Run(low: 4, high: 3, other: 3)).Actual);
    }

    [Fact]
    public void With_kinds_a_removed_goal_counts_only_those()
    {
        Assert.Equal(GoalStatus.Failed, Grade(Removed(10, ItemClass.Low), Run(low: 4, high: 30)).Status);
        Assert.Equal(GoalStatus.Passed, Grade(Removed(10, ItemClass.Low, ItemClass.High), Run(low: 4, high: 6, other: 50)).Status);
    }

    [Fact]
    public void A_goal_only_looks_at_its_own_remover()
    {
        Assert.Equal(GoalStatus.Failed, Grade(Removed(5, ItemClass.High), Run(high: 0, laneHigh: 40)).Status);

        var lane = new AssignmentGoal("lane", GoalKind.Removed, "t", "Lane remover", new[] { ItemClass.High }, 5.0);
        Assert.Equal(GoalStatus.Passed, Grade(lane, Run(laneHigh: 5)).Status);
    }

    [Fact]
    public void A_remover_the_run_did_not_report_has_received_nothing()
    {
        var goal = new AssignmentGoal("x", GoalKind.Wrong, "t", "Unknown remover", new[] { ItemClass.High });

        GoalResult result = Grade(goal, Run(high: 9));

        Assert.Equal(GoalStatus.Passed, result.Status);
        Assert.Equal(0.0, result.Actual);
    }

    // wrong

    [Fact]
    public void A_wrong_goal_passes_up_to_its_maximum_and_fails_one_over()
    {
        Assert.Equal(GoalStatus.Passed, Grade(Wrong(0, ItemClass.High), Run(high: 0, low: 20)).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Wrong(0, ItemClass.High), Run(high: 1)).Status);
        Assert.Equal(GoalStatus.Passed, Grade(Wrong(2, ItemClass.High), Run(high: 2)).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Wrong(2, ItemClass.High), Run(high: 3)).Status);
    }

    [Fact]
    public void A_wrong_goal_names_the_remover_the_count_and_the_kind_in_plain_language()
    {
        GoalResult result = Grade(Wrong(0, ItemClass.High), Run(high: 3));

        Assert.Equal("grade.wrong.fail", result.ReasonKey);
        Assert.Equal("Remover ‘End remover’ kreeg 3 hoge dozen; er mogen er hooguit 0 zijn.", result.Reason);
    }

    [Fact]
    public void Several_kinds_are_named_together()
    {
        GoalResult result = Grade(Wrong(0, ItemClass.High, ItemClass.Other), Run(other: 1));

        Assert.Contains("hoge dozen en overige items", result.Reason);
        Assert.Equal(GoalStatus.Failed, result.Status);
    }

    // fallen

    [Fact]
    public void A_fallen_goal_passes_up_to_its_maximum()
    {
        Assert.Equal(GoalStatus.Passed, Grade(Fallen(0), Run(fallen: 0)).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Fallen(0), Run(fallen: 1)).Status);
        Assert.Equal(GoalStatus.Passed, Grade(Fallen(2), Run(fallen: 2)).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Fallen(2), Run(fallen: 3)).Status);
        Assert.Equal((3.0, 2.0), (Grade(Fallen(2), Run(fallen: 3)).Actual, Grade(Fallen(2), Run(fallen: 3)).Limit));
    }

    // throughput

    [Fact]
    public void Throughput_is_all_removed_items_per_minute_over_the_whole_run()
    {
        RunOutcome run = Run(low: 20, high: 5, other: 5, runTime: 120.0);     // 30 items in 2 minutes

        Assert.Equal(15.0, run.PerMinute);
        Assert.Equal(GoalStatus.Passed, Grade(Throughput(15.0), run).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Throughput(15.1), run).Status);
        Assert.Equal(15.0, Grade(Throughput(15.1), run).Actual);
    }

    [Fact]
    public void A_run_without_time_has_no_throughput_and_fails()
    {
        RunOutcome run = Run(low: 5, runTime: 0.0);

        Assert.Equal(0.0, run.PerMinute);
        Assert.Equal(GoalStatus.Failed, Grade(Throughput(1.0), run).Status);
    }

    // never

    [Fact]
    public void A_never_goal_passes_when_no_tick_had_the_tags_on_together()
    {
        GoalResult result = Grade(Never(), Run(never: Seen(ticks: 14400)));

        Assert.Equal(GoalStatus.Passed, result.Status);
        Assert.Equal("grade.never.pass", result.ReasonKey);
        Assert.Equal(0.0, result.Actual);
    }

    [Fact]
    public void A_never_goal_fails_on_a_single_tick_and_says_when_and_which()
    {
        GoalResult result = Grade(Never(), Run(never: Seen(14400, 1, 37.5, "Forward", "Reverse")));

        Assert.Equal(GoalStatus.Failed, result.Status);
        Assert.Equal("grade.never.fail", result.ReasonKey);
        Assert.Equal(new object?[] { "Forward, Reverse", 37.5, 1L }, result.ReasonArgs);
        Assert.Equal("Forward, Reverse stonden tegelijk aan, voor het eerst na 37.5 s (in 1 ticks).", result.Reason);
        Assert.Equal(1.0, result.Actual);
    }

    [Fact]
    public void A_never_goal_without_anything_seen_cannot_be_confirmed_and_fails()
    {
        Assert.Equal("grade.never.unobserved", Grade(Never(), Run()).ReasonKey);
        Assert.Equal(GoalStatus.Failed, Grade(Never(), Run()).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Never(), Run(never: Seen(0))).Status);
    }

    // a PLC in FOUT

    [Fact]
    public void A_plc_in_fault_fails_every_goal_with_the_code_even_when_the_figures_would_pass()
    {
        RunOutcome run = Run(low: 99, runTime: 60.0, never: Seen(7200), fault: "R301");
        AssignmentGoal[] goals = { Removed(1), Wrong(0, ItemClass.High), Fallen(0), Throughput(1.0), Never() };

        IReadOnlyList<GoalResult> results = Grader.Grade(goals, run, finished: true);

        Assert.All(results, result =>
        {
            Assert.Equal(GoalStatus.Failed, result.Status);
            Assert.Equal("grade.fault", result.ReasonKey);
            Assert.Equal(new object?[] { "R301" }, result.ReasonArgs);
            Assert.Contains("R301", result.Reason);
        });
        Assert.Equal(5, results.Count);
    }

    [Fact]
    public void A_plc_in_fault_also_fails_a_goal_during_the_run()
    {
        Assert.Equal(GoalStatus.Failed, Grade(Removed(1), Run(low: 0, fault: "R301"), finished: false).Status);
    }

    // during a run

    [Fact]
    public void During_a_run_removed_is_pending_until_it_is_reached()
    {
        GoalResult busy = Grade(Removed(20, ItemClass.Low), Run(low: 12), finished: false);

        Assert.Equal(GoalStatus.Pending, busy.Status);
        Assert.Equal((12.0, 20.0), (busy.Actual, busy.Limit));
        Assert.Equal("grade.removed.busy", busy.ReasonKey);
        Assert.Equal(GoalStatus.Passed, Grade(Removed(20, ItemClass.Low), Run(low: 20), finished: false).Status);
    }

    [Fact]
    public void During_a_run_wrong_and_fallen_stay_pending_until_they_are_exceeded_and_never_recover()
    {
        Assert.Equal(GoalStatus.Pending, Grade(Wrong(0, ItemClass.High), Run(high: 0), finished: false).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Wrong(0, ItemClass.High), Run(high: 1), finished: false).Status);
        Assert.Equal(GoalStatus.Pending, Grade(Fallen(1), Run(fallen: 1), finished: false).Status);
        Assert.Equal(GoalStatus.Failed, Grade(Fallen(1), Run(fallen: 2), finished: false).Status);
    }

    [Fact]
    public void During_a_run_throughput_is_pending_because_it_can_still_move_either_way()
    {
        GoalResult result = Grade(Throughput(10.0), Run(low: 30, runTime: 60.0), finished: false);

        Assert.Equal(GoalStatus.Pending, result.Status);
        Assert.Equal(30.0, result.Actual);
    }

    [Fact]
    public void During_a_run_never_is_pending_until_a_tick_has_the_tags_on_together()
    {
        Assert.Equal(GoalStatus.Pending, Grade(Never(), Run(never: Seen(100)), finished: false).Status);
        Assert.Equal(GoalStatus.Pending, Grade(Never(), Run(), finished: false).Status);

        // Before the first tick nothing is seen yet; that is too early, not "cannot be checked".
        Assert.Equal("grade.never.busy", Grade(Never(), Run(), finished: false).ReasonKey);
        Assert.Equal("grade.never.busy", Grade(Never(), Run(never: Seen(0)), finished: false).ReasonKey);
        Assert.Equal(GoalStatus.Failed, Grade(Never(), Run(never: Seen(100, 2, 0.5, "Forward", "Reverse")), finished: false).Status);
    }

    [Fact]
    public void A_finished_run_has_no_pending_goal()
    {
        AssignmentGoal[] goals = { Removed(1), Wrong(0, ItemClass.High), Fallen(0), Throughput(1.0), Never() };

        IReadOnlyList<GoalResult> results = Grader.Grade(goals, Run(low: 5, never: Seen(50)), finished: true);

        Assert.DoesNotContain(results, result => result.Status == GoalStatus.Pending);
        Assert.All(results, result => Assert.Equal(result.Status == GoalStatus.Passed, result.Passed));
    }

    // the outcome from the production figures

    [Fact]
    public void The_outcome_is_made_from_the_production_figures_and_the_never_watch()
    {
        var stats = new ProductionStats();
        stats.AddRemover("End remover");
        stats.AddRemover("Lane remover");
        stats.Removed("End remover", 0.0, 10.0, ItemClass.Low);
        stats.Removed("End remover", 0.0, 12.0, ItemClass.Low);
        stats.Removed("Lane remover", 0.0, 14.0, ItemClass.High);
        stats.Removed("End remover", 0.0, 16.0, ItemClass.Other);
        stats.Fallen(17.0);
        stats.Tick(60.0, 60.0, Array.Empty<(string, bool)>());
        var watch = new NeverWatch(new[] { Never() });
        watch.Observe(1.0, tag => tag == "Forward");

        RunOutcome run = RunOutcome.From(stats, watch, "R301");

        Assert.Equal(new RemoverCounts("End remover", 2, 0, 1), run.Removers.Single(r => r.Name == "End remover"));
        Assert.Equal(new RemoverCounts("Lane remover", 0, 1, 0), run.Removers.Single(r => r.Name == "Lane remover"));
        Assert.Equal(1, run.Fallen);
        Assert.Equal(60.0, run.RunTime);
        Assert.Equal(4, run.Removed);
        Assert.Equal(4.0, run.PerMinute);
        Assert.Equal(1, run.Never["lock"].Ticks);
        Assert.Equal("R301", run.PlcFault);
    }

    [Fact]
    public void The_outcome_without_a_watch_has_no_never_observations()
    {
        RunOutcome run = RunOutcome.From(new ProductionStats());

        Assert.Empty(run.Never);
        Assert.Null(run.PlcFault);
    }

    // a whole assignment, several scenarios

    private static Assignment TwoGoals(IReadOnlyList<AssignmentScenario>? grading) =>
        new("T", "", new[] { Removed(10, ItemClass.Low), Wrong(0, ItemClass.High) }, new AssignmentScenario(1, 120.0), grading);

    [Fact]
    public void The_assignment_passes_only_when_every_goal_passes_in_every_scenario()
    {
        Assignment assignment = TwoGoals(new[] { new AssignmentScenario(7, 120.0), new AssignmentScenario(21, 120.0, true, "Veel hoge") });

        AssignmentGrade good = Grader.GradeAll(assignment, new[] { Run(low: 12), Run(low: 10) });
        AssignmentGrade oneFails = Grader.GradeAll(assignment, new[] { Run(low: 12), Run(low: 12, high: 1) });

        Assert.True(good.Passed);
        Assert.False(oneFails.Passed);
        Assert.True(oneFails.Scenarios[0].Passed);
        Assert.False(oneFails.Scenarios[1].Passed);
        Assert.False(oneFails.UsedPractice);
    }

    [Fact]
    public void A_failing_goal_is_reported_with_the_scenario_it_failed_in()
    {
        Assignment assignment = TwoGoals(new[] { new AssignmentScenario(7, 120.0), new AssignmentScenario(21, 120.0, true, "Veel hoge") });

        AssignmentGrade grade = Grader.GradeAll(assignment, new[] { Run(low: 12), Run(low: 12, high: 1) });

        IReadOnlyList<GoalSummary> summary = grade.PerGoal;
        Assert.Equal(new[] { "removed", "wrong" }, summary.Select(goal => goal.GoalId));
        Assert.True(summary[0].Passed);
        Assert.Equal("Geslaagd in alle 2 scenario’s.", summary[0].Reason);
        Assert.False(summary[1].Passed);
        Assert.StartsWith("Veel hoge: ", summary[1].Reason);
        Assert.Contains("1 hoge dozen", summary[1].Reason);
        Assert.Equal(1, summary[1].ScenarioIndex);
    }

    [Fact]
    public void A_scenario_without_a_name_is_called_by_its_number()
    {
        Assignment assignment = TwoGoals(new[] { new AssignmentScenario(7, 120.0), new AssignmentScenario(21, 120.0) });

        AssignmentGrade grade = Grader.GradeAll(assignment, new[] { Run(low: 2), Run(low: 12) });

        Assert.StartsWith("Scenario 1: ", grade.PerGoal[0].Reason);
        Assert.Equal("Scenario 1", grade.Scenarios[0].Name);
        Assert.Equal("Scenario 2", grade.Scenarios[1].Name);
    }

    [Fact]
    public void With_one_scenario_the_summary_is_the_reason_of_the_goal_itself()
    {
        Assignment assignment = TwoGoals(null);

        AssignmentGrade grade = Grader.GradeAll(assignment, new[] { Run(low: 12, high: 2) });

        Assert.True(grade.UsedPractice);
        Assert.Equal("Remover ‘End remover’ kreeg 2 hoge dozen; er mogen er hooguit 0 zijn.", grade.PerGoal[1].Reason);
        Assert.Contains("12 lage dozen", grade.PerGoal[0].Reason);
    }

    [Fact]
    public void The_number_of_outcomes_has_to_match_the_scenarios_to_grade()
    {
        Assignment assignment = TwoGoals(new[] { new AssignmentScenario(7, 120.0), new AssignmentScenario(21, 120.0) });

        Assert.Throws<ArgumentException>(() => Grader.GradeAll(assignment, new[] { Run() }));
    }
}
