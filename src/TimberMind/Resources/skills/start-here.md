# Start here: the Timber Mind play loop
> Read first. The protocol every AI session follows: lessons → state → plan → dry-run → act → ledger → review.

Timber Mind gives you the whole game over HTTP at `http://localhost:8080/bridge`. Every action the player can click is a capability. `GET /bridge/ai/capabilities` lists them with JSON schemas, examples and `implemented` flags.

## Session start (always)
1. `GET /bridge/ai/lessons`: cross-game lessons, pinned and most important first. **Never skip this.** Game-over causes from past settlements are here.
2. `GET /bridge/ledger?limit=30`: what you (or an earlier session) decided in *this* settlement, and which outcomes are still `pending`.
3. `GET /bridge/summary`: time, weather countdown, population, food and water days-left, stocks, alerts.
4. `GET /bridge/ai/skills/survival-playbook`, then read the knowledge pages you need (`/bridge/ai/knowledge`).

## Decision loop (every in-game day or so)
1. **Observe.** Read `summary`, `status.alerts` and `survival.forecast`. Check `events?since=<last seq>`.
2. **Close the loop.** For every `pending` ledger entry old enough to judge, call `PATCH /bridge/ledger/entry/{id}` with `observedImpact` (numbers!) and `outcome`.
3. **Prioritise.** Use the survival order in the playbook: water → food → housing → logs and planks → hazard reserves → growth.
4. **Plan.** Pick 1–5 concrete actions. Pause first (`speed.set {speed:0}`) if the change is large.
5. **Dry-run.** `POST /bridge/action/place?dryRun=true` (or `batch` with `dryRun:true`). Fix the invalid placements the game reports.
6. **Act.** Run the same request without dryRun.
7. **Record.** `POST /bridge/ledger/entry` with `kind:"decision"`, title, reasoning, expectedImpact (measurable, with a time frame), the actions, and tags. The snapshot is auto-captured.
8. Resume speed and wait. Re-check after the expected time frame.

## After a game over (or near-miss)
1. Record `kind:"gameover"` with what ran out and why (the auto snapshot captures the state). Add `lesson:"..."` with the rule you would follow next time.
2. Promote 1–3 precise lessons with `POST /bridge/ledger/lessons` (a title is a rule, e.g. "Water reserve ≥ 1.5× hazard days × beavers × 2.13 before day 1 of drought").
3. Re-read `/bridge/ai/lessons` before starting the next settlement.

## Rules of thumb for using the API
- Prefer `batch` for multi-step work, with `stopOnError:true`.
- Every error has `code`, `message` and `details`. On `unknown_field`, `bad_enum` or `bad_id`, the details list the allowed values.
- Use ids from `buildings.list` or `building.get`. Templates come from `specs.templates` (only `unlocked:true` ones are placeable without `unlock`).
- Don't spam the ledger: routine micro-actions → `kind:"routine"` (low importance, compacted first).
