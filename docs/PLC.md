# PLC — de ingebouwde PLC (in opbouw)

Ladderlane heeft een eigen PLC-runtime in de app: een programma in Structured Text (ST) dat in dezelfde tick als de physics wordt uitgevoerd, zonder poort, zonder thread en zonder CODESYS. Dit is een leer- en oefentool; de runtime is eigen werk en geen kopie van een bestaand product.

**Stand:** de ingebouwde PLC heeft een programmeervenster (knop *PLC-programma*, zie hieronder). Programmeren gaat nu in Structured Text; de andere talen en de functieblokken komen in latere stappen. Zonder venster kan een programma ook via de zelftest worden geladen (`--selftest=plc:50 --st-plc`, zie [TESTING.md](TESTING.md)).

## Een programma

Eén `PROGRAM` met (`END_PROGRAM` mag ontbreken, zoals in CODESYS) een `VAR`-blok en de opdrachten. Een voorbeeld dat de MVP-scène sorteert staat in `src/FactorySim.App/plc/voorbeelden/sorteren.st`.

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
- **Standaardfuncties** (eigen implementaties): `ABS`, `SQRT`, `MIN`, `MAX`, `LIMIT`, `SEL`, `MUX`, `TRUNC`, `SHL`, `SHR`, `ROL`, `ROR` en de omzettingen `x_TO_y`. Een omzetting die een waarde kleiner maakt, schrijf je zelf uit (`INT_TO_SINT(…)`); anders waarschuwt de PLC.
- **Commentaar**: `(* … *)` en `// …`.

## Wat nog niet werkt

Dit geeft een melding met de code `N…`:

| Code | Betekenis |
|------|-----------|
| `N001` | Komt in een latere versie: `FUNCTION`, `FUNCTION_BLOCK`, `TYPE`, `ARRAY`, `STRUCT`, opsommingen, `VAR_IN_OUT`, `VAR_EXTERNAL`, `VAR_TEMP`, bit-toegang, `CONTINUE`. |
| `N002` | Niet ondersteund en niet gepland: `STRING`, `WSTRING`, `LINT`, `ULINT`, `LWORD`, datum- en tijdtypes. |
| `N003` | Een standaardblok dat nog ontbreekt: `TON`, `TOF`, `TP`, `R_TRIG`, `F_TRIG`, `CTU`, `CTD`, `CTUD`, `SR`, `RS`. |
| `N004` | `AT %…`-adressen: de koppeling loopt via de `IO.`-variabelen. |

Zonder `TON` is er nog geen tijdbewaking in een programma; tel in plaats daarvan scans (de klok loopt in ticks).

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
| `T` | Typen en namen (binder) | `T001` onbekende naam, met een suggestie · `T002` niet gedeclareerd · `T005` schrijven naar een ingang · `T011` voorwaarde is geen `BOOL` · `T016` `EXIT` buiten een lus |
| `N` | Nog niet ondersteund | zie de tabel hierboven |
| `W` | Waarschuwing | `W001` lokale variabele verbergt een globale · `W002` nergens gebruikt · `W004` versmallen kan een waarde veranderen |
| `R` | Tijdens het draaien | `R001` deling door nul · `R003` te veel stappen in één scan · `R004` scan te langzaam |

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
- *Project ▾ → Voorbeeld invoegen* zet een voorbeeldprogramma dat bij de scène past in `PLC_PRG` (voor de MVP-scène: sorteren). De voorbeelden zitten in de zip.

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

## Beperkingen

De ingebouwde PLC opent geen netwerkpoort en is bedoeld voor oefenen, niet voor een echte installatie. De standaardfuncties zijn eigen werk (zie [SECURITY.md](SECURITY.md)).
