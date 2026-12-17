# Improvements backlog

Closed rows: [IMPROVEMENTS-ARCHIVE.md](IMPROVEMENTS-ARCHIVE.md)

## Open

| Finding | Tool | Proposed change | Expected saving | Rejected |
|---|---|---|---|---|
| **I1** win-arm64 apps cannot be injected on a machine without the ARM64 C++ build tools; the release builds the arm64 bootstrap on CI only | `attach` | build the arm64 bootstrap locally when the toolchain exists, and run an arm64 E2E leg | one more architecture verified end to end | - |
| **I2** `get_tree` shows TextBox internals (`TextBoxView`, `AdornerLayer`) that are not template parts, ~3 lines per text box | `get_tree` | hide editor internals the way template parts are hidden, behind `parts=true` | ~10% of a form's tree | - |
