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
