namespace FactorySim.Core.Assignments;

/// <summary>
/// Watches the tags of the <see cref="GoalKind.Never"/> goals, tick by tick (plan 83). A goal is violated in a tick when more
/// than one of its tags is on: with two tags that is "never both", with more it is "at most one", the way an interlock works.
/// The watch keeps a small summary per goal (<see cref="NeverObservation"/>), not the course of the tags.
/// </summary>
/// <remarks>
/// The simulation owns a watch and calls <see cref="Observe"/> once for every physics tick that advanced the simulation (not for a
/// paused one), after the actuators of the PLC were latched, so it sees what the parts act on. It does no locking: it is used from
/// the thread of the simulation, and a snapshot from <see cref="Snapshot"/> may be read there at any time (for a live display)
/// or at the end of a run (for <see cref="RunOutcome.From"/>).
/// </remarks>
public sealed class NeverWatch
{
    private readonly List<Watched> _goals = new();
    private readonly string[] _tags;
    private readonly bool[] _on;

    /// <summary>Watches the never goals among <paramref name="goals"/>; the other goals are left alone.</summary>
    public NeverWatch(IEnumerable<AssignmentGoal> goals)
    {
        foreach (AssignmentGoal goal in goals.Where(goal => goal.Kind == GoalKind.Never))
        {
            _goals.Add(new Watched(goal.Id, goal.Tags.ToArray()));
        }

        _tags = _goals.SelectMany(goal => goal.Tags).Distinct(StringComparer.Ordinal).ToArray();
        _on = new bool[_tags.Length];
        foreach (Watched goal in _goals)
        {
            goal.Index = goal.Tags.Select(tag => Array.IndexOf(_tags, tag)).ToArray();
        }
    }

    /// <summary>A watch for the never goals of an assignment.</summary>
    public static NeverWatch For(Assignment assignment) => new(assignment.Goals);

    /// <summary>The number of goals watched.</summary>
    public int Count => _goals.Count;

    /// <summary>
    /// One tick that ended at simulation time <paramref name="time"/>. <paramref name="isOn"/> says whether a tag is on; it is asked
    /// once per tag, however many goals name it.
    /// </summary>
    public void Observe(double time, Func<string, bool> isOn)
    {
        if (_goals.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _tags.Length; i++)
        {
            _on[i] = isOn(_tags[i]);
        }

        foreach (Watched goal in _goals)
        {
            goal.Ticks++;
            int on = 0;
            foreach (int index in goal.Index)
            {
                if (_on[index])
                {
                    on++;
                }
            }

            if (on < 2)
            {
                continue;
            }

            goal.ViolationTicks++;
            if (goal.FirstViolationTime is null)
            {
                goal.FirstViolationTime = time;
                goal.TagsOnAtFirst = goal.Tags.Where((_, position) => _on[goal.Index[position]]).ToArray();
            }
        }
    }

    /// <summary>Forgets everything seen, for a new run.</summary>
    public void Reset()
    {
        foreach (Watched goal in _goals)
        {
            goal.Ticks = 0;
            goal.ViolationTicks = 0;
            goal.FirstViolationTime = null;
            goal.TagsOnAtFirst = Array.Empty<string>();
        }
    }

    /// <summary>What was seen so far, per goal id. A copy: it does not change when more ticks are observed.</summary>
    public IReadOnlyDictionary<string, NeverObservation> Snapshot() =>
        _goals.ToDictionary(
            goal => goal.Id,
            goal => new NeverObservation(goal.Id, goal.Ticks, goal.ViolationTicks, goal.FirstViolationTime, goal.TagsOnAtFirst),
            StringComparer.Ordinal);

    private sealed class Watched
    {
        public Watched(string id, string[] tags)
        {
            Id = id;
            Tags = tags;
        }

        public string Id { get; }

        public string[] Tags { get; }

        /// <summary>The place of each tag of the goal in the list of all tags of the watch.</summary>
        public int[] Index { get; set; } = Array.Empty<int>();

        public long Ticks { get; set; }

        public long ViolationTicks { get; set; }

        public double? FirstViolationTime { get; set; }

        public string[] TagsOnAtFirst { get; set; } = Array.Empty<string>();
    }
}
