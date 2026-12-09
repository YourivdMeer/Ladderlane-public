# ARCHITECTURE

Dit document beschrijft wat gebouwd wordt en is leidend voor de code.

De app heet Ladderlane. De code heet intern nog `FactorySim`: de namespaces, de assemblies, de solution en de namen van de bestandsformaten zijn niet mee veranderd.

## Overzicht

Eén simulatiekern, twee manieren om er een PLC aan te hangen. Beide routes implementeren dezelfde interface (`IPlcLink`), zodat scène, tags en UI niet weten welke PLC er draait.

```mermaid
flowchart TB
    subgraph APP["App — Godot 4 (.NET) + C#"]
        direction TB
        subgraph GD["FactorySim.App (Godot)"]
            SCENE["Scène + parts<br/>Emitter · Conveyor · PhotoEye · Pusher · Remover"]
            UI["UI<br/>werkbalk · tags · I/O-lijst · library · eigenschappen"]
        end
        subgraph CORE["FactorySim.Core (geen Godot)"]
            TS["TagStore<br/>dubbele buffer"]
            TM["TagMap<br/>tagmap.json"]
            SC["SimController<br/>Stopped · Running · Paused"]
            IF["IPlcLink"]
            MB["ModbusTcpLink<br/>route A"]
            EM["EmbeddedPlcLink<br/>route C"]
            IF --- MB
            IF -.- EM
        end
        SCENE <--> TS
        UI <--> TS
        UI --> SC
        SC --> SCENE
        TS <--> IF
        TM --> IF
    end

    MB <-->|"Modbus TCP<br/>127.0.0.1"| PLC["CODESYS Control Win V3,<br/>Python fake-PLC<br/>of ingebouwde test-PLC"]
    EXP[".exp-export uit CoDeSys V2.3"] -.-> EM
```

## Componenten

| Component | Project | Verantwoordelijkheid |
|-----------|---------|----------------------|
| Parts (`Conveyor`, `Emitter`, `Remover`, `PhotoEye`, `Pusher`, `Box`) | App | Godot-nodes met physics. `Main` bindt ze op tagnaam (`TagNames`) aan de `TagStore`: sensoren schrijven tags, actuatoren lezen tags. Aparte `ISensor`/`IActuator`-interfaces volgen pas bij de scene editor |
| `SelfTest` | App | Onbeheerde run (`--selftest=…`) die de PLC speelt via tags en PASS/FAIL meldt |
| UI | App | `Shell` maakt de schermindeling (werkbalk, zijpanelen, onderpaneel, statusbalk); `Hud` vult de simulatieknoppen, de PLC-verbinding, de tag-tabel (live + force) en de I/O-lijst; `SceneEditor` vult de library en de eigenschappen |
| Editorlogica | Core | `IoList` (tags met hun onderdeel, filter, CSV), `SceneHistory` (undo/redo), `SceneOverlap`, `SceneSupports`, `ItemParams`, `AssetCatalog.Search` — alles met unit tests |
| `Tag`, `TagStore` | Core | Eén waarheid voor alle tagwaarden; thread-safe snapshots; force |
| `TagMap` | Core | Koppelt tags aan PLC-adressen/-variabelen; JSON in, CSV uit |
| `SimController` | Core | Simulatietoestand en reset; levert tag `Sim running` |
| `IPlcLink` | Core | `Connect()`, `Exchange(sensors) → actuators`, `Status`, statistiek |
| `ModbusTcpLink` | Core | Route A: Modbus TCP-client op een eigen thread |
| `ILockstepPlcLink`, `EmbeddedPlcLink`, `TickOrder` | Core | Route C: de ingebouwde PLC als link zonder thread en zonder poort; de simulatie scant hem één keer per tick (zie *Route C*). Route B (de V2.3-runtime) hergebruikt dezelfde koppeling |
| `TestApiServer`, `ApiRouter`, `MainThreadQueue` | Core | Lokale test-API (taak 21): HTTP op `127.0.0.1` via een eigen `TcpListener`-thread, token per start. De derde koppeling naast Modbus en (later) OPC UA, maar geen `IPlcLink`: hij bestuurt de app (`ISimControl`, geïmplementeerd door `Main`) in plaats van tags uit te wisselen. Tags lezen gaat rechtstreeks via `TagStore.Snapshot`; opdrachten die de scène raken via `MainThreadQueue`, die `Main._Process` elk frame leegt (time-out 5 s). Zie SECURITY.md |
| `ProductionStats`, `ItemClass` | Core | Productiecijfers van een run: per remover het aantal items per soort (laag, hoog, overig; één indeling, `ItemClasses.Of`, ook voor de tellers van de `Remover`), gevallen items, aan-tijd per actuator |
| `Assignments` (`AssignmentFile`, `NeverWatch`, `Grader`) | Core | Een opdracht naast de scène (`.fsassignment.json`) en de beoordelaar: ze rekenen met de cijfers van een run (`RunOutcome`) en geven per doel geslaagd, mislukt of nog bezig, met een reden. Zonder Godot en zonder eigen simulatie; wie een run doet levert de cijfers en, per tick, wat er van de `never`-tags is gezien |
| Fake-PLC | `tools/fake_plc` | Python Modbus-server met dezelfde I/O-indeling, voor integratietests |
| Ingebouwde test-PLC | `FactorySim.Core.Plc.TestPlc` | Dezelfde server in C# (plan 29), in de app gestart met de knop *Ingebouwde test-PLC*; eigen threads, alleen `127.0.0.1`, vrije poort |

Ontwerpregel: **alles wat zonder Godot kan, zit in Core** en is met `dotnet test` te testen. De Godot-laag bevat alleen wat physics, rendering of invoer nodig heeft.

## Tag-model

| Veld | Betekenis |
|------|-----------|
| `Name` | Unieke naam in de scène, bijv. `At pusher` |
| `Direction` | `Sensor` (app → PLC) of `Actuator` (PLC → app) |
| `Kind` | `Bool` (aan/uit, `BOOL`) of `Int` (16 bit met teken, `INT`; sinds taak 6) |
| `Value` / `Number` | Actuele waarde: een bit, of het getal op de lijn |
| `Scale`, `Unit`, `Min`, `Max` | Alleen `Int`: getal op de lijn = waarde in de simulatie × `Scale`; daarbuiten wordt afgeknepen op `Min`–`Max` en altijd op −32768–32767 |
| `Forced`, `ForcedValue` / `ForcedNumber` | Handmatige override; bij een sensor gaat de geforceerde waarde naar de PLC, bij een actuator overschrijft hij de PLC |

`TagMap`-regel per tag: tagnaam · Modbus-area + offset (route A) · IEC-adres of variabelenaam (route B) · CODESYS-variabelenaam (documentatie) · bij een `Int`-tag `kind`, `scale`, `unit`, `min`, `max`. Een regel zonder `kind` is `Bool`; zo laden oude scènes en `tagmap.json` ongewijzigd, en een scène zonder analoge tags wordt byte voor byte hetzelfde opgeslagen.

| Soort | Richting | Modbus-area | Function code | IEC-adres |
|-------|----------|-------------|---------------|-----------|
| `Bool` | Sensor (app → PLC) | Coil | FC15 | `%IX0.0` |
| `Bool` | Actuator (PLC → app) | Discrete input | FC02 | `%QX0.0` |
| `Int` | Sensor (app → PLC) | Holding register | FC16 | `%IW0` |
| `Int` | Actuator (PLC → app) | Input register | FC04 | `%QW0` |

Een register bevat het `INT` als two's complement (−1 is `0xFFFF`). Adressen worden per area toegekend: laagste vrije offset, bestaande adressen blijven staan; coil 0 en holding register 0 bestaan naast elkaar. Let op voor route B: `%IW0` en `%IX0.0` overlappen in IEC-zin (hetzelfde byte); dat speelt pas als spoor B een eigen procesbeeld krijgt.

**Adressen toekennen** (`SceneTags.Assign`). Drie rondes: eerst de opgeslagen adressen die de gebruiker zelf koos (`ownAddress`), dan de overige opgeslagen adressen, dan de nieuwe tags op de laagste vrije offset. Een eigen adres dat niet kan blijven (dubbel, buiten het bereik, verkeerd gebied) wordt automatisch en wordt gemeld; het toekennen gooit voor een adres nooit. Het bereik per gebied is wat in één Modbus-aanvraag past (coil 0–1967, discrete input 0–1999, holding register 0–122, input register 0–124). Het IEC-adres volgt altijd uit de offset. De naam van de PLC-variabele en de beschrijving blijven bij de tag, ook als het adres verschuift; elke naam is uniek zonder op hoofdletters te letten (een afgeleide naam krijgt zo nodig een cijfer erachter), en een zelf gekozen naam (`ownVariable`) is een geldige IEC-naam en geen gereserveerd woord. Een onderdeel hernoemen zet de regels van zijn tags over op de nieuwe namen, met hun adressen (`SceneTags.Rename`). De bewerkingen van de gebruiker staan in `IoAssignment` (pure functies op de lijst met tags).

**Eén store, twee soorten** (keuze bij taak 6). `TagStore` houdt naast de bool-arrays vier arrays met getallen bij (sensor werkend/gepubliceerd, actuator inbox/vastgeklikt), met dezelfde regels: publiceren bij `EndTick`, force en release. De bestaande aanroepen (`SensorNames`, `ActuatorNames`, `SnapshotSensors`, `ApplyActuators`) zien alleen de bool-tags, precies als vóór taak 6; elke zelftest en de koppeling blijven zo ongewijzigd. De getallen hebben eigen aanroepen: `AnalogSensorNames`, `SetSensorNumber`/`SetSensorValue`, `GetActuatorNumber`/`GetActuatorValue`, `SnapshotSensorNumbers`, `ApplyActuatorNumbers`, `Force(naam, int)`. Het alternatief, een tweede store voor getallen, zou elke plek die tags doorgeeft (scène, koppeling, UI, zelftest) twee stores laten meenemen en force/release en de tick op twee plaatsen laten synchroniseren; dat is afgewezen.

### Tags van de MVP-scène

| Tag | Richting | Modbus (route A) | IEC-adres (route B) | Variabele |
|-----|----------|------------------|---------------------|-----------|
| Start button | Sensor | Coil 0 | `%IX0.0` | `iStart` |
| Stop button | Sensor | Coil 1 | `%IX0.1` | `iStop` |
| At pusher | Sensor | Coil 2 | `%IX0.2` | `iAtPusher` |
| High box | Sensor | Coil 3 | `%IX0.3` | `iHighBox` |
| Pusher back | Sensor | Coil 4 | `%IX0.4` | `iPusherBack` |
| Pusher front | Sensor | Coil 5 | `%IX0.5` | `iPusherFront` |
| Sim running | Sensor | Coil 6 | `%IX0.6` | `iSimRunning` |
| Conveyor | Actuator | Discrete Input 0 | `%QX0.0` | `oConveyor` |
| Pusher | Actuator | Discrete Input 1 | `%QX0.1` | `oPusher` |
| Emitter | Actuator | Discrete Input 2 | `%QX0.2` | `oEmitter` |
| Run lamp | Actuator | Discrete Input 3 | `%QX0.3` | `oRunLamp` |

## Datastromen

Per physics tick (120 Hz, main thread), in `Main._PhysicsProcess`:
1. De sensorwaarden die de parts in de vorige tick hebben gemeten gaan naar `TagStore` (`SetSensor`), samen met de operator-knoppen en `Sim running`.
2. `TagStore.EndTick()` publiceert die sensorwaarden voor de PLC-link en klikt de laatste actuatorwaarden van de PLC vast.
3. De parts krijgen hun actuatorwaarden (`GetActuator`): band aan/uit, pusher, emitter.
4. Daarna draaien de parts en de physics-stap; de sensoren meten opnieuw.

Direct na stap 2 neemt `TagRecorder` (Core) de tick op met de simulatietijd, maar alleen als de simulatietijd verder is gegaan (Running of één *Stap*). De recorder bewaart alleen wijzigingen per tag (tijd, waarde als `int`, force), de laatste 10 minuten en hooguit een miljoen; wat wegvalt laat de stand op de grens achter (`Origin`). Lezen: `ValueAt`, `Changes`, `Edges`, `ToCsv`. Alles op de main thread. Het tabblad *Trace* (`TraceView`, `TraceCanvas`) tekent er alleen het zichtbare venster uit.

Na stap 3 krijgt `ProductionStats` (Core) dezelfde tick met de toename van de simulatietijd als `dt` en de stand van de actuator-tags; ook alleen als de simulatietijd verder ging, dus in pauze loopt de aan-tijd niet op. Emitters en removers melden hun items via events van `SceneView` (die overleven het opnieuw opbouwen van de scène); een item (`Box`) draagt zijn `SpawnTime`.

Sensoren lopen daardoor één tick (8,3 ms) achter op de physics. De PLC-link leest en schrijft alleen wat `EndTick` heeft vrijgegeven; de simulatie wacht nooit op de PLC en geen van beide kanten ziet een half geschreven tick.

**Analoge tags op de lijn**: de link neemt bits en getallen van dezelfde tick (`SnapshotSensorImage`), maar op de lijn zijn het twee aanvragen (FC15 en FC16), en terug ook (FC02 en FC04). Tussen die twee kan de PLC een scan draaien; binnen één area is de waarde wel altijd van één tick. De twee extra aanvragen gaan alleen over de lijn als de scène analoge tags heeft.

**Waarom FC02 vóór FC04, en één aanroep in de store.** Een PLC-programma zet vaak een getal (een vaknummer, een positie) samen met een `go`-bit. Zo'n paar mag de simulatie nooit uit elkaar zien komen. Dat kan op twee plekken misgaan. *Op de lijn*: de bits (FC02) en de getallen (FC04) zijn twee aanvragen, en tussen die twee kan de PLC een scan draaien. Omdat de link de bits **eerst** leest, is het getal minstens zo nieuw als de `go` ernaast; draai je de volgorde om, dan kan een nieuwe `go` met het oude getal binnenkomen. Een integratietest (`ModbusRequestOrderIntegrationTests`) bewaakt die volgorde. *In de store*: de link zet de bits en de getallen met één aanroep neer (`TagStore.ApplyActuatorImage`, onder één lock) en de tick vergrendelt ze samen (`EndTick`); met twee losse aanroepen kan de hoofdthread er tussenin een tick doen en ziet de simulatie een nieuwe `go` met het getal van de vorige uitwisseling (`TagStoreImageTests`). De regel voor het PLC-programma staat in `SCENES.md`: schrijf het getal in dezelfde scan als `go`, of eerder.

**Pauze**: alle bewegende en metende parts hangen onder de node `World` (pausable). Bij Stopped en Paused staat de scene tree op pauze, waardoor physics en parts stilstaan; `Main`, de UI en de camera blijven draaien, zodat tags, force en de PLC-link doorwerken.

**Zelftest**: `SelfTest` speelt de PLC via dezelfde aanroepen als een link (`SnapshotSensors` / `ApplyActuators`, en `ApplyActuatorImage` voor bits en getallen samen) en stuurt geen part rechtstreeks aan.

## Route A — CODESYS V3 via Modbus TCP

- CODESYS-kant: *Modbus TCP Slave Device* (server) in CODESYS Control Win V3. De app is de client.
- Per iteratie (10 ms, eigen thread): **FC15** schrijft alle sensor-tags naar coils; **FC02** leest alle actuator-tags uit discrete inputs.
- Coils zijn voor het PLC-programma ingangen; discrete inputs zijn uitgangen. Dit wordt in M4 tegen de echte runtime bevestigd.
- Unit ID 0 of 255 bij CODESYS SP16+.
- Time-out 200 ms, daarna status *Disconnected* en automatisch opnieuw verbinden; actuatoren houden hun laatste waarde tot Reset.
- De fake-PLC gebruikt dezelfde indeling op poort 5020.

## Route B — CoDeSys V2.3 direct

```mermaid
flowchart LR
    PRO["V2.3-project (.pro)"] -->|"Project → Export"| EXP[".exp"]
    EXP --> CP["Container-parser<br/>objecten splitsen"]
    CP --> DP["Declaratie-parser<br/>types · AT-adressen"]
    DP --> FE["Body-vertalers<br/>ST · IL · LD/FBD · SFC"]
    FE --> AST["AST"]
    AST --> REP["Unsupported-rapport"]
    AST --> NST["Genormaliseerde ST"]
    AST --> INT["Interpreter (C#)<br/>standaard-FB's native"]
    INT <--> IMG["Procesbeeld %I · %Q · %M"]
    IMG <-->|"TagMap: adres of naam"| TS["TagStore"]
```

- Invoer is de tekstexport `.exp`; binaire projectbestanden worden niet gelezen.
- Eén interne boom (AST) voor alle talen; IL, LD/FBD en SFC worden ernaar vertaald.
- **Unsupported-rapport** bij elke import: taal, constructie, library of parserfout, met POU, pad en regel. Een project start alleen als alle vanuit de taak bereikbare POU's volledig ondersteund zijn.
- Scan in **lockstep** met physics; PLC-tijd is simulatietijd; run, pause en single-step.
- De `.exp`-import voedt later dezelfde runtime als route C (zie *Route C*): één interpreter, één procesbeeld, één koppeling.

## Route C — ingebouwde PLC

De PLC draait in de app zelf, in dezelfde tick als de physics. De keten: ST-tekst → parser → syntaxboom → binder → interpreter, met een procesbeeld (`IoProcessImage`) tussen de variabelen van het programma en de `TagStore`. `EmbeddedPlcLink` is een `ILockstepPlcLink`: geen thread, geen poort; de simulatie roept `Scan()` aan.

Het einde van een tick (`TickOrder.EndTick`, aangeroepen door `Main` vóór de trace opneemt):

1. `TagStore.EndTick()` publiceert de sensoren van deze tick (en klikt de uitgangen van de vorige scan vast).
2. Alleen als de simulatietijd is opgeschoven: één scan. De ingangen komen uit de snapshot van stap 1, het programma draait, de uitgangen gaan in de inbox van de store (een `INT` buiten het bereik van zijn tag wordt afgekapt en genoteerd).
3. `TagStore.LatchActuators()` klikt de nieuwe uitgangen meteen vast. De parts handelen dus in dezelfde tick, en de trace ziet de uitgang in de tick waarin de PLC hem zette: een flank van een sensor in tick *n* geeft de actuator in tick *n*.

- **Pauze bevriest de PLC**, *Stap* is precies één scan, en bij ×4 zijn het vier keer zoveel scans per echte seconde met dezelfde uitkomst. De PLC-klok telt ticks (ms = ticks × 1000 / 120).
- **Reset van de scène = koude start**: alle variabelen op hun beginwaarde, de klok op nul, ook na een fout. Een PLC die in RUN stond, blijft in RUN. Een nieuwe of gewijzigde scène verbreekt de link.
- **Statistiek**: `Exchanges` telt de scans, `LastExchangeMs` is de duur van de laatste scan, `Errors` telt fouten tijdens het draaien (deling door nul, waakhond), één keer per fout. Een afgekapte `INT`-uitgang is geen fout; die staat in `EmbeddedPlcLink.Clipped`.

## Timing: physics-step versus scan cycle

### Route A — drie asynchrone klokken

| Klok | Waarde | Waar |
|------|--------|------|
| Physics tick | 120 Hz (8,33 ms), vaste stap | Godot main thread |
| Link-poll | 10 ms | Eigen thread in Core |
| PLC task cycle | 10–20 ms | CODESYS (Windows, geen hard real-time) |

```mermaid
sequenceDiagram
    participant PH as Physics (120 Hz)
    participant TS as TagStore
    participant LK as Link-thread (10 ms)
    participant PLC as PLC-task (10–20 ms)
    PH->>TS: sensorflank (bijv. At pusher = TRUE)
    Note over TS,LK: wacht ≤ 10 ms
    LK->>PLC: FC15 write coils
    Note over PLC: wacht ≤ 1 cycle, logica, uitgangen
    LK->>PLC: FC02 read discrete inputs
    PLC-->>LK: actuatorwaarden
    LK->>TS: actuator-snapshot
    Note over TS,PH: wacht ≤ 8,3 ms
    PH->>PH: actuator beweegt
```

Berekende vertraging sensorflank → actuator: ~2–5 ms in het beste geval, ~50 ms in het slechtste (task 20 ms), gemiddeld ~20–25 ms.

**Gemeten in M3** (2026-11-15, localhost, fake-PLC met scan 10 ms, poll 10 ms): Modbus round-trip gemiddeld 0,05 ms (p99 0,34 ms); sensorflank → actuator gemiddeld 22 ms, p99 32 ms, maximum 33 ms over 200 flanken. Die meting loopt van de tag store tot de tag store; in de app komt daar tot één physics tick (8,3 ms) aan elke kant bij. De waarden tegen CODESYS Control Win volgen in M4. Bij 0,6 m/s is 50 ms ongeveer 30 mm bandweg, dus de scène krijgt ≥ 50 mm marge rond sensoren en pusher.

Gevolgen en maatregelen:
- **Pauze**: de PLC loopt door. De tag `Sim running` gaat naar de PLC zodat het programma timers en sequenties kan vasthouden.
- **Tijdschaal** (sinds taak 9): `SimController` heeft een simulatieklok (`SimTime`, de som van de ticks die de wereld echt liep) en een schaal ×0,25–×4. `Main` zet `Engine.TimeScale` en schaalt `Engine.PhysicsTicksPerSecond` mee (120 × schaal), zodat elke stap 1/120 s simulatietijd blijft; `Engine.TimeScale` alleen houdt het aantal ticks per seconde gelijk en maakt de stap groter (gemeten, zie `TROUBLESHOOTING.md`). Boven ×1 mag Godot ook meer stappen per frame doen (8 × schaal). Een stap in pauze haalt de scene tree één physics-frame uit pauze. In route A pollt de koppeling op echte tijd door; bij een andere schaal kloppen de timers van een externe PLC dus niet, en de statusbalk waarschuwt.
- **Korte pulsen**: een doos van 0,3 m bij 0,6 m/s geeft een puls van 500 ms — ruim boven poll + cycle.
- **Consistent I/O-beeld**: alle coils in één FC15-request; buffers wisselen atomisch.

### Route B — één klok

Scan en physics lopen in lockstep: sensor-tags → `%I` → taak uitvoeren → `%Q` → actuator-tags → physics-stap. Het scan-interval is een geheel aantal physics ticks. Timers rekenen met simulatietijd, dus pauze, single-step en time scale zijn exact en twee runs met dezelfde seed geven dezelfde trace.

## Asset-pijplijn

De looks staan los van het gedrag. Elk part heeft een primitive collider in code en hangt daar een model onder; het model heeft geen colliders en geen invloed op de physics.

```mermaid
flowchart LR
    PY["assets/blender_scripts/build_assets.py"] -->|"blender --background"| GLB["assets/models/*.glb"]
    PY --> BLEND["assets/source/factorysim_assets.blend"]
    PY --> THUMB["docs/assets-preview/*.png"]
    GLB -->|"kopie"| RES["src/FactorySim.App/models/*.glb"]
    RES -->|"godot --import"| SCN["PackedScene"]
    SCN -->|"Models.Instantiate(naam)"| PART["Part (collider in code)"]
```

- `Parts/Models.cs` laadt `res://models/<naam>.glb`, zoekt bewegende delen op naam (`Models.Part`) en geeft een mesh een eigen materiaal (`Models.OwnMaterial`) zodat het per exemplaar kan veranderen.
- Wat de code met de modellen doet:

| Part | Model | Gestuurd door |
|------|-------|---------------|
| `Conveyor` | `Belt`: UV schuift met `Speed / 0,25` per seconde · `Roller_Head`/`Roller_Tail`: draaien met `Speed / 0,06` rad/s | `Running` (tag `Conveyor`) |
| `Pusher` | `PusherPlate` en `PusherRod` bewegen met de body; `PusherBody` staat los van de beweging (`TopLevel`) | tag `Pusher` |
| `PhotoEye` | `SensorLed` licht op, `SensorBeam` wordt feller; de straal wordt naar het bereik geschaald | `Detecting` (tags `At pusher`, `High box`) |
| `Emitter` | `EmitterLamp` groen | `Enabled` (tag `Emitter`) |
| Rails | `guide_rail_1m` in de lengte geschaald + `rail_bracket` om de ~0,9 m | — |

Conventies, stijlgids en "een asset toevoegen": [ASSETS.md](ASSETS.md).

## Scènes en editor

De scène staat niet in de code maar in een scènebestand. Details: [SCENES.md](SCENES.md).

```mermaid
flowchart LR
    CAT["library/catalog.json"] --> AC["AssetCatalog (Core)"]
    FILE[".fsscene.json"] <-->|"openen / opslaan<br/>importeren / exporteren"| LVL["Scène (Core)"]
    ED["SceneEditor<br/>palet · plaatsen · slepen · draaien"] -->|"bewerkingen"| LVL
    AC --> ED
    LVL --> LT["SceneTags<br/>tags afleiden, adressen behouden"]
    LVL --> LS["SceneView<br/>part per item"]
    AC --> LS
    LT --> TM["TagMap + TagStore"]
    LS -->|"sensoren lezen / actuatoren schrijven"| TM
    TM <--> LINK["IPlcLink"]
```

- `SceneView` maakt voor elk item het part dat bij het gedrag van het asset hoort (conveyor, bocht, stop, pusher, photo-eye, emitter, remover, rail, knop, lamp, wielsorteerder/kettingovername, zwenkarm, draaitafel, pick & place, lift, palletiseerder, bewerkingscentrum, magazijnkraan, stelling) en legt vast welke tag uit welk part leest of ernaar schrijft. Assets zonder gedrag worden als decoratie geplaatst, zonder collider.
- `Main` wisselt per physics tick alle tags van de scène uit met de `TagStore`; het weet niet welke onderdelen er staan.
- Het bedieningspaneel is een bron van tags zonder onderdeel: `ScenePanel` en `PanelElement` (Core, in de scène en het bestand), `PanelState` (Core, het gedrag van de knoppen met `ButtonLogic` en `KnobLogic`), `PanelView` (Godot, één inhoud voor de strook onder de werkbalk en voor het losse `PanelWindow`). `Main` zet elke tick de sensoren van `PanelState` in de `TagStore`; lampen en displays volgen de tags. `WindowPlacement` (Core) zet een bewaarde vensterplek terug op een scherm dat er nog is.
- Het programmeervenster van de ingebouwde PLC (spoor C) is het tweede eigen `Window` van de app: `PlcWindow` (`ForceNative`, dus een echt venster van het besturingssysteem dat naar een tweede scherm kan; zonder scherm een zwevend venster in het hoofdvenster) met `PlcWorkbench` als inhoud, geopend door `Main.OpenPlcWindow()`. Sluiten verbergt het venster. `AppSettings.PlcWindow` onthoudt plek, grootte, scherm, open of niet, en apart of ingebed; `WindowPlacement.FirstPlace` kiest de eerste plek (tweede scherm, anders de rechterhelft van het scherm van het hoofdvenster) en `WindowPlacement.Fit` zet een bewaarde plek terug. De rest van de app blijft ingebed. Een wijziging van de scène verbreekt de ingebouwde PLC niet: `Main.ApplyScene` roept `PlcSession.Rebind` aan, dat het geladen programma tegen de nieuwe I/O compileert (RUN met een koude start, of STOP met de meldingen). Het venster houdt de I/O van de laatste *Laden* bij (`PlcProject.LoadedIo`) en vergelijkt die met die van nu (`IoVariables.Diff`, `IoChanges`): de tabel onder *IO* en de balk boven de editor tonen wat nieuw, weg, hernoemd of van type veranderd is, en een hernoeming is in het programma te vervangen.
- Bij elke wijziging in de editor wordt de scène opnieuw opgebouwd en worden de tags opnieuw afgeleid; opgeslagen adressen blijven behouden.
- De editor werkt alleen met de simulatie gestopt.

## Talen van de UI

Alle teksten van de UI staan in taalbestanden, niet in de code: `src/FactorySim.App/lang/<code>.json`, één bestand per taal (`nl.json`, `en.json`). Een bestand is een plat JSON-object van sleutel naar tekst, met bovenaan `"_name"`: de naam van de taal in die taal, zoals die in **Help ▾ → Taal** staat.

- `Strings` (Core, `FactorySim.Core.Localization`) geeft de tekst bij een sleutel voor de actieve taal. Ontbreekt de sleutel, dan komt de Engelse tekst, en anders de sleutel zelf: een gat is dan te zien en er crasht niets. Plaatshouders zijn `{0}`, `{1}`, … zoals bij `string.Format`; getallen volgen de taal (een komma in het Nederlands).
- In de app is dat `T("toolbar.step")` of `T("editor.placed", naam)`.
- Namen van onderdelen en categorieën gaan op id: `part.<id>` en `category.<id>`. `catalog.json` en de generator blijven gelijk; de naam in de catalogus is alleen de reserve als een taal de sleutel niet heeft. Zoeken in de library gebruikt de namen in de actieve taal.
- De taal komt uit de instellingen (`ui.language`); zonder keuze die van Windows als er een bestand voor is, anders Nederlands. Een andere keuze geldt na een herstart. Een zelftest draait in het Nederlands, of in de taal van `--lang=<code>`.
- De teksten van het programmeervenster van de ingebouwde PLC en van de knop *PLC-programma* hebben het voorvoegsel `plcwin.` (de knop zelf en de derde rij van het PLC-venster `plc.program.…`), zodat ze bij elkaar staan; elke nieuwe sleutel staat in `nl.json` én `en.json`, en een test vangt een sleutel die in één taal ontbreekt.
- Niet vertaald: tag-namen, scènebestanden (een scène is taalonafhankelijk), logbestanden en technische termen.

**Een taal toevoegen**: kopieer `en.json` naar `<code>.json` (bijvoorbeeld `de.json`), zet `"_name"` op de naam van de taal en vertaal de teksten. Meer is er niet nodig: de app vindt het bestand bij de start. De unit test `Every_language_has_exactly_the_keys_of_English` meldt welke sleutels ontbreken of over zijn, en `Placeholders_match_those_of_English` of de plaatshouders kloppen.

**Een tekst toevoegen**: kies een sleutel met een voorvoegsel per deel van de UI (`toolbar.`, `editor.`, `library.`, `props.`, `param.`, `tags.`, `gallery.`, …), zet hem in **alle** taalbestanden en gebruik `T("sleutel")` in de code.

## Toestanden

```mermaid
stateDiagram-v2
    [*] --> Stopped
    Stopped --> Running: Run
    Running --> Paused: Pause
    Paused --> Running: Resume
    Running --> Stopped: Reset
    Paused --> Stopped: Reset
```

Reset: dozen verwijderen, actuatoren naar rust, sensoren FALSE, tellers op nul.
