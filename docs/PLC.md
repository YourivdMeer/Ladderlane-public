# PLC — de ingebouwde PLC (in opbouw)

Ladderlane heeft een eigen PLC-runtime in de app: een programma in Structured Text (ST) dat in dezelfde tick als de physics wordt uitgevoerd, zonder poort, zonder thread en zonder CODESYS. Dit is een leer- en oefentool; de runtime is eigen werk en geen kopie van een bestaand product.

**Stand:** de ingebouwde PLC heeft een programmeervenster (knop *PLC-programma*, zie hieronder). Programmeren gaat nu in Structured Text; de andere talen en de functieblokken komen in latere stappen. Zonder venster kan een programma ook via de zelftest worden geladen (`--selftest=plc:50 --st-plc`, zie [TESTING.md](TESTING.md)).

## Een programma

Eén `PROGRAM` met (`END_PROGRAM` mag ontbreken, zoals in CODESYS) een `VAR`-blok en de opdrachten. Een voorbeeld dat de MVP-scène sorteert staat in `src/FactorySim.App/plc/voorbeelden/nl/sorteren.st`, en in het Engels in `en/sorting.st` (dezelfde code, ander commentaar).

```
PROGRAM Sorteren
VAR
    bRun : BOOL;
END_VAR

IF IO.iStop THEN
    bRun := FALSE;
ELSIF IO.iStart THEN
    bRun := TRUE;
END_IF
IO.oConveyor := bRun;
END_PROGRAM
```

## Wat werkt

- **Opdrachten**: `:=`, `IF`/`ELSIF`/`ELSE`, `CASE` (met bereiken en `ELSE`), `FOR` (met `BY`), `WHILE`, `REPEAT`, `EXIT`, `RETURN`.
- **Types**: `BOOL`, `SINT`, `INT`, `DINT`, `USINT`, `UINT`, `UDINT`, `BYTE`, `WORD`, `DWORD`, `REAL`, `LREAL`, `TIME`. Rekenen loopt rond zoals in een echte PLC (een `INT` die over 32767 gaat, komt negatief uit).
- **Operatoren**: `+ - * / MOD **`, vergelijkingen, `AND OR XOR NOT`, haakjes.
- **Arrays**: `ARRAY [a..b] OF type`, ook met twee of drie dimensies (`ARRAY [1..3, 0..4] OF INT`) en met beginwaarden (`:= [1, 2, 3]`, of `[3(0)]` voor drie keer 0). De grenzen zijn vaste gehele getallen (een constante mag) en een array heeft hooguit 4096 plaatsen. Een element is `a[2]`, `m[i, j]` of `s[1].x`; de index is een uitdrukking. Een index buiten de grenzen stopt de PLC met `R002` (met het programma, de regel en de index); een vaste index buiten de grenzen is al bij *Controleren* een fout (`T047`). Een array van structuren werkt, ook met een index die pas tijdens het draaien bekend is (`ap[i].x`). Een array in een instantie van een functieblok werkt ook; een hele array kopieert met `:=` naar een array van hetzelfde type. Een array van arrays, een array van functieblokken, en een array als parameter, argument of uitkomst van een functie of een blok kunnen nog niet.
- **Bit-toegang**: `w.3` leest of schrijft één bit van een `BYTE`, `WORD`, `DWORD` of een geheel getal (`SINT` tot en met `UDINT`); schrijven laat de andere bits staan. Een bitnummer dat het type niet heeft (`b.8` bij een `BYTE`) is een fout (`T056`), en bij een `BOOL`, `REAL` of `TIME` is bit-toegang een fout (`T055`). Ook `a[i].3` en `s.w.3` werken.
- **Globale variabelen**: een project kan lijsten met globale variabelen hebben (`VAR_GLOBAL`, ook `VAR_GLOBAL CONSTANT`), naast de lijst `IO` van de scène. Een variabele van een lijst is in elk programma, functieblok en elke functie te gebruiken, met de naam van de lijst ervoor (`Globaal.nTeller`) of zonder (`nTeller`); staat dezelfde naam in twee lijsten, dan moet de lijst ervoor (`T042`). Een lokale variabele met dezelfde naam wint (`W001`). Een lijst mag niet `IO` heten (`T043`) en niet de naam hebben van een eenheid, een datatype, een andere lijst of een variabele (`T044`); in een lijst staan alleen `VAR_GLOBAL`-blokken (`T045`). Een constante van een lijst kun je niet schrijven; ze mag een beginwaarde of de grens van een array zijn, in dezelfde lijst, in een lijst die later in het project staat (de lijsten worden in de volgorde van het project gemaakt) en in een programma. `VAR_EXTERNAL naam : type;` zegt dat een eenheid een bestaande globale variabele gebruikt en controleert dat hij bestaat (`T057`) en hetzelfde type heeft (`T058`); het mag, maar hoeft niet. Structuren en arrays werken in een lijst; een functieblok in een lijst kan nog niet. Een lijst is een eigen eenheid van het project en staat in het programmabestand (versie 4); het programmeervenster krijgt er in een latere stap een eigen plek voor. De waarden van de lijsten staan nog niet in het tabblad *Live waarden*.
- **Standaardfuncties** (eigen implementaties): `ABS`, `SQRT`, `MIN`, `MAX`, `LIMIT`, `SEL`, `MUX`, `TRUNC`, `SHL`, `SHR`, `ROL`, `ROR` en de omzettingen `x_TO_y`. Een omzetting die een waarde kleiner maakt, schrijf je zelf uit (`INT_TO_SINT(…)`); anders waarschuwt de PLC.
- **Commentaar**: `(* … *)` en `// …`.
- **Tijdelijke variabelen**: een `VAR_TEMP`-blok werkt; de variabelen beginnen elke scan opnieuw met hun beginwaarde. Een `VAR_IN_OUT`-blok in `PLC_PRG` gedraagt zich als `VAR` (de melding `W005` zegt dat).

## Wat nog niet werkt

Dit geeft een melding met de code `N…`:

| Code | Betekenis |
|------|-----------|
| `N001` | Komt in een latere versie: `CONTINUE`, `VAR_EXTERNAL CONSTANT`, een functieblok in een lijst met globale variabelen, een array van functieblokken. |
| `N002` | Niet ondersteund en niet gepland: `STRING`, `WSTRING`, `LINT`, `ULINT`, `LWORD`, datum- en tijdtypes, een array van arrays, een array als parameter, argument of uitkomst, een hele structuur met een index die pas tijdens het draaien bekend is (`ap[i] := x`; een veld ervan, `ap[i].x`, mag wel), een beginwaarde bij een array van structuren. |
| `N003` | Een standaardblok van de norm dat de ingebouwde PLC niet heeft en ook niet krijgt: `RTC`, `SEMA`. De tien blokken die er wel zijn (zie hieronder) geven deze melding niet meer. |
| `N004` | `AT %…`-adressen: de koppeling loopt via de `IO.`-variabelen. |
| `N005` | Een `STRUCT` of een opsomming die in een `VAR`-blok staat: zet hem in een eigen datatype (`TYPE … END_TYPE`) en gebruik de naam daarvan. |

## De standaardblokken

De ingebouwde PLC heeft tien standaardblokken: de timers `TON`, `TOF` en `TP`, de tellers `CTU`, `CTD` en `CTUD`, de flankdetectoren `R_TRIG` en `F_TRIG` en de geheugens `SR` (set wint) en `RS` (reset wint). Een blok gebruik je zoals een eigen functieblok: declareer een instantie in een `VAR`-blok (`tonPush : TON;`) en roep die elke scan aan met de ingangen (`tonPush(IN := bStart, PT := T#3S);`); de uitgangen lees je met een punt erachter (`tonPush.Q`, `tonPush.ET`). De toestand die een blok voor zichzelf bijhoudt is niet te lezen (`T023`).

- **Tijd** komt alleen van de klok van de PLC (ticks van 1/120 s), nooit van de klok van de pc: `T#3S` is over na precies 360 ticks, bij elke tijdschaal, en in pauze loopt er geen tick en dus geen timer. `ET` loopt in hele milliseconden en blijft op `PT` staan; `Q` van een `TON` is waar in de eerste scan waarin `ET` gelijk is aan `PT`. De `PT` wordt in elke scan gelezen, dus een andere `PT` werkt meteen.
- **Tellers** tellen stijgende flanken (niet de tijd dat een ingang waar is) en blijven binnen het bereik van `INT`: ze lopen niet om.
- **`R_TRIG`** geeft een flank in de eerste scan als `CLK` dan al waar is; **`F_TRIG`** niet.
- Een eenheid van het project mag niet heten als een standaardblok (`T059`), en `TON(IN := x)` zonder instantie geeft `T060`. Een instantie in een lijst met globale variabelen of in een array kan nog niet (`N001`), in een structuur, een functie of `VAR_TEMP` ook niet (`N002`), net als bij een eigen functieblok.

De volledige beschrijving van elk blok komt in een latere versie van deze handleiding en in het programmeervenster.

## De IO-variabelen

De scène bepaalt welke variabelen er zijn. Elke tag met een aansluiting wordt een variabele van de lijst `IO`: een ingang (sensor, van de scène naar de PLC) heet `IO.i…`, een uitgang (actuator, van de PLC naar de scène) `IO.o…`. De namen zijn die van de IO-lijst in de app (`Exporteer GVL`), bijvoorbeeld `IO.iAtPusher` en `IO.oConveyor`. Schrijven naar een ingang is een fout. Een analoge tag is een `INT`; een uitgang buiten het bereik van zijn tag wordt afgekapt (dat is geen fout).

## De scan en de klok

- Eén scan per tick (120 per seconde bij 1×), direct na het publiceren van de sensoren. De uitgangen worden in dezelfde tick vastgeklikt, dus een flank van een sensor in tick *n* geeft de uitgang in tick *n*.
- Er wordt alleen gescand als de simulatietijd loopt: **pauze bevriest de PLC**, *Stap* is precies één scan, en op ×4 zijn het vier keer zoveel scans per seconde.
- Een reset van de scène is een **koude start**: alle variabelen op hun beginwaarde en de klok op nul.
- De PLC-klok telt ticks en is dus de simulatietijd, niet de klok van je pc.

## De waakhond

Een scan die te lang duurt wordt gestopt: na een miljoen opdrachten, of na 50 ms rekentijd. Ook een deling door nul stopt de PLC. Hij blijft dan in **FOUT** staan en houdt zijn laatste uitgangen vast, tot een koude start. De fout wordt één keer geteld op de koppeling.

## De meldingen

Elke melding heeft een code, een regel en een kolom, en een tekst in het Nederlands en het Engels. Een ontbrekende `;` (of `)`, `THEN`, `DO`, `OF`) wordt gemeld op de regel waar hij mist, direct achter wat ervoor staat (en dus voor een eventueel commentaar), niet op de regel eronder, met een tekst die alleen zegt wat er ontbreekt: *Hier ontbreekt ‘;’* (Engels: *‘;’ is missing here*). De letter zegt de soort:

| Letter | Soort | Voorbeelden |
|--------|-------|-------------|
| `S` | Syntaxis (lezen van de tekst) | `S001` verwacht een teken, en hier staat iets anders · `S007` een afsluitend teken ontbreekt (`;`, `)`, `THEN`, `DO`, `OF`) · `S101` een teken dat niet in ST hoort · `S102` een commentaar dat niet sluit · `S105` geen geldige tijd |
| `T` | Typen en namen (binder) | `T001` onbekende naam, met een suggestie · `T002` niet gedeclareerd · `T005` schrijven naar een ingang · `T011` voorwaarde is geen `BOOL` · `T016` `EXIT` buiten een lus · `T042` een naam die in twee globale lijsten staat · `T047` een vaste index buiten de grenzen van de array |
| `N` | Nog niet ondersteund | zie de tabel hierboven |
| `W` | Waarschuwing | `W001` lokale variabele verbergt een globale · `W002` nergens gebruikt · `W004` versmallen kan een waarde veranderen |
| `R` | Tijdens het draaien | `R001` deling door nul · `R002` index buiten de grenzen van een array · `R003` te veel stappen in één scan · `R004` scan te langzaam |

Een programma met een fout (`S`, `T` of `N`) start niet; een waarschuwing mag.

## Het programmeervenster

De knop **PLC-programma** (een toetsenbordicoon, met de tooltip *PLC-programma*) staat rechtsboven in de 3D-weergave, boven de knop *Focus* (naast de knop die het bedieningspaneel losmaakt, als die er is). Hij opent het programmeervenster, of haalt het naar voren als het al open is. Dezelfde actie staat in het PLC-venster (de knop *PLC: …* in de werkbalk) als derde rij, *Eigen programma (ingebouwde PLC)*. De PLC start nooit vanzelf: openen is alleen kijken en typen.

Het programmeervenster is een eigen venster van Windows, dus je kunt het naar een tweede scherm slepen. Plek, grootte en scherm worden onthouden, en was het venster open bij het afsluiten, dan gaat het bij de volgende start weer open. Heb je één scherm, kies dan *Project ▾ → Venster in het hoofdvenster*: hetzelfde venster, zwevend binnen het hoofdvenster. Sluit je het venster, dan loopt de PLC gewoon door.

Links staat de boom *Project* (`PLC_PRG` en *I/O uit de scène*), in het midden de declaratie en de body van de geopende eenheid met kleuren, onderaan de tabbladen *Meldingen* en *Live waarden*, en onder de statusbalk met de cursor, de toestand van de PLC (STOP, RUN of FOUT, het aantal scans en de duur van een scan) en de toestand van de simulatie. In de werkbalk van het venster staan het bedieningspaneel en de simulatieknoppen (*Run*, *Pauze*, *Stap*, *Reset*): ze doen hetzelfde als die in het hoofdvenster.

### Van programma naar draaiende scène

1. Schrijf het programma in `PLC_PRG`. Na een halve seconde zonder typen wordt het gecontroleerd; een fout krijgt een teken in de rand, en *Meldingen* noemt de regel (een klik zet de cursor erheen). Typ `IO.` voor de lijst met variabelen van de scène.
2. **Controleren** (F7) compileert alleen en toont de meldingen.
3. **Laden en starten** (F5) controleert, schakelt van *Ontwerpen* naar *Simuleren*, zet de simulatie terug, laadt het programma met een koude start, zet de PLC op RUN en start de simulatie. Is er een andere verbinding open (Modbus of de test-PLC), dan vraagt het venster eerst of die verbroken mag worden. Heeft het programma een fout, dan verandert er niets.
4. **Stoppen** (Shift+F5) zet de PLC op STOP en schakelt de uitgangen uit, zoals een PLC in STOP. De simulatie blijft zoals ze is.
5. Typ je terwijl het draait, dan loopt het geladen programma door en zegt de statusbalk *gewijzigd, nog niet geladen*. Een volgende *Laden en starten* zet alles terug en draait de nieuwe versie. Online wijzigen, met behoud van waarden, bestaat nog niet.

**Stap** (F10) is één tick vooruit, alleen in pauze, en is dus precies één scan.

### Live waarden, schrijven en forceren

Zolang er een programma geladen is, staan er waarden bij de code: achter elke regel van de body de variabelen van die regel (`bRun = TRUE`), en achter elke declaratie de waarde. Getallen en tijden staan in de notatie van de code (`1.5`, `T#2s300ms`). Het tabblad *Live waarden* toont alle variabelen van de geopende eenheid en de I/O, met bij een uitgang ook de waarde van de tag (en *afgekapt op 100* als die verschilt).

- **Schrijven**: dubbelklik op een eigen variabele, typ een waarde in IEC-notatie. De waarde geldt aan het begin van de volgende scan.
- **Forceren**: dubbelklik op een I/O-variabele om de tag vast te zetten op een waarde; *Loslaten* haalt de force weg. De force staat ook in het tabblad *Tags* van het hoofdvenster.
- Staat de PLC in FOUT, dan kun je niets schrijven; laad het programma opnieuw.

### Als de scène verandert

De variabelen `IO.…` komen uit de scène. Voeg je in *Ontwerpen* een onderdeel toe, haal je er een weg of geef je er een andere naam, dan zegt een balk boven de editor *De scène is veranderd: 1 nieuw, 1 weg, 1 hernoemd*, en de tabel *I/O uit de scène* markeert wat nieuw is, wat weg is (met de regels waar het gebruikt wordt) en wat hernoemd is. Bij een hernoeming vervangt de knop *Vervang in het programma* de oude naam door de nieuwe, in de code en niet in het commentaar. Compileert het geladen programma nog tegen de nieuwe scène, dan blijft de PLC in RUN (met een koude start); zo niet, dan gaat hij naar STOP en zegt de statusbalk van het hoofdvenster *PLC: fout na wijziging van de scène*.

### Het programma bewaren

Het programma staat in een eigen bestand naast de scène: `<scène>.fsplc.json`, in dezelfde map als `<scène>.fsscene.json`. Het scènebestand zelf verandert er nooit door; een scène waarvoor je geen programma maakte, krijgt geen programmabestand.

- *Project ▾ → Opslaan* (Ctrl+S) bewaart de scène en het programma samen. *Exporteren…*, *Importeren…* en het automatisch opslaan nemen het programma mee, en *Openen* laadt het programma met dezelfde naam. Een programmabestand dat niet te lezen is, geeft een melding; de scène opent gewoon.
- *Project ▾ → Programma openen…* laadt een ander programmabestand in de huidige scène (met een vraag als er niet-opgeslagen code staat). De I/O-tabel laat zien wat niet past. Bij het volgende *Opslaan* wordt het het programma van deze scène.
- *Project ▾ → Programma opslaan als…* schrijft een kopie naar een plek naar keuze; de koppeling met de scène blijft.
- *Project ▾ → Voorbeeld invoegen* zet een voorbeeldprogramma dat bij de scène past in `PLC_PRG` (voor de MVP-scène: sorteren). De voorbeelden zitten in de zip, in de taal van de app: een map per taal in `plc/voorbeelden/`; een taal zonder eigen voorbeelden krijgt de Engelse.

### Naar CODESYS

*Project ▾ → Exporteren als ST…* schrijft één `.st`-bestand met de declaratie en de body, met een kop die zegt dat het uit Ladderlane komt. Samen met de GVL uit de IO-lijst (*Exporteer GVL*) is het in CODESYS te plakken. *Importeren uit ST…* leest zo'n bestand terug in `PLC_PRG`, na een vraag als er al code staat. Voor nu gaat alleen `PLC_PRG` mee.

### Sneltoetsen in het programmeervenster

| Toets | Doet |
|-------|------|
| F7 | Controleren |
| F5 | Laden en starten |
| Shift+F5 | Stoppen |
| F10 | Stap (één tick vooruit, in pauze) |
| Ctrl+S | Opslaan (scène en programma) |

Ze staan ook in *Help ▾ → Sneltoetsen en muis*. Toetsen die je in het programmeervenster typt, bereiken het hoofdvenster niet: een `.` in de code doet dus geen *Stap*.

### Nog niet nagelopen met de hand

Muis en toetsenbord in het venster, het venster op een tweede scherm met een andere schaal (DPI) en het beeld met twee vensters op een groot scherm zijn met zelftests alleen zover te controleren als een venster zonder muis kan; ze zijn nog niet door een mens uitgeprobeerd.

## Nakijken zonder venster (plan 84)

Een map met programma's (`.fsplc.json`, zoals *Opslaan* ze naast de scène zet) kan worden nagekeken tegen een opdracht, zonder dat er een venster opengaat: `Nakijken.bat` in de zip, of de commandoregel `Ladderlane.exe --headless -- --grade --submissions=<map> --report=<rapport.csv>`. Het formaat van de opdracht, de seeds, het CSV-bestand en de exitcodes staan in [SCENES.md](SCENES.md) onder *Nakijken zonder venster*.

Voor de ingebouwde PLC betekent dat:

- **Dezelfde weg als in de app.** Elk programma wordt geladen zoals *Laden en starten* dat doet: eerst de controle van *Controleren*, dan een koude start, één scan per simulatietick. Er is geen tweede manier om een programma te draaien. Alles wat in het programmeervenster werkt, werkt dus ook hier; wat daar een foutmelding geeft, geeft hier *Compileert niet* met de eerste fout.
- **Eerst past het, dan loopt het.** Het bestand onthoudt de I/O van de scène bij de laatste *Laden* (`io`). Wijkt die af van de I/O van de scène van de opdracht (een naam die anders is, een variabele die ontbreekt of nieuw is, een ander type), dan is de uitslag *Past niet* en staat in het rapport wat er schort; het programma loopt dan niet. Een bestand zonder `io` wordt niet gecontroleerd en gaat meteen naar de controle.
- **FOUT is een zakkende uitslag.** Gaat de PLC tijdens een run in FOUT (de waakhond, een deling door nul), dan eindigt die run meteen en faalt elk doel met de foutcode als reden. Het volgende scenario begint weer met een koude start.
- **De leerling hoeft niets te drukken.** De Start-knop wordt door het nakijken ingedrukt (van 1,0 s tot 1,3 s simulatietijd, als het scenario `start` aan heeft); een programma dat op de Start-knop wacht, moet dus de variabele van de vaste tag gebruiken, zoals het voorbeeld *sorteren* doet.
- **Zelfde programma, zelfde uitslag.** Elke run begint van niets, en de ingebouwde PLC draait in de pas met de simulatie (één scan per tick van 1/120 s), niet op de klok. De uitslag hangt dus niet af van hoe snel het nakijken gaat (zie *Nakijken: hoe snel* in [TROUBLESHOOTING.md](TROUBLESHOOTING.md)). Twee uitzonderingen. De waakhond rekent met echte tijd (50 ms per scan). Een programma met een lange scan op een zeer trage of zwaar belaste pc kan daardoor in FOUT gaan waar het op een andere pc slaagt; een gewoon leerlingenprogramma komt daar niet in de buurt. De tweede uitzondering is de simulatie-tag *Sim reset* (alleen als de scène hem aan heeft): die blijft na een reset 1 s echte tijd hoog, bij ×32 dus 32 s simulatietijd. Een programma dat hem leest, kan bij een andere snelheid een andere uitslag geven; de testopdracht heeft hem niet.

## Beperkingen

De ingebouwde PLC opent geen netwerkpoort en is bedoeld voor oefenen, niet voor een echte installatie. De standaardfuncties zijn eigen werk (zie [SECURITY.md](SECURITY.md)).
