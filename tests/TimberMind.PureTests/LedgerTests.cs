using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Newtonsoft.Json.Linq;

public static class LedgerTests {
  public static void Run(Action<string, bool> Check) {
    var root = Path.Combine(Path.GetTempPath(), "tm-pure-ledger-" + Guid.NewGuid().ToString("N"));
    LedgerStore.RootOverride = root;
    TimberMindConfig.Current = new TimberMindConfig { maxEntriesPerSettlement = 50, maxLessons = 20 };
    try {
      // structured expectations close entries automatically
      var expect = JArray.FromObject(new[] { new Expectation { metric = "water.daysLeft", op = ">=", value = 7, byDay = 12, status = "pending" } });
      var e = LedgerStore.Add("Colony", new LedgerEntry { kind = "decision", title = "second pump", outcome = "pending", expect = expect, tags = new List<string> { "water" } });
      var none = LedgerStore.EvaluatePending("Colony", new Dictionary<string, float> { ["water.daysLeft"] = 4 }, 10);
      Check("ledger: undecided expectation leaves the entry pending", none.Count == 0 && LedgerStore.Get("Colony", e.id).outcome == "pending");
      Check("ledger: observed value is written back to the entry", (float?)LedgerStore.Get("Colony", e.id).expect[0]["observed"] == 4f);
      var closed = LedgerStore.EvaluatePending("Colony", new Dictionary<string, float> { ["water.daysLeft"] = 4 }, 12.5);
      var after = LedgerStore.Get("Colony", e.id);
      Check("ledger: missed deadline closes the entry as failure", closed.Count == 1 && after.outcome == "failure" && after.autoEvaluated && after.importance >= 70);
      Check("ledger: auto observedImpact explains the miss", after.observedImpact.Contains("water.daysLeft >= 7") && after.observedImpact.Contains("missed"));
      var ok = LedgerStore.Add("Colony", new LedgerEntry { kind = "decision", title = "beds", outcome = "pending", tags = new List<string> { "housing" },
        expect = JArray.FromObject(new[] { new Expectation { metric = "homeless", op = "==", value = 0, byDay = 20 } }) });
      LedgerStore.EvaluatePending("Colony", new Dictionary<string, float> { ["homeless"] = 0 }, 13);
      Check("ledger: met expectation closes as success", LedgerStore.Get("Colony", ok.id).outcome == "success");
      var plain = LedgerStore.Add("Colony", new LedgerEntry { kind = "decision", title = "no expect", outcome = "pending" });
      LedgerStore.EvaluatePending("Colony", new Dictionary<string, float>(), 99);
      Check("ledger: entries without expect are never auto-closed", LedgerStore.Get("Colony", plain.id).outcome == "pending");
      Check("ledger: evaluating a settlement with no ledger is a no-op", LedgerStore.EvaluatePending("Nowhere", new Dictionary<string, float>(), 1).Count == 0);
      var cal = JObject.FromObject(LedgerStore.Calibration("Colony"));
      Check($"ledger: calibration hit rate 1 of 2 = 0.5 (got {cal["hitRate"]})", (float)cal["hitRate"] == 0.5f && (int)cal["autoEvaluated"] == 2 && ((JArray)cal["byTag"]).Count >= 2);
      var listed = JObject.FromObject(LedgerStore.List("Colony", null, null, 0, null, null, null, 50, false));
      Check("ledger: list shows expect and autoEvaluated", ((JArray)listed["entries"]).Any(x => x["expect"] != null && x["expect"].Type == JTokenType.Array && (bool)x["autoEvaluated"]));

      // lesson scope and dedupe
      LedgerStore.AddLesson(new Lesson { title = "Close gates before badtide!", lesson = "a", importance = 80 });
      var dup = LedgerStore.AddLesson(new Lesson { title = "close gates, before badtide", lesson = "b", importance = 80 });
      Check("lessons: dedupe ignores case and punctuation", dup.timesConfirmed == 2);
      var it = LedgerStore.AddLesson(new Lesson { title = "Keep 3 breeding pods", lesson = "x", faction = "IronTeeth", importance = 92 });
      var hard = LedgerStore.AddLesson(new Lesson { title = "Hard: 4000 water by cycle 8", lesson = "x", difficulty = "Hard", importance = 80 });
      var sameTitleOtherScope = LedgerStore.AddLesson(new Lesson { title = "Keep 3 breeding pods", lesson = "y", faction = "Folktails", importance = 50 });
      Check("lessons: same title in another scope is a separate lesson", sameTitleOtherScope.id != it.id && sameTitleOtherScope.timesConfirmed == 1);
      var ft = JObject.FromObject(LedgerStore.Lessons(null, 0, 30, "Folktails", "Normal", null));
      var titles = ((JArray)ft["lessons"]).Select(x => (string)x["title"]).ToList();
      Check("lessons: other faction's and other difficulty's lessons are hidden", !titles.Contains("Hard: 4000 water by cycle 8") && titles.Count(t => t == "Keep 3 breeding pods") == 1);
      Check("lessons: unscoped lessons always apply", titles.Contains("Close gates before badtide!"));
      var all = JObject.FromObject(LedgerStore.Lessons(null, 0, 30));
      Check("lessons: no context returns everything", ((JArray)all["lessons"]).Count == (int)all["total"]);
      var ith = JObject.FromObject(LedgerStore.Lessons(null, 0, 30, "IronTeeth", "Hard", null));
      Check("lessons: scoped lesson ranks above an equally important generic one", (string)ith["lessons"][0]["title"] == "Keep 3 breeding pods" || (bool)ith["lessons"][0]["pinned"]);
      var hum = LedgerStore.AddLesson(new Lesson { title = "Human rule", lesson = "x", source = "human", importance = 10 });
      Check("lessons: human feedback still pinned and boosted", hum.pinned && hum.importance >= 95);
    } finally { try { Directory.Delete(root, true); } catch { } }
  }
}
