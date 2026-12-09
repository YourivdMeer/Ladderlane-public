using FactorySim.Core.Localization;

namespace FactorySim.Core.Assignments;

/// <summary>
/// The keys of the texts that say why an assignment cannot be read or does not fit its scene, and the grader's reasons, with
/// the Dutch text each key has when no language file is loaded (<see cref="Strings.Or"/>). The language files <c>nl.json</c>
/// and <c>en.json</c> have every key; a test compares the Dutch ones with these.
/// </summary>
public static class AssignmentTexts
{
    // Reading the file (assignment.reason.*)
    public const string NotJson = "assignment.reason.notjson";
    public const string NotAssignment = "assignment.reason.notassignment";
    public const string Newer = "assignment.reason.newer";
    public const string Missing = "assignment.reason.missing";
    public const string WrongType = "assignment.reason.wrongtype";
    public const string UnknownField = "assignment.reason.unknownfield";
    public const string NoGoals = "assignment.reason.nogoals";
    public const string GoalType = "assignment.reason.goaltype";
    public const string DuplicateId = "assignment.reason.duplicateid";
    public const string Count = "assignment.reason.count";
    public const string Number = "assignment.reason.number";
    public const string ItemKind = "assignment.reason.itemkind";
    public const string NeverTags = "assignment.reason.nevertags";
    public const string Seed = "assignment.reason.seed";
    public const string Duration = "assignment.reason.duration";
    public const string EmptyGrading = "assignment.reason.emptygrading";

    // Checking against the scene (assignment.reason.*)
    public const string RemoverUnknown = "assignment.reason.removerunknown";
    public const string RemoverDuplicate = "assignment.reason.removerduplicate";
    public const string TagUnknown = "assignment.reason.tagunknown";
    public const string TagNotBool = "assignment.reason.tagnotbool";
    public const string SceneBroken = "assignment.reason.scenebroken";

    // The reasons of the grader (grade.*)
    public const string RemovedPass = "grade.removed.pass";
    public const string RemovedFail = "grade.removed.fail";
    public const string RemovedBusy = "grade.removed.busy";
    public const string WrongPass = "grade.wrong.pass";
    public const string WrongFail = "grade.wrong.fail";
    public const string WrongBusy = "grade.wrong.busy";
    public const string FallenPass = "grade.fallen.pass";
    public const string FallenFail = "grade.fallen.fail";
    public const string FallenBusy = "grade.fallen.busy";
    public const string ThroughputPass = "grade.throughput.pass";
    public const string ThroughputFail = "grade.throughput.fail";
    public const string ThroughputBusy = "grade.throughput.busy";
    public const string NeverPass = "grade.never.pass";
    public const string NeverFail = "grade.never.fail";
    public const string NeverBusy = "grade.never.busy";
    public const string NeverUnobserved = "grade.never.unobserved";
    public const string Fault = "grade.fault";
    public const string ScenarioName = "grade.scenario.name";
    public const string ScenarioPrefix = "grade.scenario.prefix";
    public const string PassedEverywhere = "grade.summary.passed";
    public const string KindLow = "grade.kind.low";
    public const string KindHigh = "grade.kind.high";
    public const string KindOther = "grade.kind.other";
    public const string KindAll = "grade.kind.all";
    public const string KindSeparator = "grade.kind.sep";

    // The report of a grading run (plan 84): the result of a student, the columns of the CSV and why a program was not graded (grade.*)
    public const string StatusPassed = "grade.status.passed";
    public const string StatusFailed = "grade.status.failed";
    public const string StatusDoesNotFit = "grade.status.nofit";
    public const string StatusDoesNotCompile = "grade.status.nocompile";
    public const string StatusUnreadable = "grade.status.unreadable";
    public const string CsvStudent = "grade.csv.student";
    public const string CsvResult = "grade.csv.result";
    public const string CsvScenarios = "grade.csv.scenarios";
    public const string CsvReason = "grade.csv.reason";
    public const string CsvWithGrading = "grade.csv.with.grading";
    public const string CsvWithPractice = "grade.csv.with.practice";
    public const string CsvGoalReason = "grade.csv.goalreason";
    public const string DoesNotFit = "grade.submission.nofit";
    public const string DoesNotFitGone = "grade.submission.nofit.gone";
    public const string DoesNotFitNew = "grade.submission.nofit.new";
    public const string DoesNotFitRenamed = "grade.submission.nofit.renamed";
    public const string DoesNotFitType = "grade.submission.nofit.type";
    public const string DoesNotFitMore = "grade.submission.nofit.more";
    public const string DoesNotCompile = "grade.submission.nocompile";
    public const string DoesNotCompilePlace = "grade.submission.nocompile.place";
    public const string DoesNotCompileMore = "grade.submission.nocompile.more";
    public const string Unreadable = "grade.submission.unreadable";

    // The command line and what a grading run says (grade.run.*)
    public const string RunArgumentMissing = "grade.run.argmissing";
    public const string RunArgumentSpeed = "grade.run.argspeed";
    public const string RunNoAssignment = "grade.run.noassignment";
    public const string RunSeveralAssignments = "grade.run.several";
    public const string RunNoScene = "grade.run.noscene";
    public const string RunAssignmentBroken = "grade.run.assignmentbroken";
    public const string RunNoSubmissions = "grade.run.nosubmissions";
    public const string RunSceneFails = "grade.run.scenefails";
    public const string RunReportFails = "grade.run.reportfails";
    public const string RunStudent = "grade.run.student";
    public const string RunDone = "grade.run.done";

    private static readonly IReadOnlyDictionary<string, string> DutchTexts = new Dictionary<string, string>
    {
        [NotJson] = "Het bestand is geen geldige JSON: {0}",
        [NotAssignment] = "Dit is geen opdrachtbestand.",
        [Newer] = "Deze opdracht is gemaakt met een nieuwere versie (formaat {0}); deze app leest tot en met formaat {1}.",
        [Missing] = "Het veld ‘{0}’ ontbreekt of is leeg.",
        [WrongType] = "Het veld ‘{0}’ heeft een waarde van het verkeerde soort.",
        [UnknownField] = "Het veld ‘{0}’ kent deze versie niet. Controleer de spelling.",
        [NoGoals] = "De opdracht heeft geen doelen. Zet er minstens één in ‘goals’.",
        [GoalType] = "Het doel ‘{0}’ heeft een onbekend soort: ‘{1}’. Kies removed, wrong, fallen, throughput of never.",
        [DuplicateId] = "Twee doelen hebben dezelfde id: ‘{0}’.",
        [Count] = "Het veld ‘{0}’ moet een geheel getal zijn van {1} of meer.",
        [Number] = "Het veld ‘{0}’ moet een getal zijn groter dan 0.",
        [ItemKind] = "Het veld ‘{0}’ noemt de soort ‘{1}’; die bestaat niet. Kies low, high of other.",
        [NeverTags] = "Het doel ‘{0}’ (never) heeft minstens twee verschillende tags nodig.",
        [Seed] = "Het veld ‘{0}’ moet een geheel getal zijn van {1} tot en met {2}, zoals de seed van een emitter.",
        [Duration] = "Het veld ‘{0}’ moet een aantal seconden zijn, meer dan 0 en hoogstens {1}.",
        [EmptyGrading] = "Het veld ‘grading’ is leeg. Zet er minstens één scenario in, of laat het veld weg om met ‘practice’ na te kijken.",
        [RemoverUnknown] = "Doel ‘{0}’: de scène heeft geen remover met de naam ‘{1}’. Removers in de scène: {2}.",
        [RemoverDuplicate] = "De scène heeft meer dan één remover met de naam ‘{0}’; hun cijfers zouden samenvallen. Geef ze een eigen naam.",
        [TagUnknown] = "Doel ‘{0}’: de scène heeft geen tag ‘{1}’.",
        [TagNotBool] = "Doel ‘{0}’: ‘{1}’ is een tag met een geheel getal en kan niet aan of uit zijn.",
        [SceneBroken] = "De tags van de scène zijn niet te bepalen: {0}",
        [RemovedPass] = "Remover ‘{0}’ kreeg {1} {2}; minstens {3} gevraagd.",
        [RemovedFail] = "Remover ‘{0}’ kreeg {1} {2}; er moeten er minstens {3} zijn.",
        [RemovedBusy] = "Remover ‘{0}’ kreeg tot nu toe {1} van de {3} {2}.",
        [WrongPass] = "Remover ‘{0}’ kreeg {1} {2}; er mogen er hooguit {3} zijn.",
        [WrongFail] = "Remover ‘{0}’ kreeg {1} {2}; er mogen er hooguit {3} zijn.",
        [WrongBusy] = "Remover ‘{0}’ kreeg tot nu toe {1} {2}; er mogen er hooguit {3} zijn.",
        [FallenPass] = "Gevallen items: {0} (hooguit {1} toegestaan).",
        [FallenFail] = "Er zijn {0} items gevallen; er mogen er hooguit {1} zijn.",
        [FallenBusy] = "Tot nu toe {0} items gevallen (hooguit {1} toegestaan).",
        [ThroughputPass] = "Doorvoer: {0:0.#} per minuut (minstens {1:0.#} gevraagd).",
        [ThroughputFail] = "De doorvoer was {0:0.#} per minuut; er moet minstens {1:0.#} zijn.",
        [ThroughputBusy] = "Tot nu toe {0:0.#} per minuut (minstens {1:0.#} gevraagd).",
        [NeverPass] = "{0} stonden nooit tegelijk aan.",
        [NeverFail] = "{0} stonden tegelijk aan, voor het eerst na {1:0.0} s (in {2} ticks).",
        [NeverBusy] = "Tot nu toe stonden {0} nooit tegelijk aan.",
        [NeverUnobserved] = "Van {0} is niets waargenomen, dus dit doel is niet te controleren.",
        [Fault] = "De PLC ging in FOUT ({0}); dan haalt geen enkel doel het.",
        [ScenarioName] = "Scenario {0}",
        [ScenarioPrefix] = "{0}: {1}",
        [PassedEverywhere] = "Geslaagd in alle {0} scenario’s.",
        [KindLow] = "lage dozen",
        [KindHigh] = "hoge dozen",
        [KindOther] = "overige items",
        [KindAll] = "items",
        [KindSeparator] = " en ",
        [StatusPassed] = "Geslaagd",
        [StatusFailed] = "Niet geslaagd",
        [StatusDoesNotFit] = "Past niet",
        [StatusDoesNotCompile] = "Compileert niet",
        [StatusUnreadable] = "Niet te lezen",
        [CsvStudent] = "Leerling",
        [CsvResult] = "Uitslag",
        [CsvScenarios] = "Nagekeken met",
        [CsvReason] = "Reden",
        [CsvWithGrading] = "scenario’s: {0}",
        [CsvWithPractice] = "oefenscenario (de opdracht heeft geen eigen scenario’s om na te kijken)",
        [CsvGoalReason] = "{0}: {1}",
        [DoesNotFit] = "Het programma past niet bij de I/O van deze scène: {0}.",
        [DoesNotFitGone] = "ontbreekt in de scène: {0}",
        [DoesNotFitNew] = "nieuw in de scène: {0}",
        [DoesNotFitRenamed] = "andere naam: {0}",
        [DoesNotFitType] = "ander type: {0}",
        [DoesNotFitMore] = "{0} (+{1})",
        [DoesNotCompile] = "Het programma compileert niet: {0}",
        [DoesNotCompilePlace] = "{0}, regel {1}: {2}",
        [DoesNotCompileMore] = "{0} (en nog {1} andere)",
        [Unreadable] = "Het bestand is niet te lezen: {0}",
        [RunArgumentMissing] = "Het nakijken heeft {0} nodig.",
        [RunArgumentSpeed] = "De snelheid ‘{0}’ is geen getal van 0,25 tot en met 100.",
        [RunNoAssignment] = "Geen opdrachtbestand (.fsassignment.json) gevonden in ‘{0}’ of in de map erboven.",
        [RunSeveralAssignments] = "Meer dan één opdrachtbestand gevonden: {0}. Kies er één.",
        [RunNoScene] = "De scène bij de opdracht ontbreekt: {0}",
        [RunAssignmentBroken] = "De opdracht ‘{0}’ is niet te gebruiken: {1}",
        [RunNoSubmissions] = "Geen programma’s (.fsplc.json) gevonden in ‘{0}’.",
        [RunSceneFails] = "De scène van de opdracht kan niet draaien: {0}",
        [RunReportFails] = "Het rapport ‘{0}’ kon niet worden geschreven: {1}",
        [RunStudent] = "{0}: {1}",
        [RunDone] = "Klaar: {0} programma’s nagekeken, {1} geslaagd. Rapport: {2}",
    };

    /// <summary>Every key of the problems of reading and checking a file.</summary>
    public static readonly IReadOnlyList<string> ProblemKeys = DutchTexts.Keys.Where(key => key.StartsWith("assignment.", StringComparison.Ordinal)).ToArray();

    /// <summary>Every key of the grader's texts: the reasons, the names of the kinds and of the scenarios.</summary>
    public static readonly IReadOnlyList<string> GradeKeys = DutchTexts.Keys.Where(key => key.StartsWith("grade.", StringComparison.Ordinal)).ToArray();

    /// <summary>The Dutch text of a key, with the placeholders as they are.</summary>
    public static string Dutch(string key) => DutchTexts.TryGetValue(key, out string? text) ? text : key;

    /// <summary>The text for a key in the language of the app, with the placeholders filled in.</summary>
    public static string Format(string key, object?[] args) => Strings.Or(key, Dutch(key), args);
}
