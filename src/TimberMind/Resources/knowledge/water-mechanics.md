# Water mechanics and irrigation
> How water flows, irrigation range, reservoirs, floodgates and pumps.

- Water is simulated per column and flows downhill. Sources have a strength. Badwater is contaminated water.
- **Irrigation:** moist soil spreads from water. The range drops by about 6 for each block of elevation above the water. Fields far from water or uphill stay dry.
- **Reservoirs:** dams, levees and floodgates hold water upstream for droughts. Wider and deeper bodies evaporate less (3-wide channels are a common rule).
- **Floodgate:** height 0..max in 0.05 steps (`floodgate.set {ids, height}`). Synchronisation with adjacent gates is on by default. A raised gate holds water back; lower it to release. Build cost is about 10 logs and 5 planks (check `specs.templates`).
- **Fill valve / throttling valve:** regulate a downstream level or an outflow limit (1.1 replaced the old sluice).
- **Pumps (water movers):** flow rate, and clean or contaminated toggles (`pump.set`). Use clean-only during badtide. During a badtide, regular fresh water sources also emit badwater (not only dedicated badwater sources), so a river that was clean in temperate will contaminate pumps and farms unless it is dammed or gated upstream.
- **Water pumps** (the building that produces the Water good) need water deep enough under the intake. In a drought they stop when the water dries up, so tanks are needed.
- Small 3×3 ponds fed by fluid dumps can irrigate farms during droughts (advanced).
- Query: `water.sources` (every source, including fresh ones that turn bad in a badtide), `water.trace` (downstream path from a source), `water.region` (height/depth/contamination/flow in a bbox), `map.region` (heights and blocking objects), `water.structures` (floodgates, pumps, regulators).
