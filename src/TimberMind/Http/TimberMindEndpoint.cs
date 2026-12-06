using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Ledger;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Timberborn.HttpApiSystem;
using UnityEngine;

namespace Mudit.TimberMind.Http {
  /// <summary>Routes /bridge/* on the vanilla HttpApi listener. Every request is fully guarded: nothing can escape into the game.</summary>
  public class TimberMindEndpoint : IHttpApiEndpoint {
    public const string Prefix = "/bridge";
    readonly BridgeContext _ctx;
    readonly MainThreadDispatcher _dispatcher;
    readonly EventRecorder _events;
    public TimberMindEndpoint(Bindito.Core.IContainer container, MainThreadDispatcher dispatcher, EventRecorder events) {
      _dispatcher = dispatcher; _events = events;
      _ctx = new BridgeContext(container);
      try { _ctx.Registry = new CapabilityRegistry(); } catch (Exception e) { Debug.LogException(e); }
    }

    public async Task<bool> TryHandle(HttpListenerContext http) {
      string path;
      try { path = http.Request.Url.AbsolutePath.TrimEnd('/'); } catch { return false; }
      if (path != Prefix && !path.StartsWith(Prefix + "/", StringComparison.Ordinal)) return false;
      try {
        await Route(http, path.Substring(Prefix.Length));
      } catch (Exception e) {
        try { await Error(http, e); } catch { }
      }
      return true;
    }

    async Task Error(HttpListenerContext http, Exception e) {
      while (e is AggregateException ae && ae.InnerException != null) e = ae.InnerException;
      if (e is System.Reflection.TargetInvocationException tie && tie.InnerException != null) e = tie.InnerException;
      var be = e as BridgeException;
      if (be == null) Debug.LogWarning("[TimberMind] " + e);
      var status = be?.Status ?? (e is JsonException ? 400 : 500);
      var code = be?.Code ?? (e is JsonException ? "bad_json" : "game_exception");
      await Json(http, status, new { ok = false, error = new { status, code, message = e.Message, details = be?.Details } });
    }

    static Task Json(HttpListenerContext http, int status, object o) {
      var pretty = http.Request.QueryString["pretty"] == "true";
      return HttpUtil.Write(http, status, "application/json", Core.Json.Ser(o, pretty));
    }

    void Guard(HttpListenerRequest req) {
      var origin = req.Headers["Origin"];
      if (!string.IsNullOrEmpty(origin) && !(origin.StartsWith("http://localhost") || origin.StartsWith("http://127.0.0.1")))
        throw new BridgeException(403, "forbidden_origin", "cross-origin requests are not allowed");
      var token = TimberMindConfig.Current.token;
      if (!string.IsNullOrEmpty(token) && (req.Headers["X-TimberMind-Token"] ?? req.QueryString["token"]) != token)
        throw new BridgeException(401, "unauthorized", "missing or wrong X-TimberMind-Token");
      if (req.HttpMethod == "POST" || req.HttpMethod == "PATCH") {
        var ct = req.ContentType ?? "";
        if (req.HasEntityBody && !ct.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
          throw new BridgeException(415, "unsupported_media_type", "send Content-Type: application/json");
      }
    }

    async Task<JObject> Body(HttpListenerRequest req) {
      var s = await HttpUtil.ReadBody(req);
      if (string.IsNullOrWhiteSpace(s)) return new JObject();
      JToken t;
      try { t = JToken.Parse(s); } catch (JsonException e) { throw new BridgeException(400, "bad_json", "invalid JSON: " + e.Message); }
      if (!(t is JObject o)) throw new BridgeException(400, "type_mismatch", "body must be a JSON object");
      return o;
    }

    async Task Route(HttpListenerContext http, string sub) {
      var req = http.Request; var m = req.HttpMethod; var q = HttpUtil.Query(req);
      if (sub == "/ui" || sub == "/ui/index.html") { await HttpUtil.Write(http, 200, "text/html", ResourceStore.Text("ui/index.html") ?? "<h1>Timber Mind: UI resource missing</h1>"); return; }
      Guard(req);
      if (_ctx.Registry == null) throw new BridgeException(503, "registry_failed", "capability registry failed to build; see Player.log");
      var seg = sub.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
      var head = seg.Length > 0 ? seg[0] : "";
      bool dry = q.TryGetValue("dryRun", out var dr) && (dr == "true" || dr == "1");

      switch (head) {
        case "":
          await Json(http, 200, new { ok = true, mod = "Timber Mind", ui = "/bridge/ui", ai = "/bridge/ai", capabilities = "/bridge/capabilities", summary = "/bridge/summary" }); return;
        case "capabilities":
          await Json(http, 200, _ctx.Registry.DescribeAll(Get(q, "kind"), Get(q, "tag"), Get(q, "implemented") != "true")); return;
        case "summary":
          await Invoke(http, "summary", CapabilityKind.Query, Schema.FromQuery(q, Schema.For(typeof(NoInput))), false, q); return;
        case "query":
          Need(seg, 2);
          var qc = _ctx.Registry.Find(seg[1], CapabilityKind.Query);
          var qargs = m == "POST" ? await Body(req) : Schema.FromQuery(q, SchemaOf(qc));
          await Invoke(http, seg[1], CapabilityKind.Query, qargs, false, q); return;
        case "action":
          Need(seg, 2); Method(m, "POST");
          var ab = await Body(req);
          if (ab["dryRun"]?.Type == JTokenType.Boolean) { dry |= (bool)ab["dryRun"]; ab.Remove("dryRun"); }
          await Invoke(http, seg[1], CapabilityKind.Action, ab, dry, q); return;
        case "batch":
          Method(m, "POST"); await Json(http, 200, await Batch(await Body(req), dry)); return;
        case "events":
          long.TryParse(Get(q, "since") ?? "0", out var since); int.TryParse(Get(q, "limit") ?? "200", out var lim);
          await Json(http, 200, new { ok = true, result = _events.Since(since, Math.Max(1, Math.Min(1000, lim))) }); return;
        case "ledger":
          await LedgerRoute(http, seg, m, q); return;
        case "ai":
          await AiRoute(http, seg, m, q); return;
        case "config":
          if (m == "POST" && Get(q, "reload") == "true") TimberMindConfig.Reload();
          var c = TimberMindConfig.Current;
          await Json(http, 200, new { ok = true, result = new { path = TimberMindConfig.FilePath, c.autoStartHttpApi, c.allowDev, tokenSet = !string.IsNullOrEmpty(c.token), c.maxEntriesPerSettlement, c.maxLessons, c.mainThreadTimeoutMs, c.maxBatchItems, c.watchdog, c.watchdogPauseOnCritical, c.watchdogSlowSpeed, c.hazardReviews, c.autoEvaluateExpectations, c.difficulty, c.reserveMargin } }); return;
      }
      throw new BridgeException(404, "unknown_route", $"no route {m} {Prefix}{sub}", new[] { "/bridge/ui", "/bridge/capabilities", "/bridge/summary", "/bridge/query/{name}", "/bridge/action/{name}", "/bridge/batch", "/bridge/events", "/bridge/ledger", "/bridge/ai" });
    }

    async Task LedgerRoute(HttpListenerContext http, string[] seg, string m, Dictionary<string, string> q) {
      var req = http.Request;
      var a = seg.Length > 1 ? seg[1] : "";
      if (a == "" && m == "GET") { await Invoke(http, "ledger.list", CapabilityKind.Query, Schema.FromQuery(q, SchemaOf("ledger.list")), false, q); return; }
      if (a == "entry" && seg.Length == 2 && m == "POST") { await Invoke(http, "ledger.add", CapabilityKind.Action, await Body(req), false, q); return; }
      if (a == "entry" && seg.Length == 3) {
        if (m == "PATCH" || m == "POST") { var b = await Body(req); b["id"] = seg[2]; await Invoke(http, "ledger.update", CapabilityKind.Action, b, false, q); return; }
        if (m == "GET") { await Invoke(http, "ledger.get", CapabilityKind.Query, new JObject { ["id"] = seg[2] }, false, q); return; }
      }
      if (a == "lessons" && m == "GET") { await Invoke(http, "lessons.list", CapabilityKind.Query, Schema.FromQuery(q, SchemaOf("lessons.list")), false, q); return; }
      if (a == "lessons" && m == "POST") { await Invoke(http, "lessons.add", CapabilityKind.Action, await Body(req), false, q); return; }
      if (a == "settlements" && m == "GET") { await Invoke(http, "ledger.settlements", CapabilityKind.Query, new JObject(), false, q); return; }
      throw new BridgeException(404, "unknown_route", $"no ledger route {m} {string.Join("/", seg)}", new[] { "GET /bridge/ledger", "POST /bridge/ledger/entry", "PATCH /bridge/ledger/entry/{id}", "GET /bridge/ledger/entry/{id}", "GET|POST /bridge/ledger/lessons", "GET /bridge/ledger/settlements" });
    }

    async Task AiRoute(HttpListenerContext http, string[] seg, string m, Dictionary<string, string> q) {
      var a = seg.Length > 1 ? seg[1] : "";
      var name = seg.Length > 2 ? string.Join("/", seg.Skip(2)) : null;
      switch (a) {
        case "":
          await Json(http, 200, new {
            ok = true, mod = "Timber Mind",
            start = new[] { "1. GET /bridge/ai/skills/start-here (protocol)", "2. GET /bridge/ai/lessons?faction=&difficulty= (cross-game lessons: ALWAYS read before playing)", "3. GET /bridge/query/turn.status (one call per decision loop)", "4. GET /bridge/ai/capabilities", "5. decide -> POST /bridge/action/{name}?dryRun=true -> POST for real -> POST /bridge/ledger/entry (with expect)" },
            skills = ResourceStore.List("skills"), knowledge = ResourceStore.List("knowledge"),
            routes = new { capabilities = "/bridge/ai/capabilities", skills = "/bridge/ai/skills/{name}", knowledge = "/bridge/ai/knowledge/{name}", ledger = "/bridge/ai/ledger", lessons = "/bridge/ai/lessons", query = "/bridge/query/{name}", action = "/bridge/action/{name}", batch = "/bridge/batch", events = "/bridge/events?since=" }
          }); return;
        case "capabilities":
          await Json(http, 200, _ctx.Registry.DescribeAll(Get(q, "kind"), Get(q, "tag"), Get(q, "implemented") != "true")); return;
        case "skills": case "knowledge":
          if (name == null) { await Json(http, 200, new { ok = true, result = ResourceStore.Index(a) }); return; }
          var md = ResourceStore.Text($"{a}/{name.Replace(".md", "")}.md");
          if (md == null) throw new BridgeException(404, "not_found", $"no {a} document '{name}'", ResourceStore.List(a));
          await HttpUtil.Write(http, 200, Get(q, "format") == "json" ? "application/json" : "text/markdown", Get(q, "format") == "json" ? Core.Json.Ser(new { ok = true, name, markdown = md }) : md); return;
        case "ledger": await LedgerRoute(http, new[] { "ledger" }.Concat(seg.Skip(2)).ToArray(), m, q); return;
        case "lessons": await LedgerRoute(http, new[] { "ledger", "lessons" }, m, q); return;
      }
      throw new BridgeException(404, "unknown_route", "unknown /bridge/ai route", new[] { "/bridge/ai", "/bridge/ai/capabilities", "/bridge/ai/skills[/name]", "/bridge/ai/knowledge[/name]", "/bridge/ai/ledger", "/bridge/ai/lessons" });
    }

    async Task<object> Batch(JObject body, bool dry) {
      var items = body["items"] as JArray ?? throw new BridgeException(400, "missing_field", "batch needs items: [{kind,name,args}]");
      foreach (var p in body.Properties()) if (p.Name != "items" && p.Name != "stopOnError" && p.Name != "dryRun") throw new BridgeException(400, "unknown_field", $"unknown batch field '{p.Name}'");
      if (items.Count > TimberMindConfig.Current.maxBatchItems) throw new BridgeException(400, "out_of_range", $"max {TimberMindConfig.Current.maxBatchItems} items per batch");
      bool stop = body["stopOnError"]?.Type != JTokenType.Boolean || (bool)body["stopOnError"];
      if (body["dryRun"]?.Type == JTokenType.Boolean) dry |= (bool)body["dryRun"];
      var results = new List<object>(); bool allOk = true;
      for (int i = 0; i < items.Count; i++) {
        if (!(items[i] is JObject it)) { results.Add(new { index = i, ok = false, error = new { code = "type_mismatch", message = "item must be an object" } }); allOk = false; if (stop) break; continue; }
        var kindStr = it["kind"]?.ToString() ?? "action"; var name = it["name"]?.ToString();
        var args = it["args"] as JObject ?? new JObject();
        try {
          if (kindStr != "query" && kindStr != "action") throw new BridgeException(400, "bad_enum", "kind must be query|action");
          var r = await Execute(name, kindStr == "query" ? CapabilityKind.Query : CapabilityKind.Action, args, dry || (it["dryRun"]?.Type == JTokenType.Boolean && (bool)it["dryRun"]));
          results.Add(new { index = i, name, ok = true, result = r });
        } catch (Exception e) {
          while (e is AggregateException ae && ae.InnerException != null) e = ae.InnerException;
          var be = e as BridgeException; allOk = false;
          results.Add(new { index = i, name, ok = false, error = new { status = be?.Status ?? 500, code = be?.Code ?? "game_exception", message = e.Message, details = be?.Details } });
          if (stop) break;
        }
      }
      return new { ok = allOk, dryRun = dry, results };
    }

    JObject SchemaOf(string name) => SchemaOf(_ctx.Registry.Find(name));
    static JObject SchemaOf(ICapability c) => c.InputType == typeof(JObject) ? new JObject { ["type"] = "object", ["additionalProperties"] = true } : Schema.For(c.InputType);

    async Task Invoke(HttpListenerContext http, string name, CapabilityKind kind, JObject args, bool dry, Dictionary<string, string> q) {
      var result = await Execute(name, kind, args, dry);
      var tok = result == null ? JValue.CreateNull() : JToken.FromObject(result, Core.Json.Serializer);
      if (q.TryGetValue("fields", out var f) && !string.IsNullOrWhiteSpace(f)) tok = Project(tok, f.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
      await Json(http, 200, new { ok = true, dryRun = dry, result = tok });
    }

    /// <summary>The single execution path shared by HTTP routes, batch and (via the same registry) the console and AI.</summary>
    public async Task<object> Execute(string name, CapabilityKind kind, JObject args, bool dry) {
      var cap = _ctx.Registry.Find(name, kind);
      if (!cap.Implemented) cap.Execute(args, _ctx, dry); // throws 501
      var errs = Schema.Validate(args ?? new JObject(), SchemaOf(cap));
      if (errs.Count > 0) throw new BridgeException(400, errs[0]["code"].ToString(), $"invalid input for '{name}': {errs[0]["message"]} at {errs[0]["path"]}", errs);
      if (dry && kind == CapabilityKind.Action && !cap.SupportsDryRun)
        return new { validated = true, executed = false, note = $"'{name}' has no deep dry-run; input passed validation only." };
      if (!cap.MainThread) return cap.Execute(args, _ctx, dry);
      return await _dispatcher.Run(() => cap.Execute(args, _ctx, dry), TimberMindConfig.Current.mainThreadTimeoutMs);
    }

    static JToken Project(JToken t, string[] fields) {
      if (t is JArray arr) return new JArray(arr.Select(x => Project(x, fields)));
      if (!(t is JObject o)) return t;
      var r = new JObject();
      foreach (var f in fields) {
        var tok = o.SelectToken(f);
        if (tok == null && o["items"] is JArray) return new JObject(o.Properties().Select(p => p.Name == "items" ? new JProperty("items", Project(p.Value, fields)) : p));
        if (tok != null) r[f] = tok;
      }
      return r;
    }

    static string Get(Dictionary<string, string> q, string k) => q.TryGetValue(k, out var v) ? v : null;
    static void Need(string[] seg, int n) { if (seg.Length < n) throw new BridgeException(400, "missing_name", "capability name missing in path"); }
    static void Method(string m, string want) { if (m != want) throw new BridgeException(405, "method_not_allowed", $"use {want}"); }
  }
}
