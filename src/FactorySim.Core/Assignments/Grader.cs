namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 83: grades a run against the goals of an assignment. Pure: it takes the figures (<see cref="RunOutcome"/>) and gives a
/// <see cref="GoalResult"/> per goal, so it can be called at the end of a run and, with <c>finished: false</c>, in the middle of one.
/// </summary>
/// <remarks>
/// Counts only grow, so some goals are decided before the end: <c>removed</c> passes as soon as it is reached, <c>wrong</c>, <c>fallen</c>
/// and <c>never</c> fail as soon as they are broken. Everything else is <see cref="GoalStatus.Pending"/> until the run is finished
/// (<c>throughput</c> can still move either way). A PLC in FOUT fails every goal, at any moment.
/// </remarks>
public static class Grader
{
    /// <summary>Grades every goal, in the order given.</summary>
    public static IReadOnlyList<GoalResult> Grade(IEnumerable<AssignmentGoal> goals, RunOutcome run, bool finished) =>
        goals.Select(goal => Grade(goal, run, finished)).ToArray();

    /// <summary>Grades one goal.</summary>
    public static GoalResult Grade(AssignmentGoal goal, RunOutcome run, bool finished)
    {
        (double actual, double limit) = Figures(goal, run);
        if (run.PlcFault is { } fault)
        {
            return new GoalResult(goal.Id, GoalStatus.Failed, actual, limit, AssignmentTexts.Fault, new object?[] { fault });
        }

        return goal.Kind switch
        {
            GoalKind.Removed => Count(goal, run, finished, actual, limit, atLeast: true),
            GoalKind.Wrong => Count(goal, run, finished, actual, limit, atLeast: false),
            GoalKind.Fallen => Fallen(goal, finished, actual, limit),
            GoalKind.Throughput => Throughput(goal, finished, actual, limit),
            _ => Never(goal, run, finished),
        };
    }

    /// <summary>
    /// Grades a run of each scenario of the assignment (<see cref="Assignment.ScenariosToGrade"/>), after the runs, and gives the result.
    /// </summary>
    /// <param name="outcomes">One outcome per scenario to grade, in the same order.</param>
    public static AssignmentGrade GradeAll(Assignment assignment, IReadOnlyList<RunOutcome> outcomes)
    {
        IReadOnlyList<AssignmentScenario> scenarios = assignment.ScenariosToGrade;
        if (outcomes.Count != scenarios.Count)
        {
            throw new ArgumentException($"The assignment has {scenarios.Count} scenarios to grade, but {outcomes.Count} outcomes were given.", nameof(outcomes));
        }

        var grades = new List<ScenarioGrade>();
        for (int i = 0; i < scenarios.Count; i++)
        {
            grades.Add(new ScenarioGrade(i, scenarios[i], Grade(assignment.Goals, outcomes[i], finished: true)));
        }

        return new AssignmentGrade(assignment.Goals, grades, UsedPractice: !assignment.HasGrading);
    }

    /// <summary>The number the run has now and the number the goal asks, for a display and for the reason.</summary>
    private static (double Actual, double Limit) Figures(AssignmentGoal goal, RunOutcome run) => goal.Kind switch
    {
        GoalKind.Removed or GoalKind.Wrong => (run.Remover(goal.Remover).Of(goal.Kinds), goal.Limit),
        GoalKind.Fallen => (run.Fallen, goal.Limit),
        GoalKind.Throughput => (run.PerMinute, goal.Limit),
        _ => (run.Never.TryGetValue(goal.Id, out NeverObservation? seen) ? seen.ViolationTicks : 0, 0.0),
    };

    private static GoalResult Count(AssignmentGoal goal, RunOutcome run, bool finished, double actual, double limit, bool atLeast)
    {
        string kinds = KindsText(goal.Kinds);
        object?[] args = { goal.Remover, (int)actual, kinds, (int)limit };
        string prefix = atLeast ? "grade.removed." : "grade.wrong.";
        bool reached = atLeast ? actual >= limit : actual > limit;

        // removed passes for good once reached; wrong fails for good once exceeded. Until then it depends on the end of the run.
        GoalStatus status = reached
            ? (atLeast ? GoalStatus.Passed : GoalStatus.Failed)
            : (finished ? (atLeast ? GoalStatus.Failed : GoalStatus.Passed) : GoalStatus.Pending);
        return new GoalResult(goal.Id, status, actual, limit, prefix + Suffix(status), args);
    }

    private static GoalResult Fallen(AssignmentGoal goal, bool finished, double actual, double limit)
    {
        GoalStatus status = actual > limit ? GoalStatus.Failed : (finished ? GoalStatus.Passed : GoalStatus.Pending);
        return new GoalResult(goal.Id, status, actual, limit, "grade.fallen." + Suffix(status), new object?[] { (int)actual, (int)limit });
    }

    private static GoalResult Throughput(AssignmentGoal goal, bool finished, double actual, double limit)
    {
        GoalStatus status = finished ? (actual >= limit ? GoalStatus.Passed : GoalStatus.Failed) : GoalStatus.Pending;
        return new GoalResult(goal.Id, status, actual, limit, "grade.throughput." + Suffix(status), new object?[] { actual, limit });
    }

    private static GoalResult Never(AssignmentGoal goal, RunOutcome run, bool finished)
    {
        string tags = string.Join(", ", goal.Tags);
        if (!run.Never.TryGetValue(goal.Id, out NeverObservation? seen) || seen.Ticks == 0)
        {
            // Nothing was watched. At the end that cannot be confirmed, so the goal is not met; during a run it is simply too early
            // (the first refresh of a display is before the first tick), so it reads like any other goal that is not broken yet.
            return finished
                ? new GoalResult(goal.Id, GoalStatus.Failed, 0.0, 0.0, AssignmentTexts.NeverUnobserved, new object?[] { tags })
                : new GoalResult(goal.Id, GoalStatus.Pending, 0.0, 0.0, AssignmentTexts.NeverBusy, new object?[] { tags });
        }

        if (seen.ViolationTicks > 0)
        {
            return new GoalResult(goal.Id, GoalStatus.Failed, seen.ViolationTicks, 0.0, AssignmentTexts.NeverFail,
                new object?[] { string.Join(", ", seen.TagsOnAtFirstViolation), seen.FirstViolationTime ?? 0.0, seen.ViolationTicks });
        }

        GoalStatus status = finished ? GoalStatus.Passed : GoalStatus.Pending;
        return new GoalResult(goal.Id, status, 0.0, 0.0, "grade.never." + Suffix(status), new object?[] { tags });
    }

    private static string Suffix(GoalStatus status) => status switch
    {
        GoalStatus.Passed => "pass",
        GoalStatus.Failed => "fail",
        _ => "busy",
    };

    /// <summary>"lage dozen", "hoge dozen en overige items", or "items" for every kind.</summary>
    private static string KindsText(IReadOnlyList<ItemClass> kinds)
    {
        if (kinds.Count == 0)
        {
            return AssignmentTexts.Format(AssignmentTexts.KindAll, Array.Empty<object?>());
        }

        string separator = AssignmentTexts.Format(AssignmentTexts.KindSeparator, Array.Empty<object?>());
        return string.Join(separator, kinds.Select(kind => AssignmentTexts.Format(kind switch
        {
            ItemClass.Low => AssignmentTexts.KindLow,
            ItemClass.High => AssignmentTexts.KindHigh,
            _ => AssignmentTexts.KindOther,
        }, Array.Empty<object?>())));
    }
}
