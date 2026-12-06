using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mudit.TimberMind.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Timberborn.PlatformUtilities;

namespace Mudit.TimberMind.Ledger {
  public class LedgerEntry {
    public string id; public string ts; public string updated; public string settlement;
    public int? cycle; public int? day;
    public string kind; public int importance; public bool pinned;
    public string title; public string reasoning;
    public JToken snapshot; public JToken actions;
    public string expectedImpact; public string observedImpact; public string outcome;
    public List<string> tags = new List<string>();
    public JObject aggregate; // only for kind=aggregate
    public string clientId; // optional caller key; Add is a no-op if this id already exists
    /// <summary>Structured expectations [{metric, op, value, byDay}] the mod checks automatically (see Expectations).</summary>
    public JToken expect;
    public bool autoEvaluated;
  }
  public class Lesson {
    public string id; public string ts; public string updated; public string settlement;
    public string title; public string lesson; public string source; // gameover|failure|success|manual|human|aggregate
    public List<string> evidence = new List<string>(); public List<string> tags = new List<string>();
    public int importance = 90; public bool pinned; public int timesConfirmed = 1;
    public JObject aggregate;
    /// <summary>Optional scope. Empty = applies to every game. Lessons from another faction/difficulty are filtered out when the caller names its own.</summary>
    public string faction, difficulty, map;
  }
  class LedgerFile { public int version = 1; public string settlement; public List<LedgerEntry> entries = new List<LedgerEntry>(); }
  class LessonsFile { public int version = 1; public List<Lesson> lessons = new List<Lesson>(); }

  /// <summary>
  /// File-backed decision ledger per settlement + cross-game lessons. Bounded:
  /// when count > cap, the lowest-importance, oldest unpinned entries (then pinned non-gameover if needed)
  /// are folded into one "aggregate" entry until count is 90% of cap.
  /// </summary>
  public static class LedgerStore {
    public static readonly string[] Kinds = { "decision", "observation", "routine", "outcome", "gameover", "lesson", "plan", "aggregate" };
    public static readonly string[] Outcomes = { "pending", "success", "partial", "failure", "unknown" };
    static readonly object Lock = new object();
    /// <summary>Tests may override; otherwise &lt;UserDataFolder&gt;/BridgeLedger.</summary>
    public static string RootOverride;
    public static string Root => RootOverride ?? Path.Combine(UserDataFolder.Folder, "BridgeLedger");
    public static string LessonsPath => Path.Combine(Root, "lessons.json");

    public static string Safe(string settlement) {
      var s = new StringBuilder();
      foreach (var ch in string.IsNullOrWhiteSpace(settlement) ? "unnamed" : settlement.Trim())
        s.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == ' ' ? ch : '_');
      var r = s.ToString().Trim(); return r.Length == 0 ? "unnamed" : (r.Length > 80 ? r.Substring(0, 80) : r);
    }
    static string LedgerPath(string settlement) => Path.Combine(Root, Safe(settlement), "ledger.json");

    public static int DefaultImportance(string kind, string outcome) {
      switch (kind) {
        case "gameover": return 100; case "lesson": return 90; case "plan": return 50;
        case "decision": return outcome == "failure" ? 70 : 40; case "outcome": return outcome == "failure" ? 70 : 35;
        case "observation": return 20; case "routine": return 10; case "aggregate": return 15; default: return 30;
      }
    }

    static T Read<T>(string path) where T : new() {
      try { return File.Exists(path) ? (JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) ?? new T()) : new T(); }
      catch (Exception e) {
        try { File.Copy(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true); } catch { }
        UnityEngine.Debug.LogWarning($"[TimberMind] ledger file {path} unreadable ({e.Message}); backed up and starting fresh");
        return new T();
      }
    }
    static void Write(string path, object o) {
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      var tmp = path + ".tmp";
      File.WriteAllText(tmp, JsonConvert.SerializeObject(o, Formatting.Indented));
      if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
    }
    static string NewId(string prefix) => prefix + "-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);

    // ---------------- entries ----------------
    public static LedgerEntry Add(string settlement, LedgerEntry e, out bool reused) {
      reused = false;
      lock (Lock) {
        var f = Read<LedgerFile>(LedgerPath(settlement)); f.settlement = settlement;
        if (!string.IsNullOrEmpty(e.clientId)) {
          var existing = f.entries.FirstOrDefault(x => x.clientId == e.clientId);
          if (existing != null) { reused = true; return existing; }
        }
        e.id = NewId("e"); e.ts = DateTime.UtcNow.ToString("o"); e.updated = e.ts; e.settlement = settlement;
        if (e.kind == "gameover") e.pinned = true;
        if (e.importance <= 0) e.importance = DefaultImportance(e.kind, e.outcome);
        e.importance = Math.Max(0, Math.Min(100, e.importance));
        f.entries.Add(e);
        Compact(f, TimberMindConfig.Current.maxEntriesPerSettlement);
        Write(LedgerPath(settlement), f);
        return e;
      }
    }
    public static LedgerEntry Add(string settlement, LedgerEntry e) => Add(settlement, e, out _);

    public static LedgerEntry Update(string settlement, string id, Action<LedgerEntry> mutate) {
      lock (Lock) {
        var f = Read<LedgerFile>(LedgerPath(settlement));
        var e = f.entries.FirstOrDefault(x => x.id == id) ?? throw new BridgeException(404, "not_found", $"ledger entry {id} not found in '{settlement}'");
        mutate(e); e.updated = DateTime.UtcNow.ToString("o");
        if (e.outcome == "failure") e.importance = Math.Max(e.importance, 70);
        Write(LedgerPath(settlement), f);
        return e;
      }
    }

    public static LedgerEntry Get(string settlement, string id) {
      lock (Lock) return Read<LedgerFile>(LedgerPath(settlement)).entries.FirstOrDefault(x => x.id == id) ?? throw new BridgeException(404, "not_found", $"ledger entry {id} not found");
    }

    public static object List(string settlement, string kind, string tag, int minImportance, string since, string outcome, string text, int limit, bool includeSnapshots) {
      lock (Lock) {
        var f = Read<LedgerFile>(LedgerPath(settlement));
        IEnumerable<LedgerEntry> q = f.entries;
        if (!string.IsNullOrEmpty(kind)) q = q.Where(x => x.kind == kind);
        if (!string.IsNullOrEmpty(tag)) q = q.Where(x => x.tags != null && x.tags.Contains(tag));
        if (!string.IsNullOrEmpty(outcome)) q = q.Where(x => x.outcome == outcome);
        if (minImportance > 0) q = q.Where(x => x.importance >= minImportance);
        if (!string.IsNullOrEmpty(since)) q = q.Where(x => string.CompareOrdinal(x.ts, since) > 0);
        if (!string.IsNullOrEmpty(text)) q = q.Where(x => (x.title + " " + x.reasoning + " " + x.observedImpact).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
        var all = q.ToList();
        var page = all.Skip(Math.Max(0, all.Count - limit)).Select(x => includeSnapshots ? (object)x : Strip(x)).ToList();
        return new {
          settlement, path = LedgerPath(settlement), total = f.entries.Count, matched = all.Count, returned = page.Count,
          cap = TimberMindConfig.Current.maxEntriesPerSettlement,
          pendingOutcomes = f.entries.Count(x => x.outcome == "pending"),
          entries = page
        };
      }
    }
    static object Strip(LedgerEntry x) => new { x.id, x.ts, x.updated, x.cycle, x.day, x.kind, x.importance, x.pinned, x.title, x.reasoning, x.actions, x.expectedImpact, x.expect, x.autoEvaluated, x.observedImpact, x.outcome, x.tags, x.aggregate, hasSnapshot = x.snapshot != null && x.snapshot.Type != JTokenType.Null };

    public static object Settlements() {
      lock (Lock) {
        if (!Directory.Exists(Root)) return new object[0];
        return Directory.GetDirectories(Root).Where(d => File.Exists(Path.Combine(d, "ledger.json"))).Select(d => {
          var f = Read<LedgerFile>(Path.Combine(d, "ledger.json"));
          return new { settlement = f.settlement ?? Path.GetFileName(d), entries = f.entries.Count, gameovers = f.entries.Count(e => e.kind == "gameover"), last = f.entries.LastOrDefault()?.ts };
        }).ToArray();
      }
    }

    static double Age(string ts) => DateTime.TryParse(ts, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? (DateTime.UtcNow - t).TotalHours : 0;

    /// <summary>Fold lowest-importance, oldest entries into an aggregate until count &lt;= 90% of cap.</summary>
    static void Compact(LedgerFile f, int cap) {
      if (f.entries.Count <= cap) return;
      int target = (int)(cap * 0.9);
      int remove = f.entries.Count - target + 1; // +1 for the aggregate line we add
      var victims = f.entries.Where(x => !x.pinned && x.kind != "aggregate").OrderBy(x => x.importance).ThenBy(x => x.ts, StringComparer.Ordinal).Take(remove).ToList();
      if (victims.Count < remove) victims.AddRange(f.entries.Where(x => x.pinned && x.kind != "gameover" && x.kind != "aggregate").OrderBy(x => x.importance).ThenBy(x => x.ts, StringComparer.Ordinal).Take(remove - victims.Count));
      if (victims.Count < remove) victims.AddRange(f.entries.Where(x => x.kind == "aggregate").OrderBy(x => x.ts, StringComparer.Ordinal).Take(remove - victims.Count));
      if (victims.Count == 0) return;
      var set = new HashSet<LedgerEntry>(victims);
      // merge any aggregates among victims into the new one
      int count = 0; var kinds = new Dictionary<string, int>(); var outcomes = new Dictionary<string, int>(); var tags = new Dictionary<string, int>(); var titles = new List<string>();
      int? minCycle = null, maxCycle = null; string first = null, last = null;
      foreach (var v in victims.OrderBy(x => x.ts, StringComparer.Ordinal)) {
        if (v.kind == "aggregate" && v.aggregate != null) {
          count += (int?)v.aggregate["count"] ?? 0;
          Merge(kinds, v.aggregate["kinds"] as JObject); Merge(outcomes, v.aggregate["outcomes"] as JObject); Merge(tags, v.aggregate["tags"] as JObject);
          foreach (var t in (v.aggregate["sampleTitles"] as JArray) ?? new JArray()) if (titles.Count < 15) titles.Add(t.ToString());
          minCycle = MinN(minCycle, (int?)v.aggregate["fromCycle"]); maxCycle = MaxN(maxCycle, (int?)v.aggregate["toCycle"]);
        } else {
          count++; Inc(kinds, v.kind); Inc(outcomes, v.outcome ?? "none"); foreach (var t in v.tags ?? new List<string>()) Inc(tags, t);
          if (titles.Count < 15 && !string.IsNullOrEmpty(v.title)) titles.Add($"[{v.kind}/{v.outcome ?? "-"}] {v.title}");
          minCycle = MinN(minCycle, v.cycle); maxCycle = MaxN(maxCycle, v.cycle);
        }
        first = first ?? v.ts; last = v.ts;
      }
      f.entries.RemoveAll(set.Contains);
      var agg = new LedgerEntry {
        id = NewId("agg"), ts = last, updated = DateTime.UtcNow.ToString("o"), settlement = f.settlement, kind = "aggregate", importance = 15,
        title = $"Compacted {count} low-importance entries (cycles {minCycle?.ToString() ?? "?"}–{maxCycle?.ToString() ?? "?"})",
        outcome = null, cycle = maxCycle,
        aggregate = new JObject { ["count"] = count, ["from"] = first, ["to"] = last, ["fromCycle"] = minCycle, ["toCycle"] = maxCycle,
          ["kinds"] = JObject.FromObject(kinds), ["outcomes"] = JObject.FromObject(outcomes), ["tags"] = JObject.FromObject(tags.OrderByDescending(x => x.Value).Take(20).ToDictionary(x => x.Key, x => x.Value)), ["sampleTitles"] = new JArray(titles) }
      };
      // keep chronological order: insert aggregate where the oldest remaining entry newer than it sits
      int idx = f.entries.FindIndex(x => string.CompareOrdinal(x.ts, agg.ts) > 0);
      if (idx < 0) f.entries.Add(agg); else f.entries.Insert(idx, agg);
    }
    static void Inc(Dictionary<string, int> d, string k) { if (k == null) return; d[k] = d.TryGetValue(k, out var v) ? v + 1 : 1; }
    static void Merge(Dictionary<string, int> d, JObject o) { if (o == null) return; foreach (var p in o) d[p.Key] = (d.TryGetValue(p.Key, out var v) ? v : 0) + (int)p.Value; }
    static int? MinN(int? a, int? b) => a == null ? b : b == null ? a : Math.Min(a.Value, b.Value);
    static int? MaxN(int? a, int? b) => a == null ? b : b == null ? a : Math.Max(a.Value, b.Value);

    // ---------------- lessons (cross-game) ----------------
    public static Lesson AddLesson(Lesson l) {
      lock (Lock) {
        var f = Read<LessonsFile>(LessonsPath);
        var norm = LessonFilter.NormalizeTitle(l.title);
        var dup = f.lessons.FirstOrDefault(x => x.aggregate == null && LessonFilter.NormalizeTitle(x.title) == norm && SameScope(x, l));
        if (dup != null) {
          dup.timesConfirmed++; dup.updated = DateTime.UtcNow.ToString("o");
          dup.importance = Math.Min(100, Math.Max(dup.importance, l.importance) + 1);
          dup.pinned |= l.pinned || l.source == "gameover" || l.source == "human";
          if (l.source == "human") dup.importance = Math.Max(dup.importance, 95);
          if (!string.IsNullOrEmpty(l.lesson) && dup.lesson != l.lesson && (dup.lesson ?? "").Length < 1500) dup.lesson += "\n— also: " + l.lesson;
          foreach (var ev in l.evidence) if (!dup.evidence.Contains(ev)) dup.evidence.Add(ev);
          foreach (var t in l.tags) if (!dup.tags.Contains(t)) dup.tags.Add(t);
          if (!string.IsNullOrEmpty(l.settlement) && dup.settlement != null && !dup.settlement.Contains(l.settlement)) dup.settlement += ", " + l.settlement;
          Write(LessonsPath, f); return dup;
        }
        l.id = NewId("l"); l.ts = DateTime.UtcNow.ToString("o"); l.updated = l.ts;
        if (l.source == "gameover") { l.pinned = true; l.importance = Math.Max(l.importance, 100); }
        if (l.source == "human") { l.pinned = true; l.importance = Math.Max(l.importance, 95); }
        l.importance = Math.Max(0, Math.Min(100, l.importance));
        f.lessons.Add(l);
        CompactLessons(f, TimberMindConfig.Current.maxLessons);
        Write(LessonsPath, f); return l;
      }
    }

    static bool SameScope(Lesson a, Lesson b) =>
      string.Equals(a.faction ?? "", b.faction ?? "", StringComparison.OrdinalIgnoreCase) && string.Equals(a.difficulty ?? "", b.difficulty ?? "", StringComparison.OrdinalIgnoreCase) && string.Equals(a.map ?? "", b.map ?? "", StringComparison.OrdinalIgnoreCase);

    public static object Lessons(string tag, int minImportance, int limit, string faction = null, string difficulty = null, string map = null) {
      lock (Lock) {
        var f = Read<LessonsFile>(LessonsPath);
        var applicable = f.lessons.Where(x => LessonFilter.Applies(x.faction, x.difficulty, x.map, faction, difficulty, map)).ToList();
        var q = applicable.Where(x => (tag == null || x.tags.Contains(tag)) && x.importance >= minImportance)
          .OrderByDescending(x => x.pinned).ThenByDescending(x => x.importance + LessonFilter.Specificity(x.faction, x.difficulty, x.map, faction, difficulty, map)).ThenByDescending(x => x.timesConfirmed).ThenByDescending(x => x.updated, StringComparer.Ordinal).Take(limit).ToList();
        return new { path = LessonsPath, total = f.lessons.Count, applicable = applicable.Count, cap = TimberMindConfig.Current.maxLessons, returned = q.Count,
          context = new { faction, difficulty, map }, lessons = q };
      }
    }

    // ---------------- structured expectations ----------------
    public static List<Expectation> ParseExpect(JToken t) {
      if (t == null || t.Type != JTokenType.Array) return null;
      try { return t.ToObject<List<Expectation>>(); } catch { return null; }
    }

    /// <summary>Check every pending entry that has structured expectations; close the ones that are decided. Returns what changed.</summary>
    public static List<object> EvaluatePending(string settlement, IDictionary<string, float> metrics, double dayNumber) {
      var changed = new List<object>();
      lock (Lock) {
        var path = LedgerPath(settlement);
        if (!File.Exists(path)) return changed;
        var f = Read<LedgerFile>(path); bool dirty = false;
        foreach (var e in f.entries.Where(x => x.outcome == "pending" && x.expect != null)) {
          var list = ParseExpect(e.expect); if (list == null || list.Count == 0) continue;
          var before = e.expect.ToString(Formatting.None);
          var outcome = Expectations.Evaluate(list, metrics, dayNumber);
          e.expect = JArray.FromObject(list);
          if (e.expect.ToString(Formatting.None) != before) dirty = true;
          if (outcome == null) continue;
          e.outcome = outcome; e.autoEvaluated = true; e.updated = DateTime.UtcNow.ToString("o"); dirty = true;
          var auto = "auto (day " + Math.Round(dayNumber, 1) + "): " + Expectations.Describe(list);
          e.observedImpact = string.IsNullOrEmpty(e.observedImpact) ? auto : e.observedImpact + " | " + auto;
          if (outcome == "failure") e.importance = Math.Max(e.importance, 70);
          changed.Add(new { e.id, e.title, outcome, observed = auto });
        }
        if (dirty) Write(path, f);
      }
      return changed;
    }

    /// <summary>How often decisions met their expectations, per tag (worst first).</summary>
    public static object Calibration(string settlement) {
      lock (Lock) {
        var f = Read<LedgerFile>(LedgerPath(settlement));
        var decided = f.entries.Where(x => x.kind == "decision" || x.kind == "plan").ToList();
        var rows = Core.Calibration.ByTag(decided.Select(x => ((IEnumerable<string>)x.tags, x.outcome ?? "unknown")));
        int n = decided.Count(x => x.outcome == "success" || x.outcome == "partial" || x.outcome == "failure");
        float hit = n == 0 ? 0f : (float)Math.Round((decided.Count(x => x.outcome == "success") + 0.5f * decided.Count(x => x.outcome == "partial")) / n, 2);
        return new { settlement, decisions = decided.Count, decidedOutcomes = n, hitRate = hit, autoEvaluated = decided.Count(x => x.autoEvaluated),
          withExpect = decided.Count(x => x.expect != null), byTag = rows,
          worstMisses = decided.Where(x => x.outcome == "failure").OrderByDescending(x => x.ts, StringComparer.Ordinal).Take(5).Select(x => new { x.id, x.title, x.expectedImpact, x.observedImpact }).ToList(),
          note = "Low hit rates mark the categories where your predictions are poor: be more conservative there." };
      }
    }

    static void CompactLessons(LessonsFile f, int cap) {
      if (f.lessons.Count <= cap) return;
      int remove = f.lessons.Count - (int)(cap * 0.9) + 1;
      var victims = f.lessons.Where(x => !x.pinned && x.aggregate == null).OrderBy(x => x.importance).ThenBy(x => x.timesConfirmed).ThenBy(x => x.updated, StringComparer.Ordinal).Take(remove).ToList();
      if (victims.Count < remove) victims.AddRange(f.lessons.Where(x => x.pinned && x.aggregate == null).OrderBy(x => x.timesConfirmed).ThenBy(x => x.updated, StringComparer.Ordinal).Take(remove - victims.Count));
      if (victims.Count < remove) victims.AddRange(f.lessons.Where(x => x.aggregate != null).Take(remove - victims.Count));
      if (victims.Count == 0) return;
      var set = new HashSet<Lesson>(victims);
      int count = 0; var lines = new List<string>();
      foreach (var v in victims) {
        if (v.aggregate != null) { count += (int?)v.aggregate["count"] ?? 0; foreach (var t in (v.aggregate["titles"] as JArray) ?? new JArray()) if (lines.Count < 40) lines.Add(t.ToString()); }
        else { count++; if (lines.Count < 40) lines.Add(v.title); }
      }
      f.lessons.RemoveAll(set.Contains);
      f.lessons.Add(new Lesson { id = NewId("lagg"), ts = DateTime.UtcNow.ToString("o"), updated = DateTime.UtcNow.ToString("o"), source = "aggregate", importance = 30,
        title = $"Compacted {count} older/lower-value lessons", lesson = "One-line summaries: " + string.Join(" | ", lines),
        aggregate = new JObject { ["count"] = count, ["titles"] = new JArray(lines) } });
    }
  }
}
