namespace FactorySim.Core.Iec;

/// <summary>The texts of the messages: Dutch in code, any language through the key <c>plcmsg.&lt;code&gt;</c>.</summary>
public static class IecMessages
{
    private static readonly Dictionary<string, string> Dutch = new()
    {
        [IecCodes.Expected] = "Verwacht ‘{0}’, maar hier staat ‘{1}’.",
        [IecCodes.MissingEnd] = "Bij de {0} op regel {1} ontbreekt {2}.",
        [IecCodes.UnexpectedToken] = "‘{0}’ kan hier niet staan.",
        [IecCodes.ExpressionExpected] = "Hier hoort een uitdrukking, maar hier staat ‘{0}’.",
        [IecCodes.NameExpected] = "Hier hoort een naam, maar hier staat ‘{0}’.",
        [IecCodes.TypeExpected] = "Hier hoort een type, maar hier staat ‘{0}’.",
        [IecCodes.ClosingTokenMissing] = "Hier ontbreekt ‘{0}’.",
        [IecCodes.UnknownCharacter] = "Het teken ‘{0}’ hoort niet in ST. Haal het weg of zet het in een commentaar.",
        [IecCodes.CommentNotClosed] = "Dit commentaar sluit niet: er mist een sluitende ‘*)’.",
        [IecCodes.NumberTooLarge] = "Het getal ‘{0}’ is te groot.",
        [IecCodes.DigitNotInBase] = "‘{0}’ is geen cijfer in een getal met grondtal {1}.",
        [IecCodes.TimeLiteralInvalid] = "‘{0}’ is geen geldige tijd. Schrijf bijvoorbeeld T#1h30m of T#1.5s.",
        [IecCodes.StringNotClosed] = "Deze tekst sluit niet: er mist een aanhalingsteken op dezelfde regel.",
        [IecCodes.PragmaNotClosed] = "Deze pragma sluit niet: er mist een sluitende accolade.",
        [IecCodes.TypedLiteralInvalid] = "‘{0}’ is geen geldige waarde voor dit type.",
        [IecCodes.PragmaIgnored] = "De pragma ‘{0}’ doet niets in de ingebouwde PLC en wordt overgeslagen.",
        [IecCodes.UnknownName] = "‘{0}’ bestaat niet. Bedoel je ‘{1}’?",
        [IecCodes.UnknownNameNoSuggestion] = "‘{0}’ bestaat niet. Declareer de variabele in een VAR-blok.",
        [IecCodes.UnknownType] = "Het type ‘{0}’ bestaat niet.",
        [IecCodes.DuplicateName] = "‘{0}’ is in dit programma al gedeclareerd.",
        [IecCodes.InputWritten] = "‘{0}’ is een ingang van de scène en kan niet door het programma veranderen. Schrijf alleen naar een uitgang.",
        [IecCodes.IoVariableInvalid] = "De I/O-variabele ‘{0}’ kan niet gebruikt worden: {1}",
        [IecCodes.ValueInvalid] = "‘{0}’ is geen geldige waarde voor een {1}. Schrijf bijvoorbeeld {2}.",
        [IecCodes.ValueOutOfRange] = "De waarde {0} past niet in een {1}: kies een waarde van {2} tot {3}.",
        [IecCodes.ConstantWritten] = "‘{0}’ is een constante en kan niet veranderen.",
        [IecCodes.UnknownFunction] = "‘{0}’ is geen functie die de ingebouwde PLC kent.",
        [IecCodes.WrongArgumentCount] = "{0} verwacht {1} argument(en), maar hier staan er {2}.",
        [IecCodes.NotConvertible] = "Een {0} past niet in een {1}. Schrijf {2}(…) als je dat echt wilt.",
        [IecCodes.OperatorNotApplicable] = "De bewerking ‘{0}’ werkt niet op een {1}.",
        [IecCodes.ConditionNotBool] = "Een voorwaarde moet een BOOL zijn, maar dit is een {0}. Vergelijk het getal, bijvoorbeeld ‘x > 0’.",
        [IecCodes.OperandMismatch] = "Links staat een {0}, rechts een {1}. Vergelijk het getal, bijvoorbeeld ‘nTeller > 0’.",
        [IecCodes.LiteralOutOfRange] = "De waarde {0} past niet in een {1}.",
        [IecCodes.CaseNotInteger] = "Een CASE werkt met gehele getallen: de keuze moet een geheel getal zijn en elke waarde een vast geheel getal.",
        [IecCodes.ForCounterInvalid] = "De teller van een FOR moet een eigen variabele van een geheel type zijn.",
        [IecCodes.ExitOutsideLoop] = "EXIT staat buiten een lus.",
        [IecCodes.NotConstant] = "De beginwaarde van ‘{0}’ moet een vast getal zijn, geen variabele.",
        [IecCodes.NamedArguments] = "‘{0}’ neemt zijn argumenten op volgorde; ‘naam :=’ werkt hier niet.",
        [IecCodes.NotYetSupported] = "‘{0}’ wordt door de ingebouwde PLC nog niet ondersteund; het komt in een latere versie.",
        [IecCodes.NotPlanned] = "‘{0}’ wordt door de ingebouwde PLC niet ondersteund en is ook niet gepland.",
        [IecCodes.StandardBlockLater] = "Het blok ‘{0}’ bestaat nog niet in de ingebouwde PLC; het komt in een latere versie.",
        [IecCodes.AddressNotUsed] = "‘AT {0}’ wordt in eigen code niet gebruikt: de ingebouwde PLC koppelt via de IO-variabelen. Haal AT weg.",
        [IecCodes.ShadowsGlobal] = "‘{0}’ heeft dezelfde naam als een globale variabele; de lokale variabele wint.",
        [IecCodes.UnusedVariable] = "‘{0}’ wordt nergens gebruikt.",
        [IecCodes.RetainIgnored] = "{0} werkt niet in de ingebouwde PLC: ‘{1}’ gedraagt zich als een gewone variabele.",
        [IecCodes.ImplicitNarrowing] = "Een {0} in een {1} stoppen kan een waarde veranderen. Schrijf ‘{2}(…)’ als je dat bewust doet.",
        [IecCodes.InputOutputInProgram] = "{0} in een programma gedraagt zich als VAR: ‘{1}’ is een gewone variabele.",
        [IecCodes.DivisionByZero] = "Deling door nul in {0}, regel {1}. De PLC is gestopt.",
        [IecCodes.StepBudgetExceeded] = "De scan stopte na {0} stappen in {1}, regel {2}: waarschijnlijk een lus die niet eindigt. De PLC is gestopt.",
        [IecCodes.TimeBudgetExceeded] = "De scan duurde langer dan {0} ms in {1}, regel {2}: waarschijnlijk een lus die niet eindigt. De PLC is gestopt.",
    };

    /// <summary>The Dutch text of a code, with placeholders; the code itself when it has none.</summary>
    public static string DutchText(string code) => Dutch.GetValueOrDefault(code, code);

    /// <summary>The text of a message in the active language.</summary>
    public static string Text(IecDiagnostic diagnostic) => Text(diagnostic, Strings.Current);

    /// <summary>The text of a message in the given language.</summary>
    public static string Text(IecDiagnostic diagnostic, Strings strings) =>
        strings.TOr(Key(diagnostic.Code), DutchText(diagnostic.Code), diagnostic.Args.ToArray());

    /// <summary>The language-file key of a code.</summary>
    public static string Key(string code) => "plcmsg." + code;
}
