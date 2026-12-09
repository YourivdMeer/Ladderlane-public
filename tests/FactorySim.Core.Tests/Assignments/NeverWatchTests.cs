using FactorySim.Core.Assignments;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 83 (A3): what is seen of the tags of a "never" goal, tick by tick.</summary>
public class NeverWatchTests
{
    private static AssignmentGoal Never(string id, params string[] tags) => new(id, GoalKind.Never, "t", Tags: tags);

    private static Func<string, bool> On(params string[] tags) => tag => tags.Contains(tag);

    [Fact]
    public void Two_tags_that_are_never_on_together_leave_no_violation()
    {
        var watch = new NeverWatch(new[] { Never("lock", "Forward", "Reverse") });

        watch.Observe(0.1, On("Forward"));
        watch.Observe(0.2, On("Reverse"));
        watch.Observe(0.3, On());

        NeverObservation seen = watch.Snapshot()["lock"];
        Assert.Equal(3, seen.Ticks);
        Assert.Equal(0, seen.ViolationTicks);
        Assert.Null(seen.FirstViolationTime);
        Assert.Empty(seen.TagsOnAtFirstViolation);
    }

    [Fact]
    public void One_tick_with_both_tags_on_is_a_violation_with_its_time_and_the_tags()
    {
        var watch = new NeverWatch(new[] { Never("lock", "Forward", "Reverse") });

        watch.Observe(0.1, On("Forward"));
        watch.Observe(0.2, On("Forward", "Reverse"));
        watch.Observe(0.3, On("Forward", "Reverse"));
        watch.Observe(0.4, On());

        NeverObservation seen = watch.Snapshot()["lock"];
        Assert.Equal(4, seen.Ticks);
        Assert.Equal(2, seen.ViolationTicks);
        Assert.Equal(0.2, seen.FirstViolationTime);
        Assert.Equal(new[] { "Forward", "Reverse" }, seen.TagsOnAtFirstViolation);
    }

    [Fact]
    public void With_three_tags_at_most_one_may_be_on_so_two_of_the_three_is_already_a_violation()
    {
        var watch = new NeverWatch(new[] { Never("lock", "A", "B", "C") });

        watch.Observe(0.1, On("A"));
        watch.Observe(0.2, On("B"));
        watch.Observe(0.3, On("A", "C"));       // two of three: not allowed
        watch.Observe(0.4, On("A", "B", "C"));

        NeverObservation seen = watch.Snapshot()["lock"];
        Assert.Equal(2, seen.ViolationTicks);
        Assert.Equal(0.3, seen.FirstViolationTime);
        Assert.Equal(new[] { "A", "C" }, seen.TagsOnAtFirstViolation);
    }

    [Fact]
    public void Tags_that_are_not_in_the_goal_do_not_count()
    {
        var watch = new NeverWatch(new[] { Never("lock", "Forward", "Reverse") });

        watch.Observe(0.1, On("Forward", "Lamp", "Pusher"));

        Assert.Equal(0, watch.Snapshot()["lock"].ViolationTicks);
    }

    [Fact]
    public void Every_never_goal_is_watched_on_its_own_and_other_goals_are_ignored()
    {
        var goals = new AssignmentGoal[]
        {
            Never("one", "A", "B"),
            new("fall", GoalKind.Fallen, "t"),
            Never("two", "C", "D"),
        };
        var watch = new NeverWatch(goals);

        watch.Observe(1.0, On("C", "D"));

        Assert.Equal(2, watch.Count);
        Assert.Equal(0, watch.Snapshot()["one"].ViolationTicks);
        Assert.Equal(1, watch.Snapshot()["two"].ViolationTicks);
        Assert.False(watch.Snapshot().ContainsKey("fall"));
    }

    [Fact]
    public void A_watch_made_for_an_assignment_takes_its_never_goals()
    {
        var watch = NeverWatch.For(AssignmentFixtures.FullAssignment());

        Assert.Equal(1, watch.Count);
        Assert.True(watch.Snapshot().ContainsKey("interlock"));
    }

    [Fact]
    public void Reset_forgets_what_was_seen()
    {
        var watch = new NeverWatch(new[] { Never("lock", "A", "B") });
        watch.Observe(0.1, On("A", "B"));

        watch.Reset();

        NeverObservation seen = watch.Snapshot()["lock"];
        Assert.Equal((0, 0), (seen.Ticks, seen.ViolationTicks));
        Assert.Null(seen.FirstViolationTime);
    }

    [Fact]
    public void A_snapshot_does_not_change_when_more_ticks_are_seen()
    {
        var watch = new NeverWatch(new[] { Never("lock", "A", "B") });
        watch.Observe(0.1, On("A"));
        var before = watch.Snapshot();

        watch.Observe(0.2, On("A", "B"));

        Assert.Equal(0, before["lock"].ViolationTicks);
        Assert.Equal(1, watch.Snapshot()["lock"].ViolationTicks);
    }

    [Fact]
    public void The_tags_are_asked_once_per_tick_per_tag_not_per_goal()
    {
        // Two goals share the tag "A": a tick asks for each tag of the assignment once, so the cost does not grow with the goals.
        var watch = new NeverWatch(new[] { Never("one", "A", "B"), Never("two", "A", "C") });
        int asked = 0;

        watch.Observe(0.1, tag =>
        {
            asked++;
            return false;
        });

        Assert.Equal(3, asked);
    }
}
