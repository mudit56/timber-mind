using System;
using System.Collections.Generic;
using System.Linq;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Newtonsoft.Json.Linq;

namespace Mudit.TimberMind.Capabilities {
  public class LedgerAddA : GameAction<LedgerAddA.In> {
    public class In {
      [Req, OneOf("decision", "observation", "routine", "outcome", "gameover", "lesson", "plan")] public string Kind { get; set; }
      [Req, Doc("short headline, e.g. 'Built 2 water pumps + tank before drought'")] public string Title { get; set; }
      [Doc("why: the evidence and trade-off behind the decision")] public string Reasoning { get; set; }
      [Doc("what you expect to happen, with numbers and a time frame")] public string ExpectedImpact { get; set; }
      [Doc("actions taken, e.g. [{name:'place',args:{...}}]")] public JArray Actions { get; set; }
      [Doc("state snapshot; omit to auto-capture a compact one")] public JObject Snapshot { get; set; }
      [Doc("observed impact (for outcome/observation)")] public string ObservedImpact { get; set; }
      [OneOf("pending", "success", "partial", "failure", "unknown")] public string Outcome { get; set; }
      [Bounds(0, 100), Doc("override importance; defaults: gameover 100, lesson 90, failure 70, plan 50, decision 40, observation 20, routine 10")] public int? Importance { get; set; }
      public bool? Pinned { get; set; }
      public List<string> Tags { get; set; }
      [Doc("for kind=lesson|gameover: also write this cross-game lesson text")] public string Lesson { get; set; }
      [Doc("optional caller-chosen key; a retried ledger.add with the same clientId returns the existing entry instead of creating a duplicate")] public string ClientId { get; set; }
    }
    public override string Name => "ledger.add";
    public override string Description => "Record a decision/observation/outcome/game-over with reasoning, snapshot and expected impact. Returns the entry id for a later ledger.update with the observed outcome. Pass clientId to make a retried call idempotent.";
    public override string[] Tags => new[] { "core", "ai", "ledger" };
    public override object Example => new { kind = "decision", title = "Add 2nd water pump before drought", reasoning = "water lasts 3.1 days, drought ~4 days", expectedImpact = "water days-left > 6 within 1 day", tags = new[] { "water", "drought-prep" } };
    public static JObject AutoSnapshot(BridgeContext c) {
      try {
        var w = GameState.Weather(c); var p = GameState.GlobalPop(c);
        return JObject.FromObject(new { time = GameState.Time(c), weather = new { w.isHazardous, w.type, w.daysToHazard, w.hazardDays }, population = new { p.NumberOfAdults, p.NumberOfChildren, p.NumberOfBots, homeless = p.BedData.Homeless, unemployed = p.BeaverWorkplaceData.Unemployed, contaminated = p.ContaminationData.ContaminatedTotal },
          wellbeing = GameState.Wellbeing(c, null), science = c.Get<Timberborn.ScienceSystem.ScienceService>().SciencePoints, forecast = GameState.Forecast(c, null) }, Json.Serializer);
      } catch (Exception e) { return new JObject { ["error"] = e.Message }; }
    }
    static (int? cycle, int? day) When(BridgeContext c) { try { var g = c.Get<Timberborn.GameCycleSystem.GameCycleService>(); return (g.Cycle, g.CycleDay); } catch { return (null, null); } }
    protected override object Run(In a, BridgeContext c, bool dry) {
      var settlement = GameState.Settlement(c); var (cy, dy) = When(c);
      var outcome = a.Outcome ?? (a.Kind == "decision" || a.Kind == "plan" ? "pending" : null);
      var e = new LedgerEntry { kind = a.Kind, title = a.Title, reasoning = a.Reasoning, expectedImpact = a.ExpectedImpact, actions = a.Actions, observedImpact = a.ObservedImpact,
        snapshot = a.Snapshot ?? AutoSnapshot(c), outcome = outcome, importance = a.Importance ?? 0, pinned = a.Pinned == true, tags = a.Tags ?? new List<string>(), cycle = cy, day = dy, clientId = a.ClientId };
      if (dry) return new { validated = true, wouldStore = e };
      bool reused; e = LedgerStore.Add(settlement, e, out reused);
      Lesson lesson = null;
      if (!reused && (a.Kind == "lesson" || a.Kind == "gameover") && (!string.IsNullOrEmpty(a.Lesson) || a.Kind == "lesson"))
        lesson = LedgerStore.AddLesson(new Lesson { title = a.Title, lesson = a.Lesson ?? a.Reasoning, source = a.Kind == "gameover" ? "gameover" : "manual", settlement = settlement, evidence = new List<string> { e.id }, tags = e.tags, importance = a.Kind == "gameover" ? 100 : 90 });
      return new { entry = new { e.id, e.kind, e.importance, e.pinned, e.cycle, e.day, e.outcome, e.clientId }, reused, lesson = lesson == null ? null : new { lesson.id, lesson.timesConfirmed },
        reminder = reused ? "Returned the existing entry for this clientId (no duplicate written)." : (e.outcome == "pending" ? $"Later: PATCH /bridge/ledger/entry/{e.id} with observedImpact + outcome" : null) };
    }
  }
  public class LedgerUpdateA : GameAction<LedgerUpdateA.In> {
    public class In {
      [Req] public string Id { get; set; }
      public string ObservedImpact { get; set; }
      [OneOf("pending", "success", "partial", "failure", "unknown")] public string Outcome { get; set; }
      [Bounds(0, 100)] public int? Importance { get; set; } public bool? Pinned { get; set; }
      public List<string> Tags { get; set; } public string Reasoning { get; set; }
      [Doc("attach a fresh auto snapshot as observedSnapshot")] public bool? Snapshot { get; set; }
      [Doc("promote to a cross-game lesson with this text")] public string Lesson { get; set; }
    }
    public override string Name => "ledger.update";
    public override string Description => "Fill in observed impact and outcome (success|partial|failure) for an earlier entry; optionally promote to a lesson.";
    public override string[] Tags => new[] { "core", "ai", "ledger" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var settlement = GameState.Settlement(c); var snap = a.Snapshot == true ? LedgerAddA.AutoSnapshot(c) : null;
      if (dry) { LedgerStore.Get(settlement, a.Id); return new { validated = true }; }
      var e = LedgerStore.Update(settlement, a.Id, x => {
        if (a.ObservedImpact != null) x.observedImpact = a.ObservedImpact; if (a.Outcome != null) x.outcome = a.Outcome;
        if (a.Importance.HasValue) x.importance = a.Importance.Value; if (a.Pinned.HasValue) x.pinned = a.Pinned.Value;
        if (a.Tags != null) x.tags = a.Tags; if (a.Reasoning != null) x.reasoning = a.Reasoning;
        if (snap != null) { var o = x.snapshot as JObject ?? new JObject(); o["observed"] = snap; x.snapshot = o; }
      });
      Lesson l = null;
      if (!string.IsNullOrEmpty(a.Lesson)) l = LedgerStore.AddLesson(new Lesson { title = e.title, lesson = a.Lesson, source = e.outcome == "failure" ? "failure" : e.outcome == "success" ? "success" : "manual", settlement = settlement, evidence = new List<string> { e.id }, tags = e.tags, importance = e.outcome == "failure" ? 95 : 85 });
      return new { entry = new { e.id, e.outcome, e.importance }, lesson = l == null ? null : new { l.id, l.timesConfirmed } };
    }
  }
  public class LedgerGetQ : Query<LedgerGetQ.In> {
    public class In { [Req] public string Id { get; set; } public string Settlement { get; set; } }
    public override string Name => "ledger.get"; public override string Description => "One ledger entry with full snapshot.";
    public override string[] Tags => new[] { "ledger" };
    protected override object Get(In a, BridgeContext c) => LedgerStore.Get(a.Settlement ?? GameState.Settlement(c), a.Id);
  }
  public class LedgerListQ : Query<LedgerListQ.In> {
    public class In {
      [OneOf("decision", "observation", "routine", "outcome", "gameover", "lesson", "plan", "aggregate")] public string Kind { get; set; }
      public string Tag { get; set; } [Bounds(0, 100)] public int? MinImportance { get; set; }
      [Doc("ISO timestamp; entries after it")] public string Since { get; set; }
      [OneOf("pending", "success", "partial", "failure", "unknown")] public string Outcome { get; set; }
      [Doc("substring search in title/reasoning/observed")] public string Text { get; set; }
      [Bounds(1, 500)] public int? Limit { get; set; } public bool? Snapshots { get; set; }
      [Doc("another settlement's ledger (see ledger.settlements)")] public string Settlement { get; set; }
    }
    public override string Name => "ledger.list"; public override string Description => "Filter this settlement's ledger (newest last). pendingOutcomes counts decisions still awaiting an observed outcome.";
    public override string[] Tags => new[] { "core", "ai", "ledger" };
    protected override object Get(In a, BridgeContext c) => LedgerStore.List(a.Settlement ?? GameState.Settlement(c), a.Kind, a.Tag, a.MinImportance ?? 0, a.Since, a.Outcome, a.Text, a.Limit ?? 50, a.Snapshots == true);
  }
  public class LedgerSettlementsQ : Query<NoInput> {
    public override string Name => "ledger.settlements"; public override string Description => "All settlements that have a ledger, with entry and game-over counts.";
    public override string[] Tags => new[] { "ledger" }; public override bool MainThread => false;
    protected override object Get(NoInput a, BridgeContext c) => LedgerStore.Settlements();
  }
  public class LessonsListQ : Query<LessonsListQ.In> {
    public class In { public string Tag { get; set; } [Bounds(0, 100)] public int? MinImportance { get; set; } [Bounds(1, 500)] public int? Limit { get; set; } }
    public override string Name => "lessons.list"; public override string Description => "Cross-game lessons, pinned and most important first. READ BEFORE PLAYING and after any game over.";
    public override string[] Tags => new[] { "core", "ai", "ledger" }; public override bool MainThread => false;
    protected override object Get(In a, BridgeContext c) => LedgerStore.Lessons(a.Tag, a.MinImportance ?? 0, a.Limit ?? 100);
  }
  public class LessonsAddA : GameAction<LessonsAddA.In> {
    public class In { [Req] public string Title { get; set; } [Req] public string Lesson { get; set; } [OneOf("gameover", "failure", "success", "manual", "human")] public string Source { get; set; }
      public List<string> Evidence { get; set; } public List<string> Tags { get; set; } [Bounds(0, 100)] public int? Importance { get; set; } public bool? Pinned { get; set; } }
    public override string Name => "lessons.add"; public override string Description => "Add a cross-game lesson (deduplicated by title; repeats raise timesConfirmed and importance).";
    public override string[] Tags => new[] { "ai", "ledger" };
    protected override object Run(In a, BridgeContext c, bool dry) {
      var l = new Lesson { title = a.Title, lesson = a.Lesson, source = a.Source ?? "manual", evidence = a.Evidence ?? new List<string>(), tags = a.Tags ?? new List<string>(), importance = a.Importance ?? 90, pinned = a.Pinned == true, settlement = GameState.Settlement(c) };
      if (dry) return new { validated = true };
      return LedgerStore.AddLesson(l);
    }
  }
}
