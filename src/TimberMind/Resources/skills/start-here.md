# Start here: the Timber Mind play loop
> Read first. Session start, the one-call decision loop, the hazard checklist, and where the rules live.

Timber Mind gives you the whole game over HTTP at `http://localhost:8080/bridge` (MCP tools `timbermind_*`). Every player action is a capability; `GET /bridge/ai/capabilities` lists them with schemas and examples.

**Where the rules live (read each once per session):**
- **FEEDBACK:** the player's own rules (game speed, pausing, layout, hazards). Follow them like game-over lessons.
- **survival-playbook:** numbers and procedures for water, food, population, droughts and badtides.
- **ledger-protocol:** how to log decisions with checkable expectations.
- **api-usage:** request shapes and recipes.

## Session start
1. `timbermind_start`. It returns:
   - the cross-game lessons that apply to this faction and difficulty (**read every one; never skip them**);
   - your prediction calibration (`ledger.calibration`): be more careful where your hit rate is low;
   - the hazard outlook (`hazard.outlook`);
   - the first `turn.status`.
2. `GET /bridge/ledger?outcome=pending`: what an earlier session decided in this settlement.
3. Read FEEDBACK and survival-playbook if you have not this session.

## Decision loop (about twice per game day)
1. **Observe with one call:** `timbermind_turn` (`GET /bridge/query/turn.status?since=<eventSeq>`). It contains time, speed, population, readiness, outlook, the watchdog's actions, new events, pending decisions and `nextSteps`.
2. **Work `nextSteps` top-down:** CRITICAL → FIX → badtide gates → growth advice → PLAN.
3. **Decide 1–5 actions.** Log each non-trivial one *before* acting with `ledger.add`, including `expect` (for example `[{metric:"water.daysLeft",op:">=",value:7,withinDays:2}]`). The mod checks it every game day and closes the entry for you.
4. **Act.**
   - Pause once (FEEDBACK). Dry-run all of this turn's placements (`batch` with `dryRun`, `placeLine`, `placeRect`), place them, verify the ids and that entrances touch a path.
   - Then return to the 3x button (`speed.set {speed:3}`).
5. **Call `timbermind_turn` again** after about half a game day. The in-game **watchdog** slows or pauses the game by itself between your turns if water or food falls under 2 days, a beaver dies, or a hazard is about to start while you are unready. When it has, `turn.status.watchdog.lastDecision` says why.

## The hazard checklist (`hazard.readiness`; `turn.status.readiness` is the short form)
Before every hazard, and whenever `daysToHazard ≤ 3`:
1. **How long can it be?** This cycle's hazard is already rolled (`weather.hazardDays`). Size **storage** for `hazard.outlook.planningDays`: next cycle's worst case. Hazards ramp every cycle (Hard: up to 15–30 days).
2. **Water:** tanks plus usable reservoir ≥ beavers × 2.12 × hazard days × 1.3. Every tank full. No paused working pump.
3. **Food:** stock ≥ beavers × 2.67 × (hazard days + crop regrowth) × 1.3. Regrowth applies when the crops die before the hazard ends (`food.crops`).
4. **Badtide:** close the floodgates upstream of the pumps and farms and set pumps clean-only before it starts. Reopen them after it ends.
5. **Growth advice:** `freeze` means build no housing and cut non-essential consumers. `hold` means no new housing until storage covers the worst case. `grow` means housing a little ahead of food and water.

## After a game over, a big mistake, or player feedback
- **Game over:** `ledger.add {kind:"gameover", lesson:"<numeric rule>"}`.
- **Big mistake:** close the decision as `failure` with a lesson. Use `scope:"current"` when the rule only holds for this faction or difficulty.
- **Player feedback:** `lessons.add {source:"human", importance:95, pinned:true}` and add it to FEEDBACK.
- **Hazard reviews:** the watchdog writes one automatically when each hazard ends (tag `hazard-review`). A near miss also becomes a lesson. Read them before the next hazard.

## Rules of thumb for the API
- Every error has `code`, `message` and `details` (allowed values).
- Use ids from `buildings.list` / `building.get`, and templates from `specs.templates?unlockedOnly=true`.
- **Exact numbers** (recipes, crop times, tank sizes) come from the game's own data: `specs.goods`, `specs.recipes`, `specs.templates`, `specs.plantables`.
- **Live wiki:** use `timbermind_wiki_search` / `timbermind_wiki_page` for strategy and unfamiliar mechanics. Bundled `/bridge/ai/knowledge` pages are an offline snapshot.
- **Speed and pausing:** see FEEDBACK. The default is the fastest button (index 3, UI "3x", timescale 7).
