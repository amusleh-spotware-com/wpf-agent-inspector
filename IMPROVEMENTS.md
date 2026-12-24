# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I70** [quality] The review of 33 green rows found 13 warnings; 6 were an answer that claimed more than the code checked (`closed:` for a hidden window, `changed: nothing` after a toggle, a 1:1 contrast over an unseen plate, "password text is never recorded", a watch on a replaced object, a guard change the changelog tied to one command) | `/ship-improvements` planner contract | Every plan names one input for which its new answer would be false, and the test for it | one review round per release; next run counts warnings of this shape | — |
| **I71** [speed] `/ship-improvements` took 401 main-thread calls over 33 rows, 12 a row, twice its own ceiling of 6 (94 `edit_text`, 56 `Bash`, 40 `run_tests`); new `.cs` files came back as text or with a token that was never issued | `/ship-improvements` planner contract | Planners hand new files over as a `write_text files=` dryRun token, and quote the answer line that printed it | about 200 calls a run of this size (lever a); read the count from the transcript | — |
| **I72** [speed] A cancelled `wait_for` keeps searching the tree every 100 ms until its own timeout, now up to 5 minutes: requests only observe the host's stop token | `wait_for`, agent pipe | One token per pipe connection, linked into every request | up to 3000 tree searches per abandoned call | — |
| **I73** [correctness] `emulate reset=true` stops at the first window whose UI thread hangs or whose restore throws, so the other windows and the theme stay emulated | `emulate` | Restore each window on its own, go on, and name the ones that failed | one manual restart per occurrence; found by review, not yet seen live | — |
| **I74** [correctness] A watch started on an element that is not loaded never gets `Unloaded`, so its handler stays until `action=stop` | `watch_property` | Say so in the start answer, or end the watch when the window closes | found by review | — |
| **I75** [accuracy] `trace_log source=http since=N` never shows how a request ended that was still running when it was read | `trace_log` | List a request again when it ends after the last read | one extra full read per slow request | — |
| **I76** [perf] The cost of the stack capture on every recorded change is not measured; a property that changes thousands of times a second pays it each time | `watch_property` | Benchmark `AppFrames.Caller`, then cap captures per second if it matters | unknown until measured | — |
| **I77** [correctness] `launch timeoutSeconds=` outside its range is changed without a word, unlike every agent-side number since I60 | `launch` | Answer `capped at` / `raised to` in the server too | one confusing wait per misuse | — |
| **I78** [quality] The xUnit export skips a step for plain keys (Tab, Enter, End) and `replay` stops at every step whose secret text was left out | `record` | Map simple keys to FlaUI, and let `replay` take the missing text as an argument | a sample flow of 22 steps stops at step 10 | — |
| **I79** [accuracy] .NET Framework apps on Windows on ARM are untested, and restart of a killed guest server was validated as task XML but never watched in a VM | attach, `guest` | An E2E run on the arm64 runner with the Net48 sample, and one kill in a VM | unknown until run | — |
