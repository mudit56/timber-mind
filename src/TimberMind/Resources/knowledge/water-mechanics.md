# Water mechanics and irrigation
> How water flows, irrigation range, reservoirs, floodgates and pumps.

- Water is simulated per column and flows downhill. Sources have a strength. Badwater is contaminated water.
- **Irrigation:** moist soil spreads from water. The range drops by about 6 for each block of elevation above the water. Fields far from water or uphill stay dry.
- **Reservoirs:** dams, levees and floodgates hold water upstream for droughts. Wider and deeper bodies evaporate less (3-wide channels are a common rule).
- **Floodgate:** height 0..max in 0.05 steps (`floodgate.set {ids, height}`). Synchronisation with adjacent gates is on by default. A raised gate holds water back; lower it to release. Build cost is about 10 logs and 5 planks (check `specs.templates`).
- **Fill valve / throttling valve:** regulate a downstream level or an outflow limit (1.1 replaced the old sluice).
- **Pumps (water movers):** flow rate, and clean or contaminated toggles (`pump.set`). Use clean-only during badtide.
- **Water pumps** (the building that produces the Water good) need water deep enough under the intake. In a drought they stop when the water dries up, so tanks are needed.
- Small 3×3 ponds fed by fluid dumps can irrigate farms during droughts (advanced).
- Query: `water.structures`; and `map.region` when implemented.
