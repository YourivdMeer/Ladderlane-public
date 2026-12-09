#!/usr/bin/env bash
# Full regression: build, unit and integration tests, the public check, every scene self-test headless,
# ui in English, plc:50 and api against the fake PLC, plc:50 against the built-in test PLC and the built-in ST PLC (the example and the acceptance program), and twelve
# self-tests with a window. Takes about 40 minutes.
#
#   bash tools/regress.sh                (Git Bash, from anywhere)
#   bash tools/regress.sh --test-runner  (checks the verdicts below against fake Godot runs; seconds)
#
# Plan 39: a self-test fails when Godot exits with a code other than 0, when there is no line
# "SELFTEST RESULT: PASS", when a check says FAILED, or when the log shows a crash after the result
# ("Leaked unsafe reference", "Illegal instruction", Godot's crash handler). The full log of every run
# is kept in $TMP. The last line is "REGRESS: PASS (n runs)" or "REGRESS: FAIL: <what>"; the exit code
# is 0 only when everything passed.
cd "$(dirname "$0")/.." || exit 1
G="${GODOT:-../tools/godot-4.7.2/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe}"
TMP="${TMPDIR:-/tmp}/factorysim-regress"
mkdir -p "$TMP"

FAILS=()
RUNS=0

# verdict LABEL EXIT_CODE LOG: records a failure when the run did not end cleanly with PASS.
verdict() {
  local label="$1" rc="$2" log="$3" why=()
  RUNS=$((RUNS + 1))
  [ "$rc" -ne 0 ] && why+=("exit code $rc")
  grep -q "SELFTEST RESULT: PASS" "$log" || why+=("no PASS")
  grep -q "FAILED" "$log" && why+=("a check FAILED")
  grep -qE "Leaked unsafe reference|Illegal instruction|CrashHandlerException|Program crashed with signal" "$log" && why+=("crash or leak after the result")
  if [ ${#why[@]} -gt 0 ]; then
    local IFS=", "
    echo "   FAIL: ${why[*]} (log: $log)"
    FAILS+=("$label")
  fi
}

# run_godot LABEL EXTRA_PATTERN ARGS...: runs Godot with ARGS, keeps the log, shows the result lines.
run_godot() {
  local label="$1" extra="$2"
  shift 2
  local log="$TMP/$(printf '%s' "$label" | tr -c 'A-Za-z0-9_.-' '_').log"
  echo "== $label"
  "$G" "$@" > "$log" 2>&1
  local rc=$?
  grep -E "SELFTEST RESULT|FAILED${extra:+|$extra}" "$log"
  verdict "$label" "$rc" "$log"
}

# check_step LABEL OK_PATTERN FAIL_PATTERN LOG: a non-Godot step (build, tests, public check).
check_step() {
  local label="$1" ok="$2" bad="$3" log="$4"
  RUNS=$((RUNS + 1))
  if ! grep -qE "$ok" "$log" || grep -qE "$bad" "$log"; then
    echo "   FAIL (log: $log)"
    FAILS+=("$label")
  fi
}

finish() {
  if [ ${#FAILS[@]} -eq 0 ]; then
    echo "REGRESS: PASS ($RUNS runs)"
    return 0
  fi
  local IFS=", "
  echo "REGRESS: FAIL: ${FAILS[*]} (logs in $TMP)"
  return 1
}

if [ "$1" = "--test-runner" ]; then
  # Fake Godot runs; each must get the verdict in its name.
  FAKE="$TMP/fake-godot"
  mkdir -p "$FAKE"
  fake() {      # fake NAME EXIT_CODE LINE...
    local name="$1" code="$2"
    shift 2
    { echo '#!/usr/bin/env bash'; for line in "$@"; do printf 'echo %q\n' "$line"; done; echo "exit $code"; } > "$FAKE/$name.sh"
    chmod +x "$FAKE/$name.sh"
  }
  fake pass_clean 0 "SELFTEST ui view: ok" "SELFTEST RESULT: PASS"
  fake fail_crash_code 132 "SELFTEST RESULT: PASS" "Illegal instruction"
  fake fail_leak 0 "SELFTEST RESULT: PASS" "ERROR: Leaked unsafe reference to object" "   at GodotObject.Finalize()"
  fake fail_no_result 0 "SELFTEST start mode=ui"
  fake fail_check 1 "SELFTEST ui filter: FAILED" "SELFTEST RESULT: FAIL"
  problems=0
  for script in "$FAKE"/*.sh; do
    name="$(basename "$script" .sh)"
    before=${#FAILS[@]}
    G="$script" run_godot "$name" "" > /dev/null
    failed=$([ ${#FAILS[@]} -gt "$before" ] && echo yes || echo no)
    want=$([ "${name#fail_}" != "$name" ] && echo yes || echo no)
    if [ "$failed" = "$want" ]; then echo "ok   $name"; else echo "BAD  $name (failed=$failed)"; problems=$((problems + 1)); fi
  done
  FAILS=()
  echo "RUNNER TEST: $([ $problems -eq 0 ] && echo PASS || echo FAIL)"
  exit $([ $problems -eq 0 ] && echo 0 || echo 1)
fi

echo "== dotnet build"; dotnet build FactorySim.sln > "$TMP/build.log" 2>&1
grep -E "rror\(s\)" "$TMP/build.log"; check_step "dotnet build" " 0 Error\(s\)" "^Build FAILED" "$TMP/build.log"
echo "== dotnet test"; dotnet test FactorySim.sln > "$TMP/test.log" 2>&1
grep -E "Passed!|Failed!|Failed " "$TMP/test.log"; check_step "dotnet test" "Passed!" "Failed!|Failed " "$TMP/test.log"
if [ -f tools/public/export_public.py ]; then     # optional local check
  BL="${BLENDER:-/c/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe}"
  BLARG=()
  if [ -f "$BL" ]; then BLARG=(--blender "$BL"); else echo "   note: Blender not found ($BL); the .blend is not checked for paths (set BLENDER=...)"; fi
  echo "== public check"; py -X utf8 tools/public/export_public.py --check "${BLARG[@]}" > "$TMP/public.log" 2>&1
  grep -E "LEAK|PUBLIC CHECK" "$TMP/public.log"; check_step "public check" "PUBLIC CHECK: PASS" "LEAK" "$TMP/public.log"
fi

for m in blocks snap bodyorder sorterangle freeplace decor timescale trace stats bidir speed tank robot robotsize assembly sensors transport crane machining ui palletizer lift station heavy sorters panel operator plcwin plcfb sort:20 controls editor line grade; do
  run_godot "$m" "" --headless --path src/FactorySim.App -- --selftest=$m
done

run_godot "ui (English)" "" --headless --path src/FactorySim.App -- --selftest=ui --lang=en
run_godot "freeplace (English)" "" --headless --path src/FactorySim.App -- --selftest=freeplace --lang=en

echo "(fake PLC on port 5020)"
py tools/fake_plc/fake_plc.py --mode sorter --port 5020 > /dev/null 2>&1 & P=$!
sleep 2
run_godot "plc:50 (fake PLC)" "low=|errors" --headless --path src/FactorySim.App -- --selftest=plc:50 --plc-port=5020
run_godot "api" "" --headless --path src/FactorySim.App -- --selftest=api --plc-port=5020
kill $P

run_godot "plc:50 (built-in test PLC, no Python)" "low=|errors|test PLC" --headless --path src/FactorySim.App -- --selftest=plc:50 --test-plc
run_godot "plc:50 (built-in PLC, ST)" "low=|errors|ST PLC" --headless --path src/FactorySim.App -- --selftest=plc:50 --st-plc
run_godot "plc:50 (built-in PLC, acceptance program)" "low=|errors|ST PLC" --headless --path src/FactorySim.App -- --selftest=plc:50 --st-plc=codesys/acceptatie/PLC_PRG.st

# With a window: timing differs from headless, and screenshots only work here.
for m in blocks snap freeplace decor ui editor machining crane assembly robot timescale trace plcwin; do
  run_godot "$m (window)" "" --path src/FactorySim.App -- --selftest=$m "--screenshot=$TMP/$m.png" --screenshot-at=9999
done
echo "== done (screenshots and logs in $TMP)"
finish
