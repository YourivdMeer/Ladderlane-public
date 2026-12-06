using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 63: checking a whole project, with the place of every message.</summary>
public class PlcCheckTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oConveyor", IecType.Bool),
    };

    private const string Declaration = "VAR\n    bRun : BOOL;\nEND_VAR";

    private static PlcProject Project(string declaration, string body)
    {
        var project = new PlcProject();
        project.Main.Declaration = declaration;
        project.Main.Body = body;
        return project;
    }

    [Fact]
    public void A_correct_program_has_no_messages()
    {
        PlcProject project = Project(Declaration, "bRun := IO.iStart;\nIO.oConveyor := bRun;");
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void The_empty_project_has_no_messages()
    {
        Assert.Empty(PlcCheck.Run(new PlcProject(), Io));
    }

    [Fact]
    public void The_missing_semicolon_of_the_self_test_is_one_message_at_the_end_of_line_2_of_the_body()
    {
        // Line 2 has no semicolon; the parser reports it just after the last token of that line (plan 73, see ParserTests).
        PlcProject project = Project(Declaration, "bRun := IO.iStart;\nIO.oConveyor := bRun\nbRun := FALSE;");
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal(IecCodes.ClosingTokenMissing, message.Code);
        Assert.Equal(IecSeverity.Error, message.Severity);
        Assert.Equal(IecPart.Body, message.Origin.Part);
        Assert.Equal(2, message.Origin.Line);
        Assert.Equal(21, message.Origin.Column);          // "IO.oConveyor := bRun" is 20 characters: the place of the semicolon
        Assert.Equal(1, message.Origin.Length);
        Assert.Equal("PLC_PRG", message.Origin.Pou);

        project.Main.Body = "bRun := IO.iStart;\nIO.oConveyor := bRun;\nbRun := FALSE;";
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void An_error_in_the_declaration_points_at_the_declaration_with_a_line_of_its_own()
    {
        PlcProject project = Project("VAR\n    bRun : ;\nEND_VAR", "bRun := TRUE;");
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal(IecPart.Declaration, message.Origin.Part);
        Assert.Equal(2, message.Origin.Line);
        Assert.Equal("PLC_PRG", message.Origin.Pou);
    }

    [Fact]
    public void An_unknown_name_in_the_body_points_at_the_body()
    {
        PlcProject project = Project(Declaration, "\n\nbRum := TRUE;");
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io), d => d.Code == IecCodes.UnknownName);
        Assert.Equal(IecPart.Body, message.Origin.Part);
        Assert.Equal(3, message.Origin.Line);
        Assert.Equal("PLC_PRG", message.Origin.Pou);
    }

    [Fact]
    public void An_unused_variable_in_the_declaration_is_a_warning_in_the_declaration()
    {
        PlcProject project = Project(Declaration, "IO.oConveyor := TRUE;");
        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal(IecCodes.UnusedVariable, message.Code);
        Assert.Equal(IecSeverity.Warning, message.Severity);
        Assert.Equal(IecPart.Declaration, message.Origin.Part);
    }

    [Fact]
    public void A_syntax_error_does_not_cause_follow_up_messages_from_the_binder()
    {
        PlcProject project = Project("VAR\n    bRun : BOOL\nEND_VAR", "bRun := TRUE;\nIO.oConveyor := bRun;");
        Assert.All(PlcCheck.Run(project, Io), d => Assert.StartsWith("S", d.Code));
    }

    [Fact]
    public void Messages_without_a_place_in_the_source_say_so()
    {
        var withoutPlace = new IecDiagnostic(IecCodes.IoVariableInvalid, IecSeverity.Error, IecOrigin.At(1, 1, 1), new object?[] { "IO.x", "y" });
        Assert.False(PlcCheck.HasPlace(withoutPlace));
        PlcProject project = Project(Declaration, "bRun := TRUE;\n\nbRum := TRUE;");
        Assert.All(PlcCheck.Run(project, Io), d => Assert.True(PlcCheck.HasPlace(d)));
    }
}
