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

## Logistics
- Beavers carry 14 kg and bots 20 kg per trip. Heavy goods move slowly, so put producers near storage and consumers.
- Storage: single-good warehouses, piles and tanks (`stockpile.setGood`, `stockpile.setMode`). `obtain` pulls goods in and `supply` pushes them out.
- Haul priority (`building.setHaulPriority`) and work priority (`building.setWorkPriority`) direct labour during crises.

## Reading the numbers
- `stocks.global`: available (usable), all (including in processing), capacity, fillRate.
- `district.goodsBalance`: production and consumption recorded by the district for the current sampling window. Compare signs over time rather than absolute values.
- `survival.forecast`: days-left for food and water against the hazard.
