# Survival-first playbook
> Priorities and numeric targets for staying alive through droughts and badtides while growing symmetrically.

## Core principle
A colony dies from **one** missing resource, not from low averages. Grow *symmetrically*: every new beaver needs water, food, a bed and a job. Never let one chain lag. Diversify, so that no single food, water source or building is a single point of failure.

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
- **Badtide:** sources emit badwater. Water contaminated above 50% contaminates terrain and kills plants in about 0.2–0.3 days. Pumps pick up badwater, so set pumps to clean only (`pump.set {clean:true, contaminated:false}`) or pause them, close badwater regulators, and block or divert bad flow with floodgates and levees. Keep beavers out of badwater (contamination needs an antidote or decontamination).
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
