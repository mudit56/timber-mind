using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Timberborn.SingletonSystem;
using Timberborn.TimeSystem;
using UnityEngine;

namespace Mudit.TimberMind.Capabilities {
  /// <summary>
  /// Runs inside the game every in-game hour, independent of the AI:
  /// samples water and food stocks for trends, slows or pauses the game on emergencies (WatchdogPolicy),
  /// writes a hazard after-action review when a hazard ends, and closes ledger decisions whose expectations are decided.
  /// An AI at the 3x button (timescale 7) sees the colony about once per game day; this covers the gap.
  /// </summary>
  public class Watchdog : ILoadableSingleton, IUpdatableSingleton, IUnloadableSingleton {
    public static Watchdog Instance { get; private set; }
    public readonly TrendBook Trends = new TrendBook();
    readonly BridgeContext _c;
    readonly EventRecorder _events;
    WatchdogPolicy _policy;
    readonly HazardReview _review = new HazardReview();
    double _lastSampleDay = -1, _lastEvalDay = -1, _lastFullDay = -1;
    float _nextRealCheck;
    int _lastBeavers = -1, _lastContaminated = -1;
    bool _wasHazardous; bool _failedOnce;
    public object LastDecision { get; private set; }
    public object LastReadiness { get; private set; }
    public List<object> LastClosed { get; private set; } = new List<object>();
    public string LastError { get; private set; }

    public Watchdog(Bindito.Core.IContainer container, EventRecorder events) { _c = new BridgeContext(container); _events = events; }

    public void Load() { Instance = this; GameState.ResetCaches(); Trends.Clear(); ApplyConfig(); }
    public void Unload() { if (Instance == this) Instance = null; }

    public void ApplyConfig() {
      var cfg = TimberMindConfig.Current;
      _policy = new WatchdogPolicy(new WatchdogPolicy.Settings { enabled = cfg.watchdog, pauseOnCritical = cfg.watchdogPauseOnCritical, slowIndex = cfg.watchdogSlowSpeed });
    }

    public object Status() => new {
      enabled = TimberMindConfig.Current.watchdog, pauseOnCritical = TimberMindConfig.Current.watchdogPauseOnCritical, slowSpeed = TimberMindConfig.Current.watchdogSlowSpeed,
      activeReasons = _policy?.Active.ToList(), lastDecision = LastDecision, lastReadiness = LastReadiness, lastClosedLedgerEntries = LastClosed,
      hazardReview = _review.active ? new { _review.type, _review.cycle, _review.plannedDays, _review.minWaterDays, _review.minFoodDays, _review.deaths } : null,
      trendKeys = Trends.Keys(), lastError = LastError
    };

    public void UpdateSingleton() {
      // Check a few times per real second at most; act once per game hour.
      if (UnityEngine.Time.unscaledTime < _nextRealCheck) return;
      _nextRealCheck = UnityEngine.Time.unscaledTime + 0.25f;
      double day;
      try { day = GameState.DayFloat(_c); } catch { return; }
      if (_lastSampleDay >= 0 && day >= _lastSampleDay && day - _lastSampleDay < 1.0 / 24) return;
      if (_lastSampleDay >= 0 && day < _lastSampleDay - 0.5) { Trends.Clear(); _lastEvalDay = -1; } // loaded an older save
      _lastSampleDay = day;
      try { Tick(day); LastError = null; }
      catch (Exception e) {
        LastError = e.Message;
        if (!_failedOnce) { _failedOnce = true; Debug.LogWarning("[TimberMind] watchdog tick failed (further failures are only reported in watchdog.status): " + e); }
      }
    }

    void Tick(double day) {
      var cfg = TimberMindConfig.Current;
      // 1) Sample stocks for trends (global).
      var totals = GameState.Totals(_c, null);
      Trends.Add("water", day, totals.waterAvailable);
      Trends.Add("food", day, totals.foodAvailable);
      foreach (var kv in totals.foods) Trends.Add("food:" + kv.Key, day, kv.Value);
      foreach (var k in Trends.Keys("food:")) if (!totals.foods.ContainsKey(k.Substring(5))) Trends.Add(k, day, 0);
      var pop = GameState.GlobalPop(_c);
      int beavers = pop.NumberOfAdults + pop.NumberOfChildren, contaminated = pop.ContaminationData.ContaminatedTotal;
      Trends.Add("beavers", day, beavers);

      // 2) Readiness: the reservoir flood fill runs at most every 3 game hours.
      bool full = _lastFullDay < 0 || day - _lastFullDay >= 0.125;
      if (full) _lastFullDay = day;
      var b = GameState.Assess(_c, null, cfg.reserveMargin, full);
      var r = b.result;
      LastReadiness = new { day = Math.Round(day, 2), r.ready, r.growth, r.waterDaysLeft, r.foodDaysLeft, alerts = r.alerts.Select(a => a.code).ToList() };

      // 3) Watchdog decision.
      int deaths = _lastBeavers < 0 ? 0 : Math.Max(0, _lastBeavers - beavers);
      int newlyContaminated = _lastContaminated < 0 ? 0 : Math.Max(0, contaminated - _lastContaminated);
      _lastBeavers = beavers; _lastContaminated = contaminated;
      var speed = _c.Get<SpeedManager>();
      var state = new WatchdogPolicy.State {
        waterDaysLeft = r.waterDaysLeft, foodDaysLeft = r.foodDaysLeft, isHazardous = b.weather.isHazardous,
        daysToHazard = b.weather.isHazardous ? 0 : b.weather.daysToHazard, hazardType = b.input.hazardType, readinessReady = r.ready,
        deathsSinceLast = deaths, newlyContaminated = newlyContaminated, speedIndex = Planning.SpeedIndex(speed.CurrentSpeed)
      };
      var d = _policy.Decide(state);
      if (d.reasons.Count > 0) {
        if (d.Acts) speed.ChangeSpeed(Planning.TimescaleForIndex(d.setSpeedIndex.Value));
        LastDecision = new { day = Math.Round(day, 2), d.severity, d.reasons, setSpeed = d.setSpeedIndex.HasValue ? Planning.SpeedState(d.setSpeedIndex.Value) : null };
        _events.Add("watchdog." + d.severity, new { d.reasons, setSpeed = d.setSpeedIndex.HasValue ? Planning.UiLabel(d.setSpeedIndex.Value) : null,
          hint = "Read hazard.readiness, fix the cause, then return to the 3x button (speed.set {speed:3})." });
      }

      // 4) Hazard after-action review.
      if (cfg.hazardReviews) {
        int cycle = 0; try { cycle = _c.Get<Timberborn.GameCycleSystem.GameCycleService>().Cycle; } catch { }
        if (b.weather.isHazardous && !_review.active)
          _review.Start(b.weather.type, cycle, day, b.weather.hazardDays, beavers, totals.waterAvailable, totals.foodAvailable, b.reservoir?.goodsUsable ?? 0);
        if (_review.active) _review.Observe(beavers, r.waterDaysLeft, r.foodDaysLeft, contaminated, deaths);
        if (!b.weather.isHazardous && _wasHazardous && _review.active) WriteReview(day, beavers, totals);
      }
      _wasHazardous = b.weather.isHazardous;

      // 5) Structured expectations, about every game day (and right after a hazard ends).
      if (cfg.autoEvaluateExpectations && (_lastEvalDay < 0 || day - _lastEvalDay >= 1.0)) {
        _lastEvalDay = day;
        var closed = LedgerStore.EvaluatePending(GameState.Settlement(_c), GameState.Metrics(_c, b), day);
        if (closed.Count > 0) { LastClosed = closed; _events.Add("ledger.autoEvaluated", new { closed }); }
      }
    }

    void WriteReview(double day, int beavers, GameState.StockTotals totals) {
      var s = _review.End(day, beavers, totals.waterAvailable, totals.foodAvailable);
      var settlement = GameState.Settlement(_c);
      var e = LedgerStore.Add(settlement, new LedgerEntry {
        kind = "outcome", title = s.title, observedImpact = s.observed, outcome = s.outcome, tags = s.tags, reasoning = "Automatic hazard after-action review by the Timber Mind watchdog.",
        snapshot = LedgerAddA.AutoSnapshot(_c), importance = s.outcome == "success" ? 45 : 80
      });
      object lesson = null;
      if (s.lesson != null) {
        var l = LedgerStore.AddLesson(new Lesson { title = (s.title.Split(':')[0]).Replace(" review", "") + " nearly failed: hold more " + s.lacking, lesson = s.lesson, source = "failure",
          settlement = settlement, evidence = new List<string> { e.id }, tags = s.tags, importance = 85, faction = LessonContext.Faction(_c), difficulty = LessonContext.Difficulty(_c) });
        lesson = new { l.id, l.title, l.timesConfirmed };
      }
      _events.Add("hazard.review", new { entry = e.id, s.outcome, s.observed, lesson });
    }
  }
}
