# Survival-first playbook
> Numbers and procedures for water, food, population, droughts and badtides. Read with FEEDBACK (the player's rules, including game speed).

## Core principle
A colony dies from **one** missing resource, almost always water or food during a hazard that ran longer than planned.
- **Grow symmetrically:** every new beaver needs water, food, a bed and a job.
- **Diversify:** never rely on one pump, one water body or one crop.

## The numbers (game 1.1; check `specs.*` for your version)

**Beavers:**

| | per beaver per day | death when out |
|---|---|---|
| Water | 2.12 | about 5.7 days after the last drink from full (thirst falls 0.7/day; 1 water = 0.33) |
| Food | 2.67 | about 5 days from full (hunger falls 0.8/day; 1 food = 0.3) |

Children eat and drink like adults. Easy difficulty multiplies consumption by about 0.4. Hunger halves work speed and thirst slows movement before either kills.

**Water capacity and production:**
- **Map water:** 1 tile × 1 m deep holds about **5 water goods**. Evaporation is about 0.046 m/day, and much faster on puddles under 0.02 m. Deep, wide reservoirs survive droughts.
- **Tanks:** Small 30, Medium 300, Large 1200.
- **Dam heights:** a dam holds 0.65 m, a levee 1 m (stackable), a floodgate 1/2/3 m.
- **Pumps:** a Water Pump makes about 48 water/day per worker at 16 h, enough for about 22 beavers when staffed and hauled. Real output is often about half that. Pump output falls with intake contamination.

**Crops** (grow days / dies-dry after):

| Faction | Crop | Grow days | Dies dry after | Notes |
|---|---|---|---|---|
| Folktails | Carrot | 4 | 2 d | |
| Folktails | Potato | 6 | 1 d | |
| Folktails | Wheat | 10 | 0.5 d | |
| Folktails | Sunflower | 5 | 3.5 d | |
| Folktails | Cattail | 8 | 1 d | needs water exactly 1 deep |
| Folktails | Spadderdock | 12 | 0.3 d | needs water exactly 1 deep |
| Iron Teeth | Kohlrabi | 3 | 2 d | |
| Iron Teeth | Corn | 10 | 2 d | |
| Iron Teeth | Cassava | 5 | 3 d | |
| Iron Teeth | Soybean | 8 | 0.25 d | |
| Iron Teeth | Eggplant | 12 | 1 d | |
| Iron Teeth | Canola | 9 | 0.5 d | |

A drought longer than "dies dry" wipes the crop, and you then wait the full grow time again. `hazard.readiness` adds that regrowth to the food target.

**Irrigation:** keep fields within about 8 tiles of water and no more than 1 block above it.
- Soil stays moist about 10 tiles from water at bank level, about 5 tiles one block up, and about 0–1 tiles three blocks up.
- Water at 53% contamination or more does not irrigate, and at 50% or more it poisons the soil it touches.

## Hazard lengths ramp every cycle (plan for it from day 1)
`hazard.outlook` reads your game's settings and projects the ramp.

| | Easy | Normal | Hard |
|---|---|---|---|
| Temperate days | 16–19 | 13–17 | **5–8** |
| First drought | about 1 | 2–3 | 3–6 |
| Full-length drought (reached around cycle) | 2–4 (10) | 5–9 (7) | **15–30 (14)** |
| First possible badtide cycle | 6 | 5 | 4 |
| Full-length badtide | 1–3 | 4–8 | **15–30** |

What this means:
- **Hard:** each temperate season is only 5–8 days to prepare. By cycle 8–10, a 50-beaver colony needs about 50 × 2.12 × 20 × 1.3 ≈ **2,800 water**: two or three Large Tanks, or a dammed reservoir. Start the reservoir in cycle 1–2.
- **Never size storage from the last hazard.** Use `planningDays`: the known current hazard, or next cycle's worst case if that is longer.
- **Badtide chance:** about 40% per cycle once badtides are possible. The game avoids long streaks of one type, so plan for both.

## Survival order (resolve top-down; `turn.status.nextSteps` already follows it)
1. **Water.** Production > consumption. Reserve ≥ beavers × 2.12 × hazard days × 1.3, from tanks plus usable reservoir. At least two pumps, on different intakes if you can.
2. **Food.** Production > consumption. Reserve ≥ beavers × 2.67 × (hazard + regrowth days) × 1.3. Two or more food types, with the first field on land that stays moist.
3. **Housing.** Homeless = 0, but see Population below.
4. **Logs and planks.** A cutting area plus foresters replanting. Keep about 100 logs and 50 planks early.
5. **Storage for next cycle's worst case.** Tanks, reservoir and warehouses (`storageForNextCycle` in the checklist).
6. **Growth:** science, power, wellbeing, districts. Only when 1–5 are green.

## Population (free beds drive births)
- **Folktails:** a lodge with a free bed and two or more adults has about an 18.75% chance per day of a kit. **Free beds are the growth throttle.**
- **Iron Teeth:** breeding pods use 1 water and 1 berries per day for 5 days per child. Keep at least 3 pods, then beavers/10 + 1. Pause pods when growth is `freeze`.
- Beavers live about 50 days, and childhood lasts 6 days. Children eat and drink but don't work.
- **Follow `turn.status.readiness.growth`:**
  - `grow`: keep a few free beds ahead of food and water capacity, so births replace deaths from old age.
  - `hold`: build no new housing.
  - `freeze`: build no new housing, and pause non-essential consumers (attractions, industry using water or food).
- Track `population.trendPerDay` and births vs deaths every day.

## Water and badtide workflow (every map, early, before the first hazard)
1. **Read this cycle's hazard:** `weather.forecast`: `thisCycleHazard.type`, `durationDays`, `daysToHazard`. `cycleLength` is temperate plus hazard, not the hazard length.
2. **Map the sources:** `water.sources` lists every source. `turnsBadDuringBadtide` = a regular fresh source that **also emits badwater during a badtide**, not only the dedicated badwater sources.
3. **Trace the river:** `water.trace` from the sources that feed the pumps and farms. The tiles it returns are where a dam or floodgate cuts the flow.
4. **Inspect the site:** `water.region` / `map.region` around that course. For a whole-map view use `water.region {summary:true}`.
5. **Build the gate:**
   - Unlock floodgates early (budget science).
   - Build a dam or floodgate upstream of the pumps and farms, and a clean reservoir behind it.
   - Check its size with `reservoirs`.
6. **Before a badtide:**
   - Close the gates (`floodgate.set`) and the badwater regulators.
   - Set pumps clean-only (`pump.set {clean:true, contaminated:false}`).
   - Drink from tanks and the clean reservoir.
   - Reopen the gates when it ends.
7. **Ask the player to automate the gate.** Game 1.0+ has automation: a Weather Station (signals up to 3 days before a season) or a Contamination Sensor can close a floodgate automatically, which is safer than your turn timing.
   - Timber Mind cannot wire automation yet.
   - Place the sensor and the gate, then ask the player to connect them in the game UI.
8. **After every hazard:** read the automatic `hazard-review` entry. Refill tanks, then raise storage for the next `planningDays`.

## Before every hazard (`daysToHazard ≤ 3`; the watchdog also warns)
- Run `hazard.readiness` and fix every critical or high alert.
- Fill every tank before a drought. Never pause a working pump within 2 days of a hazard.
- Pause non-essential consumers of water and food if a reserve is short.
- Log a `plan` entry with the targets and an `expect` list (e.g. `water.stock >= need`, `withinDays` = days to the hazard).

## During a hazard
- Run `turn.status` about every half day. If days-left < remaining hazard days:
  - Cut consumption (pause attractions and industry).
  - Raise haul priority on food and water storage.
  - Set storage to `obtain` in the starving district.
  - Freeze growth.
- **Contaminated beavers** (wading in water over 5% contamination) cannot work after 3 days of incubation. Folktails cure them with Antidote (Herbalist); Iron Teeth with the Decontamination Pod.

## Growth checklist (only when green)
- **Science:** unlocks that raise water or food capacity first (tanks, floodgates, Efficient Farmhouse, deep pumps).
- **Power:**
  - Folktails: water wheels and wind turbines. Water wheels stop in a drought.
  - Iron Teeth: Large Water Wheel and Steam Engine.
- **Wellbeing:** varied food, decorations and attractions. Work speed rises +20% per 5 wellbeing.
- **Districts:** only when the main district is stable.

## Anti-patterns that caused game overs
- Sizing tanks for the last hazard instead of the ramp (`planningDays`).
- Expanding population faster than water and food storage; ignoring `growth: hold/freeze`.
- One pump, one water body or one crop as a single point of failure.
- Storage too small for the reserve, so the surplus was wasted.
- Wheat or Spadderdock as the only food going into a drought (dies dry in 0.5 / 0.3 days).
- Pumps pulling badwater during a badtide; leaving the main river (fed by fresh sources that turn bad) open into pumps and farms.
- Unlocking floodgates too late, or not closing them before the badtide (and not reopening after).
- Placing a building with a water intake where the intake is dry.
- Staffed buildings that cannot operate left unpaused, holding workers.
- Pausing a working pump within 2 days of a hazard; heading into a drought with tanks not full.
- Scattering buildings instead of grouped blocks along a straight path spine.
