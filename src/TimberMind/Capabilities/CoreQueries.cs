using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Timberborn.TimeSystem;
using Timberborn.WindSystem;
using Timberborn.HazardousWeatherSystem;
using Timberborn.MapStateSystem;
using Timberborn.StatusSystem;
using Timberborn.MechanicalSystem;

namespace Mudit.TimberMind.Capabilities {
  public class DistrictArg { [EntityId, Doc("district center entity id; omit for global")] public string District { get; set; } }

  public class SummaryQ : Query<DistrictArg> {
    public override string Name => "summary";
    public override string Description => "One-call colony overview: time, weather & hazard countdown, science, population, wellbeing, key stocks, food/water days-left forecast, alerts. Start every decision loop here.";
    public override string[] Tags => new[] { "core", "ai" };
    protected override object Get(DistrictArg a, BridgeContext c) {
      var dc = GameState.District(c, a.District);
      var key = new[] { "Water", "Log", "Plank", "Gear", "TreatedPlank", "MetalBlock", "Biofuel", "Berries", "Carrot", "Bread", "Potato", "GrilledPotato", "Badwater", "Extract", "Explosives", "Paper", "ScienceBox" };
      var goods = GameState.Goods(c).ToList();
      var stocks = GameState.Stocks(c, goods.Where(g => key.Contains(g) || GameState.IsFood(c, g)), dc);
      int alerts = 0, unpowered = 0;
      try { alerts = AlertsQ.Collect(c, dc).Count; } catch { }
      try { unpowered = PowerQ.Graphs(c).Count(g => g.PowerDemand > g.PowerSupply + g.BatteryCharge); } catch { }
      return new {
        settlement = GameState.Settlement(c), faction = GameState.Faction(c), district = a.District,
        time = GameState.Time(c), speed = GameState.Speed(c), weather = GameState.WeatherForecast(c),
        science = c.Get<Timberborn.ScienceSystem.ScienceService>().SciencePoints,
        population = GameState.Population(GameState.GlobalPop(c)),
        wellbeing = GameState.Wellbeing(c, dc),
        forecast = GameState.Forecast(c, dc, false),
        hazardOutlook = OutlookBrief(c),
        stocks, alertsCount = alerts, underpoweredNetworks = unpowered,
        districts = GameState.Districts(c).Select(d => new { id = BridgeContext.Id(d), name = d.DistrictName }).ToList(),
        hints = new[] { "GET /bridge/query/turn.status once per decision loop (summary + readiness + events + pending ledger)", "GET /bridge/query/status.alerts for blockers", "Log decisions with expect: POST /bridge/ledger/entry" }
      };
    }
    static object OutlookBrief(BridgeContext c) {
      try { var o = GameState.Outlook(c); return new { o.difficulty, o.source, o.worstCaseNextDays, o.fullLengthMaxDays, o.cyclesUntilFullLength, o.badtidePossibleNextCycle }; }
      catch (System.Exception e) { return new { error = e.Message }; }
    }
  }

  public class TimeQ : Query<NoInput> {
    public override string Name => "game.time"; public override string Description => "Cycle, cycle day, day number, day progress, working hours."; public override string[] Tags => new[] { "core" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Time(c);
  }
  public class SpeedQ : Query<NoInput> {
    public override string Name => "game.speed"; public override string Description => "Current game speed: index (0..3), uiLabel (pause/1x/2x/3x — the label on the button) and timescale (0/1/3/7). The 3x button runs at 7; the 2x button runs at 3."; public override string[] Tags => new[] { "core" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Speed(c);
  }
  public class WeatherQ : Query<NoInput> {
    public override string Name => "weather.current"; public override string Description => "Current season (Temperate|Drought|Badtide) and this cycle's already-rolled hazard: type (Drought or Badtide, not the internal *Weather id), duration in days, days until it starts and until it ends. Same payload as weather.forecast."; public override string[] Tags => new[] { "core", "weather" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.WeatherForecast(c);
  }
  public class WeatherForecastQ : Query<NoInput> {
    public override string Name => "weather.forecast"; public override string Description => "Current and upcoming hazard for this cycle (Drought or Badtide), when it starts, how long it lasts, days remaining, plus whether a badtide can occur next cycle (type and length of the next cycle are not rolled yet). Prefer this over reading cycleLength as the hazard length — cycleLength is temperateDays + hazardDays."; public override string[] Tags => new[] { "core", "weather" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.WeatherForecast(c);
  }
  public class WeatherHistoryQ : Query<NoInput> {
    public override string Name => "weather.history"; public override string Description => "Hazard streak and counts per hazard type."; public override string[] Tags => new[] { "weather" };
    protected override object Get(NoInput a, BridgeContext c) {
      var h = c.Get<HazardousWeatherHistory>();
      return new { streak = h.CurrentStreak, streakId = h.CurrentStreakId, drought = h.GetCyclesCount("DroughtWeather"), badtide = h.GetCyclesCount("BadtideWeather") };
    }
  }
  public class WindQ : Query<NoInput> {
    public override string Name => "wind"; public override string Description => "Wind strength (0..1) and direction."; public override string[] Tags => new[] { "power" };
    protected override object Get(NoInput a, BridgeContext c) { var w = c.Get<WindService>(); return new { strength = Json.R(w.WindStrength), direction = w.WindDirection, forced = w.IsForcedWind }; }
  }
  public class ScienceQ : Query<NoInput> {
    public override string Name => "science"; public override string Description => "Science points."; public override string[] Tags => new[] { "core" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Science(c);
  }
  public class FactionQ : Query<NoInput> {
    public override string Name => "faction"; public override string Description => "Current faction id and name (Folktails / IronTeeth)."; public override string[] Tags => new[] { "core" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Faction(c);
  }
  public class MapInfoQ : Query<NoInput> {
    public override string Name => "map.info"; public override string Description => "Map size."; public override string[] Tags => new[] { "map" };
    protected override object Get(NoInput a, BridgeContext c) { var m = c.Get<MapSize>(); return new { terrainSize = m.TerrainSize, totalSize = m.TotalSize }; }
  }
  public class PopulationQ : Query<NoInput> {
    public override string Name => "population.summary"; public override string Description => "Adults, children, bots, beds, jobs, contamination (global)."; public override string[] Tags => new[] { "population" };
    protected override object Get(NoInput a, BridgeContext c) => GameState.Population(GameState.GlobalPop(c));
  }
  public class WellbeingQ : Query<DistrictArg> {
    public override string Name => "wellbeing"; public override string Description => "Average well-being (global or district)."; public override string[] Tags => new[] { "population" };
    protected override object Get(DistrictArg a, BridgeContext c) => new { average = GameState.Wellbeing(c, GameState.District(c, a.District)) };
  }
  public class ForecastQ : Query<DistrictArg> {
    public override string Name => "survival.forecast"; public override string Description => "Food & water days-left vs. hazard length, with stock targets for the coming hazard."; public override string[] Tags => new[] { "core", "ai", "survival" };
    protected override object Get(DistrictArg a, BridgeContext c) => GameState.Forecast(c, GameState.District(c, a.District));
  }

  public class HazardReadinessQ : Query<HazardReadinessQ.In> {
    public class In {
      [EntityId] public string District { get; set; }
      [Bounds(1, 3), Doc("safety margin applied to beavers × hazard days (default from config reserveMargin, 1.3)")] public float? Margin { get; set; }
    }
    public override string Name => "hazard.readiness"; public override string Cost => "medium";
    public override string Description => "The hazard checklist in one call. Water need = beavers × 2.12 × hazard days × margin; food need adds crop regrowth days when crops die before the hazard ends. Counts usable clean reservoir water around pump intakes. Storage is sized for NEXT cycle's worst-case hazard (hazards ramp up each cycle; see hazard.outlook). Uses the measured stock trend to warn early when reserves will not be ready by the hazard. Lists pumps (paused, contaminated intake), crops at risk, a checklist, alerts (critical/high/medium) and growth advice (grow | hold | freeze). Reserve alerts escalate within 3 days of a hazard.";
    public override string[] Tags => new[] { "core", "ai", "survival", "water" };
    public override object Example => new { margin = 1.3 };
    protected override object Get(In a, BridgeContext c) => GameState.ReadinessReport(c, GameState.District(c, a.District), a.Margin ?? TimberMindConfig.Current.reserveMargin);
  }
  public class EventsQ : Query<EventsQ.In> {
    public class In { [Doc("return events with seq > since")] public long Since { get; set; } [Bounds(1, 1000)] public int? Limit { get; set; } }
    public override string Name => "events"; public override string Description => "Recent game events (hazard start/end, cycle/day start, game over, entity created/deleted)."; public override string[] Tags => new[] { "core" };
    public override bool MainThread => false;
    protected override object Get(In a, BridgeContext c) => c.Get<EventRecorder>().Since(a.Since, a.Limit ?? 200);
  }
}
