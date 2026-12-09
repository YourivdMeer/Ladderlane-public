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
        [IecCodes.CaseNotInteger] = "Een CASE werkt met gehele getallen of een opsomming: de keuze moet een geheel getal of een opsomming zijn en elke waarde een vast geheel getal of een lid van die opsomming.",
        [IecCodes.ForCounterInvalid] = "De teller van een FOR moet een eigen variabele van een geheel type zijn.",
        [IecCodes.ExitOutsideLoop] = "EXIT staat buiten een lus.",
        [IecCodes.NotConstant] = "De beginwaarde van ‘{0}’ moet een vast getal zijn, geen variabele.",
        [IecCodes.NamedArguments] = "‘{0}’ neemt zijn argumenten op volgorde; ‘naam :=’ werkt hier niet.",
        [IecCodes.Recursion] = "Recursie is niet toegestaan: {0}.",
        [IecCodes.BlockMemberPrivate] = "‘{0}’ is een interne variabele van het functieblok ‘{1}’. Van buiten het blok zijn alleen de ingangen en uitgangen te gebruiken.",
        [IecCodes.BlockOutputWritten] = "‘{0}’ is een uitgang van een functieblok en kan van buiten het blok niet veranderen. Lees hem na de aanroep, of gebruik ‘=>’ in de aanroep.",
        [IecCodes.BlockNoSuchParameter] = "Het functieblok ‘{0}’ heeft geen parameter ‘{1}’. De parameters zijn: {2}.",
        [IecCodes.BlockArgumentUnnamed] = "Bij een functieblok staat voor elke waarde de naam van de parameter, bijvoorbeeld ‘{0}(naam := waarde)’.",
        [IecCodes.BlockArgumentTwice] = "‘{0}’ krijgt in deze aanroep twee waarden.",
        [IecCodes.BlockArgumentOperator] = "Bij ‘{0}’ hoort ‘{1}’: ingangen en VAR_IN_OUT krijgen hun waarde met ‘:=’, uitgangen met ‘=>’.",
        [IecCodes.BlockArgumentNotVariable] = "Bij ‘{0}’ hoort een variabele die het programma mag veranderen, geen waarde of constante.",
        [IecCodes.InOutTypeMismatch] = "‘{0}’ is een VAR_IN_OUT van het type {1}, maar de variabele ‘{2}’ is een {3}. Ze moeten hetzelfde type hebben.",
        [IecCodes.InOutMissing] = "‘{0}’ is een VAR_IN_OUT van ‘{1}’ en krijgt bij elke aanroep een variabele.",
        [IecCodes.BlockIsNoValue] = "‘{0}’ is een functieblok en geeft zelf geen waarde. Roep het aan als opdracht en lees daarna een uitgang, bijvoorbeeld ‘{0}.Q’.",
        [IecCodes.FunctionNoSuchParameter] = "De functie ‘{0}’ heeft geen parameter ‘{1}’. De parameters zijn: {2}.",
        [IecCodes.FunctionArgumentsMixed] = "Bij ‘{0}’ staan de waarden óf allemaal met een naam (‘naam := waarde’) óf allemaal op volgorde, niet door elkaar.",
        [IecCodes.StructIsNoValue] = "‘{0}’ is een structuur en geeft zelf geen waarde. Gebruik een veld, bijvoorbeeld ‘{1}’, of zet hem in een variabele van hetzelfde type.",
        [IecCodes.FunctionIsNoValue] = "‘{0}’ is een functie. Roep hem aan met haakjes, bijvoorbeeld ‘{0}(…)’.",
        [IecCodes.EnumMemberAmbiguous] = "‘{0}’ komt in meer dan één opsomming voor: {1}. Schrijf het type ervoor, bijvoorbeeld ‘{2}’.",
        [IecCodes.StructTypeMismatch] = "Een structuur van het type {0} past niet in een {1}: allebei moeten hetzelfde type hebben.",
        [IecCodes.EnumMismatch] = "Een {0} past niet in een {1}. Een opsomming krijgt alleen een lid van zichzelf, bijvoorbeeld ‘{2}’.",
        [IecCodes.TypeNameReserved] = "‘{0}’ is de naam van een ingebouwd type en kan niet opnieuw gebruikt worden.",
        [IecCodes.EnumNoSuchMember] = "De opsomming ‘{0}’ heeft geen lid ‘{1}’. De leden zijn: {2}.",
        [IecCodes.GlobalAmbiguous] = "‘{0}’ komt in meer dan één lijst met globale variabelen voor: {1}. Schrijf de lijst ervoor, bijvoorbeeld ‘{2}’.",
        [IecCodes.GlobalListReserved] = "‘{0}’ kan niet de naam van een globale lijst zijn: die naam hoort bij de I/O van de scène.",
        [IecCodes.GlobalListNameTaken] = "De naam ‘{0}’ van een globale lijst is al in gebruik voor een POU, een datatype, een andere lijst of een variabele. Kies een andere naam.",
        [IecCodes.GlobalListBlock] = "In een lijst met globale variabelen staan alleen VAR_GLOBAL-blokken, maar hier staat {0}.",
        [IecCodes.IndexNotInteger] = "Een index moet een geheel getal zijn, maar dit is een {0}.",
        [IecCodes.IndexOutOfBounds] = "De index {1} ligt buiten de grenzen van ‘{0}’: de index loopt van {2} tot en met {3}.",
        [IecCodes.IndexCount] = "‘{0}’ heeft {1} index(en), maar hier staan er {2}.",
        [IecCodes.NotAnArray] = "‘{0}’ is geen array en kan geen index krijgen.",
        [IecCodes.ArrayBounds] = "De grenzen van de array ‘{0}’ moeten vaste gehele getallen zijn, met de eerste niet groter dan de laatste.",
        [IecCodes.ArrayTooLarge] = "De array ‘{0}’ heeft {1} plaatsen; de ingebouwde PLC staat er hooguit {2} toe.",
        [IecCodes.ArrayStartValues] = "‘{0}’ krijgt {1} beginwaarden, maar de array heeft {2} plaatsen.",
        [IecCodes.ArrayIsNoValue] = "‘{0}’ is een array en geeft zelf geen waarde. Gebruik een element, bijvoorbeeld ‘{1}’, of zet hem in een array van hetzelfde type.",
        [IecCodes.ArrayTypeMismatch] = "Een array van het type {0} past niet in een {1}: allebei moeten hetzelfde type hebben.",
        [IecCodes.BitAccessType] = "Bit-toegang werkt op BYTE, WORD, DWORD en gehele getallen, maar ‘{0}’ is een {1}.",
        [IecCodes.BitOutOfRange] = "Een {1} heeft de bits 0 tot en met {2}; bit {0} bestaat niet.",
        [IecCodes.ExternalNotGlobal] = "‘{0}’ staat in geen enkele lijst met globale variabelen; VAR_EXTERNAL kan alleen een bestaande globale variabele noemen.",
        [IecCodes.ExternalTypeMismatch] = "‘{0}’ is hier een {1} gedeclareerd, maar de globale variabele is een {2}. Ze moeten hetzelfde type hebben.",
        [IecCodes.StandardBlockName] = "‘{0}’ is de naam van een standaardblok van de ingebouwde PLC en kan niet de naam van een eigen eenheid zijn. Kies een andere naam, bijvoorbeeld ‘Mijn{0}’.",
        [IecCodes.BlockNeedsInstance] = "‘{0}’ is een functieblok en geen functie. Declareer eerst een instantie in een VAR-blok (‘naam : {0};’) en roep die instantie aan (‘naam(…);’).",
        [IecCodes.NotYetSupported] = "‘{0}’ wordt door de ingebouwde PLC nog niet ondersteund; het komt in een latere versie.",
        [IecCodes.NotPlanned] = "‘{0}’ wordt door de ingebouwde PLC niet ondersteund en is ook niet gepland.",
        [IecCodes.StandardBlockLater] = "Het standaardblok ‘{0}’ zit niet in de ingebouwde PLC en is ook niet gepland.",
        [IecCodes.AddressNotUsed] = "‘AT {0}’ wordt in eigen code niet gebruikt: de ingebouwde PLC koppelt via de IO-variabelen. Haal AT weg.",
        [IecCodes.InlineTypeDeclaration] = "‘{0}’ kan niet in een VAR-blok staan: zet het in een eigen datatype met TYPE … END_TYPE en gebruik de naam van dat type.",
        [IecCodes.ShadowsGlobal] = "‘{0}’ heeft dezelfde naam als een globale variabele; de lokale variabele wint.",
        [IecCodes.UnusedVariable] = "‘{0}’ wordt nergens gebruikt.",
        [IecCodes.RetainIgnored] = "{0} werkt niet in de ingebouwde PLC: ‘{1}’ gedraagt zich als een gewone variabele.",
        [IecCodes.ImplicitNarrowing] = "Een {0} in een {1} stoppen kan een waarde veranderen. Schrijf ‘{2}(…)’ als je dat bewust doet.",
        [IecCodes.InputOutputInProgram] = "{0} in een programma gedraagt zich als VAR: ‘{1}’ is een gewone variabele.",
        [IecCodes.DivisionByZero] = "Deling door nul in {0}, regel {1}. De PLC is gestopt.",
        [IecCodes.IndexOutOfRange] = "Index {1} buiten de grenzen van {0} in {2}, regel {3}. De PLC is gestopt.",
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
