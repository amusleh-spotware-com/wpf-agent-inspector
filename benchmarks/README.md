# Benchmarks

BenchmarkDotNet suite of the paths every tool call crosses. It runs in-process (the separate-process toolchain
races on the agent's obj folder), with the memory diagnoser on.

```bash
dotnet run -c Release --project benchmarks/WpfAgentInspector.Benchmarks -- --filter "*"            # everything
dotnet run -c Release --project benchmarks/WpfAgentInspector.Benchmarks -- --filter "*TreeDiff*" --job Short
dotnet run -c Release --project benchmarks/WpfAgentInspector.Benchmarks -- --filter "*" --job Dry  # what CI runs
```

| Class | Covers |
|---|---|
| `ProtocolBenchmarks` | pipe frames: request encode/decode, a 200-line tree reply, a 100 KB screenshot reply |
| `TreeDiffBenchmarks` | `diff=true` and `snapshot action=diff` on 300 and 3000 nodes |
| `ValueTextBenchmarks` | value formatting behind every property answer |
| `ServerBenchmarks` | the guard hook decision and the unknown-argument check run on every call |

## The rule

Change a covered path, or add a new per-call path: run its benchmark before and after (`--job Short` while you
iterate, the default job for the numbers you report), put both in the commit message, and add or tighten its
budget in `tests/WpfAgentInspector.UnitTests/AllocationBudgetTests.cs` - those budgets are what CI enforces.

## Measured (2026-12-17, `--job Short`, in-process, .NET 11)

| Benchmark | Before | After |
|---|---|---|
| `TreeDiff.Diff` 3000 nodes | 746 us, 1062 KB | 203 us, 189 KB |
| `TreeDiff.Diff` 300 nodes | 43.5 us, 109 KB | 16.4 us, 20 KB |
| `ArgumentCheckKnown` | 205 ns, 672 B | 85 ns, 0 B |
| screenshot reply (100 KB PNG) | 103 KB copied per reply | head only: the PNG is written straight to the pipe |
