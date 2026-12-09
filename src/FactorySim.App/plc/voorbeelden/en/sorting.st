(* Sorting by height for the MVP scene — own work, for the built-in PLC.
   Start/stop, and high boxes go into the side lane with the pusher; low boxes ride on.
   No monitoring of the pusher (that comes with the timers in a later step). *)
PROGRAM Sorting
VAR
    bRun    : BOOL;         (* line running *)
    nStep   : INT := 0;     (* 0 = transport, 10 = push, 20 = back *)
    nSorted : UDINT;        (* number of boxes sorted out *)
END_VAR

(* Start/stop: stop wins, and only while the simulation runs *)
IF IO.iStop OR NOT IO.iSimRunning THEN
    bRun := FALSE;
ELSIF IO.iStart THEN
    bRun := TRUE;
END_IF

(* Sorting step *)
CASE nStep OF
    0:  (* transport *)
        IF bRun AND IO.iAtPusher AND IO.iHighBox AND IO.iPusherBack THEN
            nStep := 10;
        END_IF

    10: (* belt stopped, pusher out *)
        IF IO.iPusherFront THEN
            nSorted := nSorted + 1;
            nStep := 20;
        END_IF

    20: (* pusher back *)
        IF IO.iPusherBack THEN
            nStep := 0;
        END_IF
END_CASE

(* Outputs *)
IO.oConveyor := bRun AND (nStep = 0);
IO.oPusher   := (nStep = 10);
IO.oEmitter  := bRun;
IO.oRunLamp  := bRun;
