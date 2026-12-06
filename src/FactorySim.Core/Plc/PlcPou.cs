namespace FactorySim.Core.Plc;

/// <summary>The language of a POU. Only ST for now; LD, FBD, SFC and IL follow.</summary>
public enum PlcLanguage
{
    St,
}

/// <summary>What a POU is. Only programs for now; functions and function blocks follow.</summary>
public enum PlcPouKind
{
    Program,
}

/// <summary>
/// One program organisation unit: a name, a kind, a language, and its declaration (the <c>VAR</c> blocks) and body
/// (the statements) as two texts, as the programming window shows them. For the compiler they are one POU.
/// </summary>
public sealed class PlcPou
{
    private string _declaration;
    private string _body;

    public PlcPou(string name, PlcPouKind kind, PlcLanguage language, string declaration, string body)
    {
        Name = name;
        Kind = kind;
        Language = language;
        _declaration = declaration;
        _body = body;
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
