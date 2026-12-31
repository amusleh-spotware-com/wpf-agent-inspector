# M7 — Deep research: what the field knows, launched in parallel with the scan

The corpus says what *this* agent wasted. It cannot say what a better-designed tool surface would
have avoided in the first place. This phase is **mandatory**, it is not a literature review for its
own sake, and it ends in rows. **It is launched in M0's single message, alongside the scan** — it
shares no data with M2 and has no reason to wait for it.

## M7.1 — Start from the standing corpus of already-verified findings

**Do not re-derive what is already settled.** What is settled, with the instrument that settled it:

| Finding | Verified by | Status |
|---|---|---|
| Cache reads are 98.8% of input-side volume; 1h writes are 97.1% of cache writes | corpus | confirmed — a cost model without multipliers is wrong by design |
| A tool-result-only scan misses ~26% of records and 70 MB of attachment context | corpus | confirmed |
| `tool_use`↔`tool_result` timestamps pair at 99.6% | corpus | confirmed |
| Per-tool **error rate** exposes defects a raw count hides (`Write` 12.4% vs `read_text` 0.0%) | corpus | confirmed |
| Multi-space padding costs 1 token per run; blank lines and trailing whitespace cost ~0 | tokenizer | confirmed / **refuted the intuition** |
| 19 of 20 abbreviations save exactly zero tokens | tokenizer | confirmed |
| Claude ≥4.7 tokenizes ~30% higher than earlier models; do not reuse old counts | primary source | confirmed verbatim |
| Claude Code caps a tool response at **25 000 tokens**; concise vs detailed measured 72 vs 206 | primary source | confirmed verbatim |
| Tool-use examples in the schema: **72% → 90%** on complex parameter handling | primary source | confirmed |
| Error messages should be engineered as steering, not logs | primary source | confirmed verbatim |
| API failures are dominated by rate limiting | corpus | **refuted here** — 503×198 against 429×6 |
| "Claude's tool selection degrades past 30–50 tools" | not found in the cited page | **UNVERIFIED — do not cite** |
| Compression that changes shape (TOON −18% at −9pp, TRON −27% at −14pp; LLMLingua 71% → 0% on code) | primary source | confirmed — caps how far M3 may go |
| **Tool Search Tool: ~85% fewer tokens on a 50+ tool surface** (≈77 K → ≈8.7 K, search tool ~500 tok); enabled by default in Claude Code | primary source (Anthropic, advanced tool use) | confirmed — the M3.4 deferral row is measured against this |
| **Code execution / programmatic tool calling: 150 K → 2 K tokens (98.7%) on a multi-server task**; independent reproductions 58%→92.8% as the surface grows | primary source | confirmed — but it needs a sandbox, and the trade is ~7% higher per-call latency |
| **Pass-by-reference tool results**: 82.2% SWE-bench Verified at 29 calls / 1.1 M tokens vs 66 calls / 2.2 M | primary source (harness study) | confirmed — the evidence behind mechanism 5 |
| **Prompting alone does not produce parallel tool calls**; reliable width came from injecting the request immediately before the call | primary source (W&D, ICLR 2026 workshop) | confirmed — the reason mechanism 2 outranks a `CLAUDE.md` line |
| **MCP-Bench grades parallelism**: top marks need <10% redundant calls and 90–100% of parallelisable work run in parallel | primary source | confirmed — gate 9's target |
| **Speculative tool execution (PASTE): −48.5% task completion time, 1.8× throughput** — but it *loses* when tool-idle is under ~5% | primary source (Microsoft Research, 2026) | confirmed, with the breakeven — section B prints the gap share that decides it |
| **Context rot**: accuracy degrades continuously with input length well before the limit | primary source | confirmed — trimming is an accuracy lever, not only a cost one |
| **Cache invalidation is asymmetric**: a broken prefix loses the ~90% read discount *and* re-pays the 25% write premium; tool-schema reordering is a common cause | primary source | confirmed — the `mid-session re-prime` counter exists for this |
| **Cross-session repo adaptation** (facts mined from recurring failures, usage-based tool pruning, a stuck-turn guard): **18.4–30.9% lower cost on 277 SWE-Bench tasks at −1.0 to +2.6 pts pass@1**, savings in all 30 repo × agent-model cells | primary source (microsoft/TokenEconomizer README, read 2026-10-22) | confirmed — the three mechanisms were logged as `I813`, `I814`, `I816`, now closed in the archive |
| A conversation continued under a changed tool list "writes its whole history to the cache again instead of reading it", so tool changes are applied only after the repo idles longer than a cache lives (`toolprune_quiet_minutes` 60) | primary source (TokenEconomizer `docs/PLUGIN.md`) | confirmed for a resumed conversation; a mid-session `tools/list_changed` is still unmeasured — `I817` |
| A stuck-turn guard counts **shell-side edits** — `sed -i`, `perl -pi`, redirects, `tee`, inline Python, `patch`/`git apply` — and redirects once via `PostToolUse` before ever notifying the user; floor 20 calls, backstop 2.5× the repo's learned turn envelope | primary source (TokenEconomizer `docs/PLUGIN.md`) | confirmed — the guard gap is `I815`, the redirect `I814` |
| **Trajectory reduction (AgentDiet)**: removing useless, redundant and expired text "can reduce input tokens by 39.9%-59.7% and the total computational cost by 21.1%-35.9%" at the same task performance | arXiv 2509.23586 abstract, read 2026-12-04 | confirmed — section D's `unused` and `again` are the same two classes |
| **Masking old observations** "halves cost relative to the raw agent while matching" LLM summarization | arXiv 2508.21433 abstract | confirmed — an old answer is worth little, so `carried` is the price that matters |
| **Next-action-preserving compression (CoACT)** "reduces average total token consumption by 33.0%" | arXiv 2607.02911 abstract | confirmed — the test for a trim is that the next action stays the same |
| **Minifying source costs accuracy**: "reduces average input token usage by 42% with a 12 percentage-point drop in resolution rate" | arXiv 2606.01326 abstract | confirmed — caps M3: de-frame, never minify code |
| **A runtime ledger that reuses an unchanged read and nudges a repeated test** "raises Pass@1 from 56.2% to 64.2%" while "cutting total cost by 28.9%" | arXiv 2608.00808 abstract | confirmed — a partial read is reusable only when its range is fully covered, and a repeated read after a reuse must be allowed |
| **Fused tools mined from traces (AWO)**: "reduces the number of LLM calls up to 11.9%" and raises success up to 4.2 points. Success fell 89.3% to 85.7% for one model on AppWorld, where uptake was 98.2%; uptake of 16-31% is a different benchmark, VisualWebArena | arXiv 2601.22037, agent-quoted 2026-12-24 | both numbers confirmed; reading them as one effect is **refuted** |
| **Committing a predicted chain (SMC)** cuts latency 18.59% against sequential execution; a match on the pattern alone predicted the exact next steps in 34.6% of cases | arXiv 2609.03236 | confirmed — a frequent sequence is not a predictable one; that is what `p` measures |
| **A language server does not save tokens by default**: "The answer is conditional and usually negative", +6% to +118% on locating a named symbol, and renames miss comments and strings | arXiv 2608.13568 abstract | confirmed — a semantic tool earns its place on references and edits, and must say what it did not rewrite |
| **Richer tool descriptions** lift success by a median 5.85 points but add 67.46% more steps and regress 16.67% of cases; compact variants often keep the reliability | arXiv 2602.14878 abstract | confirmed — measure a description change both ways |
| **The edit format is a speed lever**: adaptive diff formats match full-code accuracy "while reducing both latency and cost by over 30% on long-code editing tasks" | arXiv 2604.27296 abstract | confirmed here too: the model gap grows with what the agent types (`speed.md`) |
| **Agent code erodes over a long task**: "2.3x more verbose and 2.0x more eroded" than human code; quality guidance cuts the start by up to a third and leaves the slope unchanged | arXiv 2603.24755 abstract | confirmed — guidance is not enough, so quality belongs at the write |
| **Survival of agent code depends on how it is measured**: 15 of 22 specifications find an effect that 3 keep once errors are clustered by repository | arXiv 2611.21784 abstract | confirmed — never turn a section E quality count into a verdict without the session in hand |
| **Hooks can rewrite what the model reads**: `PostToolUse` `updatedToolOutput` "replaces the tool's output with the provided value before it is sent to Claude"; `PreToolUse` `updatedInput` replaces the whole input | Claude Code hooks reference, extracted summary 2026-12-04 | confirmed for `updatedInput`; probe `updatedToolOutput` on the installed version before building on it |
| **Denying a bare tool name** "removes the tool from Claude's context entirely" | Claude Code permissions page, verbatim | confirmed — the lever for SCHEMA LOADED, NEVER CALLED |
| **An edit and the run that verifies it can share one message**: 66 such pairs, and in 19 of 19 with a slow edit the run began after it ended | corpus, 2026-12-04 | confirmed — logged as `I962`; section E marks the pair `[same message]` |
| **`readOnlyHint` decides what runs in parallel**: "Claude Code also runs the tool's calls in parallel with other read-only calls" | Claude Code MCP page, verbatim, 2026-12-04 | confirmed — a tool that writes or verifies must not carry it |
| **A server can exempt one tool from tool search**: "set `"anthropic/alwaysLoad"` in that tool's `_meta` object" | Claude Code MCP page, verbatim, 2026-12-04 | confirmed, and **refuted as a saving here**: five tools cost ~874 000 BIE a week and remove 2 of 372 loads |
| **A remedy must name the exact call**: a generic "wait before retrying" recovered 6%, a rewrite naming the call to repeat a mean of 88%; a step the agent has no tool for is worse than no hint | arXiv 2609.35381, agent-quoted 2026-12-24 | 6% and 88% confirmed (rate-limit case, five models of one vendor, same-turn recovery only) |
| **Subagents cost "up to 3.8 times" a single agent** and "in other runs, subagents mainly add cost" | arXiv 2611.33893, agent-quoted 2026-12-24 | confirmed for randomly drawn tasks, a gain of "about 1 to 5 percentage points"; not a ceiling: 7 to 14 times on selected tasks |
| **No single-file metric is missing from `TERSE100`-`TERSE117`**: file and method length, cyclomatic complexity, Bumpy Road and LCOM4 are inside `TERSE114`; the maintainability index has thresholds (20 and 10) but its inputs track size, and `CA1505` already ships it | search of 2026-12-04 | not adopted — reopen with a defect study that controls for size |
| **Content anchors fail loudly, location anchors silently**: "Content-anchored formats such as search/replace and diff fail cleanly" while "location-anchored formats fail silently"; line numbers corrupted 99.1% of files under a one-line shift, function-name edits hit the wrong function 12.7% of the time | arXiv 2609.11957 abstract, agent-quoted 2026-12-11 | confirmed for the abstract — an anchor that is an address (the `fusion.md` line-range seed) needs a content check, or it is the silent kind |
| **Over-editing is measurable and promptable**: "over-editing is widespread even among strong models"; a preserve-the-original instruction cut excess Levenshtein distance 0.195 to 0.131 and added cognitive complexity by 26.6% | arXiv 2609.04061 abstract, agent-quoted 2026-12-11 | abstract only; synthetic bugs on 400 problems — the COLLATERAL counter is the local check |
| **A changed tool list rewrites the cache**: "the cache invalidates when the set of tool definitions in the request changes between turns", and with deferral "Claude Code keeps the tool list from the conversation's first request for the whole conversation" | Claude Code prompt-caching page, agent-quoted 2026-12-11 | confirmed — the premise of `I817`; a `list_changed` under deferral costs no rewrite |
| **Two coding agents on one task do worse**: "agents achieve on average 30% lower success rates when working together compared to performing both tasks individually" | CooperBench, arXiv 2601.13295 abstract, agent-quoted 2026-12-11 | confirmed for the abstract — fan-out stays negative for coupled code changes |
| **Heuristic gates block the wrong calls**: "promoting imperfect heuristics into hard gates floods the developer with false blocks"; sampled blocking precision 79.22% | arXiv 2612.31933, agent-quoted 2026-12-24 | confirmed here: 16 of 22 shell denials of the inspector guard were wrong (`I61`) |
| **An action should answer what changed**: batching plus a semantic diff after each action "raise mean score from 62.8 to 69.2 while cutting tokens per run by 51%" | arXiv 2612.13801, agent-quoted 2026-12-24 | bundled result, authors' own model; the reason for `I55` and `I56` |
| **Invoked is not effective**: an automation interface "reports invocation, which does not establish that the intended state change occurred" | arXiv 2610.41432, agent-quoted 2026-12-24 | confirmed for the wording |
| **A UI tree adds little for the strongest models**: "none of the three strongest models changed by a statistically significant amount" between screenshots and trees | Greptile engineering blog, 2026-11-19, agent-quoted 2026-12-24 | vendor test, one attempt per task; caps any accuracy claim, not the token claim |
| **An image costs `⌈width / 28⌉ × ⌈height / 28⌉` tokens**: 2 691 for 1920x1080 on current models | Claude vision docs, read 2026-12-24 | confirmed; `maxSize=` on `screenshot` is the lever |
| **Axe.Windows has no contrast rule and no duplicate-automation-id rule**; axe-core answers "incomplete" for images, gradients and unknown transparency | rule lists of both projects, agent-quoted 2026-12-24 | confirmed; the three verdicts of `I68` |
| **Client limits**: an MCP text answer over 50 000 characters is saved to a file; an error over about 11 000 keeps its first and last 5 000 | Claude Code MCP page, agent-quoted 2026-12-24 | confirmed; `updatedToolOutput` "must match the tool's output shape" |
| **A cut answer that says how to go on is followed**: "After guided truncation, 76.9% of next actions narrow the query", "compared with 44.0% narrowing after bare truncation"; "turn count explains 84% of the variance in log trajectory cost, compared with 4% for mean observation size" | arXiv 2610.15093, agent-quoted 2026-12-31 | confirmed for the wording; 468 guided against 50 bare cases, associational, and the turn count is "partly mechanical" |
| **A cut payload with no error is the likeliest source of a made-up answer**: "reaching 35.2% under partial data versus 16.0% under a structurally identical denial" | arXiv 2611.28341, agent-quoted 2026-12-31 | confirmed for four agents; the benefit of a marker is inferred, not measured |
| **A false warning costs accuracy**: a false alarm "costs two of six models over 40 points on the fictional copy" | arXiv 2612.47719, agent-quoted 2026-12-31 | one wording per message; the reason `I80` removes false reminders before adding new ones |
| **Naming the recovery tool is what works**: a warning alone matched the baseline, restoring the tool list added 11.4 points | arXiv 2608.19303, agent-quoted 2026-12-31 | two model tiers, injected faults; agrees with arXiv 2609.35381 above |
| **Deferral halves input and doubles call errors**: "With 162 tools, deferral halves input tokens (1,016k to 545k)"; errors 0.13 to 0.26 a session | arXiv 2612.13801, agent-quoted 2026-12-31 | vendor test of its own harness, no wall time |
| **Repair works from a structured difference, not from raw state**: "raises Final Fidelity from 90.0 to 91.9 and Repair Rate from 11.8% to 46.3%"; a raw dump left fidelity below the start | arXiv 2611.12112, agent-quoted 2026-12-31 | web only, needs a target design; no occurrence here yet |
| **Agents click blocked and disabled controls**: "refusal never exceeds 2.0% on either Blocked or Disabled" for the GUI models tested | arXiv 2612.11116, agent-quoted 2026-12-31 | frontier models refuse 55.7% and 67.3% unaided; disabled is refused here already, covered was not (`I82`) |
| **Waiting for "the screen looks ready" returns too early**: "more than nine out of ten interactions return unready interfaces" for one detector; fixed waits were 42.3% of the time | arXiv 2610.32482, agent-quoted 2026-12-31 | mobile replay; `wait_for` tests one element already |
| **Screenshots judged by a model raise false alarms**: "frontier models flag 18–62% of clean real screenshots" | arXiv 2611.10234, agent-quoted 2026-12-31 | the same model does well on another set (F1 0.86); keep `audit_ui` computed from the tree |
| **Target size**: "at least 24 by 24 CSS pixels", with a spacing exception (WCAG 2.2 SC 2.5.8); it is no clipping check | W3C page and Applied Sciences 16(23) 11951, agent-quoted 2026-12-31 | not adopted: nobody checked it by hand in the corpus, and dense desktop toolbars break it on purpose; reopen when a user asks for it |
| **MCP servers can push events into a Claude Code session**: opt-in beta, `CLAUDE_CODE_EXPERIMENTAL_MCP_EVENTS=1` | Claude changelog entry of 2026-12-15, search summary 2026-12-31 | extracted summary; read the page before designing on it (an app exit or a dialog is the obvious event) |

Anything in that table is a premise, not a research task. A row marked `UNVERIFIED` or "extracted summary"
is the first thing the next run re-reads.

## M7.2 — Scope: search for methods, then test them against the measured corpus

- tool and schema design: naming, description length as a two-sided optimum, parameter count,
  enum-vs-free-text, embedded examples, error-message design, how selection accuracy degrades with
  surface size, deferred/progressive tool loading;
- context engineering: what belongs in a system prompt versus a tool response, just-in-time retrieval
  versus preloading, cache-stable prefixes, context rot, compaction economics, note-taking outside the
  window;
- **parallelism and orchestration**: what makes a model actually emit several `tool_use` blocks, how
  dependency is signalled in a schema, where over-parallelisation is penalised, batch-versus-speculate
  economics, and harness-level mechanisms (hooks, `updatedInput`, batch events);
- response format: structured versus prose, truncation signalling, confidence and provenance markers,
  refusal-to-guess as an accuracy device, concise/detailed response modes;
- verification: adversarial self-check, execution as arbiter, when a second opinion pays for itself,
  and the measured net-negativity of intrinsic self-correction without evidence;
- multi-agent economics: measured token multipliers of fan-out, when delegation is negative-value;
- **code-generation quality** (`[modern]`) and **performance-aware generation** (`[perf]`): measured
  rates of deprecated API use in LLM completions, and which intervention shape — schema wording, an
  in-response diagnostic, a worked example, an analyzer surfaced at the write — measurably changes it;
- **code-quality metrics an edit can be scored on** (`[metric]`): maintainability and code-health
  models — CodeScene Code Health and its biomarkers, SonarSource cognitive complexity and S134 nesting,
  the maintainability index, LCOM cohesion, duplication and change-coupling detectors — each with its
  published default thresholds and the evidence linking it to defect rate or change speed, diffed
  against what the `.terse.json` policy (`TERSE100`-`TERSE114`) already computes (read the rule list from `PolicyRules.All`, it grows);
- benchmark evidence: token, latency and accuracy numbers from published evaluations of MCP servers
  and semantic code-navigation tools;
- **cross-session adaptation**: mechanisms that learn from a repository's own past sessions — facts
  mined from recurring failures, usage-based tool pruning, stuck-loop and edit-test-spiral detection,
  learned per-repo envelopes — and, for each, its evidence gate, its retirement rule and when it may
  change the surface without breaking a warm cache;
- **peer projects** (the M7.5 sweep): token-saving plugins, agent harness add-ons, and other MCP
  servers for semantic code navigation, Roslyn, LSP or refactoring, published or updated since the
  last run — what each does, with its own measured numbers, diffed against TerseSharp.

- **long-horizon quality**: what makes agent code decay over a session, which write-time signal changes the
  slope and not only the start, test weakening, over-editing, unverified finishes;
- **typed text**: edit formats, anchors, references and replay tokens that shorten what a model must emit.

## M7.2b — Go deeper than one search

One query and one abstract is a headline, not research. Each cluster's subagent works in four steps and
reports which it reached:

1. **Wide.** Three differently worded queries; keep what is dated after the newest entry of M7.1.
2. **Full text.** For the two best sources read the method, the ablation and the limitations, not the
   abstract. The number that decides a design is usually in the ablation.
3. **Sideways.** Follow one reference backwards and one citation forwards from the best source.
4. **Against.** Search for the result that contradicts it: *fails*, *regresses*, *does not replicate*. A claim
   with no counter-search is reported as one-sided.

**Second wave, after the scan lands.** The fan-out starts before anybody knows this week's worst number. So
take the three largest cost centres of sections B, D and E, turn each into one question without any corpus
content ("how do agents avoid re-sending unchanged text in an edit?"), and send **one** more message with at
most three searches. Their answers feed M6's invention pass.

## M7.3 — Method: fan out once, then refute

1. Spawn **four to six** parallel research subagents **in one message**, one per scope cluster, each
   briefed to return claims with sources and dates. Give them **zero** transcript content — the topic
   only (gate 3). A subagent that cannot cite is returning an opinion. **Four to six, not nine:** a
   previous fan-out died mid-verify at 16 agents, 2.32 M tokens and 15 minutes, losing every Verify
   and Synthesize result while the Research results survived on disk, and `Agent` p99 in the corpus is
   **2 303 s**. Fewer, wider briefs land.
2. Prefer primary, dated sources: vendor engineering documentation, published evaluations, papers
   with numbers. Reject undated assertions and anything supported only by another agent's summary.
3. **Verify with the instruments of gate 5, in this order.** Re-derive it from the corpus if the
   corpus can see it; encode it if a tokenizer can settle it; otherwise fetch the primary source and
   **quote the sentence**. A claim attributed to a vendor document that is not in that document is
   `UNVERIFIED`, however plausible — that is exactly how the "30–50 tools" figure entered this file.
4. **Then try to refute**, against what M2–M6 measured here. Where they disagree, **the corpus wins**.
5. Discard anything already true of WpfAgentInspector, and anything in the M7.1 table. The output of this
   phase is only the delta.
6. If the run is killed, recover from `<session>/subagents/workflows/<runId>/agent-*.jsonl` — the
   `StructuredOutput` tool input on each agent's last turn is the full result — rather than re-running
   the fan-out.
7. **One of the four to six is always the M7.5 peer-project sweep.** It does not raise the count.

## M7.5 — The peer-project sweep: what similar tools already ship

Papers say what is possible; peer projects say what someone shipped and measured. A delta found
there is cheaper to adopt, because it comes with numbers and with the failure modes already
hit. This sweep runs **every time**, as one of M7.3's subagents, briefed with the topic only (gate 3).

1. **Find.** Search GitHub (topics `mcp-server`, `claude-code`, `coding-agent`, `roslyn`, `lsp`), the
   Claude Code / Codex / Copilot plugin marketplaces, vendor engineering blogs and arXiv `cs.SE`/`cs.AI`
   for projects that cut an agent's tokens, calls or wall time, or improve its accuracy on code.
   Queries to use: *coding agent token cost reduction*, *MCP server semantic code navigation*, *agent
   tool pruning*, *agent loop detection*, *learned repository facts*, *tool output compression*,
   *Roslyn MCP*, *LSP MCP*. Keep projects created or updated since the date of the last ledger row
   below, plus any project the ledger names whose README now reports a new number.
2. **Read the primary source.** For each project: its README and its design docs, never a summary.
   Record every mechanism it uses and every measured number, with the sentence quoted. A number with
   no benchmark named is `UNVERIFIED`.
3. **Diff against WpfAgentInspector.** Classify each mechanism: *already true here* (name the tool or gate),
   *already logged* (name the open or archived row; a refuted approach in a `Rejected` cell stays
   refuted), or *delta*. Probe the claim against this repo before calling it a delta — the guard
   gap in `I815` was confirmed with `workspace_status guard=` on the real command, not inferred from
   the peer's docs, and a probe answered by the installed server names its version.
4. **Convert** each delta through M7.4. Then append one line to the ledger below: the project, the date,
   and the rows it produced, or `nothing new`. A project already in the ledger is re-read only for
   what changed since its date.

| Peer project | Analysed | What it gave |
|---|---|---|
| microsoft/TokenEconomizer | 2026-10-22 | `I813` repo facts at `SessionStart`, `I814` stuck-turn redirect, `I815` shell-edit guard gap, `I816` usage-based pruning, `I817` cache cost of a changed tool list; its cache-aware ledger was already true here (M2 section A) |
| jfmeyers/roslyn-lens | 2026-12-04 | 18 anti-pattern detectors, duplicate and "god node" finders, batch lookups; reports a 77% pooled token reduction on its own repository. Batch lookups are already true here; the duplicate finder is a delta to check against `TERSE114` |
| RoselineMCP 4.1.0 | 2026-12-04 | member-level diffs, compile-verified edits, warm workspace: already true here. It ships a runnable token benchmark for the user's own solution: a delta to check against `AnswerQualityE2ETests` |
| TokenSaver.Mcp 1.15.5 | 2026-12-04 | prints tokens saved on every answer, which is framing and banned here; its own figure on real tasks is ~8% |
| charpcodemap 3.0.3 | 2026-12-04 | one `trace_feature` call answers an annotated call tree (config keys, DI, tables) for "5-10 calls"; a semantic index diff between commits; a persistent index that opens in ~2 ms against ~30 s. Two deltas to price: the trace composite and the cold start |
| alexgreensh/token-optimizer v5.13 | 2026-12-04 | loop detection: 0 loops of three identical red runs here, `I814` stays closed; delta answers on a re-read: one server serves a parent and its subagents and cannot know whose context holds the text. Nothing new |
| blackwell-systems/agent-lsp | 2026-12-04 | `blast_radius`, simulated and verified edits: already true here (`impact=true`, `dryRun=true`, the compile gate). Nothing new |
| aovestdipaperino/tokensave | 2026-12-04 | a core tool list plus a "more" tool, savings printed on every answer (banned here; its own issue says they cost tokens). Nothing new |
| Mibayy/token-savior | 2026-12-04 | withdrew a benchmark because deferred tools were almost never called; that led to pricing `alwaysLoad`, refuted in `I970` |
| nikolai-vysotskyi/trace-mcp | 2026-12-11 | "Four of 23 tools return more tokens than they replace" in its own 18 329-call production sample, and 13 of 60 PR reviews cost more than reading the files - per-tool net saving against the replaced built-in is the measurement; nothing new to log beside the `carried` ranking |
| 2026-12-11 sweep: token-optimizer, token-savior, tokensave, agent-lsp, roslyn-lens | 2026-12-11 | no README number dated after 2026-12-04 found; nothing new |
| Darylmcd/Roslyn-Backed-MCP | 2026-12-04 | 171 tools, preview tokens before every apply: already true here (`dryRun=true` with `retryWith=`). Nothing new |
| WpfVisualTreeMcp 0.21.0 | 2026-12-24 | closest rival, 38 tools: record, replay, export as a test (`I51` strengthened), trigger explanation, reads that reach open context menus. Its issue 16 reported a success for a failed injection. No performance numbers |
| InitialForce SnoopAgent 1.4.1 | 2026-12-24 | wait until idle, tree changes against a version, one-call binding resolution (`I27`) |
| trrahul/XamlMcp 1.0.0 | 2026-12-24 | every mutating tool waits for a settle window and returns a digest of what changed: `I56` |
| Playwright MCP 0.0.88, XcodeBuildMCP 2.7.1 | 2026-12-24 | action answers list the changes since a named snapshot, or "None"; XcodeBuildMCP's 70% time and 68% token cut is one self-reported task, `UNVERIFIED` |
| chrome-devtools-mcp 1.17.0, WinApp CLI 0.9.0, MAUI DevFlow, Avalonia DevTools MCP | 2026-12-24 | emulation, traces, jank and HTTP capture: already open as `I53`, `I33`, `I32`. Nothing new |
| skuzadev/wpfpilot-mcp | 2026-12-24 | records a workflow and writes an xUnit + FlaUI test (`I51`); needs a code change in the app |
| 2026-12-24 sweep: token-optimizer 5.13.90, RoselineMCP 4.4.0, trace-mcp 3.48.1, TokenEconomizer, token-savior | 2026-12-24 | nothing new |
| nikolai-vysotskyi/trace-mcp 4.6.0 | 2026-12-31 | ten releases since 3.48.1: 19 default tools, 8 deferred, one-shot mode. Its own auto routing used 1.77M against 2.84M tokens "but took 1,226 s against 812 s": measure both. Nothing new to log |
| alexgreensh/token-optimizer 5.13.92 | 2026-12-31 | a saving counted too low fails its tests as well; its issue 401 denied reads as "already in context" when they were not. Nothing new |
| raeseoklee/ego-desktop 0.9.0-beta.2 | 2026-12-31 | runs apps in a separate Windows child session, so input never takes the user's desktop; UI Automation only, no numbers. A delta to weigh when `I81` shows the VM set-up is what keeps agents away |
| ChrisPulman/UIInspect.MCP | 2026-12-31 | an action invalidates every element reference; states that it offers no dependency properties, bindings, DataContext or screenshots. Nothing new |
| 2026-12-31 sweep: WpfVisualTreeMcp 0.21.0, SnoopAgent 1.4.1, XamlMcp, wpfpilot-mcp, Playwright MCP 0.0.88, chrome-devtools-mcp 1.17.0, XcodeBuildMCP 2.7.1, WinApp CLI 0.9.0, RoselineMCP 4.4.0, TokenEconomizer, token-savior | 2026-12-31 | no release after 2026-12-24; Avalonia DevTools MCP was not checked |

## M7.4 — Conversion

A research finding becomes a row only if it is actionable **here**. Name the concrete change: a tool
description reworded, a parameter added or removed, a response format changed, a `remedy:` that
teaches the retry, a `SKILL.md` section rewritten, a default flipped, a hook that fires at the call.
State the expected accuracy or productivity gain, **the instrument that verified it**, and how the
next run would *observe* it — a row whose success can only be felt is not accepted. A method that is
real but has no lever in this repo goes in the report's research section, not in the backlog.

**A `[metric]` finding is implemented, not only logged.** A UI-quality metric an agent keeps checking by hand
(contrast, tab order, a clipped label, a hard-coded colour) becomes an `audit_ui` check in the same run: the
check in `src/WpfAgentInspector.Agent/Inspection/UiAudit.cs`, an integration test per threshold edge against
`SampleWindow`, an E2E against the sample apps, and the docs gate. A metric that needs state the live tree
does not hold (the app's source, its history) is logged as an open row naming that dependency.
