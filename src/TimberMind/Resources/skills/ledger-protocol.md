# Ledger protocol
> How to record decisions, reasoning, snapshots, expected vs observed impact and lessons, so you never repeat a game over.

The ledger is your memory. One file per settlement (`~/Documents/Timberborn/BridgeLedger/<settlement>/ledger.json`), plus one cross-game file (`BridgeLedger/lessons.json`).

## The loop (every session)
1. **Session start:** read the lessons that apply to this game. `timbermind_start` does it, or call `GET /bridge/ai/lessons?faction=<id>&difficulty=<Easy|Normal|Hard>`. Never skip this.
   - Read `ledger.calibration`: your hit rate per tag. Where it is low, be more conservative.
   - Read this settlement's `outcome=pending` entries.
2. **Before acting:** write a `decision` (or `plan`) entry with reasoning, a measurable `expectedImpact` and an **`expect` list**. Then dry-run large actions (especially placements), then act. Do not act first and log later.
3. **Closing the loop:**
   - The mod checks `expect` lists about once per game day (`ledger.evaluate` runs it now) and closes the entry as success, partial or failure, with the observed numbers.
   - Close entries without `expect` yourself, about every game day, with `PATCH /bridge/ledger/entry/{id}` (`observedImpact` with numbers, and `outcome`).
4. **On a game over or a big mistake:** write a `gameover` or failure entry *and* a lesson that is a concrete rule (a number, a trigger). Read the lessons again before the next settlement.
5. **When the player gives feedback:** see Human feedback below.

## Rules
1. **Read lessons first.** Call `GET /bridge/ai/lessons` before playing, and again after any game over.
2. **Log the decision before you act** via `POST /bridge/ledger/entry`:
   ```json
   {"kind":"decision","title":"Second water pump + large tank before drought",
    "reasoning":"water 3.1 days left, drought 4 days next; one pump = single point of failure",
    "expectedImpact":"water daysLeft >= 7 within 1.5 days; no thirst warnings during drought",
    "actions":[{"name":"place","args":{"template":"WaterPump.Folktails","placements":[{"x":40,"y":22,"z":3}]}}],
    "tags":["water","drought-prep"]}
   ```
   - `expectedImpact` must be **measurable** (a number, a metric, a time frame).
   - **`expect`** makes it checkable by the mod. It is a list of `{metric, op, value, withinDays}`:
     - Metrics: `water.daysLeft`, `food.daysLeft`, `water.stock`, `food.stock`, `water.capacity`, `food.capacity`, `beavers`, `adults`, `children`, `bots`, `homeless`, `beds.free`, `unemployed`, `contaminated`, `wellbeing`, `science`, `readiness.alerts`, `reservoir.goods`, `stock.<Good>`.
     - Ops: `>= > <= < ==`.
     - An expectation is met as soon as it holds; it is missed if the deadline passes first.
     - Example: `"expect":[{"metric":"water.daysLeft","op":">=","value":7,"withinDays":1.5},{"metric":"water.capacity","op":">=","value":1500,"withinDays":3}]`
   - The state snapshot is captured automatically (time, weather, population, wellbeing, forecast). Pass `snapshot` only to add more.
3. **Close the loop** about every in-game day, or as soon as the effect is visible:
   ```json
   {"observedImpact":"water daysLeft 8.2 after 1 day; no thirst","outcome":"success","snapshot":true}
   ```
   Outcomes: `success | partial | failure | unknown`. `GET /bridge/ledger?outcome=pending` lists open loops.
4. **Failures teach.** For `failure`, add `lesson:"<rule to follow next time>"` in the PATCH. It becomes a cross-game lesson.
5. **Game over or a big mistake.** Add `{"kind":"gameover","title":"Died of thirst in cycle 4 drought","reasoning":"<chain of causes>","lesson":"<rule>"}`. It is pinned (importance 100) and the lesson goes to `lessons.json`. Do the same with `kind:"decision"` / `outcome:"failure"` plus a lesson for a serious mistake that was not a game over.
6. Use `kind:"routine"` for minor repetitive actions (a worker tweak, a speed change) and `observation` for notable facts without a decision. Use `plan` for multi-day intentions.

## Automatic entries
- **Hazard reviews:** when a hazard ends, the watchdog writes an `outcome` entry tagged `hazard-review`. It records the planned vs actual length, beavers before and after, deaths, lowest water and food days-left, and peak contamination.
  - A near miss (under 1 day left) or any death also writes a lesson with a numeric reserve rule, scoped to this faction and difficulty.
  - Read the reviews before the next hazard.
- **Watchdog events** (`watchdog.critical`, `watchdog.warning`) appear in `turn.status.events`. When the watchdog paused or slowed the game, log what you did about it.

## Human feedback
When the player comments on a decision — agrees, disagrees, corrects you, or states a preference — record it as a cross-game lesson immediately (do not wait for a game over):

```json
{"title":"Don't pause farms in temperate just to stockpile planks",
 "lesson":"Player feedback, cycle 3: keep food production running in temperate; plank shortages are lower priority than the food reserve.",
 "source":"human",
 "importance":95,
 "pinned":true,
 "tags":["food","human-feedback"]}
```

Use `POST /bridge/ledger/lessons` or the `timbermind_lesson_add` tool. `source` must be `"human"`. Give it high importance (95 or more) and pin it. Human-feedback lessons are treated like game-over lessons: they stay pinned and must be followed in later sessions.

## Importance and caps (how the ledger stays small)
| kind | default importance |
|---|---|
| gameover | 100 (pinned) |
| human-feedback lesson | 95 (pinned) |
| lesson | 90 |
| decision or outcome with failure | 70 |
| plan | 50 |
| decision | 40 |
| outcome | 35 |
| observation | 20 |
| routine | 10 |
- Caps (from `config.json`): `maxEntriesPerSettlement` 500, `maxLessons` 200.
- On overflow, the lowest-importance, oldest unpinned entries are folded into one `aggregate` entry (counts by kind, outcome and tag, plus sample titles) until the ledger is at 90% of the cap. Game overs and human-feedback lessons are never compacted while other entries remain.
- Lessons deduplicate by title. Repeating a lesson raises `timesConfirmed` and importance instead of adding a copy.

## Lesson scope
- **Global lessons** apply to every game; this is the default.
- If a rule only holds for one faction or difficulty, add it with `scope:"current"` (this game's faction and difficulty), `"faction"` or `"difficulty"`. Lessons scoped elsewhere are hidden when the caller names its context.
- Titles are de-duplicated after normalizing case and punctuation within the same scope. A repeat raises `timesConfirmed` and importance.

## Writing good lessons
- Write a lesson as a rule with a number: "Keep food ≥ 1.5 × next hazard days × beavers × 2.67 from cycle 2 on".
- Name the trigger: "When badtide is next, set all pumps clean-only 1 day before".
- One idea per lesson. Tag it (`water`, `food`, `badtide`, `drought`, `housing`, `power`, `expansion`, `human-feedback`).
