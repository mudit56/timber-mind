# Buildings overview
> Key building roles by category and when to build them. Exact names come from specs.templates.

Template names are faction-suffixed, e.g. `LumberjackFlag.Folktails`. Always look them up with `specs.templates?search=...`.

| category (toolGroup) | key buildings | role |
|---|---|---|
| Paths | Path, stairs, platforms | connect everything to the district center; unconnected = idle |
| Wood | Lumberjack Flag, Forester, Lumber Mill | logs → planks |
| Water | Water Pump, Tank (small/medium/large) | Water good; reserves for drought |
| Food | Gatherer Flag, Farmhouse, Grill, Gristmill, Bakery, Beehive | food chains |
| Housing | Lodge (Folktails), Rowhouse and Breeding Pod (Iron Teeth) | beds; Folktails population growth |
| Storage | Small/Large Warehouse, Pile | capacity for reserves |
| Landscaping | Dam, Levee, Floodgate, Fill/Throttling Valve, Dynamite | reservoirs, badtide diversion |
| Power | Water Wheel, Windmill, Large Power Wheel, Steam Engine, Gravity Battery, Clutch | mechanical power for industry |
| Science | Inventor / Numbercruncher | science points |
| Wellbeing | Campfire, decorations, attractions, monuments | wellbeing |
| Industry | Gear Workshop, Smelter, Wood Workshop, Bot factories | advanced goods, bots |

Placement uses grid coords x,y and height z. `place` runs the same validation as the build tool. `orientation` is Cw0, Cw90, Cw180 or Cw270, and the entrance must reach a path.
