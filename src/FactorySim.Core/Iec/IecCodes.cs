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

    /// <summary>A function block that contains itself, directly or through other blocks (plan 76). Args: the chain, for example <c>A → B → A</c>.</summary>
    public const string Recursion = "T022";

    /// <summary>A variable of an instance that is not an input or an output, used from outside the block (<c>inst.nLocal</c>). Args: the name, the function block.</summary>
    public const string BlockMemberPrivate = "T023";

    /// <summary>An output of an instance that is written from outside the block (<c>inst.Q := TRUE</c>). Args: the name.</summary>
    public const string BlockOutputWritten = "T024";

    /// <summary>A call of an instance with a parameter the block does not have. Args: the function block, the name given, the parameters it has (or <c>-</c>).</summary>
    public const string BlockNoSuchParameter = "T025";

    /// <summary>A call of an instance with a value that has no parameter name in front of it. Args: the instance.</summary>
    public const string BlockArgumentUnnamed = "T026";

    /// <summary>A parameter that gets a value twice in one call. Args: the parameter.</summary>
    public const string BlockArgumentTwice = "T027";

    /// <summary>A parameter given with the wrong sign: <c>:=</c> for an output, <c>=&gt;</c> for an input or a VAR_IN_OUT. Args: the parameter, the sign that belongs to it.</summary>
    public const string BlockArgumentOperator = "T028";

    /// <summary>A VAR_IN_OUT or a target of <c>=&gt;</c> that is not a variable the program may change (a value, a constant or an input of the scene). Args: the parameter.</summary>
    public const string BlockArgumentNotVariable = "T029";

    /// <summary>A VAR_IN_OUT that gets a variable of another type. Args: the parameter, its type, the variable, its type.</summary>
    public const string InOutTypeMismatch = "T030";

    /// <summary>A VAR_IN_OUT that gets nothing in a call. Args: the parameter, the function block.</summary>
    public const string InOutMissing = "T031";

    /// <summary>An instance used where a value is needed (<c>x := inst;</c>, or <c>inst(…)</c> inside an expression). Args: the name.</summary>
    public const string BlockIsNoValue = "T032";

    /// <summary>A call of a function with a parameter the function does not have (plan 77). Args: the function, the name given, the parameters it has (or <c>-</c>).</summary>
    public const string FunctionNoSuchParameter = "T033";

    /// <summary>A call of a function with some values named (<c>x := a</c>) and some in order. Args: the function.</summary>
    public const string FunctionArgumentsMixed = "T034";

    /// <summary>A structure variable used where a value is needed (<c>x := s;</c> with a number for <c>x</c>). Args: the name, a field to use instead.</summary>
    public const string StructIsNoValue = "T035";

    /// <summary>The name of a function used without a call. Args: the name.</summary>
    public const string FunctionIsNoValue = "T036";

    /// <summary>A bare member name that more than one enumeration has. Args: the name, the enumerations, an example with the type in front.</summary>
    public const string EnumMemberAmbiguous = "T037";

    /// <summary>A structure that goes into a structure of another type. Args: the type of the value, the type it goes into.</summary>
    public const string StructTypeMismatch = "T038";

    /// <summary>A value that goes into an enumeration but is not one of its members, or an enumeration that goes into something that is no number. Args: the type of the value, the type it goes into, a member as an example.</summary>
    public const string EnumMismatch = "T039";

    /// <summary>The name of a type, function or function block that is the name of a built-in type. Args: the name.</summary>
    public const string TypeNameReserved = "T040";

    /// <summary>A member of an enumeration that does not exist (<c>Kleur.Paars</c>). Args: the type, the member, the members it has.</summary>
    public const string EnumNoSuchMember = "T041";

    /// <summary>A bare name that two or more global lists have (plan 78). Args: the name, the lists, an example with the list in front.</summary>
    public const string GlobalAmbiguous = "T042";

    /// <summary>A global list named <c>IO</c> or like a list of I/O variables of the scene. Args: the name.</summary>
    public const string GlobalListReserved = "T043";

    /// <summary>A global list with the name of a POU, a data type, another list or a variable. Args: the name.</summary>
    public const string GlobalListNameTaken = "T044";

    /// <summary>A block in a global list that is not <c>VAR_GLOBAL</c>. Args: the keyword that is there.</summary>
    public const string GlobalListBlock = "T045";

    /// <summary>An index that is not a whole number. Args: the type of the index.</summary>
    public const string IndexNotInteger = "T046";

    /// <summary>A fixed index outside the bounds of the array. Args: the array, the index, the lowest index, the highest index.</summary>
    public const string IndexOutOfBounds = "T047";

    /// <summary>An index with too many or too few numbers (<c>m[1]</c> for a two-dimensional array). Args: the array, how many it needs, how many there are.</summary>
    public const string IndexCount = "T048";

    /// <summary>An index on something that is no array. Args: the name.</summary>
    public const string NotAnArray = "T049";

    /// <summary>The bounds of an array that are not fixed whole numbers, or the first is above the last. Args: the name.</summary>
    public const string ArrayBounds = "T050";

    /// <summary>An array with more places than the built-in PLC allows. Args: the name, the number of places, the most it may have.</summary>
    public const string ArrayTooLarge = "T051";

    /// <summary>More start values than an array has places. Args: the name, the number of values, the number of places.</summary>
    public const string ArrayStartValues = "T052";

    /// <summary>An array used where a value is needed (<c>x := a;</c> with a number for <c>x</c>). Args: the name, an element to use instead.</summary>
    public const string ArrayIsNoValue = "T053";

    /// <summary>An array that goes into an array of another type. Args: the type of the value, the type it goes into.</summary>
    public const string ArrayTypeMismatch = "T054";

    /// <summary>Bit access (<c>w.3</c>) on something that is no whole number or bit row. Args: the name, its type.</summary>
    public const string BitAccessType = "T055";

    /// <summary>A bit number a type does not have (<c>b.8</c> on a BYTE). Args: the bit, the type, the last bit.</summary>
    public const string BitOutOfRange = "T056";

    /// <summary><c>VAR_EXTERNAL</c> for a name that is no global variable. Args: the name.</summary>
    public const string ExternalNotGlobal = "T057";

    /// <summary><c>VAR_EXTERNAL</c> with another type than the global variable has. Args: the name, the type written here, the type of the global variable.</summary>
    public const string ExternalTypeMismatch = "T058";

    /// <summary>A unit of the project (a program, block, function, data type or list) with the name of a standard block such as <c>TON</c> (plan 79). Args: the name.</summary>
    public const string StandardBlockName = "T059";

    /// <summary>The name of a function block used as if it were a function: <c>TON(IN := x)</c> where <c>tonPush(IN := x)</c> is meant (plan 79). Args: the block.</summary>
    public const string BlockNeedsInstance = "T060";

    /// <summary>A construct that comes in a later version. Args: the construct.</summary>
    public const string NotYetSupported = "N001";

    /// <summary>A construct that is not planned. Args: the construct.</summary>
    public const string NotPlanned = "N002";

    /// <summary>A standard function block of the norm that the built-in PLC does not have, such as <c>RTC</c> or <c>SEMA</c> (the ten of plan 79 exist). Args: the name.</summary>
    public const string StandardBlockLater = "N003";

    /// <summary>A fixed address (AT) in own code. Args: the address.</summary>
    public const string AddressNotUsed = "N004";

    /// <summary>A <c>STRUCT</c> or an enumeration written inside a <c>VAR</c> block (plan 77): it has to be a <c>TYPE</c> of its own. Args: the construct.</summary>
    public const string InlineTypeDeclaration = "N005";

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

    /// <summary>An index outside the bounds of an array while the program runs (plan 78). Args: the array with its bounds (<c>a[1..5]</c>), the index, the program, the line.</summary>
    public const string IndexOutOfRange = "R002";

    /// <summary>A scan that took more steps than the budget, usually a loop that does not end. Args: the number of steps, the program, the line.</summary>
    public const string StepBudgetExceeded = "R003";

    /// <summary>A scan that took longer than the time budget. Args: the number of milliseconds, the program, the line.</summary>
    public const string TimeBudgetExceeded = "R004";
}
