namespace FactorySim.Core.Iec;

/// <summary>
/// The codes of all messages, in one place. The first letter is the kind: <c>S</c> syntax, <c>T</c> names and types,
/// <c>N</c> not supported, <c>R</c> while running, <c>W</c> warning. The lexer uses 101 and up of S and W, the parser
/// starts at 001, so the two never collide. Every code needs a text in <see cref="IecMessages"/> and a key
/// <c>plcmsg.&lt;code&gt;</c> in each language file.
/// </summary>
public static class IecCodes
{
    /// <summary>A token that must be here is missing, and it is not one that closes a statement (see <see cref="ClosingTokenMissing"/>), such as <c>:=</c>, <c>:</c>, <c>TO</c> or <c>UNTIL</c>. Args: what must be here (a symbol or keyword), what is here.</summary>
    public const string Expected = "S001";

    /// <summary>A block that is not closed. Args: the opening keyword, its line, the closing keyword.</summary>
    public const string MissingEnd = "S002";

    /// <summary>A word or symbol that cannot start here. Args: the text.</summary>
    public const string UnexpectedToken = "S003";

    /// <summary>An expression must be here. Args: what is here.</summary>
    public const string ExpressionExpected = "S004";

    /// <summary>A name must be here. Args: what is here.</summary>
    public const string NameExpected = "S005";

    /// <summary>A type must be here. Args: what is here.</summary>
    public const string TypeExpected = "S006";

    /// <summary>A closing token is missing at the end of what comes before it: <c>;</c>, <c>)</c>, <c>THEN</c>, <c>DO</c> or <c>OF</c>. The place is just after the last token before it, so the text names only the token that is missing (plan 75). Args: the token that is missing.</summary>
    public const string ClosingTokenMissing = "S007";

    /// <summary>A character that is not part of ST. Args: the character.</summary>
    public const string UnknownCharacter = "S101";

    /// <summary>A <c>(*</c> comment that never closes.</summary>
    public const string CommentNotClosed = "S102";

    /// <summary>A number that does not fit in 64 bits, or a real that is too large. Args: the text.</summary>
    public const string NumberTooLarge = "S103";

    /// <summary>A digit that does not exist in the base of the number. Args: the digit, the base.</summary>
    public const string DigitNotInBase = "S104";

    /// <summary>A time literal that is not shaped like <c>T#1h30m</c>. Args: the text.</summary>
    public const string TimeLiteralInvalid = "S105";

    /// <summary>A string literal that does not close before the end of the line.</summary>
    public const string StringNotClosed = "S106";

    /// <summary>A pragma in braces that never closes.</summary>
    public const string PragmaNotClosed = "S107";

    /// <summary>A literal with a type in front of it whose value is not a value. Args: the text.</summary>
    public const string TypedLiteralInvalid = "S108";

    /// <summary>A pragma is skipped. Args: the pragma text.</summary>
    public const string PragmaIgnored = "W101";

    /// <summary>A name that is not declared, with the closest known name. Args: the name, the suggestion.</summary>
    public const string UnknownName = "T001";

    /// <summary>A name that is not declared and resembles no known name. Args: the name.</summary>
    public const string UnknownNameNoSuggestion = "T002";

    /// <summary>A type that does not exist. Args: the type name.</summary>
    public const string UnknownType = "T003";

    /// <summary>A name declared twice in one program. Args: the name.</summary>
    public const string DuplicateName = "T004";

    /// <summary>An input of the scene (a sensor) that the program writes to. Args: the name.</summary>
    public const string InputWritten = "T005";

    /// <summary>A constant that is written to. Args: the name.</summary>
    public const string ConstantWritten = "T006";

    /// <summary>A call of something that is no function the built-in PLC knows. Args: the name.</summary>
    public const string UnknownFunction = "T007";

    /// <summary>A call with too few or too many arguments. Args: the function, how many it takes, how many there are.</summary>
    public const string WrongArgumentCount = "T008";

    /// <summary>A value that cannot be turned into the type it goes into. Args: the type of the value, the type it goes into, the conversion function to write when you mean it.</summary>
    public const string NotConvertible = "T009";

    /// <summary>An operator that does not work on this type. Args: the operator, the type.</summary>
    public const string OperatorNotApplicable = "T010";

    /// <summary>A condition that is not a BOOL. Args: the type.</summary>
    public const string ConditionNotBool = "T011";

    /// <summary>The two sides of an operator that cannot be combined, such as a BOOL and a number. Args: the left type, the right type.</summary>
    public const string OperandMismatch = "T012";

    /// <summary>A number that does not fit in its type. Args: the value, the type.</summary>
    public const string LiteralOutOfRange = "T013";

    /// <summary>A CASE on something that is not a whole number, or a label that is not a fixed whole number.</summary>
    public const string CaseNotInteger = "T014";

    /// <summary>A FOR counter that is not a variable of a whole-number type of the program.</summary>
    public const string ForCounterInvalid = "T015";

    /// <summary>An EXIT that is not inside a loop.</summary>
    public const string ExitOutsideLoop = "T016";

    /// <summary>A start value or constant that is not a fixed value. Args: the name.</summary>
    public const string NotConstant = "T017";

    /// <summary>A standard function called with name-assigned arguments. Args: the function.</summary>
    public const string NamedArguments = "T018";

    /// <summary>The name of an I/O variable of the scene that is no valid name. Args: the name, why.</summary>
    public const string IoVariableInvalid = "T019";

    /// <summary>A typed-in value (a live value to write or force) that is no value of its type. Args: the text, the type, an example.</summary>
    public const string ValueInvalid = "T020";

    /// <summary>A typed-in value that is a number but does not fit its type. Args: the text, the type, the lowest value, the highest value.</summary>
    public const string ValueOutOfRange = "T021";

    /// <summary>A construct that comes in a later version. Args: the construct.</summary>
    public const string NotYetSupported = "N001";

    /// <summary>A construct that is not planned. Args: the construct.</summary>
    public const string NotPlanned = "N002";

    /// <summary>A standard function block such as TON. Args: the name.</summary>
    public const string StandardBlockLater = "N003";

    /// <summary>A fixed address (AT) in own code. Args: the address.</summary>
    public const string AddressNotUsed = "N004";

    /// <summary>A local variable with the name of a global one. Args: the name.</summary>
    public const string ShadowsGlobal = "W001";

    /// <summary>A local variable that is never used. Args: the name.</summary>
    public const string UnusedVariable = "W002";

    /// <summary>RETAIN or PERSISTENT, which does nothing here. Args: the keyword, the name.</summary>
    public const string RetainIgnored = "W003";

    /// <summary>A value that may lose something on its way into a smaller type or another sign. Args: the type of the value, the type it goes into, the conversion function.</summary>
    public const string ImplicitNarrowing = "W004";

    /// <summary>VAR_INPUT or VAR_OUTPUT in a program, where it acts as VAR. Args: the keyword, the name.</summary>
    public const string InputOutputInProgram = "W005";

    /// <summary>The usual severity of a code: warnings (<c>W</c>) are warnings, except <see cref="InputOutputInProgram"/> which is only information; everything else is an error.</summary>
    public static IecSeverity DefaultSeverity(string code) =>
        code == InputOutputInProgram ? IecSeverity.Info : code.StartsWith('W') ? IecSeverity.Warning : IecSeverity.Error;


    /// <summary>A division by zero while the program runs. Args: the program, the line.</summary>
    public const string DivisionByZero = "R001";

    /// <summary>A scan that took more steps than the budget, usually a loop that does not end. Args: the number of steps, the program, the line.</summary>
    public const string StepBudgetExceeded = "R003";

    /// <summary>A scan that took longer than the time budget. Args: the number of milliseconds, the program, the line.</summary>
    public const string TimeBudgetExceeded = "R004";
}
