# Weather and hazards
> Temperate, drought and badtide seasons: durations, effects and counter-strategies (source: timberborn.wiki.gg, condensed).

Every **cycle** = a temperate season followed by one hazardous season (drought or badtide). Games start temperate. Query: `weather.current`, `weather.history`.

## Temperate
Water sources flow and plants grow. This is the time to build reserves.

## Drought
- Water sources stop. Surface water evaporates over time (3-wide or deeper channels and reservoirs evaporate less).
- Stored water in **tanks** and water held behind **dams and floodgates** is the last supply.
- Unirrigated soil dries. Crops and trees on dry soil start dying after a while.
- First-drought length by difficulty (approximately): Easy about 1 day; Normal about 2–3 days; Hard about 3–6 days. **Hazards lengthen each cycle** (the difficulty handicap ramps up).

## Badtide
- Water sources emit **badwater** (contaminated water). Contamination of a water column ramps from about 50% toward 100% over about 12 hours.
- Water contaminated **above 50%** contaminates the soil it touches and kills plants within about 0.2–0.3 days. Below 50% it still irrigates.
- Beavers in or drinking badwater get **contaminated** (ailment): 70% slower and refuse to work until cured (antidote, or decontamination pod for Iron Teeth).
- First badtide on Normal is short (about 1 day). Its chance and length grow over cycles. There is a streak mechanic that changes the odds between hazard types.
- Strategies:
  - Close badwater source regulators.
  - Divert the flow with floodgates, levees and valves away from farms and pumps.
  - Set pumps to clean-only (`pump.set {clean:true, contaminated:false}`) or pause them.
  - Store clean water beforehand.
  - Folktails: the Contamination Barrier.

## Planning formula
`reserve(good) = consumption_per_day × (next hazard days + 1 or 2 margin) × 1.3`. Check it against `survival.forecast.targets`.
