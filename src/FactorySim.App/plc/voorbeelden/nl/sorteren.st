(* Sorteren op hoogte voor de MVP-scène — eigen werk, voor de ingebouwde PLC.
   Start/stop, en hoge dozen gaan met de pusher de zijbaan in; lage dozen rijden door.
   Zonder bewaking van de pusher (die komt met de timers in een latere stap). *)
PROGRAM Sorteren
VAR
    bRun    : BOOL;         (* installatie in bedrijf *)
    nStep   : INT := 0;     (* 0 = transport, 10 = duwen, 20 = terug *)
    nSorted : UDINT;        (* aantal uitgesorteerde dozen *)
END_VAR

(* Start/stop: stop wint, en alleen als de simulatie draait *)
IF IO.iStop OR NOT IO.iSimRunning THEN
    bRun := FALSE;
ELSIF IO.iStart THEN
    bRun := TRUE;
END_IF

(* Sorteerstap *)
CASE nStep OF
    0:  (* transport *)
        IF bRun AND IO.iAtPusher AND IO.iHighBox AND IO.iPusherBack THEN
            nStep := 10;
        END_IF

    10: (* band stil, pusher uit *)
        IF IO.iPusherFront THEN
            nSorted := nSorted + 1;
            nStep := 20;
        END_IF

    20: (* pusher terug *)
        IF IO.iPusherBack THEN
            nStep := 0;
        END_IF
END_CASE

(* Uitgangen *)
IO.oConveyor := bRun AND (nStep = 0);
IO.oPusher   := (nStep = 10);
IO.oEmitter  := bRun;
IO.oRunLamp  := bRun;
