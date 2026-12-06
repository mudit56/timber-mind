# Capabilities

> Generated from the live registry by `TM_WRITE_DOCS=docs/capabilities.md dotnet run --project tests/TimberMind.Tests`. In game, `GET /bridge/capabilities` is the source of truth (full JSON schemas + examples).

**129 capabilities: 97 implemented, 32 specified but not yet implemented (return 501).**

## Queries

| name | status | tags | description | input fields |
|---|---|---|---|---|
| `turn.status` | ✅ | core ai survival | Start every decision loop here: time, speed, weather, population, readiness (alerts, failing checklist, growth advice), hazard outlook, watchdog actions, events since your last call, pending ledger decisions and nextSteps. | since, district, eventLimit |
| `hazard.outlook` | ✅ | core ai survival weather | Next cycle's worst-case drought/badtide length from the difficulty ramp (game settings, config, or guessed from the temperate length), planningDays, fullLengthMaxDays, cyclesUntilFullLength and a ramp table. |  |
| `reservoirs` | ✅ | ai survival water | Clean water stored on the map around each pump intake in goods (1 tile × 1 m ≈ 5), counted once per water body; goodsUsable after evaporation and a 0.25 m pump floor. | district, evaporationDays |
| `district.goodHistory` | ✅ | economy survival | Hourly stock samples (water, food, each food good, beavers) recorded by the watchdog, with netPerDay. | series, max |
| `watchdog.status` | ✅ | ai survival | The in-game watchdog: active reasons, last slow/pause and why, last readiness snapshot, hazard under review, ledger entries it closed. |  |
| `ledger.calibration` | ✅ | ai ledger | Hit rate of your decisions' expectations, overall and per tag (worst first), plus recent failures. | settlement |
| `building.get` | ✅ | core buildings | Everything curated about one building: construction, inventories, workplace, manufactory, consumer, power, storage, dwelling, water structure, automation, statuses. | **id** |
| `buildings.idleStaffed` | ✅ | core buildings population | Finished, unpaused workplaces that have assigned workers but cannot currently operate. Reasons come from the game's own active statuses (priority, notifying, or alert) and component state (BlockableObject blocked, WaterInput not underwater). No template-name lists. | district |
| `buildings.list` | ✅ | core buildings | List buildings (and optionally paths or natural resources) with id, template, coords, finished, paused, workers, priorities, district and statuses. Natural resources (trees, bushes, crops) are excluded by default; pass includeNatural:true to include them, or use nature.list. bbox is [x0,y0,x1,y1]. For one cell use entity.at. | template, district, component, finished, paused, hasStatus, bbox, limit, offset, includePaths, includeNatural |
| `characters.list` | ✅ | population | Beavers and bots: id, name, type, age, district, workplace, home, wellbeing, contaminated, critical needs. | district, type, filter, limit, offset |
| `construction.sites` | ✅ | buildings | Unfinished construction sites with progress, priority and missing materials. | district |
| `district.distribution` | ✅ | districts economy | Per-good import option (Disabled\|Auto\|Forced) and export threshold for a district. | district, goods |
| `district.goodsBalance` | ✅ | core economy survival | Production and consumption per good recorded by the district (current sampling window) and net. | district, goods |
| `district.stocks` | ✅ | economy | Stock per good within one district. | district, goods |
| `districts.list` | ✅ | core districts | Districts: id, name, center coords, population, wellbeing, connected districts, default worker type. |  |
| `entity.at` | ✅ | core map buildings | Every entity in a map cell (or the whole column if z is omitted): buildings, paths, trees, bushes, construction sites. | **x**, **y**, z |
| `entity.components` | ✅ | generic | Reflection dump of an entity's components and their readable public properties. Fallback for anything not covered by curated queries. | **id**, components |
| `enums` | ✅ | specs | Allowed enum values used by actions. |  |
| `events` | ✅ | core | Recent game events (hazard start/end, cycle/day start, game over, entity created/deleted). | since, limit |
| `faction` | ✅ | core | Current faction id and name (Folktails / IronTeeth). |  |
| `game.speed` | ✅ | core | Current game speed: index (0..3), uiLabel (pause/1x/2x/3x — the label on the button) and timescale (0/1/3/7). The 3x button runs at 7; the 2x button runs at 3. |  |
| `game.time` | ✅ | core | Cycle, cycle day, day number, day progress, working hours. |  |
| `hazard.readiness` | ✅ | core ai survival water | The hazard checklist in one call: water and food need vs have (tanks + usable reservoir; food adds crop regrowth), measured trend and value at hazard start, storage sized for next cycle's worst-case hazard, pumps (paused, contaminated intake), crops at risk, checklist, alerts (critical/high/medium) and growth advice (grow \| hold \| freeze). Reserve alerts escalate within 3 days of a hazard. | district, margin |
| `housing` | ✅ | population | Dwellings with occupants and beds. totals.occupied/free/beds match summary.beds (MaxBeavers). adultSlotsPreferred is the adult/child split and can be lower than adults in the house. | district |
| `layout.slots` | ✅ | core build layout | Free, valid placements for a template whose doorstep sits on (or closest to) the existing path network, ranked by fewest new path tiles and alignment with neighbouring buildings of the same tool group. Search with bbox and/or near. Uses the game's grid, terrain and blocking data. | **template**, bbox, near, radius, orientation, flip, limit |
| `ledger.get` | ✅ | ledger | One ledger entry with full snapshot. | **id**, settlement |
| `ledger.list` | ✅ | core ai ledger | Filter this settlement's ledger (newest last). pendingOutcomes counts decisions still awaiting an observed outcome. | kind, tag, minImportance, since, outcome, text, limit, snapshots, settlement |
| `ledger.settlements` | ✅ | ledger | All settlements that have a ledger, with entry and game-over counts. |  |
| `lessons.list` | ✅ | core ai ledger | Cross-game lessons that apply to this game (pass faction and difficulty), pinned and most important first. READ BEFORE PLAYING and after any game over. | tag, minImportance, limit, faction, difficulty, map |
| `manufactories` | ✅ | economy buildings | Production buildings with current recipe, available recipes, progress, workers working, statuses. | district |
| `map.info` | ✅ | map | Map size. |  |
| `map.region` | ✅ | core map | Terrain height plus blocking objects on each tile of a bbox. Heights are a packed row-major array; objects are a sparse list with id and template. Split large areas (max 16384 cells). | **bbox** |
| `nature.list` | ✅ | core nature | Trees, bushes and crops with growth, ready-to-harvest yield, dying and drying state. Kind is detected from the game's own components (Crop, TreeComponent, Gatherable), not from template names. Prefer this over buildings.list; set includeNatural:true there only if you need nature mixed into a building list. | bbox, type, readyToHarvest, dying, drying, limit, offset |
| `placement.check` | ✅ | build | Validate placements without building (same as place with dryRun), including entrance path, pathTilesNeeded, and water-intake depth warnings. | **template**, **placements**, unlock, force |
| `population.summary` | ✅ | population | Adults, children, bots, beds, jobs, contamination (global). |  |
| `power.networks` | ✅ | power | Mechanical power networks: supply, demand, surplus, batteries, efficiency, member ids. |  |
| `science` | ✅ | core | Science points. |  |
| `science.tree` | ✅ | science | Locked/unlocked buildings with science cost and whether affordable now; worker-type (bot) unlocks. |  |
| `specs.goods` | ✅ | specs economy | All goods in this faction: id, name, type, group, weight, and which need they satisfy (Hunger/Thirst/...). |  |
| `specs.plantables` | ✅ | specs nature | Plantable crops/trees with resource group and plant time. |  |
| `specs.recipes` | ✅ | specs economy | Every recipe: id, hours per cycle, ingredients, products, science, fuel. |  |
| `specs.templates` | ✅ | core specs build | Everything you can place: template name (use in place), tool group, size, build cost, science cost, unlocked, workers, dwelling slots, recipes. | group, unlockedOnly, search |
| `status.alerts` | ✅ | core ai alerts | All active status icons grouped by text (no power, lacks resources, unconnected, flooded, no workers, ...), with subjects. | district |
| `stocks.global` | ✅ | core economy | Global stock per good: available, all, capacity, fillRate, underProcessing. | goods |
| `storage` | ✅ | economy buildings | Stockpiles/warehouses/tanks with allowed good, amount, capacity and mode (accept\|empty\|obtain\|supply). | district, good |
| `summary` | ✅ | core ai | One-call colony overview: time, weather & hazard countdown, science, population, wellbeing, key stocks, food/water days-left forecast, alerts. Start every decision loop here. | district |
| `survival.forecast` | ✅ | core ai survival | Food & water days-left vs. hazard length, with stock targets for the coming hazard. | district |
| `water.region` | ✅ | core water map | Water depth, contamination and flow. Default: packed per-tile arrays for a bbox (max 16384 cells). For a whole-map scan, pass summary=true (wet cells + per-chunk aggregates; bbox optional) and/or step=N to sample every Nth cell. | bbox, step, summary, chunk |
| `water.sources` | ✅ | core water map | Every water source: position, strength, current output, contamination, and whether it is clean, dedicated badwater, or a fresh source that turns bad during a badtide. |  |
| `water.structures` | ✅ | water | Floodgates, valves, pumps, regulators with their settings. | bbox |
| `water.trace` | ✅ | core water map | Downstream path from a water source (or from x,y), following the flow, as a list of tiles with depth and contamination. Use this to find cells to dam or floodgate before a badtide. | source, x, y, maxSteps |
| `weather.current` | ✅ | core weather | Current season (Temperate\|Drought\|Badtide) and this cycle's already-rolled hazard: type (Drought or Badtide, not the internal *Weather id), duration in days, days until it starts and until it ends. Same payload as weather.forecast. |  |
| `weather.forecast` | ✅ | core weather | Current and upcoming hazard for this cycle (Drought or Badtide), when it starts, how long it lasts, days remaining, plus whether a badtide can occur next cycle (type and length of the next cycle are not rolled yet). Prefer this over reading cycleLength as the hazard length — cycleLength is temperateDays + hazardDays. |  |
| `weather.history` | ✅ | weather | Hazard streak and counts per hazard type. |  |
| `wellbeing` | ✅ | population | Average well-being (global or district). | district |
| `wind` | ✅ | power | Wind strength (0..1) and direction. |  |
| `workplaces` | ✅ | population buildings | All workplaces with assigned/desired/max workers, worker type, priority, paused. | district, understaffed |
| `automation.list` | ⏳ stub | automation | Levers, sensors, logic gates |  |
| `character.get` | ⏳ stub | population | One beaver/bot in detail (needs, age, activity) |  |
| `connectivity` | ⏳ stub | buildings | Road reachability between buildings |  |
| `consumers` | ⏳ stub | buildings | Good-consuming buildings (attractions, fuel users) |  |
| `district.migration` | ⏳ stub | districts | Migration rules per district |  |
| `district.populationBalance` | ⏳ stub | districts | Births/deaths/bots per district |  |
| `notifications` | ⏳ stub | alerts | In-game notification log |  |
| `placement.suggest` | ⏳ stub | build | Ranked valid placements in an area |  |
| `planting.areas` | ⏳ stub | nature | Marked planting cells and cutting area |  |
| `specs.needs` | ⏳ stub | specs | Need specs (hunger, thirst, sleep, ...) |  |
| `water.gauges` | ⏳ stub | water | Stream gauges and water sensors |  |
| `wonders` | ⏳ stub | buildings | Wonders and activation state |  |
| `ziplines` | ⏳ stub | buildings | Zipline towers and connections |  |

## Actions

| name | status | tags | description | input fields |
|---|---|---|---|---|
| `placeLine` | ✅ · dry-run | build | Place a straight or L-shaped line of a template like the drag tool (paths, levees, dams); z defaults to the terrain. | **template**, **from**, **to**, z, orientation, unlock, force |
| `placeRect` | ✅ · dry-run | build | Place a filled rectangle or a hollow ring of a 1×1 template. | **template**, **bbox**, hollow, z, orientation, unlock, force |
| `watchdog.set` | ✅ · dry-run | ai survival | Turn the watchdog on or off or change how it reacts, for this session. | enabled, pauseOnCritical, slowSpeed |
| `ledger.evaluate` | ✅ · dry-run | ai ledger | Check pending decisions' expectations now and close the decided ones. |  |
| `building.rename` | ✅ · dry-run | buildings | Rename an entity (district, beaver, building with a name). | **id**, **name** |
| `building.setBuildPriority` | ✅ · dry-run | core build | Construction priority of sites (VeryLow..VeryHigh). | **priority**, id, ids |
| `building.setHaulPriority` | ✅ · dry-run | buildings | Haulers prioritize delivering to/from this building. | **prioritized**, id, ids |
| `building.setPaused` | ✅ · dry-run | core buildings | Pause or resume buildings (frees/reassigns workers, stops consumption). | **paused**, id, ids |
| `building.setWorkers` | ✅ · dry-run | core population | Set desired workers (1..max) like pressing +/- in the workplace panel. desired=0 is rejected; pause the workplace with building.setPaused instead. | **desired**, id, ids |
| `building.setWorkerType` | ✅ · dry-run | population | Beaver or Bot workers for a workplace (bot type may need unlocking). | **workerType**, id, ids |
| `building.setWorkPriority` | ✅ · dry-run | core buildings population | Workplace priority: who gets workers first (VeryLow..VeryHigh). | **priority**, id, ids |
| `clutch.setMode` | ✅ · dry-run | power | Clutch: Engaged \| Disengaged \| Automated (cut power to a part of the network). | **mode**, id, ids |
| `construction.setDeliveryEnabled` | ✅ · dry-run | build | Allow/stop material delivery and building on a construction site (the site's pause button). | **enabled**, id, ids |
| `delete` | ✅ · dry-run | core build | Delete/deconstruct buildings or cancel construction sites (like the delete tool). Respects deletion blockers. | id, ids |
| `demolish.mark` | ✅ · dry-run | nature build | Mark (value=true) or unmark ruins/natural resources for demolition. | **value**, id, ids |
| `distribution.setDistrict` | ✅ · dry-run | districts | Set import option / export threshold for all goods of a district, or reset to defaults. | **district**, importOption, exportThreshold, reset |
| `distribution.setGood` | ✅ · dry-run | districts economy | Per-district per-good import option (Disabled\|Auto\|Forced) and export threshold (0..1 fill). | **district**, **good**, importOption, exportThreshold |
| `district.setDefaultWorkerType` | ✅ · dry-run | districts | Default worker type for new workplaces in a district. | **district**, **workerType** |
| `entity.invoke` | ✅ dev-only · dry-run | generic dev | DEV/fallback: invoke a public method on a component (e.g. Floodgate.ToggleSynchronization [true]). Requires allowDev=true in config.json. | **id**, **component**, **method**, args |
| `farmhouse.setPrioritizePlanting` | ✅ · dry-run | nature food | Farmhouse prioritizes planting over harvesting. | **value**, id, ids |
| `fillValve.set` | ✅ · dry-run | water | Fill valve target height / enabled / automation / sync. | targetHeight, targetEnabled, automationTargetHeight, automationEnabled, synchronize, id, ids |
| `floodgate.set` | ✅ · dry-run | core water | Set floodgate height (and automation height / sync). Key tool for holding water before droughts and blocking badtide. | height, automationHeight, synchronize, id, ids |
| `forester.setReplantDead` | ✅ · dry-run | nature | Forester replants dead trees. | **value**, id, ids |
| `gate.setMode` | ✅ · dry-run | automation | Path gate: open \| closed \| automated. | **mode**, id, ids |
| `ledger.add` | ✅ | core ai ledger | Record a decision/observation/outcome/game-over with reasoning, snapshot, expected impact and `expect` (machine-checked predictions the mod closes automatically). Pass clientId to make a retried call idempotent. | **kind**, **title**, reasoning, expectedImpact, actions, snapshot, observedImpact, outcome, importance, pinned, tags, lesson, clientId, expect |
| `ledger.update` | ✅ | core ai ledger | Fill in observed impact and outcome (success\|partial\|failure) for an earlier entry; optionally promote to a lesson. | **id**, observedImpact, outcome, importance, pinned, tags, reasoning, snapshot, lesson |
| `lessons.add` | ✅ | ai ledger | Add a cross-game lesson (deduplicated by title; repeats raise timesConfirmed and importance). | **title**, **lesson**, source, evidence, tags, importance, pinned |
| `lever.set` | ✅ · dry-run | automation | Switch a lever on/off, spring return, pinned. | on, springReturn, pinned, id, ids |
| `manufactory.setRecipe` | ✅ · dry-run | core economy | Choose what a production building makes. | recipe, id, ids |
| `place` | ✅ · dry-run | core build | Place buildings/paths/dams/etc. like the build tool. Returns each new entity id. dryRun reports the entrance doorstep (spec coordinates after the orientation transform), pathTilesNeeded plus a suggested straight path line to the existing network, and, for any building with a water intake (WaterInputSpec), a noWaterAtIntake warning and the intake depth. A non-dry place of a dry intake is refused unless force:true. | **template**, **placements**, unlock, force |
| `planting.mark` | ✅ · dry-run | nature food core | Mark cells for planting a crop/tree (farmers/foresters plant there) or clear marks. Invalid cells are skipped exactly like the planting tool. | plantable, **mark**, coords, bbox, z |
| `pump.set` | ✅ · dry-run | water | Water mover/pump flow rate and which water (clean/contaminated) it moves. | flowRate, clean, contaminated, id, ids |
| `regulator.setMode` | ✅ · dry-run | water | Water source regulator (badwater/water source cap): open \| closed \| automated. | **mode**, id, ids |
| `speed.set` | ✅ · dry-run | core | Set the game's UI speed. The on-screen buttons are labeled 1x/2x/3x but run at timescale 1/3/7. Accepts {speed:3} (index), {button:'3x'} or {timescale:7}. Returns index, uiLabel and timescale. Default when not placing or handling an emergency is the fastest button (index 3, UI '3x', timescale 7). Mapping: 0 pause/0, 1 1x/1, 2 2x/3, 3 3x/7. | speed, button, timescale |
| `stockpile.setGood` | ✅ · dry-run | economy | Which good a single-good storage (warehouse, pile, tank) holds. | good, id, ids |
| `stockpile.setMode` | ✅ · dry-run | economy | Storage mode: accept (normal), empty, obtain (pull from others), supply (push to others). | **mode**, id, ids |
| `treeCutting.mark` | ✅ · dry-run | nature core | Mark/unmark cells as tree-cutting area (lumberjacks only cut inside). | **mark**, coords, bbox, z |
| `unlock.building` | ✅ · dry-run | science | Spend science to unlock a building (like clicking a locked tool). | **template** |
| `unlock.workerType` | ✅ · dry-run | science | Spend science to allow a worker type (usually Bot) in a workplace template. | **template**, **workerType** |
| `workingHours.set` | ✅ · dry-run | population | Working hours per day. More hours = more output but less rest/wellbeing. | **hours** |
| `automation.connect` | ⏳ stub | automation | Wire an automatable input to a transmitter |  |
| `automation.reset` | ⏳ stub | automation | Reset an automation partition |  |
| `building.copySettings` | ⏳ stub | buildings | Copy settings from one building to others |  |
| `cosmetic.set` | ⏳ stub | cosmetic | Lights, decals, fireworks, speakers |  |
| `dynamite.trigger` | ⏳ stub | build | Detonate dynamite |  |
| `game.save` | ⏳ stub | core | Save the game |  |
| `gathering.prioritize` | ⏳ stub | nature | Gatherer preferred resource |  |
| `generator.set` | ⏳ stub | power | Adjustable generator strength / flip rotation |  |
| `httpAdapter.configure` | ⏳ stub | automation | HTTP adapter webhook config |  |
| `migration.move` | ⏳ stub | districts | Move population between districts |  |
| `migration.setRule` | ⏳ stub | districts | District migration minimum/allow flags |  |
| `planting.prioritize` | ⏳ stub | nature | Farm/forester preferred plantable |  |
| `recoveredGoods.delete` | ⏳ stub | build | Delete a recovered goods stack |  |
| `sensor.configure` | ⏳ stub | automation | Configure sensors / logic (modes, thresholds) |  |
| `streamGauge.reset` | ⏳ stub | water | Reset stream gauge highest level |  |
| `throttlingValve.set` | ⏳ stub | water | Throttling valve outflow limit / reaction speed |  |
| `wonder.activate` | ⏳ stub | buildings | Activate a wonder |  |
| `zipline.connect` | ⏳ stub | build | Connect zipline towers |  |
| `zipline.disconnect` | ⏳ stub | build | Disconnect zipline towers |  |

