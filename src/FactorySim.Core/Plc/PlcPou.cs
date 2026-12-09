namespace FactorySim.Core.Plc;

/// <summary>The language of a POU. Only ST for now; LD, FBD, SFC and IL follow.</summary>
public enum PlcLanguage
{
    St,
}

/// <summary>
/// What a POU is: a program, a function block (plan 76), a function or a data type (plan 77). The declaration of a function block holds its <c>VAR</c>
/// blocks (<c>VAR_INPUT</c>, <c>VAR_OUTPUT</c>, <c>VAR_IN_OUT</c>, <c>VAR</c>, <c>VAR_TEMP</c>) and no header line, like that of a program. A function is the
/// same, with <c>VAR_INPUT</c>, <c>VAR</c> and <c>VAR_TEMP</c>, and the type of its value in <see cref="PlcPou.ReturnType"/>. A data type has the text
/// of the type as its declaration, without its name and without <c>TYPE</c>: <c>STRUCT … END_STRUCT</c>, <c>(Red, Green := 5)</c> or a type name,
/// each with a start value after <c>:=</c> when it has one; its body is empty.
/// </summary>
public enum PlcPouKind
{
    Program,
    FunctionBlock,
    Function,
    DataType,

    /// <summary>Plan 78: a list of global variables. The declaration holds its <c>VAR_GLOBAL</c> blocks (also <c>VAR_GLOBAL CONSTANT</c>) and no header line; the body is empty; the name of the POU is the name of the list.</summary>
    GlobalList,
}

/// <summary>
/// One program organisation unit: a name, a kind, a language, and its declaration (the <c>VAR</c> blocks) and body
/// (the statements) as two texts, as the programming window shows them. For the compiler they are one POU.
/// </summary>
public sealed class PlcPou
{
    private string _declaration;
    private string _body;
    private string _returnType;

    public PlcPou(string name, PlcPouKind kind, PlcLanguage language, string declaration, string body, string returnType = "")
    {
        Name = name;
        Kind = kind;
        Language = language;
        _declaration = declaration;
        _body = body;
        _returnType = returnType;
    }

    /// <summary>Called when a text changed; the project hooks in here.</summary>
    internal Action? Touched { get; set; }

    public string Name { get; }

    public PlcPouKind Kind { get; }

    public PlcLanguage Language { get; }

    public string Declaration
    {
        get => _declaration;
        set
        {
            if (_declaration != value)
            {
                _declaration = value;
                Touched?.Invoke();
            }
        }
    }

    /// <summary>Plan 77: the type of the value of a function, as it is written (<c>INT</c>); empty for every other kind of POU.</summary>
    public string ReturnType
    {
        get => _returnType;
        set
        {
            if (_returnType != value)
            {
                _returnType = value;
                Touched?.Invoke();
            }
        }
    }

    public string Body
    {
        get => _body;
        set
        {
            if (_body != value)
            {
                _body = value;
                Touched?.Invoke();
            }
        }
    }
}
