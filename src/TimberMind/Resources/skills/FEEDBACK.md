# Gameplay feedback (human)
> Rules Mudit has given during play. Append new items below; do not rewrite or delete old ones. Treat every rule here as a human-feedback lesson (`source: "human"`, importance 95+, pinned). Follow them like game-over lessons.

When the player gives new feedback, add a dated heading and a short rule, and also record it with `timbermind_lesson_add` (or `POST /bridge/ledger/lessons`) using `source: "human"`.

## Rules

### Game speed (2026-12-06)
Speed 3 is the default whenever you are not actively deciding or acting.

Pause (speed 0) before **any** placement, whether a building, a path or a road, at any size, even one tile. Dry-run, place, and verify (the new id, and that the entrance doorstep touches a path). Then return to speed 3 right away.

Also pause for emergencies: food or water under 2 days, a death, a fire or flood, or a badtide or drought starting while the colony is unprepared.

Never leave the game paused between turns unless the colony is in danger. After you finish acting, set speed back to 3.

### Population planning (2026-12-06)
Keep spare housing just ahead of food and water capacity so the population grows steadily and replaces beavers lost to old age. Track the population trend every day.

### Hazard planning from day 1 (2026-12-06)
On hard difficulty, a badtide or drought can arrive any cycle. Early in the game, scout where water enters the map and the badwater sources, and plan dams, levees and floodgates to divert a badtide away from the pumps and farms before it's needed. Keep the clean-water tanks full. After every hazard, prepare for the next one right away.

### Badtide from fresh water sources (2026-12-06)
During a badtide, the regular fresh water sources ALSO emit badwater, not only the dedicated badwater sources. The main river does not stay clean.

From early in the game, trace the main river from its source(s) to the pumps and farms, and plan a dam or floodgate upstream to cut off or divert that flow during a badtide. Keep a clean reservoir or full tanks. Unlock floodgates early (budget science for them). Close the gates before the badtide starts, and reopen them once it ends.

### Game speed mapping (2026-12-06)
The in-game buttons are labeled 1x/2x/3x but run at timescale 1/3/7:

| index | UI button | timescale |
|---|---|---|
| 0 | pause | 0 |
| 1 | 1x | 1 |
| 2 | 2x | 3 |
| 3 | 3x | 7 |

The default whenever you are not placing or handling an emergency is the **fastest** button: index 3, the UI's "3x", timescale 7. Set it with `speed.set {speed:3}` or `{button:"3x"}` or `{timescale:7}`. After a placement or emergency, return to that speed right away. `game.speed` and `speed.set` return `index`, `uiLabel` (the label on the button) and `timescale`.

### Water intake and idle workplaces (2026-12-06)
Before placing a building that takes water (a pump or any other building with a water intake), dry-run `place` and check the `noWaterAtIntake` warning and `intakeDepth`. You can also sample depth with `water.region` around the planned site (use `summary=true` or `step` for a whole-map look). Do not place unless the intake is underwater, or pass `force:true` if you really mean to.

Pause finished buildings that cannot currently operate (`buildings.idleStaffed`) so they do not hold a worker, especially when workers are short. Reasons come from the game's own statuses and component state (for example a dry intake). Night or commuting is not the same as "can't operate."

### Layout (2026-12-06)
Build in patterns and functional groups (a housing block, a food block, a water block, an industry block), not in random spots. Use as few path tiles as possible while keeping everything connected. Keep paths straight, laid out as a grid or spine, with buildings lined up along both sides. Extend existing straight paths instead of starting new branches. Keep the layout symmetric where the terrain allows.

On a dry-run, `pathTilesNeeded` is the shortest number of new path tiles from the doorstep to the existing network, plus `suggestedPath` (a straight or L-shaped line). Use `layout.slots` with a template and a `near` point or `bbox` to list free valid spots ranked by fewest new path tiles and alignment with neighbouring buildings of the same tool group. Prefer slots whose doorstep is already on a path (`pathTilesNeeded` 0).

### Hazard readiness (2026-12-06)
Fill every tank before a drought. Never pause a working pump within 2 days of a hazard. Size tank capacity to at least 1.3 × beavers × the longest hazard length. Check this with `hazard.readiness`: it compares stored water and food with beavers × the upcoming or current hazard days (plus a 1.3 margin), lists paused working pumps, and alerts when the reserve is short (or a working pump is paused, or tanks are not full) within 2 days of a hazard.

