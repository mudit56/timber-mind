using System.Collections.Immutable;
using System.Reflection;
using Mudit.TimberMind.Capabilities;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Newtonsoft.Json.Linq;
using Timberborn.BlockSystem;
using Timberborn.Coordinates;
using UnityEngine;

int fails = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fails++; }
List<JObject> V(Type t, string json) => Schema.Validate(JToken.Parse(json), Schema.For(t));
string Codes(List<JObject> e) => string.Join(",", e.Select(x => (string)x["code"]));

// --- schema/validation ---
Check("place valid", V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[{\"x\":1,\"y\":2,\"z\":3,\"orientation\":\"Cw90\"}]}").Count == 0);
Check("unknown field", Codes(V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[],\"foo\":1}")) == "unknown_field");
Check("nested unknown field", Codes(V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[{\"x\":1,\"y\":2,\"z\":3,\"rot\":1}]}")) == "unknown_field");
Check("missing field", Codes(V(typeof(PlaceA.In), "{\"placements\":[]}")) == "missing_field");
Check("bad enum", Codes(V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[{\"x\":1,\"y\":2,\"z\":3,\"orientation\":\"North\"}]}")) == "bad_enum");
Check("type mismatch", Codes(V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[{\"x\":\"1\",\"y\":2,\"z\":3}]}")) == "type_mismatch");
Check("int not float", Codes(V(typeof(PlaceA.In), "{\"template\":\"Path\",\"placements\":[{\"x\":1.5,\"y\":2,\"z\":3}]}")) == "type_mismatch");
Check("out of range", Codes(V(typeof(SpeedA.In), "{\"speed\":7}")) == "out_of_range");
Check("bad id", Codes(V(typeof(SetPausedA.In), "{\"id\":\"nope\",\"paused\":true}")) == "bad_id");
Check("priority enum", Codes(V(typeof(BuildPriorityA.In), "{\"ids\":[\"00000000-0000-0000-0000-000000000001\"],\"priority\":\"high\"}")) == "bad_enum");
Check("oneOf", Codes(V(typeof(StockpileModeA.In), "{\"id\":\"00000000-0000-0000-0000-000000000001\",\"mode\":\"hoard\"}")) == "bad_enum");
Check("free JArray ok", V(typeof(LedgerAddA.In), "{\"kind\":\"decision\",\"title\":\"t\",\"actions\":[{\"a\":1}],\"snapshot\":{\"x\":[1]}}").Count == 0);
Check("query coercion", Schema.FromQuery(new Dictionary<string, string> { ["limit"] = "5", ["finished"] = "true", ["bbox"] = "1,2,3,4" }, Schema.For(typeof(BuildingsListQ.In))).ToString(Newtonsoft.Json.Formatting.None) == "{\"limit\":5,\"finished\":true,\"bbox\":[1,2,3,4]}");
var deser = JObject.Parse("{\"ids\":[\"00000000-0000-0000-0000-000000000001\"],\"priority\":\"VeryHigh\"}").ToObject<BuildPriorityA.In>(Json.Serializer);
Check("deserialize enum", deser.Priority == Timberborn.PrioritySystem.Priority.VeryHigh && deser.Ids.Count == 1);

// --- registry (reflection, no game) ---
var reg = new CapabilityRegistry();
var impl = reg.All.Count(c => c.Implemented); var stub = reg.All.Count(c => !c.Implemented);
Console.WriteLine($"registry: {reg.All.Count} total, {impl} implemented, {stub} stubs; queries {reg.All.Count(c => c.Kind == CapabilityKind.Query)}, actions {reg.All.Count(c => c.Kind == CapabilityKind.Action)}");
foreach (var c in reg.All.OrderBy(c => c.Kind).ThenBy(c => c.Name)) { var d = reg.Describe(c); if (d["example"] == null) Check("example " + c.Name, false); }
Check("idleStaffed implemented", reg.All.Any(c => c.Name == "buildings.idleStaffed" && c.Implemented));
Check("nature.list implemented", reg.All.Any(c => c.Name == "nature.list" && c.Implemented));
Check("layout.slots implemented", reg.All.Any(c => c.Name == "layout.slots" && c.Implemented));
Check("hazard.readiness implemented", reg.All.Any(c => c.Name == "hazard.readiness" && c.Implemented));
Check("place schema has force", (reg.Describe(reg.All.First(c => c.Name == "place"))["input"]?["properties"] as JObject)?.Property("force") != null);
Check("water.region schema has summary and step", (reg.Describe(reg.All.First(c => c.Name == "water.region"))["input"]?["properties"] as JObject) is JObject wr && wr.Property("summary") != null && wr.Property("step") != null);
Check("every example validates", reg.All.Where(c => c.Implemented).All(c => { var d = reg.Describe(c); var errs = Schema.Validate(d["example"], (JObject)d["input"]); if (errs.Count > 0) Console.WriteLine("   example invalid: " + c.Name + " " + errs[0]); return errs.Count == 0; }));
File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "capabilities.txt"), string.Join("\n", reg.All.OrderBy(c => c.Kind).ThenBy(c => c.Name).Select(c => $"{c.Kind}\t{c.Name}\t{(c.Implemented ? "implemented" : "stub")}{(c.Dev ? "\tdev" : "")}")));

if (Environment.GetEnvironmentVariable("TM_WRITE_DOCS") is string docPath) {
  var sb = new System.Text.StringBuilder("# Capabilities\n\n> Generated from the live registry by `TM_WRITE_DOCS=docs/capabilities.md dotnet run --project tests/TimberMind.Tests`. In game, `GET /bridge/capabilities` is the source of truth (full JSON schemas + examples).\n\n");
  sb.Append($"**{reg.All.Count} capabilities: {impl} implemented, {stub} specified but not yet implemented (return 501).**\n\n");
  foreach (var kind in new[] { CapabilityKind.Query, CapabilityKind.Action }) {
    sb.Append($"## {(kind == CapabilityKind.Query ? "Queries" : "Actions")}\n\n| name | status | tags | description | input fields |\n|---|---|---|---|---|\n");
    foreach (var c in reg.All.Where(c => c.Kind == kind).OrderBy(c => !c.Implemented).ThenBy(c => c.Name)) {
      var d = reg.Describe(c); var props = d["input"]?["properties"] as JObject; var req = (d["input"]?["required"] as JArray)?.Select(x => (string)x).ToHashSet() ?? new HashSet<string>();
      var fields = props == null ? "" : string.Join(", ", props.Properties().Select(p => (req.Contains(p.Name) ? "**" + p.Name + "**" : p.Name)));
      sb.Append($"| `{c.Name}` | {(c.Implemented ? (c.Dev ? "✅ dev-only" : "✅") : "⏳ stub")}{(c.SupportsDryRun ? " · dry-run" : "")} | {string.Join(" ", c.Tags)} | {c.Description.Replace("|", "\\|")} | {fields} |\n");
    }
    sb.Append("\n");
  }
  File.WriteAllText(docPath, sb.ToString());
}

// --- ledger compaction ---
var root = Path.Combine(Path.GetTempPath(), "tm-ledger-test-" + Guid.NewGuid().ToString("N")); LedgerStore.RootOverride = root;
TimberMindConfig.Current = new TimberMindConfig { maxEntriesPerSettlement = 50, maxLessons = 20 };
LedgerStore.Add("Test Colony", new LedgerEntry { kind = "gameover", title = "died of thirst", cycle = 1 });
for (int i = 0; i < 120; i++) LedgerStore.Add("Test Colony", new LedgerEntry { kind = i % 10 == 0 ? "decision" : "routine", title = "e" + i, cycle = i / 10, outcome = i % 20 == 0 ? "failure" : null, tags = new List<string> { "t" + (i % 3) } });
var list = JObject.FromObject(LedgerStore.List("Test Colony", null, null, 0, null, null, null, 500, false));
var entries = (JArray)list["entries"];
Check($"ledger capped ({entries.Count} <= 50)", entries.Count <= 50);
Check("gameover kept", entries.Any(e => (string)e["kind"] == "gameover"));
Check("aggregate exists", entries.Any(e => (string)e["kind"] == "aggregate"));
var aggCount = entries.Where(e => (string)e["kind"] == "aggregate").Sum(e => (int)e["aggregate"]["count"]);
Check($"no entries lost (kept {entries.Count(e => (string)e["kind"] != "aggregate")} + aggregated {aggCount} = 121)", entries.Count(e => (string)e["kind"] != "aggregate") + aggCount == 121);
Check("high-importance decisions kept over routine", entries.Count(e => (string)e["kind"] == "decision") >= entries.Count(e => (string)e["kind"] == "routine") || entries.Count(e => (string)e["kind"] == "decision") == 12);
for (int i = 0; i < 40; i++) LedgerStore.AddLesson(new Lesson { title = "lesson " + i, lesson = "x", importance = 50 + i });
LedgerStore.AddLesson(new Lesson { title = "lesson 39", lesson = "again" });
var ls = JObject.FromObject(LedgerStore.Lessons(null, 0, 500));
Check($"lessons capped ({ls["total"]} <= 20)", (int)ls["total"] <= 20);
Check("lesson dedupe", ((JArray)ls["lessons"]).Any(l => (string)l["title"] == "lesson 39" && (int)l["timesConfirmed"] == 2));
var hum = LedgerStore.AddLesson(new Lesson { title = "Speed 3 is the default; pause only to place or for emergencies", lesson = "human feedback test", source = "human", importance = 50 });
Check("human lesson pinned and boosted", hum.pinned && hum.importance >= 95);
var upd = LedgerStore.Update("Test Colony", (string)entries.Last()["id"], e => { e.outcome = "failure"; e.observedImpact = "bad"; });
Check("update failure bumps importance", upd.importance >= 70);
Directory.Delete(root, true);

// --- planning helpers (water/weather/speed/ledger) ---
Check("hazard kind normalizes DroughtWeather", Planning.HazardKind("DroughtWeather") == "Drought");
Check("hazard kind normalizes BadtideWeather", Planning.HazardKind("BadtideWeather") == "Badtide");
Check("speed index 0 is pause", Planning.SpeedIndex(0) == 0 && Planning.TimescaleForIndex(0) == 0 && Planning.UiLabel(0) == "pause");
Check("speed index 1 is UI 1x at timescale 1", Planning.SpeedIndex(1) == 1 && Planning.TimescaleForIndex(1) == 1 && Planning.UiLabel(1) == "1x");
Check("speed index 2 is UI 2x at timescale 3", Planning.SpeedIndex(3) == 2 && Planning.TimescaleForIndex(2) == 3 && Planning.UiLabel(2) == "2x");
Check("speed index 3 is UI 3x at timescale 7", Planning.SpeedIndex(7) == 3 && Planning.TimescaleForIndex(3) == 7 && Planning.UiLabel(3) == "3x");
Check("button 3x is index 3", Planning.TryParseButton("3x", out var b3, out _) && b3 == 3);
Check("button 2x is index 2 (not timescale 2)", Planning.TryParseButton("2X", out var b2, out _) && b2 == 2);
Check("button 7x aliases the 3x button", Planning.TryParseButton("7x", out var b7, out _) && b7 == 3);
Check("timescale 7 is the 3x button", Planning.TryParseTimescale(7, out var t7, out _) && t7 == 3);
Check("timescale 3 is the 2x button", Planning.TryParseTimescale(3, out var t3, out _) && t3 == 2);
Check("timescale 2 is invalid", !Planning.TryParseTimescale(2, out _, out _));
Check("resolve {speed:3}", Planning.TryResolveSpeed(3, null, null, out var r1, out _) && r1 == 3);
Check("resolve {button:3x}", Planning.TryResolveSpeed(null, "3x", null, out var r2, out _) && r2 == 3);
Check("resolve {timescale:7}", Planning.TryResolveSpeed(null, null, 7, out var r3, out _) && r3 == 3);
Check("resolve agreeing fields", Planning.TryResolveSpeed(3, "3x", 7, out var r4, out _) && r4 == 3);
Check("resolve conflict speed 3 vs timescale 3", !Planning.TryResolveSpeed(3, null, 3, out _, out var cErr) && cErr.Contains("conflict"));
Check("resolve missing", !Planning.TryResolveSpeed(null, null, null, out _, out _));
var after = JObject.FromObject(Planning.SpeedState(3));
Check("SpeedState after set is computed (index 3, uiLabel 3x, timescale 7)", (int)after["index"] == 3 && (string)after["uiLabel"] == "3x" && (int)after["timescale"] == 7);
Check("days until hazard start", Planning.DaysUntil(17, 12.5f) == 4.5f);
Check("days until hazard end is not cycleLength-as-duration", Planning.DaysUntil(21 + 1, 1f) == 21f && Planning.DaysUntil(21 + 1, 17f) == 5f);
Check("bbox required shape", !Planning.TryBbox(null, 100, 100, 1000, out _, out _, out _, out _, out _));
Check("bbox clamp and size", Planning.TryBbox(new[] { -2, 0, 9, 9 }, 8, 8, 1000, out var bx0, out var by0, out var bx1, out var by1, out _) && bx0 == 0 && bx1 == 7 && by1 == 7);
Check("bbox max cells", !Planning.TryBbox(new[] { 0, 0, 200, 200 }, 256, 256, 16384, out _, out _, out _, out _, out _));
Check("rle packs repeats", string.Join(",", Planning.Rle(new[] { 3, 3, 3, 4, 4 })) == "3,3,4,2");
var path = Planning.FollowFlow(0, 0, (x, y) => {
  if (x == 0 && y == 0) return new[] { 1f, 0f, 1f };
  if (x == 1 && y == 0) return new[] { 1f, 0f, 0.8f };
  if (x == 2 && y == 0) return new[] { 0f, 1f, 0.5f };
  if (x == 2 && y == 1) return new[] { 0f, 0f, 0.2f };
  return new[] { 0f, 0f, 0f };
}, 16);
Check("flow trace follows the river", path.Count == 4 && path[0][0] == 0 && path[3][0] == 2 && path[3][1] == 1);
var loop = Planning.FollowFlow(0, 0, (x, y) => x == 0 && y == 0 ? new[] { 1f, 0f, 1f } : new[] { -1f, 0f, 1f }, 16);
Check("flow trace stops on a loop", loop.Count == 2);

var idRoot = Path.Combine(Path.GetTempPath(), "tm-ledger-id-" + Guid.NewGuid().ToString("N"));
LedgerStore.RootOverride = idRoot;
TimberMindConfig.Current = new TimberMindConfig { maxEntriesPerSettlement = 50, maxLessons = 20 };
var first = LedgerStore.Add("Idem", new LedgerEntry { kind = "decision", title = "once", clientId = "c-1", importance = 40 }, out var reused1);
var second = LedgerStore.Add("Idem", new LedgerEntry { kind = "decision", title = "twice", clientId = "c-1", importance = 40 }, out var reused2);
Check("ledger add first clientId is new", !reused1 && first.id != null);
Check("ledger add same clientId is reused", reused2 && second.id == first.id && second.title == "once");
var third = LedgerStore.Add("Idem", new LedgerEntry { kind = "decision", title = "other", clientId = "c-2", importance = 40 }, out var reused3);
Check("ledger add different clientId is new", !reused3 && third.id != first.id);
Directory.Delete(idRoot, true);

Check("speed 7 is still out of range on speed.set (UI index is 0..3)", Codes(V(typeof(SpeedA.In), "{\"speed\":7}")) == "out_of_range");
Check("speed.set accepts button 3x", V(typeof(SpeedA.In), "{\"button\":\"3x\"}").Count == 0);
Check("speed.set accepts timescale 7", V(typeof(SpeedA.In), "{\"timescale\":7}").Count == 0);
Check("speed.set speed still optional (no required)", V(typeof(SpeedA.In), "{\"button\":\"2x\"}").Count == 0);
Check("ledger.add accepts clientId", V(typeof(LedgerAddA.In), "{\"kind\":\"decision\",\"title\":\"x\",\"clientId\":\"abc\"}").Count == 0);


Check("DefaultContaminationOf reads public property (water.sources must not use GetComponents<BaseComponent>)", Math.Abs(WaterMap.DefaultContaminationOf(new object[] { new ContamSpec { DefaultContamination = 0.4f } }) - 0.4f) < 0.0001f);
Check("DefaultContaminationOf reads private spec field", Math.Abs(WaterMap.DefaultContaminationOf(new object[] { new Host() }) - 0.8f) < 0.0001f);
Check("SourceKind flags dedicated badwater from default contamination", WaterMap.SourceKind(0.8f, false, false) == "badwater");
Check("SourceKind flags fresh sources that turn bad", WaterMap.SourceKind(0f, false, false) == "turnsBadDuringBadtide");

bool On(int x, int y) => x == 5 && y == 2;
bool Walk(int x, int y) => true;
var already = Planning.PathToNetwork(5, 2, On, Walk);
Check("path tiles needed is 0 when the doorstep is already on the network", already != null && already.Count == 0);
var straight = Planning.PathToNetwork(2, 2, On, Walk);
Check("straight path to the network is an axis-aligned line of new tiles", straight != null && straight.Count == 3 && straight[0][0] == 2 && straight[0][1] == 2 && straight[2][0] == 4 && straight[2][1] == 2);
bool Blocked(int x, int y) => !(x == 3 && y == 2);
var detour = Planning.PathToNetwork(2, 2, On, Blocked);
Check("path around a blocked straight line still reaches the network", detour != null && detour.Count >= 3 && !detour.Any(t => t[0] == 3 && t[1] == 2));

var scoreAdj = Planning.AlignmentScore(10, 4, 2, 2, new List<int[]> { new[] { 10, 6, 2, 2 } });
var scoreFar = Planning.AlignmentScore(10, 4, 2, 2, new List<int[]> { new[] { 30, 30, 2, 2 } });
Check("alignment score rewards a same-column neighbour", scoreAdj > scoreFar && scoreAdj >= 8);

var ctor = typeof(Blocks).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).FirstOrDefault(c => c.GetParameters().Length == 2);
if (ctor != null) {
  var blocks = (Blocks)ctor.Invoke(new object[] { new Vector3Int(3, 2, 1), ImmutableArray<Block>.Empty });
  var entrance = new EntranceBlockSpec { HasEntrance = true, Coordinates = new Vector3Int(1, -1, 0) };
  var pl = new Placement(new Vector3Int(124, 42, 6), Orientation.Cw0, FlipMode.Unflipped);
  var pe = PositionedEntrance.From(blocks, entrance, pl);
  Check("entrance Coordinates is the transformed spec (path-side doorstep), not one tile inward", pe != null && pe.Coordinates.x == 125 && pe.Coordinates.y == 41 && pe.Coordinates.z == 6);
  Check("PositionedEntrance.DoorstepCoordinates is inward and must not be used as the path hint", pe != null && pe.DoorstepCoordinates != pe.Coordinates);
} else Check("Blocks private constructor available for doorstep test", false);

// --- survival upgrade: new capabilities are registered, implemented and schema-valid ---
foreach (var n in new[] { "turn.status", "hazard.outlook", "reservoirs", "district.goodHistory", "watchdog.status", "watchdog.set", "placeLine", "placeRect", "ledger.evaluate", "ledger.calibration" })
  Check("implemented " + n, reg.All.Any(c => c.Name == n && c.Implemented));
Check("ledger.add schema has expect", (reg.Describe(reg.All.First(c => c.Name == "ledger.add"))["input"]?["properties"] as JObject)?.Property("expect") != null);
Check("lessons.list schema has faction and difficulty", (reg.Describe(reg.All.First(c => c.Name == "lessons.list"))["input"]?["properties"] as JObject) is JObject llp && llp.Property("faction") != null && llp.Property("difficulty") != null);
Check("lessons.add scope enum", Codes(V(typeof(LessonsAddA.In), "{\"title\":\"t\",\"lesson\":\"l\",\"scope\":\"galaxy\"}")) == "bad_enum");
Check("placeLine valid", V(typeof(PlaceLineA.In), "{\"template\":\"Path\",\"from\":[1,2],\"to\":[5,2]}").Count == 0);
Check("placeRect needs bbox", Codes(V(typeof(PlaceRectA.In), "{\"template\":\"Levee\"}")) == "missing_field");
Check("turn.status since accepts a big seq", V(typeof(TurnStatusQ.In), "{\"since\":123456}").Count == 0);
Check("watchdog.set slowSpeed bounded", Codes(V(typeof(WatchdogSetA.In), "{\"slowSpeed\":7}")) == "out_of_range");
Check("readiness math is shared with the pure module", GameState.WaterPerBeaverDay == SurvivalConstants.WaterPerBeaverDay);

HttpSmoke.Run(Check);
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED");
return fails;

class ContamSpec { public float DefaultContamination { get; set; } }
class Host { public ContamSpec _spec = new ContamSpec { DefaultContamination = 0.8f }; }
