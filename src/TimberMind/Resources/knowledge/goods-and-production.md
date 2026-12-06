# Goods and production
> Core goods chains, carrying, storage, and how to read balance data.

Query `specs.goods` and `specs.recipes` for exact, faction-correct data (recipes include hours, ingredients, products and fuel). This page is the mental model.

## Chains (typical)
- **Logs:** lumberjack flag plus trees inside a tree-cutting area (`treeCutting.mark`). Foresters replant (`forester.setReplantDead`).
- **Planks:** lumber mill (logs → planks). **Gears:** gear workshop (planks → gears). Treated planks, metal blocks and so on come later.
- **Water:** water pump on water deep enough, stored in tanks. Water weighs 2 kg.
- **Food (Folktails):** berries (gatherer) → carrots (farmhouse, irrigated soil) → potatoes and grilled potatoes, wheat → flour → bread, and more. Iron Teeth have their own crops and hydroponics.
- **Science:** inventor or Numbercruncher. Spend it with `unlock.building`.
- **Biofuel and extract:** bots and advanced industry.

## Crops (grow days / dies-dry days / yield)
**Folktails:**
- Carrot 4 / 2 / 3
- Potato 6 / 1 / 1 (Grill → 4)
- Wheat 10 / 0.5 / 3 (flour → bread)
- Sunflower 5 / 3.5 / 2
- Cattail 8 / 1 / 3 (aquatic: water exactly 1 deep)
- Spadderdock 12 / 0.3 / 3 (aquatic)
- Blueberry bush 12, then 3 berries every 12 days

**Iron Teeth:**
- Kohlrabi 3 / 2 / 2
- Corn 10 / 2 / 2
- Cassava 5 / 3 / 1
- Soybean 8 / 0.25 / 2
- Eggplant 12 / 1 / 3
- Canola 9 / 0.5 / 3

**Notes:**
- A Beehive cuts growth time by 30%.
- Rough farmland: about 4–5 carrot tiles per beaver.
- No spoilage mechanic was found; stored food appears to keep.
- `specs.plantables` and `nature.list` give the live data.

## Logistics
- Beavers carry 14 kg and bots 20 kg per trip. Heavy goods move slowly, so put producers near storage and consumers.
- Storage: single-good warehouses, piles and tanks (`stockpile.setGood`, `stockpile.setMode`). `obtain` pulls goods in and `supply` pushes them out.
- Haul priority (`building.setHaulPriority`) and work priority (`building.setWorkPriority`) direct labour during crises.

## Reading the numbers
- `stocks.global`: available (usable), all (including in processing), capacity, fillRate.
- `district.goodsBalance`: production and consumption recorded by the district for the current sampling window. Compare signs over time rather than absolute values.
- `survival.forecast`: days-left for food and water: the need-based estimate, the measured trend (`netPerDayMeasured`, sampled hourly by the watchdog) and the more pessimistic of the two.
- `district.goodHistory`: hourly stock samples per series.
