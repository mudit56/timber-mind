using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Newtonsoft.Json.Linq;
using Timberborn.TerrainSystem;

namespace Mudit.TimberMind.Capabilities {
  public class HazardOutlookQ : Query<NoInput> {
    public override string Name => "hazard.outlook";
    public override string Description => "How long the NEXT hazards can be. Hazards ramp from a short first one to full length over several cycles (Hard: droughts and badtides reach 15–30 days). Returns the difficulty (read from the game's own settings, else config, else guessed from the temperate length), next cycle's drought/badtide range, worstCaseNextDays, planningDays (size storage for this), fullLengthMaxDays, cyclesUntilFullLength and a ramp table. Upper bounds are conservative.";
    public override string[] Tags => new[] { "core", "ai", "survival", "weather" };
    protected override object Get(NoInput a, BridgeContext c) {
      var w = GameState.WeatherForecast(c);
      var o = GameState.Outlook(c, w);
      return new { outlook = o, thisCycle = new { type = Planning.HazardKind(w.typeId), durationDays = w.hazardDays, w.daysToHazard, w.isHazardous, w.temperateDays },
        configDifficulty = string.IsNullOrEmpty(TimberMindConfig.Current.difficulty) ? null : TimberMindConfig.Current.difficulty };
    }
  }

  public class ReservoirsQ : Query<ReservoirsQ.In> {
    public class In {
      [EntityId] public string District { get; set; }
      [Bounds(0, 60), Doc("days of evaporation to subtract (default: this cycle's hazard length)")] public float? EvaporationDays { get; set; }
    }
    public override string Name => "reservoirs"; public override string Cost => "high";
    public override string Description => "Clean water stored on the map around each pump intake (connected wet cells within 40 tiles), in water goods: 1 tile × 1 m ≈ 5 goods. goodsUsable subtracts evaporation (≈0.046 m/day) and a 0.25 m pump floor. Each water body is counted once. A deep dammed reservoir is often the real drought reserve; hazard.readiness adds goodsUsable to the water you have.";
    public override string[] Tags => new[] { "ai", "survival", "water" };
    protected override object Get(In a, BridgeContext c) {
      var w = GameState.WeatherForecast(c);
      var pumps = GameState.Pumps(c, GameState.District(c, a.District));
      var est = GameState.Reservoirs(c, pumps, a.EvaporationDays ?? Math.Max(1, w.hazardDays), out var per);
      return new { total = new { est.cells, est.goodsNow, est.goodsUsable, est.maxDepth, est.truncated, est.contaminatedCells }, perPump = per,
        pumps = pumps.Select(p => new { p.id, p.template, p.intake, p.underwater, p.depth, p.contamination, p.paused }).ToList(),
        note = "Pumps with no intake listed (mechanical water movers) are not counted. Contaminated cells (over 5%) are excluded; during a badtide close the inflow so the reservoir stays clean." };
    }
  }

  /// <summary>One call per decision loop: what changed, what is wrong, and what to do next.</summary>
  public class TurnStatusQ : Query<TurnStatusQ.In> {
    public class In {
      [Bounds(0, 1e15), Doc("last event seq you saw (from the previous turn.status); returns only newer events")] public long? Since { get; set; }
      [EntityId] public string District { get; set; }
      [Bounds(1, 200), Doc("max events (default 40)")] public int? EventLimit { get; set; }
    }
    public override string Name => "turn.status"; public override string Cost => "medium";
    public override string Description => "Start every decision loop here (replaces summary + hazard.readiness + events + ledger pending). Compact: time, speed, weather, population, hazard readiness (alerts, failing checklist items, growth advice), hazard outlook, watchdog actions, notable events since your last call, pending ledger decisions, and nextSteps in priority order. Pass since = the returned eventSeq next time.";
    public override string[] Tags => new[] { "core", "ai", "survival" };
    public override object Example => new { since = 0 };
    static readonly HashSet<string> Noise = new HashSet<string> { "entity.created", "entity.deleted", "day.started" };

    protected override object Get(In a, BridgeContext c) {
      var dc = GameState.District(c, a.District);
      var b = GameState.Assess(c, dc, TimberMindConfig.Current.reserveMargin, true);
      var r = b.result; var w = b.weather; var pop = GameState.GlobalPop(c);
      var speed = GameState.Speed(c);
      // events
      long latest = 0; List<EventRecorder.Ev> evs = new List<EventRecorder.Ev>();
      try { evs = c.Get<EventRecorder>().SinceList(a.Since ?? 0, 1000, out latest); } catch { }
      var notable = evs.Where(e => !Noise.Contains(e.type)).ToList();
      notable = notable.Skip(Math.Max(0, notable.Count - (a.EventLimit ?? 40))).ToList();
      var counts = evs.Where(e => Noise.Contains(e.type)).GroupBy(e => e.type).ToDictionary(g => g.Key, g => g.Count());
      // ledger
      object pending = null; string settlement = GameState.Settlement(c);
      try { pending = LedgerStore.List(settlement, null, null, 0, null, "pending", null, 10, false); } catch (Exception e) { pending = new { error = e.Message }; }
      int alertsCount = 0; try { alertsCount = AlertsQ.Collect(c, dc).Count; } catch { }
      var wd = Watchdog.Instance;

      return new {
        eventSeq = latest,
        time = GameState.Time(c), speed,
        weather = new { season = w.currentSeason, upcoming = w.upcomingType, w.daysToHazard, hazardDays = w.hazardDays, remaining = w.isHazardous ? w.daysToHazardEnd : (float?)null },
        population = new { beavers = pop.NumberOfAdults + pop.NumberOfChildren, adults = pop.NumberOfAdults, children = pop.NumberOfChildren, bots = pop.NumberOfBots,
          freeBeds = pop.BedData.FreeBeds, homeless = pop.BedData.Homeless, unemployed = pop.BeaverWorkplaceData.Unemployed, contaminated = pop.ContaminationData.ContaminatedTotal,
          trendPerDay = wd?.Trends.Net("beavers") },
        readiness = new {
          r.ready, r.growth, r.inWindow,
          water = new { r.waterDaysLeft, have = r.waterHave, need = r.waterNeed, reservoir = b.input.reservoirWater, capacity = b.input.waterCapacity, capacityNeed = r.tankCapacityNeed, netPerDay = b.input.waterNetPerDay, atHazardStart = r.waterAtHazardStart },
          food = new { r.foodDaysLeft, have = r.foodHave, need = r.foodNeed, regrowthDays = b.input.regrowthDays, capacity = b.input.foodCapacity, capacityNeed = r.foodCapacityNeed, netPerDay = b.input.foodNetPerDay, atHazardStart = r.foodAtHazardStart },
          failing = r.checklist.Where(x => !x.ok).ToList(), alerts = r.alerts
        },
        outlook = new { b.outlook.difficulty, b.outlook.source, b.outlook.worstCaseNextDays, b.outlook.planningDays, b.outlook.fullLengthMaxDays, b.outlook.cyclesUntilFullLength, b.outlook.badtidePossibleNextCycle },
        statusAlerts = alertsCount,
        watchdog = wd == null ? null : new { enabled = TimberMindConfig.Current.watchdog, lastDecision = wd.LastDecision, lastError = wd.LastError },
        events = notable.Select(e => new { e.seq, e.type, e.data }).ToList(), routineEventCounts = counts,
        ledgerPending = pending,
        nextSteps = NextSteps(b, speed, alertsCount, pop.BedData.Homeless)
      };
    }

    public static List<string> NextSteps(GameState.ReadinessBundle b, object speedObj, int statusAlerts, int homeless) {
      var r = b.result; var steps = new List<string>();
      foreach (var al in r.alerts.Where(x => x.severity == "critical")) steps.Add("CRITICAL " + al.code + ": " + al.message);
      foreach (var al in r.alerts.Where(x => x.severity == "high")) steps.Add("FIX " + al.code + ": " + al.message);
      if (string.Equals(b.input.hazardType, "Badtide", StringComparison.OrdinalIgnoreCase) && !b.weather.isHazardous && b.weather.daysToHazard <= SurvivalConstants.WarningWindowDays)
        steps.Add($"Badtide in {b.weather.daysToHazard:0.#} days: close the floodgates upstream of pumps and farms (water.structures, floodgate.set) and set pumps clean-only (pump.set {{clean:true, contaminated:false}}). Reopen after it ends.");
      if (r.growth == "freeze") steps.Add("Growth FREEZE: build no housing; pause non-essential consumers until reserves recover.");
      else if (r.growth == "hold") steps.Add("Growth HOLD: no new housing until storage covers next cycle's worst case (" + b.outlook.worstCaseNextDays + " days).");
      foreach (var al in r.alerts.Where(x => x.severity == "medium")) steps.Add("PLAN " + al.code + ": " + al.message);
      if (homeless > 0 && r.growth == "grow") steps.Add($"{homeless} homeless: build housing (growth is allowed).");
      if (statusAlerts > 0) steps.Add($"{statusAlerts} building status alerts: check status.alerts and buildings.idleStaffed.");
      bool critical = r.alerts.Any(x => x.severity == "critical");
      try { var idx = (int)JObject.FromObject(speedObj)["index"]; if (idx < 3 && !critical) steps.Add("When done acting, return to the 3x button: speed.set {speed:3}."); } catch { }
      if (steps.Count == 0) steps.Add("All green: grow (housing a little ahead of food and water), research, and prepare storage for " + b.outlook.planningDays + "-day hazards.");
      return steps;
    }
  }

  public class GoodHistoryQ : Query<GoodHistoryQ.In> {
    public class In {
      [Doc("series: water, food, beavers or food:<Good>. Omit to list every series with its net change per day.")] public string Series { get; set; }
      [Bounds(2, 200), Doc("max samples (default 48 = two game days hourly)")] public int? Max { get; set; }
    }
    public override string Name => "district.goodHistory";
    public override string Description => "Stock history sampled every game hour by the watchdog (global): water, total food, each food good, and beavers. Each series reports netPerDay (least-squares over 2 days). Empty right after loading a save.";
    public override string[] Tags => new[] { "economy", "survival" };
    protected override object Get(In a, BridgeContext c) {
      var t = Watchdog.Instance?.Trends ?? throw new BridgeException(503, "service_unavailable", "watchdog not running yet");
      if (string.IsNullOrEmpty(a.Series)) return new { series = t.Keys().OrderBy(k => k).Select(k => new { series = k, netPerDay = t.Net(k) }).ToList() };
      if (!t.Keys().Contains(a.Series)) throw new BridgeException(404, "not_found", $"no series '{a.Series}'", t.Keys().ToArray());
      return new { series = a.Series, netPerDay = t.Net(a.Series), samples = t.Samples(a.Series, a.Max ?? 48), format = "[day, value]" };
    }
  }

  public class WatchdogStatusQ : Query<NoInput> {
    public override string Name => "watchdog.status";
    public override string Description => "The in-game watchdog: whether it is on, active reasons, the last time it slowed or paused the game and why, the last readiness snapshot, the hazard being reviewed, and ledger entries it closed.";
    public override string[] Tags => new[] { "ai", "survival" };
    protected override object Get(NoInput a, BridgeContext c) => Watchdog.Instance?.Status() ?? new { enabled = false, note = "watchdog not running (no game loaded?)" };
  }

  public class WatchdogSetA : GameAction<WatchdogSetA.In> {
    public class In {
      public bool? Enabled { get; set; }
      [Doc("pause on critical reasons (else slow down)")] public bool? PauseOnCritical { get; set; }
      [Bounds(1, 3), Doc("UI speed index to slow to on warnings (1 = the 1x button)")] public int? SlowSpeed { get; set; }
    }
    public override string Name => "watchdog.set"; public override bool SupportsDryRun => true;
    public override string Description => "Turn the watchdog on or off, or change how it reacts, for this session (config.json keeps the defaults).";
    public override string[] Tags => new[] { "ai", "survival" };
    public override object Example => new { enabled = true, pauseOnCritical = true, slowSpeed = 1 };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (dry) return new { validated = true };
      var cfg = TimberMindConfig.Current;
      if (a.Enabled.HasValue) cfg.watchdog = a.Enabled.Value;
      if (a.PauseOnCritical.HasValue) cfg.watchdogPauseOnCritical = a.PauseOnCritical.Value;
      if (a.SlowSpeed.HasValue) cfg.watchdogSlowSpeed = a.SlowSpeed.Value;
      Watchdog.Instance?.ApplyConfig();
      return Ok.Of(false, Watchdog.Instance?.Status(), "watchdog");
    }
  }

  /// <summary>Shared by placeLine and placeRect: expand cells and delegate to place (same validation, dry-run and results).</summary>
  public static class ShapePlacement {
    public static object Place(BridgeContext c, string template, List<int[]> cells, int? z, string orientation, bool? unlock, bool? force, bool dry) {
      if (cells.Count > Shapes.MaxCells) throw new BridgeException(400, "out_of_range", $"shape covers {cells.Count} cells (max {Shapes.MaxCells}); split it");
      var terrain = z.HasValue ? null : c.Get<ITerrainService>();
      var placements = new JArray();
      foreach (var cell in cells) {
        var o = new JObject { ["x"] = cell[0], ["y"] = cell[1], ["z"] = z ?? WaterMap.SurfaceZ(terrain, cell[0], cell[1]) };
        if (!string.IsNullOrEmpty(orientation)) o["orientation"] = orientation;
        placements.Add(o);
      }
      var args = new JObject { ["template"] = template, ["placements"] = placements };
      if (unlock.HasValue) args["unlock"] = unlock.Value;
      if (force.HasValue) args["force"] = force.Value;
      return new PlaceA().Execute(args, c, dry);
    }
  }

  public class PlaceLineA : GameAction<PlaceLineA.In> {
    public class In {
      [Req] public string Template { get; set; }
      [Req, Doc("[x, y] start")] public int[] From { get; set; }
      [Req, Doc("[x, y] end; a diagonal becomes an L (along x first, then y)")] public int[] To { get; set; }
      [Doc("height for every cell; omit to use the terrain surface under each cell")] public int? Z { get; set; }
      [OneOf("Cw0", "Cw90", "Cw180", "Cw270")] public string Orientation { get; set; }
      public bool? Unlock { get; set; } public bool? Force { get; set; }
    }
    public override string Name => "placeLine"; public override bool SupportsDryRun => true; public override string Cost => "medium";
    public override string Description => "Place a straight (or L-shaped) line of a template like the drag tool: paths, levees, dams. One call instead of one place per tile; same dry-run and per-cell results as place.";
    public override string[] Tags => new[] { "build" };
    public override object Example => new { template = "Path", from = new[] { 10, 10 }, to = new[] { 20, 10 } };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (a.From == null || a.From.Length != 2 || a.To == null || a.To.Length != 2) throw new BridgeException(400, "type_mismatch", "from and to must be [x, y]");
      return ShapePlacement.Place(c, a.Template, Shapes.Line(a.From[0], a.From[1], a.To[0], a.To[1]), a.Z, a.Orientation, a.Unlock, a.Force, dry);
    }
  }

  public class PlaceRectA : GameAction<PlaceRectA.In> {
    public class In {
      [Req] public string Template { get; set; }
      [Req, Doc("[x0, y0, x1, y1] corners (inclusive)")] public int[] Bbox { get; set; }
      [Doc("only the outline (e.g. a levee ring around a reservoir)")] public bool? Hollow { get; set; }
      [Doc("height for every cell; omit to use the terrain surface under each cell")] public int? Z { get; set; }
      [OneOf("Cw0", "Cw90", "Cw180", "Cw270")] public string Orientation { get; set; }
      public bool? Unlock { get; set; } public bool? Force { get; set; }
    }
    public override string Name => "placeRect"; public override bool SupportsDryRun => true; public override string Cost => "medium";
    public override string Description => "Place a filled rectangle, or only its outline with hollow:true, of a 1×1 template (paths, levees, platforms). Same dry-run and per-cell results as place.";
    public override string[] Tags => new[] { "build" };
    public override object Example => new { template = "Levee", bbox = new[] { 10, 10, 14, 14 }, hollow = true };
    protected override object Run(In a, BridgeContext c, bool dry) {
      if (a.Bbox == null || a.Bbox.Length != 4) throw new BridgeException(400, "type_mismatch", "bbox must be [x0, y0, x1, y1]");
      return ShapePlacement.Place(c, a.Template, Shapes.Rect(a.Bbox[0], a.Bbox[1], a.Bbox[2], a.Bbox[3], a.Hollow == true), a.Z, a.Orientation, a.Unlock, a.Force, dry);
    }
  }
}
