namespace FactorySim.Core.Assignments;

/// <summary>How the program of one student came out in a grading run (plan 84).</summary>
public enum SubmissionStatus
{
    /// <summary>The program ran in every scenario to grade; the grade says what it came to.</summary>
    Graded,

    /// <summary>The program was made for other I/O than the scene has; it was not run.</summary>
    DoesNotFit,

    /// <summary>The check of the program (<em>Controleren</em>) gave an error; it was not run.</summary>
    DoesNotCompile,

    /// <summary>The file is not a program this version reads; it was not run.</summary>
    Unreadable,
}
