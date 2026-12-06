# Water mechanics and irrigation
> How water flows, irrigation range, reservoirs, floodgates and pumps.

- Water is simulated per column and flows downhill. Sources have a strength. Badwater is contaminated water.
- **Irrigation:** moist soil spreads from water. Measured reach is about 10 tiles at bank level, about 5 tiles one block up, about 4 tiles two blocks up, and 0–1 tiles three or more up.
  - Rule: keep fields within about 8 tiles of water and at most 1 block above it.
  - Water at ≥ 53% contamination does not irrigate.
- **Volume:** 1 tile × 1 m of map water ≈ 5 water goods. Evaporation is about 0.046 m/day. `reservoirs` estimates the clean water around each pump intake.
- **Holding heights:** a dam holds 0.65 m, a levee 1 m (stackable), a floodgate 1, 2 or 3 m (single, double, triple).
- **Tanks:** Small 30, Medium 300, Large 1200. The Discharge (called the Fluid Dump before 1.1) puts stored water back on the map at about 3 goods per hour.
- **Reservoirs:** dams, levees and floodgates hold water upstream for droughts. Deeper bodies lose a smaller share to evaporation. Put a gate between the reservoir and the river so a drought does not drain it downstream, and pump from the deepest point.
- **Floodgate:** height 0..max in 0.05 steps (`floodgate.set {ids, height}`). Synchronisation with adjacent gates is on by default. A raised gate holds water back; lower it to release. Build cost is about 10 logs and 5 planks (check `specs.templates`).
- **Fill valve / throttling valve:** regulate a downstream level or an outflow limit (1.1 replaced the old sluice).
- **Pumps (water movers):** flow rate, and clean or contaminated toggles (`pump.set`). Use clean-only during badtide. During a badtide, regular fresh water sources also emit badwater (not only dedicated badwater sources), so a river that was clean in temperate will contaminate pumps and farms unless it is dammed or gated upstream.
- **Water pumps** (the building that produces the Water good) and any other building with a water intake need the intake tile underwater. The intake tile comes from the building's own WaterInputSpec (pipe intakes also drop down from the spec), not from the template name. Dry-run `place` reports `noWaterAtIntake` and `intakeDepth` from the water map; a real place is refused unless the intake is underwater or you pass `force:true`. Confirm with `water.region`. In a drought they stop when the water dries up, so tanks are needed. Fill every tank before a drought; size tank capacity to at least 1.3 × beavers × the longest hazard length (`hazard.readiness`). Never pause a working pump within 2 days of a hazard.
- Small 3×3 ponds fed by fluid dumps can irrigate farms during droughts (advanced).
- Query: `water.sources` (every source, including fresh ones that turn bad in a badtide), `water.trace` (downstream path from a source), `water.region` (height/depth/contamination/flow in a bbox; `{summary:true}` or `step` for a whole-map scan in one call), `map.region` (heights and blocking objects), `water.structures` (floodgates, pumps, regulators), `hazard.readiness` (reserves vs hazard days, tank capacity, paused working pumps).
