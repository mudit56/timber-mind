using Mudit.TimberMind.Core;

int fails = 0, passes = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (ok) passes++; else fails++; }
bool Near(float a, float b, float eps = 0.01f) => Math.Abs(a - b) <= eps;

// ---------------- HazardModel ----------------
// First-hazard lengths match the wiki's table: Normal drought 2–3, Hard drought 3–6, Easy drought 1, Normal badtide (ramp n=1) 1.
var nd1 = HazardModel.Range(HazardModel.Normal.Drought, 1);
Check($"Normal first drought is 2–3 days (got {nd1[0]}–{nd1[1]})", nd1[0] == 2 && nd1[1] == 3);
var hd1 = HazardModel.Range(HazardModel.Hard.Drought, 1);
Check($"Hard first drought is 3–6 days (got {hd1[0]}–{hd1[1]})", hd1[0] == 3 && hd1[1] == 6);
var ed1 = HazardModel.Range(HazardModel.Easy.Drought, 1);
Check($"Easy first drought is about 1 day (got {ed1[0]}–{ed1[1]})", ed1[0] == 1 && ed1[1] == 1);
var nb1 = HazardModel.Range(HazardModel.Normal.Badtide, 1);
Check($"Normal badtide at ramp 1 is 1 day (got {nb1[0]}–{nb1[1]})", nb1[0] == 1 && nb1[1] == 1);
Check("ramp multiplier starts at the handicap", Near(HazardModel.RampMultiplier(HazardModel.Hard.Drought, 1), 0.2f));
Check("ramp reaches 1 at rampCycles+1", Near(HazardModel.RampMultiplier(HazardModel.Hard.Drought, 14), 1f) && Near(HazardModel.RampMultiplier(HazardModel.Hard.Drought, 40), 1f));
Check("ramp never below the handicap for cycle 0", Near(HazardModel.RampMultiplier(HazardModel.Normal.Drought, 0), 0.38f));
var hFull = HazardModel.Range(HazardModel.Hard.Drought, 14);
Check($"Hard drought at full length is 15–30 (got {hFull[0]}–{hFull[1]})", hFull[0] == 15 && hFull[1] == 30);
var lengths = Enumerable.Range(1, 15).Select(c => HazardModel.Range(HazardModel.Hard.Drought, c)[1]).ToList();
Check("Hard worst-case drought never shrinks cycle over cycle", lengths.Zip(lengths.Skip(1), (a, b) => b >= a).All(x => x));
var o = HazardModel.Project(HazardModel.Hard, 3, 7);
Check($"Hard outlook after cycle 3 plans for more than the current 7 days (planningDays {o.planningDays})", o.planningDays > 7 && o.planningDays == o.worstCaseNextDays);
Check("Hard: badtide possible from cycle 4", o.badtidePossibleNextCycle && o.nextBadtideDays[1] > 0);
Check("Hard full length is 30 days", o.fullLengthMaxDays == 30);
Check("cycles until full length counts down", o.cyclesUntilFullLength > 0 && HazardModel.Project(HazardModel.Hard, 20, 0).cyclesUntilFullLength == 0);
Check("ramp table has 6 rows of 5 numbers", o.rampTable.Count == 6 && o.rampTable.All(r => r.Length == 5));
var on = HazardModel.Project(HazardModel.Normal, 1, 3);
Check("Normal: no badtide in cycle 2", !on.badtidePossibleNextCycle && on.nextBadtideDays[1] == 0);
Check("known current hazard longer than projection wins", HazardModel.Project(HazardModel.Normal, 1, 12).planningDays == 12);
Check("game's own badtide flag overrides the preset", HazardModel.Project(HazardModel.Normal, 1, 0, badtideCanOccurNext: true).badtidePossibleNextCycle);
Check("infer Hard from a 6-day temperate", HazardModel.InferFromTemperate(6).Name == "Hard");
Check("infer Normal from 14", HazardModel.InferFromTemperate(14).Name == "Normal");
Check("ambiguous 16 resolves to Normal (longer hazards)", HazardModel.InferFromTemperate(16).Name == "Normal");
Check("infer Easy from 19", HazardModel.InferFromTemperate(19).Name == "Easy");
Check("inferred preset is labelled", HazardModel.InferFromTemperate(6).Source == "inferred");
Check("presets by name", HazardModel.ByName("HARD") == HazardModel.Hard && HazardModel.ByName("x") == null);
Check("clone does not alias the preset", HazardModel.Hard.Clone("t").Drought != HazardModel.Hard.Drought);

// ---------------- SpecProbe (reads the game's settings by member name) ----------------
var svc = new FakeHazardService();
var dSet = SpecProbe.FindHazardSettings(svc, "Drought", 3, _ => true);
Check("probe finds drought range through a nested spec", dSet != null && dSet.Min == 15 && dSet.Max == 30);
Check("probe reads handicap multiplier and cycles", dSet != null && Near(dSet.StartMultiplier, 0.2f) && dSet.RampCycles == 13);
var bSet = SpecProbe.FindHazardSettings(svc, "Badtide", 3, _ => true);
Check("probe finds badtide via auto-property backing fields", bSet != null && bSet.Min == 15 && bSet.Max == 30 && Near(bSet.StartMultiplier, 0.4f) && bSet.RampCycles == 10);
var preset = SpecProbe.FindPreset(svc, 3, _ => true);
Check("probe builds a full preset with temperate range and first badtide cycle", preset != null && preset.TemperateMin == 5 && preset.TemperateMax == 8 && preset.BadtideFirstCycle == 4 && preset.Source == "game");
Check("probe returns null when settings are missing", SpecProbe.FindHazardSettings(new object(), "Drought") == null);
Check("probe survives reference cycles", SpecProbe.FindHazardSettings(new Cyclic(), "Drought", 5, _ => true) == null);
Check("probe rejects an invalid range", SpecProbe.FindHazardSettings(new BadRange(), "Drought", 3, _ => true) == null);
Check("ReadNumber by alternative names", SpecProbe.ReadNumber(new PopLike(), "NumberOfBeavers") == 12f);
Check("Norm strips backing-field decoration", SpecProbe.Norm("<DroughtDuration>k__BackingField") == "droughtduration");

// ---------------- Readiness ----------------
ReadinessInput Base() => new ReadinessInput { beavers = 20, waterStock = 300, waterCapacity = 330, foodStock = 400, foodCapacity = 600, daysToHazard = 5, hazardDays = 3, hazardType = "Drought", worstCaseNextDays = 4 };
var r0 = Readiness.Evaluate(Base());
Check($"water need = 20 × 2.12 × 3 × 1.3 = 166 (got {r0.waterNeed})", r0.waterNeed == 166);
Check($"food need = 20 × 2.67 × 3 × 1.3 = 209 (got {r0.foodNeed})", r0.foodNeed == 209);
Check("well-stocked colony is ready and may grow", r0.ready && r0.growth == "grow" && r0.alerts.Count == 0);
Check("outside the 3-day window there are no reserve alerts", !Readiness.Evaluate(new ReadinessInput { beavers = 20, waterStock = 100, waterCapacity = 400, foodStock = 400, foodCapacity = 600, daysToHazard = 8, hazardDays = 3, worstCaseNextDays = 3 }).alerts.Any(a => a.code == "waterReserveShort"));
var shortIn = Base(); shortIn.waterStock = 100; shortIn.daysToHazard = 2;
var r1 = Readiness.Evaluate(shortIn);
Check("short water within 3 days raises waterReserveShort (high) and blocks readiness", r1.alerts.Any(a => a.code == "waterReserveShort" && a.severity == "high") && !r1.ready);
Check("short reserve inside the window freezes growth", r1.growth == "freeze");
var res = Base(); res.waterStock = 100; res.reservoirWater = 200; res.daysToHazard = 2;
Check("reservoir water counts toward the reserve", !Readiness.Evaluate(res).waterShort);
var cap = Base(); cap.worstCaseNextDays = 20;
var r2 = Readiness.Evaluate(cap);
Check($"tank capacity is sized for next cycle's worst case (need {r2.tankCapacityNeed})", r2.tankCapacityShort && r2.tankCapacityNeed == (float)Math.Ceiling(20 * 2.12f * 20 * 1.3f));
Check("capacity shortfall holds growth but is not 'unready'", r2.growth == "hold" && r2.ready);
var regrow = Base(); regrow.regrowthDays = 4; regrow.daysToHazard = 1;
var r3 = Readiness.Evaluate(regrow);
Check($"regrowth days add to the food need (need {r3.foodNeed})", r3.foodNeed == (float)Math.Ceiling(20 * 2.67f * 7 * 1.3f));
var emerg = Base(); emerg.waterStock = 30;
var r4 = Readiness.Evaluate(emerg);
Check("under 2 days of water is a critical emergency anywhere in the cycle", r4.alerts.Any(a => a.code == "waterEmergency" && a.severity == "critical") && r4.growth == "freeze" && !r4.ready);
var trend = Base(); trend.waterStock = 60; trend.waterNetPerDay = 10; trend.daysToHazard = 6; trend.waterCapacity = 400;
var r5 = Readiness.Evaluate(trend);
Check($"trend early warning: 60 + 10×6 = 120 < 166 (at start {r5.waterAtHazardStart})", r5.alerts.Any(a => a.code == "waterTrendShort") && Near(r5.waterAtHazardStart, 120));
trend.waterNetPerDay = 30;
Check("a strong trend clears the early warning", !Readiness.Evaluate(trend).alerts.Any(a => a.code == "waterTrendShort"));
Check("projection is capped by capacity", Readiness.Project(100, 50, 10, 300) == 300 && Readiness.Project(100, -50, 10, 300) == 0);
var tanks = Base(); tanks.daysToHazard = 1; tanks.waterStock = 200; tanks.waterCapacity = 400;
Check("tanks not full inside the window", Readiness.Evaluate(tanks).alerts.Any(a => a.code == "tanksNotFull"));
var paused = Base(); paused.daysToHazard = 1; paused.pausedWorkingPumps = 2;
Check("paused working pump inside the window is high", Readiness.Evaluate(paused).alerts.Any(a => a.code == "pausedWorkingPump" && a.severity == "high"));
var bt = Base(); bt.hazardType = "Badtide"; bt.contaminatedPumps = 1; bt.daysToHazard = 1;
var r6 = Readiness.Evaluate(bt);
Check("badtide: pump on badwater alert and checklist item", r6.alerts.Any(a => a.code == "pumpsOnBadwater") && r6.checklist.Any(c => c.item == "pumpsOnCleanWater" && !c.ok));
var during = Base(); during.isHazardous = true; during.hazardDays = 0.5f; during.daysToHazard = 0;
Check("during a hazard the need covers only the remaining days", Readiness.Evaluate(during).waterNeed == (float)Math.Ceiling(20 * 2.12f * 0.5f * 1.3f));
Check("no beavers: no emergencies", Readiness.Evaluate(new ReadinessInput { beavers = 0, daysToHazard = 5, hazardDays = 2 }).alerts.Count(a => a.severity == "critical") == 0);
Check("margin below 1 is clamped to 1", Readiness.Evaluate(new ReadinessInput { beavers = 10, margin = 0.5f, hazardDays = 1, daysToHazard = 5 }).waterNeed == (float)Math.Ceiling(10 * 2.12f));
Check("crop table lookup by template name", SurvivalConstants.Crop("Carrot.Folktails")?[0] == 4f && SurvivalConstants.Crop("Wheat")?[1] == 0.5f && SurvivalConstants.Crop("Rock") == null);

// ---------------- Trends ----------------
var s = new StockSeries();
for (int i = 0; i <= 24; i++) s.Add(i / 12.0, 500 - 40f * (i / 12f));
Check($"slope of a falling stock is -40/day (got {s.NetPerDay()})", s.NetPerDay() is float n1 && Near(n1, -40f, 0.1f));
var flat = new StockSeries(); flat.Add(0, 1); flat.Add(0.1, 1);
Check("too few samples: no trend", flat.NetPerDay() == null);
var shortSpan = new StockSeries(); for (int i = 0; i < 5; i++) shortSpan.Add(i * 0.01, i);
Check("too short a time span: no trend", shortSpan.NetPerDay() == null);
var reload = new StockSeries(); for (int i = 0; i < 10; i++) reload.Add(5 + i * 0.1, 100); reload.Add(1, 50);
Check("time going backwards (save reload) clears the series", reload.Count == 1);
var same = new StockSeries(); same.Add(1, 10); same.Add(1, 20);
Check("a second sample at the same time replaces the first", same.Count == 1 && same.Samples[0].value == 20);
var capped = new StockSeries(8); for (int i = 0; i < 20; i++) capped.Add(i, i);
Check("series is bounded", capped.Count == 8);
Check("days left from drops: 300 / (20+10) = 10", Trend.DaysLeftFromDrops(300, new float?[] { -20, -10, 5, null }) == 10f);
Check("nothing falling: no estimate", Trend.DaysLeftFromDrops(300, new float?[] { 5, null }) == null);
Check("pessimistic picks the smaller", Trend.Pessimistic(10, 4) == 4 && Trend.Pessimistic(10, null) == 10);
var book = new TrendBook(); for (int i = 0; i < 10; i++) book.Add("water", i * 0.25, 100 + i * 5);
Check("trend book stores and reports per key", book.Net("water") is float bn && Near(bn, 20f, 0.1f) && book.Net("food") == null && book.Keys().Contains("water") && book.Samples("water", 3).Count == 3);

// ---------------- Reservoir ----------------
float[] Pond(int x, int y) => x >= 0 && x < 10 && y >= 0 && y < 10 ? new[] { 2f, 0f } : new[] { 0f, 0f };
var est = Reservoir.Fill(new List<int[]> { new[] { 5, 5 } }, Pond);
Check($"10×10 pond 2 m deep holds 1000 goods (got {est.goodsNow})", est.cells == 100 && Near(est.goodsNow, 1000f));
Check($"usable water leaves the 0.25 m pump floor (got {est.goodsUsable})", Near(est.goodsUsable, 100 * 1.75f * 5f, 0.5f));
var evap = Reservoir.Fill(new List<int[]> { new[] { 5, 5 } }, Pond, evaporationDays: 10);
Check($"10 days of evaporation removes about 0.46 m (got {evap.goodsUsable})", Near(evap.goodsUsable, 100 * (2f - 0.46f - 0.25f) * 5f, 1f));
float[] Mixed(int x, int y) => x >= 0 && x < 10 && y == 0 ? new[] { 1f, x >= 5 ? 0.6f : 0f } : new[] { 0f, 0f };
var mix = Reservoir.Fill(new List<int[]> { new[] { 0, 0 } }, Mixed);
Check("contaminated cells are excluded and counted", mix.cells == 5 && mix.contaminatedCells == 1);
var trunc = Reservoir.Fill(new List<int[]> { new[] { 5, 5 } }, Pond, maxCells: 10);
Check("cell cap truncates", trunc.cells == 10 && trunc.truncated);
var radius = Reservoir.Fill(new List<int[]> { new[] { 0, 0 } }, (x, y) => new[] { 1f, 0f }, maxCells: 100000, maxRadius: 3);
Check("radius cap bounds an endless sea", radius.cells == 49 && radius.truncated);
Check("dry seed: nothing", Reservoir.Fill(new List<int[]> { new[] { 50, 50 } }, Pond).cells == 0);
var claimed = new HashSet<long>();
var first = Reservoir.Fill(new List<int[]> { new[] { 1, 1 } }, Pond, claimed: claimed);
var second = Reservoir.Fill(new List<int[]> { new[] { 8, 8 } }, Pond, claimed: claimed);
Check("two pumps on one pond count the water once", first.cells == 100 && second.cells == 0 && second.shared);
Check("no seeds: nothing", Reservoir.Fill(null, Pond).cells == 0);

// ---------------- Shapes ----------------
var line = Shapes.Line(0, 0, 3, 0);
Check("line along x", line.Count == 4 && line[3][0] == 3);
var ell = Shapes.Line(0, 0, 2, 2);
Check("diagonal becomes an L (x then y)", ell.Count == 5 && ell[2][0] == 2 && ell[2][1] == 0 && ell[4][1] == 2);
Check("reverse line", Shapes.Line(3, 1, 0, 1).Select(p => p[0]).SequenceEqual(new[] { 3, 2, 1, 0 }));
Check("single-cell line", Shapes.Line(4, 4, 4, 4).Count == 1);
Check("filled rect 3×2", Shapes.Rect(0, 0, 2, 1, false).Count == 6);
Check("hollow 4×4 ring has 12 cells", Shapes.Rect(3, 3, 0, 0, true).Count == 12);

// ---------------- Expectations ----------------
var ex = new List<Expectation> { new Expectation { metric = "water.daysLeft", op = ">=", value = 7, byDay = 12 }, new Expectation { metric = "homeless", op = "==", value = 0, byDay = 12 } };
var metrics = new Dictionary<string, float> { ["water.daysLeft"] = 5, ["homeless"] = 0 };
Check("before the deadline: pending, no outcome", Expectations.Evaluate(ex, metrics, 10) == null && ex[0].status == "pending" && ex[1].status == "met");
metrics["water.daysLeft"] = 8;
Check("met later: success", Expectations.Evaluate(ex, metrics, 11) == "success");
var ex2 = new List<Expectation> { new Expectation { metric = "food.daysLeft", op = ">", value = 5, byDay = 3 }, new Expectation { metric = "beavers", op = ">=", value = 30, byDay = 3 } };
Check("deadline passed with one met: partial", Expectations.Evaluate(ex2, new Dictionary<string, float> { ["food.daysLeft"] = 6, ["beavers"] = 20 }, 4) == "partial");
var ex3 = new List<Expectation> { new Expectation { metric = "beavers", op = ">=", value = 30, byDay = 3 } };
Check("deadline passed and unmet: failure", Expectations.Evaluate(ex3, new Dictionary<string, float> { ["beavers"] = 1 }, 3) == "failure");
var ex4 = new List<Expectation> { new Expectation { metric = "beavers", op = ">=", value = 3 } };
Check("met stays met even if it later drops", Expectations.Evaluate(ex4, new Dictionary<string, float> { ["beavers"] = 5 }, 1) == "success" && Expectations.Evaluate(ex4, new Dictionary<string, float> { ["beavers"] = 1 }, 2) == "success");
var ex5 = new List<Expectation> { new Expectation { metric = "nonsense", op = ">=", value = 1 } };
Check("unknown metric keeps the entry open", Expectations.Evaluate(ex5, new Dictionary<string, float>(), 1) == null && ex5[0].status == "unknownMetric");
Check("validate: unknown metric", Expectations.Validate(new Expectation { metric = "x", op = ">=" }) != null);
Check("validate: stock.<Good> is allowed", Expectations.Validate(new Expectation { metric = "stock.Plank", op = ">=" }) == null);
Check("validate: bad op", Expectations.Validate(new Expectation { metric = "beavers", op = "=>" }) != null);
Check("describe lists observed values", Expectations.Describe(ex).Contains("water.daysLeft >= 7 → 8"));
Check("ops", Expectations.Holds("<", 1, 2) && Expectations.Holds("<=", 2, 2) && !Expectations.Holds(">", 2, 2) && Expectations.Holds("==", 0.0001f, 0));

// ---------------- Calibration ----------------
var cal = Calibration.ByTag(new[] {
  ((IEnumerable<string>)new[] { "water" }, "success"), (new[] { "water" }, "failure"), (new[] { "food" }, "failure"), (new[] { "food", "water" }, "partial"), ((IEnumerable<string>)null, "pending") });
var water = cal.First(r => r.tag == "water"); var food = cal.First(r => r.tag == "food");
Check($"water hit rate (1 + 0.5) / 3 = 0.5 (got {water.hitRate})", Near(water.hitRate, 0.5f));
Check($"worst-calibrated tag sorts first ({cal[0].tag})", cal[0].tag == "food" || cal[0].tag == "untagged");
Check("untagged entries are counted", cal.Any(r => r.tag == "untagged" && r.pending == 1));
Check("food hit rate 0.25", Near(food.hitRate, 0.25f));

// ---------------- Lessons ----------------
Check("normalize title", LessonFilter.NormalizeTitle("  Water reserve ≥ 1.5× hazard!! ") == "water reserve 1 5 hazard");
Check("normalized titles match despite punctuation", LessonFilter.NormalizeTitle("Close gates, before badtide.") == LessonFilter.NormalizeTitle("close gates before badtide"));
Check("unscoped lesson applies everywhere", LessonFilter.Applies(null, null, null, "Folktails", "Hard", "Plains"));
Check("faction-scoped lesson skips the other faction", !LessonFilter.Applies("IronTeeth", null, null, "Folktails", "Hard", "Plains"));
Check("difficulty scope is case-insensitive", LessonFilter.Applies(null, "hard", null, "Folktails", "Hard", "Plains"));
Check("unknown current context does not exclude", LessonFilter.Applies("IronTeeth", "Hard", null, null, null, null));
Check("specific lessons rank above generic", LessonFilter.Specificity("Folktails", "Hard", null, "Folktails", "Hard", "x") == 10 && LessonFilter.Specificity(null, null, null, "Folktails", "Hard", "x") == 0);

// ---------------- Hazard review ----------------
var hr = new HazardReview();
hr.Start("Drought", 4, 40.0, 6, 30, 500, 600, 200);
hr.Observe(30, 4, 5, 0, 0); hr.Observe(29, 0.6f, 3, 2, 1);
var sum = hr.End(46.5, 29, 20, 150);
Check("review records a failure when beavers died", sum.outcome == "failure" && sum.observed.Contains("deaths 1") && !hr.active);
Check("review writes a numeric lesson for the lacking resource", sum.lesson != null && sum.lesson.Contains("water") && sum.lesson.Contains("12 days"));
Check("review names what ran short", sum.lacking == "water");
Check("review tags", sum.tags.Contains("hazard-review") && sum.tags.Contains("drought"));
var hr2 = new HazardReview(); hr2.Start("Badtide", 6, 10, 3, 20, 400, 400, 0); hr2.Observe(20, 5, 6, 0, 0);
var ok2 = hr2.End(13, 20, 300, 300);
Check("comfortable hazard is a success with no lesson", ok2.outcome == "success" && ok2.lesson == null);
var hr3 = new HazardReview(); hr3.Start("Drought", 2, 0, 2, 10, 50, 50, 0); hr3.Observe(10, 0.5f, 4, 0, 0);
Check("near miss is partial", hr3.End(2, 10, 0, 40).outcome == "partial");
var idle = new HazardReview(); idle.Observe(1, 0, 0, 5, 3);
Check("observing an inactive review does nothing", idle.deaths == 0);

// ---------------- Watchdog ----------------
var wd = new WatchdogPolicy();
var calm = new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, daysToHazard = 5, speedIndex = 3 };
Check("calm colony: no action", !wd.Decide(calm).Acts);
var thirsty = new WatchdogPolicy.State { waterDaysLeft = 1.5f, foodDaysLeft = 10, daysToHazard = 5, speedIndex = 3 };
var d1 = wd.Decide(thirsty);
Check("water under 2 days pauses the game", d1.setSpeedIndex == 0 && d1.severity == "critical" && d1.reasons.Any(r => r.Contains("water")));
thirsty.speedIndex = 3;
Check("the same reason does not fire twice (debounced)", !wd.Decide(thirsty).Acts);
Check("does not re-arm inside the hysteresis band", !wd.Decide(new WatchdogPolicy.State { waterDaysLeft = 2.1f, foodDaysLeft = 10, daysToHazard = 5, speedIndex = 3 }).Acts && wd.Active.Contains("waterCritical"));
wd.Decide(new WatchdogPolicy.State { waterDaysLeft = 3f, foodDaysLeft = 10, daysToHazard = 5, speedIndex = 3 });
Check("re-arms after recovering 15% above the threshold", wd.Decide(new WatchdogPolicy.State { waterDaysLeft = 1f, foodDaysLeft = 10, daysToHazard = 5, speedIndex = 3 }).setSpeedIndex == 0);
var wd2 = new WatchdogPolicy();
var soon = new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, daysToHazard = 0.8f, readinessReady = false, hazardType = "Drought", speedIndex = 3 };
var d2 = wd2.Decide(soon);
Check("unready colony a day before a hazard slows to 1x (warning)", d2.setSpeedIndex == 1 && d2.severity == "warning");
var wd3 = new WatchdogPolicy();
Check("never speeds the game up", !wd3.Decide(new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, daysToHazard = 0.5f, readinessReady = false, speedIndex = 1 }).Acts);
var wd4 = new WatchdogPolicy();
wd4.Decide(new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, daysToHazard = 0.1f, readinessReady = true, speedIndex = 3 });
var d4 = wd4.Decide(new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, isHazardous = true, daysToHazard = 0, readinessReady = false, hazardType = "Badtide", speedIndex = 3 });
Check("hazard starting while unready is critical", d4.severity == "critical" && d4.setSpeedIndex == 0);
var wd5 = new WatchdogPolicy();
var d5 = wd5.Decide(new WatchdogPolicy.State { waterDaysLeft = 10, foodDaysLeft = 10, daysToHazard = 0.5f, readinessReady = true, hazardType = "Badtide", speedIndex = 3 });
Check("badtide within a day warns even when ready (gates!)", d5.severity == "warning" && d5.reasons.Any(r => r.Contains("gates")));
var wd6 = new WatchdogPolicy(new WatchdogPolicy.Settings { pauseOnCritical = false });
Check("pauseOnCritical=false slows instead of pausing", wd6.Decide(new WatchdogPolicy.State { foodDaysLeft = 1, waterDaysLeft = 9, daysToHazard = 9, speedIndex = 3 }).setSpeedIndex == 1);
var wd7 = new WatchdogPolicy(new WatchdogPolicy.Settings { enabled = false });
Check("disabled watchdog never acts", !wd7.Decide(thirsty).Acts);
var wd8 = new WatchdogPolicy();
Check("a death is critical and re-fires on the next death", wd8.Decide(new WatchdogPolicy.State { waterDaysLeft = 9, foodDaysLeft = 9, daysToHazard = 9, deathsSinceLast = 1, speedIndex = 3 }).severity == "critical"
  && wd8.Decide(new WatchdogPolicy.State { waterDaysLeft = 9, foodDaysLeft = 9, daysToHazard = 9, deathsSinceLast = 0, speedIndex = 3 }).severity == null
  && wd8.Decide(new WatchdogPolicy.State { waterDaysLeft = 9, foodDaysLeft = 9, daysToHazard = 9, deathsSinceLast = 1, speedIndex = 3 }).severity == "critical");
var wd9 = new WatchdogPolicy();
Check("already paused: no speed change but reasons still reported", wd9.Decide(new WatchdogPolicy.State { waterDaysLeft = 1, foodDaysLeft = 9, daysToHazard = 9, speedIndex = 0 }) is var d9 && !d9.Acts && d9.reasons.Count == 1);

// ---------------- Ledger (real LedgerStore, temp folder) ----------------
LedgerTests.Run(Check);

// ---------------- Planning (existing helpers still behave) ----------------
Check("speed mapping intact: 3x button is timescale 7", Planning.TimescaleForIndex(3) == 7 && Planning.SpeedIndex(7) == 3);
Check("hazard kind", Planning.HazardKind("BadtideWeather") == "Badtide");

Console.WriteLine($"{passes} passed, {fails} failed");
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED");
return fails;

// ---------- fakes shaped like the game's objects ----------
class MinMaxSpec { public int Min { get; set; } public int Max { get; set; } }
class GameModeSpecLike {
  public MinMaxSpec DroughtDuration { get; set; } = new MinMaxSpec { Min = 15, Max = 30 };
  public float DroughtDurationHandicapMultiplier { get; set; } = 0.2f;
  public int DroughtDurationHandicapCycles { get; set; } = 13;
  public MinMaxSpec BadtideDuration { get; set; } = new MinMaxSpec { Min = 15, Max = 30 };
  public float BadtideDurationHandicapMultiplier { get; set; } = 0.4f;
  public int BadtideDurationHandicapCycles { get; set; } = 10;
  public MinMaxSpec TemperateWeatherDuration { get; set; } = new MinMaxSpec { Min = 5, Max = 8 };
  public int CyclesBeforeRandomizingBadtide { get; set; } = 3;
  public float ChanceForBadtide { get; set; } = 0.4f;
}
class FakeWeather { readonly GameModeSpecLike _gameModeSpec = new GameModeSpecLike(); public FakeHazardService Back; }
class FakeHazardService { readonly FakeWeather _droughtWeather; public FakeHazardService() { _droughtWeather = new FakeWeather { Back = this }; } }
class Cyclic { public Cyclic Self; public Cyclic() { Self = this; } }
class BadRange { public MinMaxSpec DroughtDuration { get; } = new MinMaxSpec { Min = 9, Max = 2 }; }
class PopLike { public int NumberOfBeavers => 12; }
