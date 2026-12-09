using System.Globalization;

namespace FactorySim.Core.Assignments;

/// <summary>The command line of a grading run is wrong; <see cref="Text"/> says what is missing, in the language of the app.</summary>
public sealed class GradeArgumentException : Exception
{
    public GradeArgumentException(string key, params object?[] args)
        : base(key + " " + string.Join(", ", args))
    {
        Key = key;
        Args = args;
    }

    public string Key { get; }

    public object?[] Args { get; }

    public string Text => AssignmentTexts.Format(Key, Args);
}

/// <summary>
/// Plan 84: the user arguments (after <c>--</c>) of a grading run:
/// <c>--grade[=&lt;assignment.fsassignment.json&gt;] --submissions=&lt;folder&gt; --report=&lt;file.csv&gt; [--grade-speed=&lt;n&gt;]</c>.
/// Without a file after <c>--grade</c> (or with <c>auto</c>) the assignment is the one in the folder of programs or above it
/// (<see cref="AssignmentFinder"/>).
/// </summary>
/// <param name="Assignment">The assignment file, or null to look for it next to the programs.</param>
/// <param name="Submissions">The folder with the programs (<c>.fsplc.json</c>).</param>
/// <param name="Report">The CSV to write.</param>
/// <param name="Speed">How many times faster than real time the engine runs (<see cref="DefaultSpeed"/> unless <c>--grade-speed</c> says otherwise; 1 is real time). Every tick is 1/120 s of simulation time at any speed, so the result does not depend on it (see TROUBLESHOOTING).</param>
/// <param name="Trace">Print a fingerprint of every run (<c>--grade-trace</c>), to compare two ways of running; see TROUBLESHOOTING.</param>
public sealed record GradeArguments(string? Assignment, string Submissions, string Report, double Speed, bool Trace = false)
{
    public const string GradeOption = "--grade";
    public const string SubmissionsOption = "--submissions";
    public const string ReportOption = "--report";
    public const string SpeedOption = "--grade-speed";
    public const string TraceOption = "--grade-trace";

    /// <summary>The slowest and the fastest speed <c>--grade-speed</c> accepts.</summary>
    public const double MinSpeed = 0.25;

    /// <summary>The speed of a run without <c>--grade-speed</c>: the fastest the measurement of plan 84 found (a faster setting gained nothing, the pc is the limit).</summary>
    public const double DefaultSpeed = 32.0;

    public const double MaxSpeed = 100.0;

    /// <summary>True when the arguments ask for a grading run.</summary>
    public static bool Requested(IEnumerable<string> args) =>
        args.Any(arg => arg == GradeOption || arg.StartsWith(GradeOption + "=", StringComparison.Ordinal));

    /// <summary>Reads the arguments; throws a <see cref="GradeArgumentException"/> for a missing folder or report or a speed that is not a number.</summary>
    public static GradeArguments Parse(IEnumerable<string> args)
    {
        string? assignment = null;
        string? submissions = null;
        string? report = null;
        double speed = DefaultSpeed;
        bool trace = false;
        foreach (string arg in args)
        {
            if (arg == GradeOption)
            {
                continue;
            }

            if (arg == TraceOption)
            {
                trace = true;
                continue;
            }

            if (Value(arg, GradeOption) is { } file)
            {
                assignment = file.Length == 0 || file.Equals("auto", StringComparison.OrdinalIgnoreCase) ? null : file;
            }
            else if (Value(arg, SubmissionsOption) is { } folder)
            {
                submissions = folder;
            }
            else if (Value(arg, ReportOption) is { } target)
            {
                report = target;
            }
            else if (Value(arg, SpeedOption) is { } number)
            {
                if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out speed) || !(speed >= MinSpeed && speed <= MaxSpeed))
                {
                    throw new GradeArgumentException(AssignmentTexts.RunArgumentSpeed, number);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(submissions))
        {
            throw new GradeArgumentException(AssignmentTexts.RunArgumentMissing, SubmissionsOption + "=<map>");
        }

        if (string.IsNullOrWhiteSpace(report))
        {
            throw new GradeArgumentException(AssignmentTexts.RunArgumentMissing, ReportOption + "=<bestand.csv>");
        }

        return new GradeArguments(assignment, submissions, report, speed, trace);
    }

    private static string? Value(string arg, string option) =>
        arg.StartsWith(option + "=", StringComparison.Ordinal) ? arg[(option.Length + 1)..] : null;
}
