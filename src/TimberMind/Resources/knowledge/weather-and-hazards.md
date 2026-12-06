# Weather and hazards
> Temperate, drought and badtide seasons: durations by difficulty, how they ramp, and counter-strategies (timberborn.wiki.gg and game 1.1 data, condensed).

Every **cycle** is a temperate season followed by one hazardous season (drought or badtide). Games start temperate. The hazard type and length are rolled at the start of each cycle.

**Queries:**
- `weather.forecast`: this cycle's hazard.
- `hazard.outlook`: next cycle's worst case and the ramp.
- `weather.history`: hazard streaks and counts.

## Durations ramp every cycle
Length = round(random(min, max) × lerp(startMultiplier, 1, (n − 1) / rampCycles)), at least 1 day. `hazard.outlook` reads your game's own settings when it can.

| | Easy | Normal | Hard |
|---|---|---|---|
| Temperate days | 16–19 | 13–17 | 5–8 |
| Drought full length | 2–4 | 5–9 | 15–30 |
| Drought start multiplier → full after N cycles | 0.25 → 9 | 0.38 → 6 | 0.2 → 13 |
| Badtide first possible cycle | 6 | 5 | 4 |
| Badtide chance per cycle | 40% | 40% | 40% |
| Badtide full length | 1–3 | 4–8 | 15–30 |
| Badtide start multiplier → full after N cycles | 0.3 → 7 | 0.15 → 6 | 0.4 → 10 |
| Starting food / water | 300 / 250 | 130 / 0 | 90 / 0 |

- **First hazards are short:** Normal drought 2–3 days, Hard 3–6. **Do not size storage from them.**
- **Hard:** droughts and badtides reach 15–30 days, with only 5–8 temperate days between them.
- **Streaks:** the game lowers the chance of long runs of the same hazard type.
- **Warning:** the in-game Weather Station (automation, 1.0+) can send a signal up to 3 days before a season starts.

## Temperate
Water sources flow and plants grow. This is the time to build reserves, reservoirs and storage for the next, longer hazard.

## Drought
- **Water:**
  - Water sources stop. Surface water evaporates about 0.046 m/day, and much faster on puddles under 0.02 m deep. Deep, wide reservoirs keep their water.
  - **Tanks and water held behind dams and floodgates are the only supply.** 1 tile × 1 m of water ≈ 5 water goods.
- **Crops and power:**
  - Unirrigated soil dries. Crops die after their dies-dry time: Wheat 0.5 d, Potato 1, Carrot 2, Sunflower 3.5; Iron Teeth Soybean 0.25, Kohlrabi 2, Cassava 3.
  - Then they must regrow from seed.
  - Water wheels stop.

## Badtide
- **Every water source** emits badwater during a badtide, including the regular fresh sources, not only dedicated badwater sources. The main river does not stay clean.
- **Contamination:**
  - Source contamination starts at 50% and rises to 100% over 12 hours.
  - It mixes into pools and rivers and stays after the badtide.
- **Soil and crops:** water at ≥ 0.53 contamination gives no irrigation. Water at ≥ 0.5 contaminates soil up to 7 tiles away and kills the plants there.
- **Pumps:** output is multiplied by (1 − contamination).
- **Beavers:**
  - Wading in water over 5% contamination can infect them. After 3 days of incubation they cannot work.
  - Folktails cure them with Antidote (Herbalist); Iron Teeth with the Decontamination Pod.

### Strategies
- From early in the game, trace the main river from its sources to the pumps and farms (`water.sources`, `water.trace`). Plan a dam or floodgate upstream, and unlock floodgates early.
- **Before a badtide:**
  - Close the gates and the badwater source regulators.
  - Set pumps clean-only (`pump.set {clean:true, contaminated:false}`) or pause them.
  - Drink from full tanks or a clean reservoir.
- Reopen the gates once the badtide ends.
- Folktails: the Contamination Barrier.
- **Automation:** a Contamination Sensor or a Weather Station wired to the floodgate closes it on time. Ask the player to wire it.

## Planning formula
- **Reserve** = consumption per day × hazard days × 1.3. Food adds regrowth days when crops will die.
- **Storage** = the same for `hazard.outlook.planningDays`: next cycle's worst case.
- Check both with `hazard.readiness`.
