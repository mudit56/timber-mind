# API usage cheatsheet
> Endpoints, request shapes, errors and common recipes for the Timber Mind HTTP API.

Base: `http://localhost:8080/bridge` (the port is the game's HTTP API port). Send `Content-Type: application/json` on every POST. If `config.json` sets a token, send `X-TimberMind-Token`.

| purpose | call |
|---|---|
| index for AI | `GET /ai` |
| capabilities with schemas | `GET /ai/capabilities?kind=action&tag=water&implemented=true` |
| run a query | `GET /query/{name}?a=1&b=x` or `POST /query/{name} {json}` |
| run an action | `POST /action/{name}[?dryRun=true] {json}` |
| many steps | `POST /batch {"items":[{"kind":"action","name":"...","args":{}}],"stopOnError":true,"dryRun":false}` |
| events | `GET /events?since=<seq>` |
| ledger | `GET /ledger?kind=&tag=&outcome=&minImportance=&since=&text=&limit=`, `POST /ledger/entry`, `PATCH /ledger/entry/{id}`, `GET/POST /ledger/lessons`, `GET /ledger/settlements` |
| docs | `GET /ai/skills/{name}`, `GET /ai/knowledge/{name}` (markdown; `?format=json`) |
| project the result | `?fields=a,b.c` on queries |

Response: `{"ok":true,"dryRun":false,"result":...}`. Error: `{"ok":false,"error":{"status","code","message","details"}}`.
Codes: `unknown_field`, `type_mismatch`, `bad_enum`, `out_of_range`, `missing_field`, `bad_id` (400); `not_found` (404); `wrong_entity`, `locked`, `invalid_state`, `not_enough_science` (409); `not_implemented` (501); `timeout` (504, main thread busy or game in a menu); `game_exception` (500).

Validation is strict. Unknown fields are rejected. Enums are case-sensitive (`Priority`: VeryLow, Low, Normal, High, VeryHigh). Entity ids are GUIDs.

## Recipes
- **Find what to build:** `GET /query/specs.templates?unlockedOnly=true`. Then `POST /action/place?dryRun=true` with `{template, placements:[{x,y,z,orientation:"Cw0"}]}`. Fix invalid placements using the `reason`, then place for real. Check `doorstep` (the entrance spec after the orientation transform), `pathTilesNeeded` and `suggestedPath`. For a building with a water intake, also check `warning` (`noWaterAtIntake`) and `intakeDepth`; a real place is refused unless the intake is underwater or you pass `force:true`.
- **Layout slots:** `layout.slots {template, near:[x,y], radius}` or `{template, bbox:[x0,y0,x1,y1]}` lists free valid spots ranked by fewest new path tiles and alignment with the same tool group. Prefer `pathTilesNeeded` 0.
- **Idle staffed buildings:** `buildings.idleStaffed` lists finished, unpaused workplaces that have assigned workers but cannot operate (the game's own statuses and component state). Pause them with `building.setPaused` to free workers.
- **Nature:** `nature.list` with optional `bbox` and `type` (`crops`, `trees`, `bushes`) reports growth, ready-to-harvest, dying and drying. `buildings.list` excludes these unless `includeNatural:true`.
- **Hazard readiness:** `hazard.readiness` (see Survival and turn loop below). Reserve alerts escalate within 3 days of a hazard; storage is sized for next cycle's worst case.
- **Bulk settings:** most entity actions take `ids:[...]`, e.g. `building.setPaused {ids:[...],paused:true}`.
- **Workers:** `workplaces?understaffed=true`, then `building.setWorkers {id, desired}` and `building.setWorkPriority {ids, priority:"VeryHigh"}`.
- **Water control:** `water.structures`, then `floodgate.set {ids, height}` (0..maxHeight, steps of 0.05) and `pump.set {id, clean:true, contaminated:false}`.
- **Farming:** `planting.mark {plantable:"Carrot", bbox:[x0,y0,x1,y1], z, mark:true}`. Trees: `treeCutting.mark {bbox, z, mark:true}`.
- **Fallback:** `entity.components {id}` reads every component property. `entity.invoke` (only with `allowDev:true`) calls any simple component method.

## Live wiki
- MCP: `timbermind_wiki_search` and `timbermind_wiki_page` fetch current articles from https://timberborn.wiki.gg (cached about a day under `~/Documents/Timberborn/TimberMind/wiki-cache/`). If the wiki is down, they return an offline snapshot from the bundled pages.
- For exact numbers, prefer the game's own data (`specs.goods`, `specs.recipes`, `specs.templates`, `specs.plantables`): it matches the installed version. Use the wiki for strategy and unfamiliar mechanics.

## Game speed
See FEEDBACK for the rules and the button/timescale table. `speed.set` accepts `{speed:3}`, `{button:"3x"}` or `{timescale:7}` and returns `index`, `uiLabel` and `timescale`.

## Survival and turn loop
- `turn.status {since}`: one call per decision loop. Returns:
  - time, speed, weather and population (with a trend);
  - readiness (alerts, failing checklist items, growth advice);
  - the hazard outlook and what the watchdog did;
  - new events since `since`, pending ledger decisions, and `nextSteps`.

  Pass the returned `eventSeq` as `since` next time; the MCP tool `timbermind_turn` does this for you.
- `hazard.readiness`: the full checklist.
  - Water: need, have (tanks + usable reservoir), daysLeft, measured net/day, value at hazard start, capacity need for next cycle's worst case.
  - Food: the same, plus crop regrowth and crops at risk.
  - Also: pumps (paused, intake contamination), reservoir per pump, checklist, alerts and growth advice.
- `hazard.outlook`: difficulty (from the game's settings, else config, else guessed), next cycle's drought/badtide range, `worstCaseNextDays`, `planningDays`, `fullLengthMaxDays`, `cyclesUntilFullLength`, and a ramp table.
- `reservoirs`: clean water around each pump intake in goods (1 tile × 1 m ≈ 5), counted once per water body; `goodsUsable` after evaporation and a 0.25 m pump floor.
- `district.goodHistory {series}`: hourly samples of water, food, each `food:<Good>` and beavers, with `netPerDay`.
- `watchdog.status` / `watchdog.set {enabled, pauseOnCritical, slowSpeed}`: the in-game safety net that slows or pauses on emergencies between your turns. It never speeds the game up.
- `ledger.evaluate` / `ledger.calibration`: close decisions from their `expect` lists now; see your hit rate per tag.

## Building faster
- `placeLine {template, from:[x,y], to:[x,y]}`: paths, levees and dams like the drag tool. A diagonal becomes an L. `z` defaults to the terrain under each cell.
- `placeRect {template, bbox:[x0,y0,x1,y1], hollow}`: filled areas or a ring (e.g. levees around a reservoir).
- Both support dry runs and return the same per-cell results as `place` (max 500 cells).
- Put all of one turn's placements inside one pause: dry-run them together in a `batch` with `dryRun:true`, then run the batch for real.

## Water and hazard planning
Use these queries to plan a badtide diversion on any map (see the workflow in `survival-playbook`):

- `weather.forecast` / `weather.current` — this cycle's hazard type (`Drought` or `Badtide`), `durationDays`, `daysToHazard`, `daysToHazardEnd`. Do not use `cycleLength` as the hazard length (it is temperate + hazard). A badtide in this cycle is `thisCycleHazard.type == "Badtide"` even during temperate weather.
- `water.sources` — every source with position, strength, current output and `kind` (`clean`, `badwater`, or `turnsBadDuringBadtide`). Fresh sources turn bad during a badtide, not only dedicated badwater sources.
- `water.trace` — `{source}` or `{x,y}`. Downstream tiles with depth and contamination; the cells to dam or floodgate.
- `water.region` `{bbox:[x0,y0,x1,y1]}` — packed arrays of terrain height, depth, contamination and flow, plus a `wet` list. Max 16384 cells at full resolution. For a whole-map scan, `{summary:true}` (bbox optional) returns only wet cells and per-chunk aggregates in one call; `step:N` samples every Nth cell (coarse mode).
- `map.region` `{bbox:[x0,y0,x1,y1]}` — terrain heights plus blocking objects on each tile.

`ledger.add` accepts optional `clientId` (a retried call with the same id returns the existing entry and `reused: true`) and `expect` (see ledger-protocol).
