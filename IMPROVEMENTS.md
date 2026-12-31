# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I70** [quality] The review of 33 green rows found 13 warnings; 6 were an answer that claimed more than the code checked (`closed:` for a hidden window, `changed: nothing` after a toggle, a 1:1 contrast over an unseen plate, "password text is never recorded", a watch on a replaced object, a guard change the changelog tied to one command) | `/ship-improvements` planner contract | Every plan names one input for which its new answer would be false, and the test for it | one review round per release; next run counts warnings of this shape | — |
| **I71** [speed] `/ship-improvements` took 401 main-thread calls over 33 rows, 12 a row, twice its own ceiling of 6 (94 `edit_text`, 56 `Bash`, 40 `run_tests`); new `.cs` files came back as text or with a token that was never issued | `/ship-improvements` planner contract | Planners hand new files over as a `write_text files=` dryRun token, and quote the answer line that printed it | about 200 calls a run of this size (lever a); read the count from the transcript | — |
