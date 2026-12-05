# Start here: the Timber Mind play loop
> Read first. The protocol every AI session follows: lessons → state → plan → log → dry-run → act → review.

Timber Mind gives you the whole game over HTTP at `http://localhost:8080/bridge`. Every action the player can click is a capability. `GET /bridge/ai/capabilities` lists them with JSON schemas, examples and `implemented` flags. Skills, knowledge pages and lessons also appear as MCP resources (`timbermind://skill/...`, `timbermind://knowledge/...`, `timbermind://lessons`).

## Session start (always)
1. `GET /bridge/ai/lessons` (or read `timbermind://lessons`): cross-game lessons, pinned and most important first. **Never skip this.** Game-over causes and human-feedback lessons from past settlements are here.
2. `GET /bridge/ledger?limit=30`: what you (or an earlier session) decided in *this* settlement, and which outcomes are still `pending`.
3. `GET /bridge/summary`: time, weather countdown, population, food and water days-left, stocks, alerts.
4. `GET /bridge/ai/skills/survival-playbook` and `GET /bridge/ai/skills/FEEDBACK` (human-feedback rules, including game speed).
5. For any building or mechanic you are about to use, check the live wiki first (`timbermind_wiki_search` / `timbermind_wiki_page`, or the official timberborn.wiki.gg API). Only fall back to the bundled knowledge pages (`/bridge/ai/knowledge`) if the wiki is unreachable; those pages are an offline snapshot and may be stale.

## Decision loop (every in-game day or so)
1. **Observe.** Read `summary`, `status.alerts` and `survival.forecast`. Check `events?since=<last seq>`.
2. **Close the loop.** For every `pending` ledger entry that is about a day old, or whose effect is already visible, call `PATCH /bridge/ledger/entry/{id}` with `observedImpact` (numbers!) and `outcome`.
3. **Prioritise.** Use the survival order in the playbook: water → food → housing → logs and planks → hazard reserves → growth.
4. **Plan.** Pick 1–5 concrete actions.
5. **Log before you act.** `POST /bridge/ledger/entry` with `kind:"decision"`, title, reasoning, expectedImpact (measurable, with a time frame), the planned actions, and tags. The snapshot is auto-captured. Do not act first and log later.
6. **Placements (human feedback — game speed).** Pause first (`speed.set {speed:0}`) before **any** placement: a building, a path or a road, at any size, even one tile. Dry-run (`place?dryRun=true`), fix doorstep/path hints, place, verify the new `id` and that the entrance touches a path, then return to **speed 3 right away** (index 3, the UI's **3x** button, timescale 7).
7. **Other actions.** Dry-run large non-placement batches if needed, then act.
8. Return to speed 3 (the UI's 3x button, timescale 7; see Game speed below) and re-check after the expected time frame, or at the next in-game day.

## After a game over, a big mistake, or player feedback
1. On a game over: record `kind:"gameover"` with what ran out and why, and `lesson:"..."` with the rule you would follow next time.
2. On a big mistake that was not a game over: close the decision as `failure` and add a lesson with a concrete rule.
3. When the **player gives feedback** on a decision (a correction, a preference, a yes or no): record a lesson with `source:"human"`, importance 95 or more, and `pinned:true`. See the Human feedback section of `ledger-protocol`.
4. Promote precise lessons with `POST /bridge/ledger/lessons` (a title is a rule, e.g. "Water reserve ≥ 1.5× hazard days × beavers × 2.13 before day 1 of drought").
5. Re-read `/bridge/ai/lessons` before starting the next settlement.

## Rules of thumb for using the API
- Prefer `batch` for multi-step work, with `stopOnError:true`.
- Every error has `code`, `message` and `details`. On `unknown_field`, `bad_enum` or `bad_id`, the details list the allowed values.
- Use ids from `buildings.list` or `building.get`. Templates come from `specs.templates` (only `unlocked:true` ones are placeable without `unlock`).
- Don't spam the ledger: routine micro-actions → `kind:"routine"` (low importance, compacted first).
- Before placing a building with a water intake, dry-run `place` and check `warning` / `intakeDepth` (or `water.region`). A real place is refused unless the intake is underwater or you pass `force:true`.
- Query `buildings.idleStaffed` and pause buildings that cannot operate (`building.setPaused`) so they do not hold workers, especially when labor is short.
- Follow the Layout rule in FEEDBACK. Use `layout.slots` and the dry-run `pathTilesNeeded` / `suggestedPath` to keep paths short and straight.
- Use `hazard.readiness` as a hazard approaches. Fill every tank before a drought, never pause a working pump within 2 days of a hazard, and size tank capacity to at least 1.3 × beavers × the longest hazard length.
- For a whole-map water scan, `water.region {summary:true}` (optional `step`) returns wet cells and per-chunk aggregates in one call. Use `nature.list` (not `buildings.list`) for crops, trees and bushes.

## Game speed (human feedback)
The default whenever you are not placing or handling an emergency is the **fastest** button: index 3, the UI's "3x", timescale 7 (`speed.set {speed:3}` or `{button:"3x"}` or `{timescale:7}`). The in-game buttons are labeled 1x/2x/3x but run at timescale 1/3/7:

| index | UI button | timescale |
|---|---|---|
| 0 | pause | 0 |
| 1 | 1x | 1 |
| 2 | 2x | 3 |
| 3 | 3x | 7 |

- Pause before **any** placement (building, path or road), at any size, even one tile. Dry-run, place, verify, then return to speed 3 (UI 3x, timescale 7) immediately.
- Also pause for emergencies: food or water under 2 days, a death, a fire or flood, or a badtide or drought starting while you are unprepared.
- Never leave the game paused between turns unless the colony is in danger.

These rules live in `FEEDBACK.md` with the rest of Mudit's gameplay feedback.

## Live wiki
Bundled knowledge pages under `/bridge/ai/knowledge` are a snapshot. Before you rely on them for a building, good, need or mechanic, search and read the current page on the official wiki (`timbermind_wiki_search`, `timbermind_wiki_page`). If the wiki cannot be reached, the tools fall back to those bundled pages and label the result an offline snapshot.
