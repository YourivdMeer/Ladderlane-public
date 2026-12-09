# TROUBLESHOOTING

Bekende problemen en oplossingen. **Aanvullen zodra je iets oplost**: symptoom, oorzaak, oplossing, datum.

Status per item: **Verwacht** = uit onderzoek of ervaring elders, hier nog niet meegemaakt · **Bevestigd** = op deze pc meegemaakt en opgelost.

## Paden en OneDrive

### OneDrive-sync en bestandslocks — *Verwacht*
Speelt als de projectmap alsnog onder OneDrive komt te staan.
- **Symptomen**: build faalt met "file is being used by another process"; Godot meldt dat `.godot/` niet geschreven kan worden; git toont spontane wijzigingen of conflict-kopieën (`bestand-PCNAAM.ext`); trage builds.
- **Oorzaak**: OneDrive synchroniseert en vergrendelt bestanden in `bin/`, `obj/`, `.godot/` en `.git/` terwijl ze worden geschreven.
- **Oplossingen**, in volgorde van voorkeur:
  1. Houd de repo buiten een OneDrive-map.
  2. Pauzeer OneDrive-synchronisatie tijdens het bouwen.
  3. Sluit `bin/`, `obj/` en `.godot/` uit van synchronisatie.
- Zet nooit een `.git`-map in een gesynchroniseerde map op twee pc's tegelijk.

### Spatie in het pad — *Verwacht*
- **Symptoom**: een commando ziet een pad met een spatie als twee argumenten.
- **Oplossing**: paden altijd tussen aanhalingstekens; in PowerShell `-LiteralPath` gebruiken.

## Modbus-verbinding

### Connect mislukt — *Verwacht*
| Oorzaak | Controle | Oplossing |
|---------|----------|-----------|
| PLC of fake-PLC draait niet | Systray-icoon CODESYS Control Win; draait `fake_plc.py`? | *Start PLC*, login + start; of fake-PLC starten |
| Applicatie niet in RUN | CODESYS statusbalk | *Debug → Start* |
| Verkeerde poort | CODESYS: 502 · fake-PLC: 5020 | Poort in het verbindingspaneel aanpassen |
| Project draait in *Simulation* mode | *Online → Simulation* aangevinkt | Uitvinken; fieldbussen werken niet in simulatie |

### Verbonden, maar geen reactie — *Verwacht*
| Oorzaak | Oplossing |
|---------|-----------|
| Verkeerde Unit ID | Bij CODESYS SP16+ 0 of 255; bij oudere versies 1 |
| Uitgangen op coils gemapt in plaats van discrete inputs | Mapping in het Modbus TCP Slave Device nalopen |
| Variabelen worden niet bijgewerkt | *Always update variables* aanzetten in de I/O Mapping |
| Verkeerde offsets | `tagmap.json` vergelijken met de I/O Mapping (CSV-export) |

### Reactietijd hoger dan het poll-interval doet verwachten — *Bevestigd en opgelost 2026-11-15*
- **Symptoom**: sensorflank → actuator duurde gemiddeld 28 ms (p99 53 ms) bij poll 10 ms en scan 10 ms.
- **Oorzaak**: Windows rondt wachttijden standaard af op 15,6 ms, waardoor een poll van 10 ms in de praktijk ~16 ms werd.
- **Oplossing**: `ModbusTcpLink` en de fake-PLC vragen met `timeBeginPeriod(1)` een timerresolutie van 1 ms aan zolang ze draaien. Daarna gemiddeld 22 ms (p99 32 ms).
- CODESYS Control Win heeft zijn eigen timing; meet de werkelijke waarden in M4.

### Er blijft een `python.exe` van de fake-PLC draaien — *Verwacht*
- De `py`-launcher start `python.exe` als kindproces. Stop je alleen de launcher, dan blijft de server luisteren en is de poort bezet.
- **Controle en oplossing**: `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object CommandLine -match 'fake_plc'` en dat proces stoppen. De integratietests ruimen de hele procesboom zelf op.

### Verbinding valt af en toe weg — *Verwacht*
- Time-out te krap bij een zware pc-belasting → poll-interval of time-out verhogen in het verbindingspaneel.
- De app herverbindt vanzelf; blijft dat uit, kijk dan in de foutteller en het log.

## Firewall en poort 502

### Poort 502 is bezet — *Verwacht*
- **Controle**: `Get-NetTCPConnection -LocalPort 502` toont welk proces luistert.
- **Oplossing**: het andere proces stoppen, of in het Modbus TCP Slave Device én in de app een andere poort kiezen.

### Windows Firewall vraagt om toegang — *Verwacht*
- CODESYS Control Win luistert op de netwerkadapters. Voor dit project is alleen localhost nodig: kies **geen** toegang voor openbare netwerken.
- Verkeer via `127.0.0.1` wordt normaal niet geblokkeerd. Lukt verbinden niet, controleer dan of beveiligingssoftware loopback-verkeer filtert.
- Zie [SECURITY.md](SECURITY.md): poort 502 nooit naar buiten openzetten.

### Fake-PLC start niet op poort 502 — *Verwacht*
- Poorten onder 1024 kunnen beheerdersrechten vragen of bezet zijn. De fake-PLC gebruikt daarom standaard **5020**.

## CODESYS Control Win

### Alles werkt en stopt na ongeveer twee uur — *Verwacht*
- **Oorzaak**: zonder licentie draait de runtime in demo-modus, twee uur per sessie.
- **Oplossing**: *Start PLC* opnieuw, daarna login + start. De app herverbindt vanzelf.

### Login vraagt om gebruikersnaam en wachtwoord — *Verwacht*
- **Oorzaak**: vanaf runtime SP17 is device user management verplicht.
- **Oplossing**: bij de eerste verbinding een device user aanmaken en onthouden. Voor Modbus is verder geen security-instelling nodig.

### Systray-icoon ontbreekt — *Verwacht*
- Start `CODESYSControlSysTray.exe` uit de map `GatewayPLC` van de CODESYS-installatie, of start de Windows-service *CODESYS Control Win V3*.

### Modbus-device toont een rood driehoekje — *Verwacht*
- Project in simulatiemodus, verkeerde netwerkadapter bij het Ethernet-device, of de applicatie is niet gestart.

## 32- versus 64-bit CODESYS

### V2.3-project openen lukt niet in CODESYS V3 — *Verwacht*
- **Oorzaak**: de CODESYS V2.3 Converter werkt alleen in een **32-bit** CODESYS V3.
- **Oplossing**: naast de 64-bit versie ook 32-bit V3.5 installeren, daarin de converter installeren, het project converteren en daarna in 64-bit openen. Alleen relevant voor het vangnet "V2.3 via spoor A"; route B heeft geen converter nodig.

### Verkeerde CODESYS-instantie start vanaf de command line — *Verwacht*
- Bij meerdere installaties: `--profile` exact zoals in *Help → About*, en zo nodig `--additionalfolder`.

## Physics

### Dozen blijven stilstaan op een bocht — *Bevestigd en opgelost 2026-11-16*
- **Symptoom**: dozen hoopten zich op bij de overgang van de band naar de bocht en vielen eraf.
- **Oorzaak**: de bocht was één statische body met een draaiende oppervlaktesnelheid (`ConstantAngularVelocity`). De physics-engine (Jolt in Godot 4.7.2) neemt dozen daar niet mee; `ConstantLinearVelocity` werkt wel.
- **Oplossing**: de bocht bestaat nu uit twaalf statische segmenten met elk een rechte oppervlaktesnelheid langs hun eigen raaklijn.

### Pallet staat 10 cm naast zijn vak in de stelling — *Opgelost 2026-11-19*

**Symptoom**: in de zelftest `crane` lagen de pallets op z = −1,30 in plaats van −1,40, buiten de marge van 5 cm.

**Oorzaak**: de editor zet elk onderdeel op een raster van 0,25 m (`Scene.Snap`). De stelling en de pallet-emitter waren op 1,4 m van de rail gedacht en sprongen naar 1,5 m. De vorken reikten maar 1,4 m, dus de pallet lag 10 cm uit het midden op de vorken en kwam zo ook in het vak.

**Oplossing**: alle maten die de gebruiker moet plaatsen liggen op het raster: stelling en rollenbanen op 1,5 m van de rail, vorkslag 1,5 m. Reken bij een nieuw onderdeel met plaatsingsafstanden altijd met veelvouden van 0,25 m.

### Pallet in het onderste vak telt als gevallen — *Opgelost 2026-11-19*

**Symptoom**: de statusbalk en `Scene.CountBoxes()` meldden 1 gevallen doos terwijl alle pallets netjes in hun vak lagen.

**Oorzaak**: `CountBoxes` telt elke doos onder `Main.FallenBelowY` (0,45 m) als gevallen. Een pallet op draagbalken van 0,3 m heeft zijn midden op 0,37 m.

**Oplossing**: het onderste niveau van de stelling ligt op 0,6 m (`first_level_top` in de generator), zodat het midden van een pallet op 0,67 m ligt. Het niveau mag niet te dicht bij de rollenbaanhoogte (0,5 m) liggen, anders lichten `at level 0` en `at level 1` in jog-modus tegelijk op. Items die bewust lager dan 0,45 m horen te liggen zouden `FallenBelowY` moeten aanpassen.

### Tweede pallet verscheen niet — *Opgelost 2026-11-19*

**Symptoom**: in `crane` ging de kraan voor de tweede en derde pallet naar *in* en vond niets.

**Oorzaak**: de pallet-emitter heeft een interval van 10 s en de PLC zette hem maar 2,5 s aan per pallet.

**Oplossing**: de zelftest zet het interval van de emitter op 1 s. Een emitter telt alleen tijd mee terwijl hij aan staat.

### Doos ligt 2 cm naast het midden na de positioneerbalken — *Opgelost 2026-11-20*

**Symptoom**: in de zelftest `transport` mat een doos die de klemmen net losliet 2,0 cm uit het midden, terwijl de geklemde doos zelf op 0,0 cm lag.

**Oorzaak**: een tweede doos stond 0,5 m achter de eerste, met zijn voorkant al tussen de klemmen (de bladen zijn 0,5 m lang). Die werd scheef gedrukt (15° tot 20°) en telde mee voor de breedte waarop de klemmen stoppen. Dat komt door een band die stilstaat terwijl de emitter doorgaat met spawnen.

**Oplossing**: laat bij de balken maar één item tegelijk staan. In de zelftest heeft de emitter van die rij een interval van 8 s. Het staat bij de bekende beperkingen in `SCENES.md`.

### Een bochtband scrolt niet — *Opgelost 2026-11-29*

**Symptoom**: de band van `belt_conveyor_curved` en `roller_conveyor_curved` beweegt niet mee terwijl de dozen wel door de bocht gaan.

**Oorzaak**: het model had geen `Belt`-object met een textuur die langs de boog loopt; de strook was een stuk vlak, en de rollenbocht had helemaal geen rollen.

**Oplossing**: de bochtband heeft nu een eigen object `Belt` met een UV die langs de boog loopt, en de app schuift de textuur zoals op een rechte band. De rollenbocht heeft kegelrollen (`Roller_00` …) die om hun eigen as meedraaien. Alleen het beeld beweegt; de simulatie is niet veranderd. Na het vervangen van een `.glb` moet Godot het opnieuw importeren (`--import`, of de editor openen), anders ziet een zelftest nog het oude model.

### Tijdschaal: `Engine.TimeScale` maakt de physics-stap groter — *Gemeten 2026-11-21*
- **Vraag** (plan 09, stap 0): wat doet `Engine.TimeScale` in Godot 4.7.2 met de physics-ticks?
- **Gemeten** (headless, 3 s per stand, ± 145 fps): bij schaal 1 en 4 en 0,25 blijven het 120 ticks per seconde echte tijd; de `delta` per tick wordt 1/30 s bij ×4 en 1/480 s bij ×0,25. Met `PhysicsTicksPerSecond` = 120 × schaal blijft de `delta` 1/120 s: 480 ticks per seconde bij ×4, 30 bij ×0,25, en de simulatietijd loopt 4 of 0,25 keer zo snel als de echte tijd.
- **Daarom**: `Main.ApplyTimeScale` zet beide, en boven ×1 ook `MaxPhysicsStepsPerFrame` op 8 × schaal (bij 60 fps zijn er 8 per frame nodig voor ×4).
- **Met een venster op een onbeheerde pc** (geplande run, 's nachts) haalde Godot maar 1–5 fps, ook bij ×1 en zonder tijdschaal (`sort:3` met venster: 19 s simulatie in 149 s). Dan haalt de engine hoogstens 8–32 stappen per frame en loopt de simulatie achter op elke schaal. De zelftest `timescale` beoordeelt de timing daarom alleen bij gemiddeld ≥ 60 fps. Met een venster op een wakker scherm is hij nog niet gedraaid.

### Nakijken: hoe snel, en geeft sneller hetzelfde? — *Gemeten 2026-12-07*
- **Vraag** (plan 84, B0): hoe lang duurt één run zonder venster bij ×1, ×4 en sneller, en welke instelling geeft dezelfde uitslag als ×1?
- **Opstelling**: de app vanuit de Godot-console op de projectmap (dezelfde commandoregel als de exe, de ontwikkelbouw), `--headless`, de MVP-scène met de testopdracht en de zes testprogramma's (`testdata/grade/`). Gemeten op een pc die ook ander werk deed, dus de tijden zijn een orde van grootte, geen belofte. Elke run is `<godot-console> --headless --path src/FactorySim.App [--fixed-fps 120] -- --grade --submissions=<map> --report=<rapport.csv> --grade-trace [--grade-speed=<n>]`; `--grade-trace` (alleen voor deze meting) drukt per run een vingerafdruk af van tick, tellers en de plaats van elke doos op elke zesde tick.
- **Eén programma, één run van 120 s simulatietijd** (`goed`, een scenario):

  | Instelling | Echte tijd | Keer zo snel als echt | Rapport en vingerafdruk |
  |------------|-----------:|----------------------:|-------------------------|
  | `--grade-speed=1` | 121,1 s | 1,0 | de maatstaf |
  | `--grade-speed=4` | 31,4 s | 4,0 | gelijk aan ×1 |
  | `--grade-speed=16` | 8,5 s | 15,9 | gelijk aan ×1 |
  | `--grade-speed=32` | 4,9 s | 31,1 | gelijk aan ×1 |
  | `--fixed-fps 120` (snelheid toen ×1) | 8,3 s | 19,6 | gelijk aan ×1 |

- **De zes testprogramma's, acht runs van 40 s (320 s simulatietijd)**:

  | Instelling | Echte tijd | Keer zo snel als echt | Rapport en vingerafdruk |
  |------------|-----------:|----------------------:|-------------------------|
  | `--grade-speed=1` | 321,1 s | 1,0 | de maatstaf |
  | `--grade-speed=16` | 21,1 s | 15,9 | gelijk aan ×1 |
  | `--grade-speed=32` | 11,1 s | 31,6 | gelijk aan ×1 |
  | `--grade-speed=64` | 10,6 s | 33,2 | gelijk aan ×1 |
  | `--grade-speed=100` | 10,8 s | 32,6 | gelijk aan ×1 |
  | `--fixed-fps 120` (snelheid toen ×1) | 13,7 s | 24,9 | gelijk aan ×1 |

- **Opnieuw gemeten op een rustige pc** (na de merge, geen ander werk): de zes testprogramma's bij ×1 in 320,1 s en bij ×32 in 10,1 s (31,7 keer echt); het rapport is byte voor byte gelijk en de acht vingerafdrukken ook.
- **Gekozen**: standaard **×32**. Boven ongeveer ×32 wint het niets meer (×64 en ×100 halen 33,2 en 32,6 keer echt): de physics en de scan van 120 ticks per seconde zijn dan de grens, niet de instelling. Een map van 30 programma's (40 runs, 1600 s simulatietijd) duurde met de standaard 52,5 s. `--fixed-fps 120` (de engine rekent zo snel hij kan; 20 à 25 keer echt) is trager dan ×32 en geen vaste snelheid; daarom is het niet de standaard.
- **Waarom sneller hetzelfde geeft**: elke tick is bij elke snelheid 1/120 s simulatietijd (`PhysicsTicksPerSecond` = 120 × snelheid, zie *Tijdschaal* hierboven), de PLC doet één scan per tick en de dozen komen uit een seed. Er is geen echte-tijdbron in de uitslag. Twee uitzonderingen rekenen wel met echte tijd: de waakhond van de ingebouwde PLC (50 ms per scan) en de tag *Sim reset* van de simulatie-tags, die na een reset 1 s echte tijd hoog blijft (bij ×32 dus 32 s simulatietijd). Het tweede merkt alleen een scène waarin die simulatie-tags aan staan en een programma dat *Sim reset* leest; de testopdracht heeft ze niet. Zie [PLC.md](PLC.md), *Nakijken zonder venster*.
- **Een waarschuwing van Jolt** (`Jolt Physics job system exceeded the maximum number of jobs`) kwam bij sommige runs in het log (×16, ×100 en `--fixed-fps 120`; bij de herhaling op de rustige pc ook één keer bij ×32); de uitslag verandert er niet van (de vingerafdruk is gelijk).
- **De uitvoer van de release-exe**: `Ladderlane.exe` is een venster-programma (geen console). `start /wait` in een `.bat` wacht er niet op en een omleiding `> bestand` vangt niets op. `Nakijken.bat` start de exe daarom via PowerShell (`Start-Process -Wait -PassThru -RedirectStandardOutput …`), wat wel wacht, de uitvoer opvangt en de exitcode doorgeeft. De uitvoer is UTF-8; de `.bat` zet de codetabel (`chcp 65001`) alleen terwijl die uitvoer op het scherm komt en zet hem daarna terug, omdat een `set /p` in dezelfde codetabel in sommige consoles niets teruggeeft.
- **Het logbestand van de engine** (`logs\godot.log` in de gebruikersmap) wordt bij elke start van de app geschreven, ook bij het nakijken; dat is het enige dat een nakijkrun in de gebruikersmap verandert.
- **Niet gemeten**: een andere pc of videokaart (headless gebruikt er geen), een map met veel meer dan 30 programma's, en het openen van het CSV-bestand in Excel (Nederlandse en Engelse Windows). Het lijstscheidingsteken `;` en de UTF-8-BOM zijn gekozen omdat Excel in een Nederlandse Windows het zo verwacht; dat is niet nagelopen met Excel zelf.

## Blender en assets

### Na een Blender-rebuild staan er .glb-bestanden en een catalogus in `git status` die je niet bedoelde — *Bevestigd 2026-11-19*

**Symptoom**: `build_assets.py` zonder `--only` schrijft alle modellen opnieuw. Een deel (de items met deksel, `emitter_raw_*`, `stacker_crane`, soms de banden) komt anders uit de export dan in git staat, ook als je er niets aan veranderde.

**Oorzaak**: de export is niet byte voor byte reproduceerbaar.

**Oplossing**: zet alleen de bestanden terug die je niet bedoelde, bijvoorbeeld `git status --short | grep "\.glb$" | awk '{print $2}' | grep -v mijn_asset | xargs git checkout --`. Neem `catalog.json` niet mee in een `git checkout` van een map: de catalogus hoort bij de rebuild en staat op twee plekken (`assets/library/` en `src/FactorySim.App/library/`). `--only=...` maakt geen contactbladen meer; wil je de bladen in `docs/assets-preview` vernieuwen, draai dan `--sheets-only=<categorie>` (ze komen uit de hele catalogus).

Wil je geen `git checkout --` gebruiken, zet de onbedoelde modellen dan weg met `git stash push -m "rebuild-glb <taak> <datum>" -- <bestanden>` (taak 13, 2026-11-21: 14 modellen in beide mappen). Draai daarna `--import` en kijk opnieuw naar `git status`.

### Een absoluut pad in de `.blend` — *Opgelost 2026-11-24*
- **Symptoom**: in `assets/source/factorysim_assets.blend` stond het uitvoerpad van de laatste thumbnail of het laatste contactblad: een absoluut pad op de pc waar de generator draaide.
- **Oorzaak**: `render_thumbnail` en de contactbladen zetten `scene.render.filepath`, en `save_source()` slaat de scène daarna op. Dat pad is een vaste buffer van 1024 tekens die in zijn geheel in het bestand komt; een kortere waarde zoals `"//"` overschrijft alleen het begin, de rest van het oude pad blijft staan.
- **Oplossing**: `save_source()` vult de buffer eerst helemaal met spaties en zet hem daarna op `"//"`. Controleren kan door de `.blend` uit te pakken met de Python van Blender (de `.blend` is met zstd gecomprimeerd) en in de bytes naar het pad te zoeken.
- Sla je de `.blend` met de hand op terwijl het bronbestand open is, dan gaat ook de UI-data mee, zoals de laatste map van de bestandskiezer. De generator op de achtergrond doet dat niet.

### Een zelftest-opstelling valt door de vloer buiten x = ±7 m — *Opgelost 2026-11-21*
- **Symptoom**: in de eerste versie van `--selftest=decor` viel de doos boven de trap (op x = 8) tot y = −67 m, en de band op x = 13–15 duwde zijn doos de leegte in.
- **Oorzaak**: de standaardvloer van een nieuwe scène is 14 m lang, van x = −7 tot 7. Daarbuiten is er geen vloer en geen botsvorm.
- **Oplossing**: de rij van `decor` ligt tussen x = −6,5 en 6,6. Een opstelling die langer is, moet eerst de vloer groter maken (*Scène* → *Vloer…*, of `Scene.SetFloor` in een test).

### Een onderdeel knippert in de verkeerde kleur (sirene) — *Opgelost 2026-11-21*
- **Symptoom**: de app laat het verkeerde stuk van een model oplichten; bij de sirene zou de donkere rand knipperen in plaats van het rode lichaam.
- **Oorzaak**: `Models.OwnMaterial` neemt het eerste oppervlak (surface 0) van een onderdeel. De export zet de oppervlakken op volgorde van de materiaalslots, en in het gedeelde palet komt `frame_dark` vóór `red`.
- **Oplossing**: in de generator krijgt het onderdeel `Siren` een eigen materiaallijst met rood eerst (`_alarm_siren` in `fslib/parts_plant.py`). Let hierop bij elk onderdeel dat de app laat oplichten: het materiaal dat moet veranderen moet het eerste zijn.
- Daarbij: na het uitzetten werd de sirene bijna zwart (de donkere helft van het knipperen). `Siren` zet nu bij uit de gewone kleur terug.

### De export bevat een object uit een andere scène (bijv. `Cube`) — *Bevestigd en opgelost 2026-11-15*
- **Symptoom**: elke `.glb` bevatte naast het asset ook de standaard-`Cube`.
- **Oorzaak**: het script bouwde in een eigen scène, maar de glTF-exporter las de selectie van de scène waar Blender op dat moment in stond.
- **Oplossing**: het script werkt alleen nog als zijn eigen scène de actieve is (`get_scene()`); op de achtergrond neemt het de opstartscène over.

### Blender crasht met `EXCEPTION_ACCESS_VIOLATION` tijdens de export — *Bevestigd en opgelost 2026-11-15*
- **Oorzaak**: de exporter aanroepen met `bpy.context.temp_override(scene=…)` op een scène die niet de actieve is. De crash zit in het bijwerken van de dependency graph (Blender 5.3; crashlog in `%TEMP%\blender.crash.txt`).
- **Oplossing**: geen context-override; eerst de scène actief maken, dan exporteren.

### De Blender MCP geeft op elke aanroep "Request timed out" — *Bevestigd 2026-11-15, niet opgelost*
- Gebeurde direct na de aanroep die de crash hierboven veroorzaakte; daarna reageerden ook de `_for_cli`-varianten niet meer. Het Blender-venster zelf bleef open.
- **Omweg**: het generatorscript rechtstreeks draaien met `blender --background --factory-startup --python …` (zie `ASSETS.md`). Dat heeft de MCP niet nodig.
- **Herstel**: Blender en de MCP-koppeling opnieuw starten. Let op: er stond een niet-opgeslagen bestand open in die Blender-sessie.

### `No loader found for resource: res://models/….glb` — *Bevestigd en opgelost 2026-11-15*
- **Oorzaak**: Godot had de nieuwe modellen nog niet (allemaal) geïmporteerd. De import was halverwege afgebroken doordat de uitvoer van het commando werd afgekapt, wat het proces stopte.
- **Oplossing**: `& $godot --headless --path src/FactorySim.App --import` helemaal laten uitlopen (uitvoer niet afkappen met `Select-Object -First`). Er hoort per `.glb` een `.import`-bestand te staan. Een achtergebleven `*.tmp` in `models/` mag weg.

### Een onderdeel van een model wordt niet gevonden (`has no part named …`) — *Verwacht*
- Blender-objectnamen moeten uniek zijn; het script zet daarom tijdens de export tijdelijk korte namen (`Belt`, `PusherPlate`). Komt er `Belt_001` in Godot aan, dan is het asset buiten het script om geëxporteerd. Opnieuw bouwen met het script.

### FPS met V-Sync schommelt tussen ~20 en 60 — *Bevestigd 2026-11-15, oorzaak onbekend*
- Zelfde scène, opeenvolgende runs: 30, 60, 41 FPS; met minder modellen in beeld zelfs 19. Zonder V-Sync (`--disable-vsync`) haalt de scène ruim 800 FPS, dus het ligt niet aan de modellen of de rekentijd.
- Vermoeden: frame-presentatie op deze laptop met twee GPU's (Intel Arc + NVIDIA); Godot gebruikt de geïntegreerde. Niet verder uitgezocht. De simulatie zelf draait op een vaste physics tick en heeft er geen last van.

## Tooling

### Tekst in een Godot-`Label` heeft dubbele regelafstand — *Bevestigd en opgelost 2026-11-15*
- **Symptoom**: de debug-overlay toonde een lege regel tussen elke regel.
- **Oorzaak**: `StringBuilder.AppendLine` schrijft op Windows `\r\n`; Godot toont de `\r` als extra regeleinde.
- **Oplossing**: regels samenvoegen met `string.Join("\n", …)`.

### Godot-uitvoer verschijnt niet in de terminal — *Bevestigd 2026-11-15*
- Gebruik `Godot_v4.7.2-stable_mono_win64_console.exe` in plaats van de gewone `.exe`; alleen de console-variant schrijft naar de terminal en geeft een exitcode terug.

### Wijziging in C# heeft geen effect in Godot — *Verwacht*
- Bij starten vanaf de command line bouwt Godot de C#-code niet zelf. Eerst `dotnet build FactorySim.sln`, dan Godot starten.

### `godot` wordt niet gevonden — *Bevestigd 2026-11-14, opgelost 2026-11-15*
- Godot 4.7.2 .NET staat in een eigen map buiten de repo (checksum gecontroleerd) en niet in `PATH`. Gebruik het volledige pad naar de console-exe; in de commando's heet dat pad `$godot`.
- Zonder Godot compileert de scènecode wel met `dotnet build` (het `Godot.NET.Sdk`-pakket komt van NuGet), maar draait ze niet.

### Godot meldt een versieverschil of wil het project converteren — *Verwacht*
- **Oorzaak**: het `.csproj` verwijst naar `Godot.NET.Sdk/4.7.2`; de editor heeft een andere versie.
- **Oplossing**: dezelfde versie installeren, of het versienummer in `src/FactorySim.App/FactorySim.App.csproj` en de regel `config/features` in `project.godot` aanpassen aan de editor en opnieuw builden.

### Godot maakt een eigen `FactorySim.App.sln` aan — *Verwacht*
- Godot zoekt een solution met de naam van de assembly in de projectmap en maakt die bij de eerste build aan. Dat is in orde; hij mag naast `FactorySim.sln` in de repo-root bestaan en wordt meegecommit.

### `python` wijst naar een andere installatie — *Bevestigd 2026-11-14*
- `python` verwijst op deze pc naar de Python van Espressif (`C:\Espressif\tools\python\`). Gebruik de launcher `py` voor dit project, eventueel met een eigen virtual environment in `tools/fake_plc/.venv/`.

### App start met een andere scène, een andere poort of een vreemd venster — *Bevestigd 2026-11-21*

**Symptoom**: de app opent niet de MVP-scène, het PLC-venster toont niet poort 502, of het venster staat op een andere plek dan verwacht.

**Oorzaak**: sinds taak 15 onthoudt de app scène, PLC-velden, camera, onderpaneel en venster in `%APPDATA%\Ladderlane\settings.cfg`.

**Oplossing**: dat is zo bedoeld. Terug naar de standaard: sluit de app en verwijder `settings.cfg`. Een scène met `--scene=` op de commandoregel gaat altijd voor. Een venster dat op een scherm stond dat er niet meer is, komt vanzelf op de standaardplek.

### Bij het openen vraagt de app "Er is een automatisch opgeslagen versie … Herstellen?" — *Bevestigd 2026-11-21*

**Symptoom**: bij het starten of bij *Openen…* verschijnt de vraag of een automatisch opgeslagen versie hersteld moet worden.

**Oorzaak**: sinds taak 16 schrijft de editor elke 2 minuten (en bij het verlaten van de ontwerpmodus) een kopie van een gewijzigde scène naar `%APPDATA%\Ladderlane\autosave\`. Er is een kopie die nieuwer is dan het scènebestand, bijvoorbeeld na een crash of omdat je niet hebt opgeslagen.

**Oplossing**: *Herstellen* laadt de kopie (nog niet opgeslagen; de kopie blijft staan tot je *Opslaan* kiest). *Niet nu* laat alles zoals het is; de vraag komt terug tot je de scène opslaat. Wil je de kopieën kwijt: sla de scène op, of verwijder de bestanden in de map `autosave`.

### Backslashes verdwijnen uit tekst die via een shell-heredoc wordt geschreven — *Bevestigd 2026-11-21*

**Symptoom**: na een bewerking met een script in een heredoc staat er in C# `'\\'` als `'\'`, met één backslash (compileerfout *Too many characters in character literal*), of in een doc `Godotpp_userdata` in plaats van `Godot\app_userdata`.

**Oorzaak**: de Bash-tool van de agent laat een dubbele backslash in een heredoc als één backslash aankomen; `\a` wordt daarna een bel-teken.

**Oplossing**: schrijf tekst met backslashes met de Write-tool of in een scriptbestand, niet inline in een heredoc. Controleer na een scripted wijziging met `grep` op de plek.

### Zwenkarm slaat een doos van de band — *Bevestigd 2026-11-16*

**Symptoom**: bij het uitzwenken van de zwenkarm-sorteerder vliegt een doos van de band ("Gevallen" loopt op).

**Oorzaak**: de arm zwenkt in 0,4 s over de band. Een doos die op dat moment binnen het bereik van de arm staat, wordt weggeslagen. Gezien op 2026-11-16 in de zelftest `sorters`, toen de arm uitzwenkte terwijl de lijn vol stond.

**Oplossing**: de PLC moet de arm uitsturen vóórdat de doos er is (sensor stroomopwaarts), niet als de doos al voor de arm staat. Langzamer zwenken kan met `"swingSpeed"` in de `params` van het onderdeel. De zelftest laat de lijn nu eerst leeglopen.

### Tag table loopt van het scherm af — *Opgelost 2026-11-16*

**Symptoom**: bij een scène met veel tags (gezien bij de draaitafel-lijn, 14 tags) vielen de onderste rijen en de knop *Exporteer mapping* buiten het venster.

**Oorzaak**: de tabel groeide mee met het aantal tags, zonder grens.

**Oplossing**: boven de twaalf rijen staat de tabel in een scrollvak (`Hud.BuildTagTable`).

### Sensor ziet de dozen op een rollenbaan niet — *Bevestigd 2026-11-16*

**Symptoom**: een diffuse sensor naast een rollenbaan blijft uit.

**Oorzaak**: sensoren worden op 0,9 m geplaatst; een rollenbaan is 0,5 m hoog en een lage doos komt tot 0,7 m. De straal gaat eroverheen.

**Oplossing**: selecteer de sensor in de ontwerpmodus en zet *Hoogte (m)* op 0,6.

### Zelftest `lift` faalde af en toe op de hoogte bovenaan — *Opgelost 2026-11-16*

**Symptoom**: `SELFTEST lift box carried up: FAILED` in een headless run, terwijl dezelfde test met venster slaagde en de gemelde waarden gelijk waren (`surface=3,50`).

**Oorzaak**: de eindstand `at top` sluit al binnen 5 mm van het eind van de slag (`PusherLogic.LimitTolerance`). De test eiste de hoogte op 1 mm nauwkeurig op het moment dat de eindstand voor het eerst aan was; of dat lukte hing af van de timing van het frame.

**Oplossing**: de test rekent nu met de tolerantie van de eindstand. De lift zelf was in orde.

### Zelftest `ui` telde 1 steunbalk in plaats van 8 — *Opgelost 2026-11-17*

**Symptoom**: `SELFTEST ui support frame under a raised conveyor: FAILED` (`raised=1`), terwijl het onderstel op het screenshot compleet was.

**Oorzaak**: de test telde child-nodes op naam. Godot geeft een tweede node met dezelfde naam onder dezelfde ouder een automatische naam (`@Node3D@…`), dus alleen de eerste balk heette nog `Support`.

**Oplossing**: de balken zitten nu in de groep `supports` en de test telt op groep. Tel of zoek nodes niet op een naam die meer dan één keer voorkomt.

### Productdeksel zweefde boven de band — *Opgelost 2026-11-17*

**Symptoom**: een productdeksel (en een eindproduct) lag als item 1 tot 1,5 cm boven de band of de tafel.

**Oorzaak**: de collider van een item is een doos rond de origin, met de maat uit de catalogus. Het model van het deksel was niet rond zijn origin gebouwd (de knop stak alleen naar boven uit), dus model en collider lagen verschoven.

**Oplossing**: beide modellen zijn in de generator gecentreerd. De unit test `Items_are_centred_on_their_origin_like_their_collider` controleert dit voor elk item in de catalogus. Bouw een nieuw item altijd symmetrisch rond de origin.

### De bewaking van de test-PLC ging één scan later in fout dan `TON` — *Opgelost 2026-12-07*

**Symptoom**: een test die de ingebouwde test-PLC (`SorterProgram`) en het acceptatieprogramma `codesys/acceptatie/PLC_PRG.st` naast elkaar laat scannen, vond rond scan 364 een verschil: de band van de test-PLC stond één scan later stil.

**Oorzaak**: de test-PLC vergeleek de verstreken tijd als kommagetal met `> 3,0 s`. De timer `TON` van de ingebouwde PLC rekent in hele milliseconden en is om zodra `ET ≥ PT`. Bij een scan van 1/120 s valt 3,000 s precies op een tick, dus `>` wachtte één scan langer.

**Oplossing**: de test-PLC rekent nu ook in hele milliseconden en gaat in fout bij `≥ 3000 ms`, zoals `TON`. De fake-PLC in Python is niet veranderd: die draait op de klok van de pc, waar één scan verschil niet te zien is.

## Test-API

### `HttpListener` of `TcpListener` (plan 21, stap 0) — *Bevestigd 2026-11-23*

**Vraag**: vraagt `HttpListener` op Windows beheerdersrechten (een URL-reservering met `netsh http add urlacl`) voor `http://127.0.0.1:5080/`?

**Uitkomst**: op deze pc niet: `HttpListener` startte als gewone gebruiker op `http://127.0.0.1:5081/` en `http://localhost:5082/` (getest in PowerShell 5.1). Toch gebruikt de server een `TcpListener` met een kleine eigen HTTP-afhandeling (`HttpWire`: alleen `Content-Length`, geen chunked bodies, geen keep-alive). Zo bindt hij aantoonbaar alleen op `127.0.0.1` (de integratietest leest het gebonden adres), liggen de groottegrenzen en de time-out in eigen code, en hangt het niet af van http.sys of URL-reserveringen die per pc kunnen verschillen.

### Het voorbeeldscript zegt FAIL met een korte `--seconds` — *Bevestigd 2026-11-23*

**Symptoom**: `py tools/api/run_test.py --seconds 20` geeft `RESULT: FAIL` met `"End remover": 0`.

**Oorzaak**: in 20 s heeft nog geen lage doos het einde van de band gehaald; de hoge dozen gaan eerder de zijbaan in. Het script eist dozen in beide removers.

**Oplossing**: laat het minstens ± 30 s lopen (standaard 60 s; de zelftest gebruikt 40 s).

### Zelftest `api`: de main thread mag niet wachten op het script — *Ontwerp 2026-11-23*

De zelftest start `run_test.py` als subprocess. Zou hij op de main thread op het proces wachten (`WaitForExit`), dan leegt niemand de wachtrij van de API en krijgt elke opdracht na 5 s `504`. Daarom kijkt de zelftest elk frame of het proces klaar is.

## Scènes (plan 22)

### Mijn eigen levels zijn weg na de update — *Bekend 2026-11-23*

**Symptoom**: de galerij toont onder *Eigen scènes* niet alles wat er vroeger onder *Eigen levels* stond.

**Oorzaak**: de eigen map is nu `user://scenes/`. De app kopieert `user://levels/` daarheen bij de **eerste** start na de update en daarna nooit meer (het bestand `.migrated-from-levels` in de nieuwe map onthoudt dat). Wat je daarna nog in de oude map zet, ziet de galerij niet.

**Oplossing**: de oude map staat er nog (`%APPDATA%\Ladderlane\levels\`). Open zo'n bestand met *Scène* → *Importeren…* (die toont `.fslevel.json` en `.fsscene.json`) en sla het op; of verwijder `.migrated-from-levels` uit de map `scenes` en start de app opnieuw (bestaande scènes worden niet overschreven).

### `Scene` betekent in de app twee dingen — *Ontwerp 2026-11-23*

Godot heeft geen type `Scene`, wel `PackedScene` en `SceneTree`; daar botst niets. Maar in `Main` heette het 3D-beeld al `Scene` (type `LevelScene`) en in de zelftests heette de verwijzing naar `Main` ook `Scene`. Na de hernoeming heet het model in `Main` `Scene` (type `Scene`, dezelfde naam als het type, dus `Scene.MinFloor` werkt ook), het 3D-beeld `View` (type `SceneView`) en de verwijzing in de zelftests `Main`. Een statische aanroep `Scene.X` in een klasse met een eigen lid `Scene` van een ander type gaat naar dat lid; geef dan de volle naam `FactorySim.Core.Scenes.Scene.X`.

## Icoon en opstartscherm (plan 25)

- **Windows toont nog het oude icoon** (Godot-logo in de taakbalk of in de Verkenner): Windows houdt iconen vast in een cache. Voer `ie4uinit.exe -ClearIconCache` uit, of meld je af en weer aan.
- **Nog het Godot-icoon in de taakbalk bij starten met `--path`**: volgens de Godot-docs geldt `config/windows_native_icon` voor de geëxporteerde app; vanuit de editor of met `--path` kan Godot het standaard-icoon tonen. Echt controleren kan pas na de export (plan `windows-export`, dat de `.ico` ook als exe-icoon zet).
- **Standaard Windows-icoon in de taakbalk terwijl de app laadt** — *Bevestigd 2026-12-06*: de eerste seconden na het starten toont de taakbalk het standaard Windows-icoon, daarna het logo. **Oorzaak**: Godot geeft het venster bij het maken het icoon uit de icoongroep `GODOT_ICON` van de exe. De Windows-export van Godot 4.7.2 schrijft het projecticoon onder een andere naam in de exe, dus valt het venster terug op het standaard-icoon, tot de engine na het laden van de hoofdscène het projecticoon zet. De Verkenner merkt er niets van: die neemt de eerste icoongroep. **Oplossing**: `tools/export.sh` voegt na de export de icoongroep nog een keer toe onder de naam `GODOT_ICON` (`tools/branding/exe_icon.py --fix`) en controleert dat (`--check`). Een exe uit een oudere export controleer je met `py -I tools/branding/exe_icon.py --check <exe>`. Meten met `WM_GETICON` geeft een verkeerd beeld: het venster beantwoordt geen berichten zolang de engine laadt; lees het klasse-icoon (`GetClassLongPtr`) of kijk naar de taakbalk.
- **Het icoon op 16 px is een vlek**: het volledige icoon heeft te veel details voor 16 en 24 px; daarom gebruikt de `.ico` daar `ladderlane-icon-small.svg` met een grotere doos en dunnere lijnen om de doos (de eerste versie met dikke lijnen om de doos liet op 16 px geen amber over).

## Welkomstvenster (plan 30)

### Zelftest `ui`: "side panels in design mode: FAILED" na een extra knop in de werkbalk — *Bevestigd 2026-11-23*

**Symptoom**: na een knop *Aan de slag* rechtsboven in de werkbalk faalde de check `side panels in design mode`; het vrije deel liep tot x = 1437 bij een venster van 1600 px.
**Oorzaak**: in de ontwerpmodus is de werkbalk al bijna 1600 px breed. Een extra knop maakt de minimumbreedte van de hele schil groter dan het venster, en het rechterpaneel schuift buiten beeld.
**Oplossing**: *Aan de slag* staat als knop in het venster van **?** (`AcceptDialog.AddButton`), niet in de werkbalk. Er is ± 16 px over.

### Het welkomstvenster komt niet (meer) — *Ontwerp 2026-11-23*

Het venster komt alleen als er nog geen `settings.cfg` is, of als daar `welcome.show = "true"` in staat (na een eerste start die met *Sluiten* is afgesloten). Wie de app al gebruikte vóór plan 30 heeft die sleutel niet en krijgt het venster niet; het staat via **?** → **Aan de slag**. Opnieuw als eerste start: `settings.cfg` weghalen (`%APPDATA%\Ladderlane\`). Een zelftest toont het nooit.

## Fouten en crashes (plan 31)

### De app ging dicht; waar staat wat er misging? — *Bekend 2026-11-23*

In de logmap: `%APPDATA%\Ladderlane\logs\` (ook in *Over*, rij *Logbestanden*). `godot.log` is het log van de laatste start (oudere als `godot<datum>.log`); na een crash staat er ook `crash-<datum>-<tijd>.txt` met de versie en de hele exception. Een fout die de app niet stopt staat onderin de statusregel; **Details** opent `godot.log`.

### Een C#-exception in `_Process` komt niet bij `AppDomain.UnhandledException` — *Bevestigd 2026-11-23*

**Symptoom**: een handler op `AppDomain.CurrentDomain.UnhandledException` ziet een exception in een callback (`_Process`, een signaal, een uitgestelde aanroep) niet.
**Oorzaak**: Godot vangt die zelf af en logt hem als fout (`ERROR: System.…Exception: …` met de stack); de app loopt door. Alleen een exception op een eigen thread stopt het proces en komt bij de handler.
**Oplossing**: een `Logger` (`ErrorLogger`, `OS.AddLogger`) ziet elke gelogde fout; die gaat naar de statusregel. Gecontroleerd in de zelftest `ui` met een exception in `Callable.From(...).CallDeferred()`. Een `Logger` wordt vanuit elke thread aangeroepen en mag zelf niets loggen; hij zet alleen iets in `ErrorFeed` (met een lock) en `Main` haalt het er elke frame uit.

### Een uitgeschakelde knop gaat toch af met `EmitSignal(Pressed)` — *Bevestigd 2026-11-24*

**Symptoom**: de knop **Ingebouwde test-PLC** staat uit (`Disabled`), maar de zelftest drukt hem met `EmitSignal(BaseButton.SignalName.Pressed)` en de handler loopt toch.
**Oorzaak**: `Disabled` houdt alleen muis en toetsenbord tegen; een signaal dat de code zelf uitzendt gaat gewoon naar de handler.
**Oplossing**: de handler (`Main.StartTestPlc`) controleert zelf of de scène past (`TestPlcFit`) en doet anders niets. De zelftest `ui` drukt de uitgeschakelde knop en controleert dat er geen test-PLC draait.

### Rechterpaneel (deels) buiten beeld in de ontwerpmodus — *Bevestigd 2026-11-24*

**Symptoom**: bij een venster van 1600 px of smaller valt het paneel *Eigenschappen* rechts deels buiten het venster; bij 1366 en 1280 px ook bij simuleren de knoppen rechtsboven.
**Oorzaak**: een `HBoxContainer` krimpt niet onder de som van de minimumbreedtes van zijn kinderen; is die groter dan het venster, dan wordt de hele layout breder dan het venster. De werkbalk was 1648 px bij ontwerpen; onderin maakte een lang exportpad (een `Label` zonder afkappen) de layout 1574 px breed.
**Oplossing** (plan 35): de simulatieknoppen weg bij ontwerpen, *?* en *Over* in **Help ▾**, wisselende teksten een vaste breedte, het exportpad met `ClipText` en de tooltip. Controle in de zelftest `ui`: `Shell.LayoutWidth` niet groter dan het venster bij 1600, 1366 en 1280 px. Let op: `FreeRect` alleen meten is niet genoeg, die zag het niet.

### Zelftest eindigt met "Leaked unsafe reference" en "Illegal instruction" — *Gezien 2026-11-24*

**Symptoom**: na `SELFTEST RESULT: PASS` honderden regels `ERROR: Leaked unsafe reference to object` uit `GodotObject.Finalize()` en de exe stopt met *Illegal instruction*.
**Oorzaak**: vermoedelijk: de zelftest bouwde de scène opnieuw (`SetDesignMode(false)`) en stopte in hetzelfde frame, zodat de .NET-finalizers objecten opruimen die Godot al vrijgaf. Eén keer gezien, daarna niet meer.
**Oplossing**: na de laatste scènewissel een paar frames wachten vóór `Quit` (`RunUiToolbarFit` wacht 10 frames). Gebeurt het weer, kijk dan welke stap vlak vóór het einde de scène wisselt.
**Sinds plan 39**: `tools/regress.sh` ziet zo'n crash. Een zelftest faalt bij een exitcode ≠ 0, zonder `SELFTEST RESULT: PASS`, of met `Leaked unsafe reference`, `Illegal instruction` of de crash-handler in het log, ook na PASS; het log blijft bewaard in `$TMPDIR/factorysim-regress/<modus>.log`. In de eerste volledige regressie met die controle (2026-11-24, 40 runs) kwam de crash niet terug. Komt hij terug, begin dan bij dat log.

## Banden met een snelheid via de PLC (plan 40)

### Een band met *Snelheid via PLC* loopt niet — *Bevestigd 2026-11-28*

**Symptoom**: de startbit `<naam>` staat aan, maar de band staat stil; er is geen melding.
**Oorzaak**: het getal `<naam> speed` is 0. Een nieuwe analoge tag begint op 0, en een PLC-programma dat alleen de startbit zet, schrijft geen snelheid. Een band op 0 % staat stil, zoals een regelaar op 0 Hz. Staat de startbit uit, dan staat hij ook stil, hoe hoog het getal ook is.
**Oplossing**: laat de PLC beide schrijven (de startbit en een getal van 1 tot 100), of zet in de tag-tabel (kolom *Force*) een getal op `<naam> speed`. Wil je dat de band zonder snelheidstag gewoon aan/uit loopt, zet dan *Snelheid via PLC* uit.

### De knop **Ingebouwde test-PLC** is uit na het aanzetten van *Snelheid via PLC* — *Bevestigd 2026-11-28*

**Symptoom**: in de MVP-scène is de knop grijs; de tooltip zegt dat *Conveyor* de instelling heeft.
**Oorzaak**: de test-PLC schrijft alleen bits, geen input registers. Met de snelheidstag zou de band stilstaan.
**Oplossing**: zet *Snelheid via PLC* uit op *Conveyor*, of bestuur de scène met een eigen programma of met force in de tag-tabel.

## Plaatsen en de velden X en Z (plan 41)

### Een aangeklikte band toont een afgeronde plek en komt los als je het andere veld aanpast — *Bevestigd 2026-11-28*

**Symptoom**: een band die tegen een andere is aangeklikt staat bijvoorbeeld op x = 2,8. In het veld *X* staat 2,75, en pas je daarna *Z* aan, dan komt de band los van zijn buurman.
**Oorzaak**: een invoerveld van Godot rondt zijn waarde af op een veelvoud van zijn stap (0,25 m), en de editor zette bij elke wijziging beide assen op het raster.
**Oplossing**: de velden *X* en *Z* hebben een waarde-stap van 1 mm en tonen de echte plek; elk veld verplaatst alleen zijn eigen as. De pijltjes houden hun eigen stap: de rastermaat, of 0,01 m in *Vrij*. Een getypte waarde gaat in *Raster* naar het raster.

## Bedieningspaneel (plan 42)

### Het losse paneel is een eigen venster van Windows, maar zonder scherm niet — *Bevestigd 2026-11-28*

**Wat je ziet:** het paneel dat je met ⧉ losmaakt, staat in een eigen venster dat je naar een ander scherm kunt slepen. In een headless zelftest is het een zwevend venster binnen het hoofdvenster.

**Waarom:** het venster vraagt een echt venster van het besturingssysteem (`ForceNative`); zonder weergaveserver valt Godot terug op een ingebed venster. De rest van de dialogen blijft ingebed. Het venster moet onzichtbaar zijn als `ForceNative` wordt gezet, anders meldt Godot een fout.

**Wat nog niet gecontroleerd is:** de beeldsnelheid met het venster open, de eigen menu's in het venster en een tweede scherm.

### Het programmeervenster: wat Godot 4.7.2 wel en niet doet — *Bevestigd 2026-12-01*

Gemeten met de zelftest `plcwin`, zonder scherm en met een scherm. Voor wie het venster verder bouwt:

- **Eigen venster**: een `Window` met `ForceNative = true` is een echt venster van Windows (zet het onzichtbaar vóór je `ForceNative` zet). Zonder weergaveserver is het een ingebed venster, en `CodeEdit`, signalen en knoppen werken er gewoon in.
- **Menu's en dialogen**: met `GuiEmbedSubwindows = true` op het venster zelf is een `PopupMenu` in dat venster ingebed (het is geen los venster van Windows).
- **Omzetten**: verbergen, `ForceNative` omzetten en weer tonen werkt, van eigen venster naar zwevend venster en terug, zonder dat het venster opnieuw gemaakt hoeft te worden.
- **Een ingebed venster neemt de toetsen**: zolang een zwevend venster de focus heeft, komen toetsen niet bij het hoofdvenster. Een `.` in het venster doet dus geen *Stap*; in een eigen venster van Windows komt de toets sowieso niet bij het hoofdvenster.
- **`CodeEdit`** heeft wat een ST-editor nodig heeft: een eigen `SyntaxHighlighter` in C# (override van `_GetLineSyntaxHighlighting`, met `color` per kolom), `GetRectAtLineColumn`, een eigen gutter (`AddGutter`, `SetGutterType`, `SetLineGutterText`) en code-aanvulling (`AddCodeCompletionOption`, `UpdateCodeCompletionOptions`).
- **Headless** is het hoofdvenster maar 64 × 64 pixels groot: een venster dat je centreert, krijgt een negatieve plek en Godot meldt `Window 0 spawned at invalid position`. Zet het er met een rechthoek op (0, 0).
- **Toetsen versturen in een test**: `Window.PushInput` doet in Godot 4.7.2 ook het ongehandelde deel; `PushUnhandledInput` erbovenop geeft een waarschuwing.
- **F7 en andere sneltoetsen van het venster**: vang ze op met `_Input` van een node in dat venster. `_ShortcutInput` krijgt een toets die met `PushInput` in een test wordt gestuurd niet. Tekst die je in een test met `CodeEdit.Text` zet, geeft geen `TextChanged`: roep het signaal zelf aan als iets op het typen moet reageren.
- **Aanvullen**: `CodeCompletionPrefixes` met alle letters, de punt en de underscore laat `CodeEdit` na elke toets om opties vragen (`CodeCompletionRequested`); de opties zijn terug te lezen met `GetCodeCompletionOptions()` (`insert_text`).

**Nog niet gemeten:** het venster op een tweede scherm en de beeldsnelheid tijdens een draaiende simulatie. Met het venster open en de scène stil haalt het hoofdvenster ongeveer 60 beelden per seconde (de verversing van het scherm).

### Laden en starten: wat er vooral fout kan gaan — *Bevestigd 2026-12-01*

- **De toestand van de PLC staat nergens opgeslagen**: *STOP*, *RUN* en *FOUT* volgen uit de verbinding die de scène nu heeft. Een reset zet de PLC op een koude start en haalt hem uit *FOUT*, en een wijziging van de scène verbreekt de verbinding; een bewaarde toestand zou dan liegen.
- **De band blijft draaien na Stoppen**: de uitgangen die de PLC laatst schreef, blijven anders in de ingang van de actuatoren staan. *Stoppen* zet ze daarom zelf op nul en legt ze vast.
- **Een timer die de editor overleeft**: het oplichten van een regel na een klik op een melding eindigt met een timer. Wordt het programma intussen vervangen (een nieuwe scène), dan meldde Godot `ObjectDisposedException`; het beëindigen controleert nu of de editor nog bestaat.
- **Eerst de modus, dan de symbolen**: *Laden en starten* schakelt van ontwerpen naar simuleren; dat maakt nieuwe tags. De I/O-symbolen moeten dus daarna worden gelezen, niet ervoor.

### De I/O-tabel en wat er gebeurt als de scène verandert — *Bevestigd 2026-12-01*

- **Een wijziging van de scène verbreekt de ingebouwde PLC niet meer.** `Main.ApplyScene` bindt het geladen programma opnieuw tegen de nieuwe tags (`PlcSession.Rebind`): compileert het nog, dan blijft de PLC in RUN met een koude start; anders gaat hij naar STOP en zegt de statusbalk *PLC: fout na wijziging van de scène*. Een verbinding met Modbus of de test-PLC wordt nog wel verbroken. De PLC start niet vanzelf weer als de scène later weer past: laad het programma opnieuw.
- **De meldingen gaan over de tekst die je ziet.** Na een wijziging van de scène controleert het venster de getypte tekst, niet de tekst die geladen is. Heb je na het laden iets getypt, dan kan de PLC gestopt zijn door de geladen tekst terwijl de meldingen over de getypte tekst gaan.
- **Een verdwenen variabele zonder lijkende naam geeft `T002`**, niet `T001`: de melding noemt dan geen suggestie. Een test die op `T001` let, moet beide accepteren.
- **Tekst in een `CodeEdit` vervangen en ongedaan maken**: `Text = …` wist de geschiedenis van ongedaan maken. Vervang je een hele tekst in één stap, doe dat dan met `BeginComplexOperation`, `SelectAll`, `InsertTextAtCaret` en `EndComplexOperation`; na ongedaan maken komt het signaal `TextChanged` uitgesteld, binnen een paar beelden. Wie de tekst meteen in een model nodig heeft, schrijft hem er zelf in.
- **Een eigen teken-callback van een cel in een `Tree` (`SetCustomDrawCallback`) wordt alleen aangeroepen als de cel in `CELL_MODE_CUSTOM` staat.** Teken er dan op met `Tree.GetCustomDrawingCanvasItem()` (`RenderingServer.CanvasItemAddLine`). Zo staat een verdwenen variabele doorgestreept in de tabel. Zonder scherm wordt er niets getekend, dus alleen een zelftest met een venster ziet het.
- **Het venster werd breder dan het scherm**: een label zonder `ClipText` in de statusbalk zet de minimale breedte van het hele venster, en de tabel liep bij 960 pixels buiten beeld. De langste tekst (*Gecontroleerd: …*) kapt nu af.
### Live waarden: wat er vooral fout kan gaan — *Bevestigd 2026-12-01*

- **Een eigen tekening in een `CodeEdit` is niet te zien**: `_Draw` van een afgeleide `CodeEdit` wordt wel aangeroepen, maar wat erin getekend wordt komt niet op het scherm (de labels achter de regels waren onzichtbaar en een felle rechthoek in `_Draw` ook; alleen wat de editor zelf tekent, zoals de tint en het teken in de gutter, is te zien). Teken in een kind-`Control` over de editor (volledige rechthoek, `MouseFilter = Ignore`, de plek van een regel uit `GetRectAtLineColumn` van de ouder) en laat hem elk beeld opnieuw tekenen zolang er iets te tekenen is, anders lopen de tekeningen niet mee met het scrollen. Zo staan de labels achter de regels (`StLiveLayer`) en de onderstreping van een melding (`StMarkLayer`). Een teller die zegt dat er getekend is, bewijst niets over de pixels: lees de afbeelding van het venster terug (`GetTexture().GetImage()`) en zoek de kleur op de plek.
- **`GetRectAtLineColumn(regel, kolom)` geeft de rechthoek van het teken vóór die kolom** (Godot 4.7.2): kolom 0 en kolom 1 geven dezelfde x, en kolom *n* de x van teken *n* − 1. Wie iets onder of tegen een kolom tekent, zit een teken te vroeg; de onderstreping van een melding stond daardoor eerst één teken links van de tekst. De y en de hoogte van de rechthoek kloppen wel, en `GetRectAtLineColumn(regel, 0)` ook (het begin van de tekst). De onderstreping meet daarom de breedte van de tekst vóór de kolom met het lettertype van de editor (`Font.GetStringSize`), vanaf het begin van de tekst (`GetTotalGutterWidth()` plus de linkermarge van de stijl `normal`, min `ScrollHorizontal`). De breedtes in de rechthoeken zijn hele getallen (8 bij een teken van 8,67 pixels): reken op een à twee pixels.
- **Een geschreven waarde is niet meteen te zien**: ze geldt bij het begin van de volgende scan. In pauze dus pas na *Stap*; de tabel toont tot dan `TRUE → FALSE`.
- **Schrijven in een I/O-variabele doet niets**: een scan zet de ingangen over de variabele heen en het programma schrijft de uitgangen zelf. Een I/O-variabele forceer je via zijn tag; die force staat ook in het tabblad *Tags*.
- **Na een FOUT weigert *Laden en starten* elk programma**: de melding van de PLC staat in *Meldingen* en is een fout; telt ze mee als resultaat van *Controleren*, dan wordt het opnieuw laden geblokkeerd. Ze telt daar niet mee.
- **Een lange melding maakt het venster breder dan het is**: de minimale breedte van de statusbalk groeit met de tekst en alles wordt afgesneden. Het label met de toestand van de PLC heeft een eigen breedte en kapt af met puntjes; de tooltip heeft de hele tekst.
- **Een waarde achter de verkeerde regel**: de regels van de labels en van een FOUT komen uit het geladen programma. Is de tekst daarna veranderd, dan verdwijnen de labels en wordt de regel van een FOUT niet meer gemarkeerd, tot het programma opnieuw is geladen of de tekst terug is.
- **Een tekst in de vraag wordt niet gelezen**: een waarde is code (`TRUE`, `42`, `16#FF`, `1.5`, `T#2s300ms`), met een punt als decimaalteken. `1,5` en een kaal `2300` voor een TIME worden geweigerd, met een voorbeeld in de melding.

### De knop **Ingebouwde test-PLC** is uit in een nieuwe scène — *Bevestigd 2026-11-28*

**Waarom:** de test-PLC heeft `Start button`, `Stop button` en `Run lamp` nodig, en een nieuwe scène heeft die niet. **Oplossing:** zet in **Scène ▾ → Bedieningspaneel…** het vinkje van de vaste drie aan (en geef de scène onderdelen die bij de sorteerlogica passen).

## Kraan en robot met een getal (plan 44)

### De kraan gaat naar het verkeerde vak, of de robot naar de vorige positie — *Bevestigd 2026-11-29*

**Symptoom**: met *Doelvak als getal* (of *Positie als getal*) rijdt de kraan naar het vak van de vorige `go`; het nieuwe vaknummer lijkt een rit te laat.
**Oorzaak**: het PLC-programma zet `go` aan en schrijft het getal pas in de scan daarna. De app leest `go` op de opgaande flank, op dat moment staat het oude getal er nog. Met vier bits speelt hetzelfde, maar bij een getal valt het minder op.
**Oplossing**: schrijf het getal in dezelfde scan als `go`, of eerder. In ST: eerst `IO.oCraneTarget := nVak;` en pas daarna `IO.oCraneGo := TRUE;` (of in dezelfde scan, vóór de uitgangen worden geschreven).

### `go line` geeft error en de arm beweegt niet — *Bevestigd 2026-11-29*

**Symptoom**: `error` gaat aan zodra `go line` komt; er beweegt niets.
**Oorzaak**: de lijn wordt vooraf in stappen van 5 mm doorgerekend en dan geweigerd als één punt onbereikbaar is, een as buiten zijn bereik komt, een as meer dan 10° tussen twee stappen springt (vlak langs de voet), `rz` buiten ± 400° ligt, of de arm begint met de grijper schuin (bijvoorbeeld na een geleerde positie).
**Oplossing**: begin met de grijper omlaag (`go` naar home of `go point`), kies een eindpunt binnen bereik en laat de lijn niet vlak langs de voet lopen; knip een lange lijn in twee stukken met een tussenpunt.

## Eigen adressen en namen (plan 43)

### Een eigen adres is automatisch geworden — *Bevestigd 2026-11-28*

**Symptoom**: bij het openen of na een wijziging meldt de statusregel dat het eigen adres van een tag niet kon blijven.
**Oorzaak**: een dubbel adres (twee tags op dezelfde plek, bijvoorbeeld in een met de hand bewerkt bestand), een adres buiten het bereik, of de soort van de tag past niet meer bij het gebied (een instelling veranderde de tag).
**Oplossing**: kies het adres opnieuw bij *Aansluitingen* of in de I/O-lijst. Het bestand opent altijd en andere adressen veranderen niet.

### De knop **Ingebouwde test-PLC** is uit nadat ik een adres koos — *Bevestigd 2026-11-28*

**Symptoom**: in de MVP-scène is de knop grijs; de tooltip noemt een tag die ergens anders staat, of een gebied met meer dan 64 adressen.
**Oorzaak**: de test-PLC kent alleen de adressen van de MVP-scène en heeft 64 adressen per gebied.
**Oplossing**: zet de tag terug met ↺, of bestuur de scène met een eigen programma.

### Een variabelenaam heeft een cijfer erachter gekregen — *Bevestigd 2026-11-28*

**Symptoom**: `IO.iAtPusher2` terwijl je `IO.iAtPusher` verwachtte.
**Oorzaak**: twee tags leiden dezelfde naam af (`At pusher` en `At-pusher`), en Structured Text maakt geen onderscheid tussen hoofdletters en kleine letters.
**Oplossing**: kies de naam zelf bij *Aansluitingen* of in de I/O-lijst.

## Windows-export (plan 32)

### Export: "no solution file was found at …\src\FactorySim.App\FactorySim.App.sln" — *Bevestigd 2026-11-24*

**Symptoom**: `bash tools/export.sh` (of *Project → Export*) geeft per C#-script `ERROR: Export .NET Project: This project contains C# files but no solution file was found` en `res://….cs is a C# file but no solution file exists`. Er komt toch een `Ladderlane.exe` en een `.pck`, maar geen map `data_FactorySim.App_windows_x86_64`; zo'n exe start zonder C#.
**Oorzaak**: Godot zoekt de solution naast `project.godot`, met de naam van `dotnet/project/assembly_name` (`FactorySim.App.sln`). De repo had alleen `FactorySim.sln` in de root.
**Oplossing**: `src/FactorySim.App/FactorySim.App.sln` met App en Core en de configuraties `Debug`, `ExportDebug`, `ExportRelease`. Het exportscript stopt nu met `EXPORT FAILED` als Godot een `ERROR` meldt of als de DLL's ontbreken.

### Export: `ERROR: Condition "f.is_null()" is true` bij `get_multiple_md5` — *Gezien 2026-12-06, oorzaak niet vastgesteld*

**Symptoom**: `bash tools/export.sh` stopt met `EXPORT FAILED: Godot reported errors`; in `export/godot-export.log` staan deze regels tussen het opnieuw importeren van alle assets. Het aantal verschilt per keer (2, daarna 7).
**Oplossing**: laat Godot eerst zelf importeren (`godot --headless --path src/FactorySim.App --import`) en exporteer direct daarna; de export had toen niets meer te importeren en gaf geen fouten. Het importeren zelf kan dezelfde regels nog melden (4 bij de laatste keer); die kun je negeren zolang de export daarna schoon is. Zet de `.import`-bestanden pas na de export terug: na `git checkout -- "*.import"` importeert de volgende export alles opnieuw. Op 2026-12-06 nog een keer gezien: de `.import`-bestanden vóór de export teruggezet, 5 van deze fouten; een tweede export direct daarna was schoon.

### De robot pakt een doos niet meer — *Nieuw*

**Symptoom**: de zuignap pakt een item niet; `<naam> item` blijft uit en `<naam> error` is aan zolang `grip` aan staat.
**Oorzaak**: het item is zwaarder dan de maximale last van de robot (standaard 3 kg voor de kleine robot, 12 kg voor de grote, 25 kg voor de extra grote). Een grote doos is 4 kg.
**Oplossing**: kies een grotere robot of verhoog *Max. last (kg)* in het eigenschappenpaneel (1–50). `error` gaat uit zodra `grip` uit gaat.

### Export: de zip mislukt met "het bestand … Ladderlane.exe wordt gebruikt door een ander proces" — *Bevestigd 2026-11-24*

**Symptoom**: `Compress-Archive` in `tools/export.sh` faalt direct na de export.
**Oorzaak**: vlak na het schrijven houdt een ander proces (waarschijnlijk de virusscanner) de nieuwe exe van 105 MB nog even vast.
**Oplossing**: het script probeert de zip tot zes keer, met 10 s ertussen.

### Export: "Invalid version number "0.1.0-beta.1"" — *Bevestigd 2026-11-24*

**Symptoom**: een waarschuwing bij de export; de exe krijgt dan geen versie in *Eigenschappen → Details*.
**Oorzaak**: de versie van een Windows-exe mag alleen cijfers en punten bevatten; zonder `application/file_version` neemt Godot `config/version`.
**Oplossing**: `application/file_version` en `product_version` in `export_presets.cfg` op `0.1.0.1` (beta 1). Bij een nieuwe versie bijwerken; `tools/export.sh` waarschuwt als ze niet bij `config/version` passen.

### De werkbalk is bij 1280 px te breed na een nieuwe knop — *Bevestigd en opgelost 2026-12-02*

**Symptoom**: de zelftest `ui` faalt bij 1280 px in de simulatiemodus (werkbalk 1309 px, venster 1280). **Oorzaak**: een extra icoon in de werkbalk en een langere tekst op de PLC-knop (`FixWidth` neemt de breedste tekst). **Oplossing**: zet een nieuwe knop in de hoek van de 3D-weergave (`Shell.ViewButtons`), naast de knop die het paneel losmaakt, en controleer met `--selftest=ui` en `--selftest=ui --lang=en`.

### Een zelftest geeft een andere uitkomst bij de wielsorteerder als er eerder een bewerking was — *Bevestigd en opgelost 2026-11-30*

**Symptoom**: in de zelftest `snap` liepen de dozen over de 45°-wielsorteerder soms 0,8 cm en soms 7,6 cm naast de middellijn van de uitgaande band, en vroeger viel er een doos van de baan. Het verschil verscheen zodra er vóór de rij een extra onderdeel was geplaatst, ook als de scène daarna opnieuw werd begonnen.

**Oorzaak**: er blijft niets in de editor hangen. Bij het opnieuw opbouwen van een scène worden oude onderdelen met `QueueFree` weggehaald, dus hun lichamen staan tot het einde van het frame nog in de physics-wereld terwijl de nieuwe worden gemaakt. Elke bewerking in hetzelfde frame verandert daardoor de interne nummers van de lichamen en de volgorde waarin de physics de contacten oplost. Een doos die half op de band en half op het diagonale dek van de sorteerder ligt, draait dan 1° of 20°. Bewezen met wegwerplichamen: aan het einde van het frame weggegooid veranderen ze de uitkomst, meteen weggegooid niet; een andere snelheid van de sorteerder (tot 1 %) doet niets.

**Oplossing**: het dek van de wielsorteerder en de kettingovername heeft een wrijving van 0,5 in plaats van 1,0 (`DeckFriction` in `Parts/WheelSorter.cs`). De zelftest `bodyorder` bouwt de rij vijf keer, elke keer na een andere geschiedenis: bij een dekwrijving van 0,7 en hoger geven vier geschiedenissen 7,6 cm en één 0,8 cm, bij 0,5 liggen alle vijf op 0,3 cm. Een doos (wrijving 0,7) krijgt van een band en een dek van 1,0 dezelfde gecombineerde wrijving, waarschijnlijk is de verdeling over de twee oppervlakken dan onbepaald; meer solverstappen (`velocity_steps` 30) of de contactcache uitzetten helpt niet. Faalt een zelftest alleen als een ander stuk code eerder loopt, zoek dan eerst naar zo'n afhankelijkheid van de volgorde en niet naar een toestand die blijft hangen.

### Een band klikt niet of loopt naast de baan van de dozen bij een wielsorteerder met een andere hoek dan 45° — *Bevestigd en opgelost 2026-12-02*

**Symptoom**: een wielsorteerder met `"angle": 30` of `60` in de `params` van het onderdeel (scènebestand) voert de dozen onder die hoek af, maar een band die je bij de schuine uitgang houdt klikt niet (30°) of klikt onder 45° (60°); de dozen lopen dan ver naast de middellijn van de band.

**Oorzaak**: de uitgangen werden berekend met de hoek en de maten uit de bibliotheek, het onderdeel in de scène neemt ze uit het onderdeel zelf. Daarnaast was de plek van de uitgang alleen bij 45° gemeten (de doos begint te draaien ± 0,15 m na het begin van het dek, bij elke hoek en lengte, niet op 0,5 × cos(hoek) van het midden).

**Oplossing**: de uitgangen volgen `angle`, `length` en `width` van het onderdeel en liggen op breedte/2 ÷ tan(hoek) − lengte/2 + 0,15 m (zie *SCENES.md*). Gemeten met de zelftest `sorterangle` bij 30°, 60° en 75° (dek van 1,0 m) en 45° (dek van 1,4 m): de dozen lopen binnen 2 cm van de middellijn. Onder 30° en tussen 75° en 90° is niets gemeten; het model toont altijd de wielen van 45°.

### Nederlandse tekst in de Engelse UI (`--lang=en`) — *Bevestigd en opgelost 2026-12-04*

**Symptoom**: met de Engelse UI heet een nieuwe scène *Nieuwe scène* en zegt de statusbalk bij een externe PLC en ×4 *Externe PLC loopt op echte tijd: …*.
**Oorzaak**: beide teksten werden in `FactorySim.Core` gemaakt als vaste Nederlandse tekst, buiten de taalbestanden om.
**Oplossing**: een tekst die in Core ontstaat en op het scherm komt, gaat via `Strings.Or("sleutel", "Nederlandse tekst", …)` of `strings.TOr(…)`, met de sleutel in elk bestand in `lang/`. Zonder taalbestanden (de unit tests) blijft het Nederlands. Wil je de vertaling unit-testen, geef de methode dan een optionele `Strings` mee (zoals `Scene.NewName` en `SimController.TimeScaleWarning`) en test met `new Strings(talen, "en")`; zet `Strings.Current` niet in een unit test, want de tests lopen parallel en veel tests verwachten de Nederlandse tekst.

### Een zelftest slaagt in het Nederlands en faalt met `--lang=en` — *Bevestigd en opgelost 2026-12-04*

**Symptoom**: `--selftest=freeplace --lang=en` faalt na ± 7 s op "button Vrij … FAILED" en slaat de rit met de dozen over; zonder `--lang=en` slaagt hij.
**Oorzaak**: de controle zocht het Nederlandse woord `Vrij` in de statusregel.
**Oplossing**: vergelijk in een zelftest met de vertaalde tekst van de actieve taal (`T("place.now.free")`) of met de toestand (`Editor.PlacementMode`), nooit met een vaste tekst. `regress.sh` draait `ui` en `freeplace` ook met `--lang=en`.

## Naam en gebruikersmap (plan 86)

### Waar zijn mijn scènes gebleven na de nieuwe naam? — *Bekend 2026-12-06*

- **Symptoom**: na het bijwerken staan eigen scènes, blokken of instellingen niet in de app.
- **Oorzaak**: sinds de app Ladderlane heet, schrijft hij in `%APPDATA%\Ladderlane\`; daarvoor was dat `%APPDATA%\Godot\app_userdata\FactorySim\`.
- **Oplossing**: bij de eerste start kopieert de app alles uit de oude map naar de nieuwe, één keer. Niets wordt overschreven en de oude map blijft staan. Het merkteken `.migrated-from-old-folder` in de nieuwe map zegt dat het klaar is. Lukt een bestand niet, dan staat dat in het log (regels met `Plan 86:`) en probeert de volgende start het opnieuw. Zelf opnieuw laten kopiëren: sluit de app en verwijder het merkteken.

### De nieuwe gebruikersmap bestaat al vóór de eerste start — *Gezien 2026-12-06*

- **Symptoom**: na `bash tools/export.sh` staat er al een `%APPDATA%\Ladderlane\` met alleen een lege map `objectdb_snapshots`, terwijl de app niet is gestart.
- **Oorzaak**: de Godot-editor, ook headless bij het exporteren, maakt de gebruikersmap van het project aan.
- **Gevolg**: geen. De eenmalige kopie kijkt alleen naar het merkteken `.migrated-from-old-folder`, niet of de map bestaat. Houd dat zo.

### De naam in `project.godot` veranderen verplaatst `user://` — *Bevestigd 2026-12-06*

- **Oorzaak**: zonder eigen map is `user://` gelijk aan `%APPDATA%\Godot\app_userdata\<config/name>\`. Een andere naam levert dan stil een lege map op en alles lijkt weg.
- **Oplossing**: `application/config/use_custom_user_dir=true` met `custom_user_dir_name="Ladderlane"`. Nagegaan met Godot 4.7.2 .NET: `user://` is dan precies `%APPDATA%\Ladderlane\` (zonder `Godot\app_userdata`) en `OS.GetDataDir()` geeft `%APPDATA%`. De naam van de map hangt daarna niet meer van `config/name` af. De zelftest `ui` controleert de map.
- Een proces met een andere omgevingsvariabele `APPDATA` krijgt ook een andere `user://`. Zo test je zonder aan echte gegevens te komen.

## Opdrachten (plan 83)

### Een opdrachtbestand wordt geweigerd met "het veld … kent deze versie niet" — *Verwacht*
- **Symptoom**: bij het laden staat er een melding als *Het veld ‘goals[0].kind’ kent deze versie niet. Controleer de spelling.*
- **Oorzaak**: een veld dat de versie niet kent wordt met opzet geweigerd. Een typfout als `kind` voor `kinds` (of `max` bij een doel dat alleen `min` heeft) zou anders stilletjes een makkelijker doel geven: zonder `kinds` telt elke soort.
- **Oplossing**: verbeter de naam van het veld. Welke velden bij welk `type` horen staat in `SCENES.md`, *Het opdrachtbestand*. Opmerkingen (`//`) en een komma achter het laatste item mogen wel.

### Een `never`-doel faalt, terwijl de tags niet tegelijk aan leken — *Verwacht*
- **Symptoom**: het doel zegt dat twee tags tegelijk aan stonden, voor het eerst na een paar seconden.
- **Oorzaak**: de tags worden bekeken in elke tick van de simulatie, zoals de onderdelen ze krijgen: na de scan van de PLC. Schrijft een programma in één scan eerst de ene en daarna de andere tag aan, dan telt alleen de stand aan het eind van de scan. Staan er drie of meer tags in het doel, dan mag hooguit één van hen tegelijk aan zijn, niet alleen "niet allemaal".
- **Oplossing**: zet de tag van de ene richting uit vóór je de andere aanzet, in dezelfde scan, en kijk in het tabblad *Trace* in welke tick beide aan stonden.
