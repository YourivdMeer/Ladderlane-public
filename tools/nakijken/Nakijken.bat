@echo off
rem Ladderlane: kijk een map met ingeleverde programma's na, zonder venster.
rem
rem   Sleep de map met de .fsplc.json-bestanden van de leerlingen op dit bestand,
rem   of dubbelklik en typ de map. De opdracht (.fsassignment.json) is de enige in die
rem   map of in de map erboven; staan er meer, dan vraagt dit bestand welke.
rem   Het rapport (rapport.csv) komt in de map met de programma's.
rem
rem   Zelf op te geven: Nakijken.bat "C:\pad\naar\map" [snelheid]
rem   De snelheid is hoeveel keer sneller dan de echte tijd (standaard 32; de uitslag
rem   hangt er niet van af).
setlocal EnableExtensions DisableDelayedExpansion

rem De uitvoer van de app is UTF-8. De codetabel gaat alleen op 65001 zolang die uitvoer op het scherm komt
rem en daarna weer terug naar wat hij was, zodat de vragen en de rest van het venster niet veranderen.
for /f "tokens=2 delims=:" %%C in ('chcp ^<nul') do set /a OLDCP=%%C
if not defined OLDCP set "OLDCP=850"

set "EXE=%~dp0Ladderlane.exe"
if not exist "%EXE%" goto geenexe

set "MAP=%~1"
if defined MAP goto mapgekozen
echo Sleep de map met ingeleverde programma's op Nakijken.bat, of typ hier de map.
set /p "MAP=Map: "
:mapgekozen
if not defined MAP goto einde
set "MAP=%MAP:"=%"
if "%MAP:~-1%"=="\" set "MAP=%MAP:~0,-1%"

rem Is er een bestand neergezet in plaats van een map, dan is het de map waar het in staat.
if exist "%MAP%\" goto mapbestaat
if not exist "%MAP%" goto geenmap
for %%I in ("%MAP%") do set "MAP=%%~dpI"
set "MAP=%MAP:~0,-1%"
if not exist "%MAP%\" goto geenmap
:mapbestaat

set "SNELHEID="
if not "%~2"=="" set "SNELHEID=--grade-speed=%~2"
set "RAPPORT=%MAP%\rapport.csv"
set "OPDRACHT="

echo.
echo Nakijken van: %MAP%
echo Dit duurt even; er gaat geen venster open.
echo.

:nakijken
rem Ladderlane.exe is een venster-programma: cmd wacht er niet op en de uitvoer komt niet in een bestand
rem met een gewone omleiding. PowerShell (op elke Windows 10 en 11) wacht wel, vangt de uitvoer op en geeft
rem de exitcode door.
set "GRADEARG=--grade"
if defined OPDRACHT set "GRADEARG="--grade=%OPDRACHT%""
set "EXTRA="
if defined SNELHEID set "EXTRA= %SNELHEID%"
set "GRADEARGS=--headless -- %GRADEARG% "--submissions=%MAP%" "--report=%RAPPORT%"%EXTRA%"
set "LOG=%TEMP%\ladderlane-nakijken.log"
set "LOGERR=%TEMP%\ladderlane-nakijken-fouten.log"
if exist "%LOG%" del "%LOG%"
if exist "%LOGERR%" del "%LOGERR%"
powershell -NoProfile -Command "$p = Start-Process -FilePath $env:EXE -ArgumentList $env:GRADEARGS -Wait -PassThru -RedirectStandardOutput $env:LOG -RedirectStandardError $env:LOGERR; exit $p.ExitCode" < nul
set "CODE=%errorlevel%"
chcp 65001 >nul
if exist "%LOG%" findstr /v /b /c:"Godot Engine" "%LOG%"
if exist "%LOGERR%" type "%LOGERR%"
chcp %OLDCP% >nul
echo.
if "%CODE%"=="0" goto gelukt
if "%CODE%"=="2" goto meerdere
echo Het nakijken is niet gelukt (code %CODE%); lees de melding hierboven.
goto einde

:gelukt
echo Het nakijken is klaar. Open het rapport met een dubbelklik:
echo   %RAPPORT%
goto einde

:meerdere
echo Er staat meer dan een opdracht bij deze programma's.
set "OPDRACHT="
set /p "OPDRACHT=Sleep de opdracht (.fsassignment.json) die je wilt gebruiken hierheen en druk op Enter: "
if not defined OPDRACHT goto einde
set "OPDRACHT=%OPDRACHT:"=%"
goto nakijken

:geenexe
echo Ladderlane.exe staat niet naast dit bestand: %EXE%
goto einde

:geenmap
echo Die map bestaat niet: %MAP%

:einde
echo.
pause
endlocal
