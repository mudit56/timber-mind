# Survival-first playbook
> Priorities and numeric targets for staying alive through droughts and badtides while growing symmetrically.

## Core principle
A colony dies from **one** missing resource, not from low averages. Grow *symmetrically*: every new beaver needs water, food, a bed and a job. Never let one chain lag. Diversify, so that no single food, water source or building is a single point of failure.

## Game speed (human feedback)
Speed 3 is the default whenever you are not actively deciding or acting.

Pause (speed 0) before **any** placement, whether a building, a path or a road, at any size, even one tile. Dry-run, place, and verify, then return to speed 3 right away.

Also pause for emergencies: food or water under 2 days, a death, a fire or flood, or a badtide or drought starting while the colony is unprepared. Never leave the game paused between turns unless the colony is in danger.

See `FEEDBACK.md` for the full list of human-feedback rules.

## Population planning (human feedback)
Keep spare housing just ahead of food and water capacity so the population grows steadily and replaces beavers lost to old age. Do not wait until beds are full or until food and water are already tight — a little unused housing is how births keep pace with deaths from old age.

Track the population trend every day (headcount, beds free, births vs deaths, food and water days-left versus current and next-cycle need). If housing, food or water is the lagging chain, fix that before anything else.

## Hazard planning from day 1 (human feedback)
On hard difficulty, a badtide or drought can arrive any cycle — do not assume cycle 1 is safe. Early in the game, scout where water enters the map and where the badwater sources are. Plan dams, levees and floodgates to divert a badtide away from the pumps and farms *before* that diversion is needed.

Keep the clean-water tanks full. After every hazard, prepare for the next one right away (refill tanks, extend or finish the diversion, raise the reserve target for a longer next cycle).

## Badtide from fresh water sources (human feedback)
During a badtide, the regular fresh water sources ALSO emit badwater, not only the dedicated badwater sources. Do not assume the main river stays clean.

From early in the game, trace the main river from its source(s) to the pumps and farms. Plan a dam or floodgate upstream of the colony to cut off or divert that flow during a badtide. Keep a clean reservoir or full tanks so the colony can drink while the river is closed. Unlock floodgates early (budget science for them). Close the gates before the badtide starts, and reopen them once it ends.

## Water and hazard planning workflow
Map-agnostic. Do this on every settlement, early, before the first hazard.

1. `weather.forecast` (or `weather.current`): read **thisCycleHazard.type** (`Drought` or `Badtide`, not the internal `*Weather` id), **thisCycleHazard.durationDays**, **daysToHazard** and **daysToHazardEnd**. `cycleLength` is temperate days plus hazard days — do not treat it as the hazard length. The next cycle's type is not rolled until that cycle starts; use `nextCycle.badtideCanOccur` and `chanceForBadtide` only as a planning hint.
2. `water.sources`: list every source with position, strength, current output and `kind`. `turnsBadDuringBadtide` means a regular fresh source that will also emit badwater during a badtide, not only dedicated `badwater` sources.
3. `water.trace` from each important source (the ones that feed the pumps and farms). The tile list is the current downstream course — those are the cells where a dam or floodgate can cut off or divert the flow.
4. `water.region` and `map.region` on a bbox around that path to see depth, contamination, flow and blocking objects (existing levees, dams, paths). Split large bboxes.
5. Unlock floodgates early (budget science). Build the dam or floodgate on the traced path, upstream of the pumps and farms, *before* it is needed. Keep a clean reservoir or full tanks. Close the gates before the badtide starts; reopen them when it ends.
6. After every hazard, run this workflow again and raise the reserve for a longer next cycle.

Default play speed is UI index 3 (`speed.set {speed:3}`), which is the fastest standard button (7×). Index 2 is 3×, index 1 is 1×, 0 is pause.

## Survival order (resolve top-down)
1. **Water.** Production must exceed consumption, and stored water must cover the coming hazard. Beavers drink about 2.13 water per day each. Thirst kills in about 5–6 days.
2. **Food.** Production above consumption, and storage that covers the hazard. About 2.67 food per beaver per day. Hunger kills in about 5 days. Keep at least 2 food types. Different foods add wellbeing and hedge against crop failure.
3. **Housing.** Homeless beavers lose wellbeing. Folktails do not reproduce without housing.
4. **Logs and planks.** Construction stalls without them. Keep lumberjacks, a cutting area (`treeCutting.mark`) and foresters replanting.
5. **Hazard reserves**, built *before* the hazard starts (see below).
6. **Growth**: science, power, comfort, new districts. Only when 1–5 are green.

## Numeric targets (check with `survival.forecast`)
- `food.daysLeft` and `water.daysLeft` ≥ **hazardDays × 1.5** at all times once cycle 2 starts. Hazards get longer every cycle, so plan for next cycle's hazard being 1–2 days longer.
- Storage **capacity** (tanks, granaries, warehouses) ≥ the reserve target. Stock is useless if it overflows.
- Production − consumption > 0 for Water and the main foods (`district.goodsBalance`).
- Homeless = 0. Unemployed small (a few is fine for flexibility). Contaminated = 0.
- Logs and planks ≥ about 100 / 50 early, more when expanding.

## Early game (cycle 1)
1. Pause and read the map (`summary`, `specs.templates?unlockedOnly=true`).
2. Water pump next to clean, deep water, plus a tank. Gatherer and berries for food early. Lumberjack flag plus a cutting area of nearby trees.
3. Paths connecting everything to the district center. Unconnected buildings show the "not connected" status in `status.alerts`.
4. Housing (lodges) before population growth outruns beds.
5. Farmhouse plus crops (Folktails: carrots early) on moist (irrigated) soil, near water.
6. By the end of the first temperate season: a reserve covering the first hazard (Normal: drought of about 2–3 days; badtide 1 day in cycle 1). Then grow.

## Before every hazard (`weather.daysToHazard` ≤ 3)
- Stockpile water and food above target. Pause non-essential consumers to save goods.
- **Drought:** water sources stop and surface water evaporates. Tanks are your lifeline. Use dams and floodgates to hold water in reservoirs (`floodgate.set` raises gates to keep water upstream). Irrigated farms dry out: keep crops near deep reservoirs, or accept losses.
- **Badtide:** every water source emits badwater, including the regular fresh sources — not only dedicated badwater sources. The main river will contaminate pumps and farms unless you have already closed or diverted it upstream. Water contaminated above 50% contaminates terrain and kills plants in about 0.2–0.3 days. Close floodgates or dams on the river before the badtide starts (`floodgate.set`); also close badwater regulators. Set pumps to clean only (`pump.set {clean:true, contaminated:false}`) or pause them, and drink from a clean reservoir or full tanks. Reopen the gates once the badtide ends. Keep beavers out of badwater (contamination needs an antidote or decontamination).
- Log a `plan` entry with the targets you are preparing for.

## During a hazard
- Watch `survival.forecast` every half day. If days-left < remaining hazard days: cut consumption (pause attractions and industry), re-prioritise haulers to the food and water storages, and set water and food storages to `obtain` in the starving district.

## Growth checklist (only when green)
- Science building and research unlocks with high value per science (more efficient food or water, storage).
- Power (water wheels or wind for Folktails; large wheel or engine for Iron Teeth) to run industry.
- Wellbeing: varied food, decorations and attractions. Higher wellbeing → +work speed.
- New districts only when the main district's chains are stable.

## Anti-patterns that caused past game overs (check lessons too)
- Expanding population faster than water and food storage.
- One water pump or one food type: a single point of failure.
- Storage too small for the reserve, so the surplus was wasted.
- Forgetting that the hazard grows longer each cycle.
- Farms on soil that dries during drought, with no stored food.
- Pumps pulling badwater during a badtide.
- Treating only dedicated badwater sources as the threat, and leaving the main river (fed by regular fresh sources) open into the pumps and farms.
- Unlocking floodgates too late, or failing to close them before the badtide starts (and to reopen them after it ends).
