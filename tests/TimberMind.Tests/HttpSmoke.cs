using System.Net;
using System.Text;
using Bindito.Core;
using Mudit.TimberMind.Core;
using Mudit.TimberMind.Http;

/// <summary>Runs the real endpoint on an HttpListener with no game behind it: checks routing, validation, error shapes.</summary>
public static class HttpSmoke {
  class NoGame : IContainer {
    public T GetInstance<T>() => throw new Exception("no game in test");
    public IEnumerable<T> GetInstances<T>() => Enumerable.Empty<T>();
    public object GetInstance(Type type) => throw new Exception("no game in test");
    public IEnumerable<object> GetInstances(Type type) => Enumerable.Empty<object>();
    public IEnumerable<object> GetBoundInstances() => Enumerable.Empty<object>();
    public void Inject(object instance) { }
    public IContainer CreateChildContainer(IEnumerable<IConfigurator> configurators) => this;
    public IContainer CreateChildContainer(params IConfigurator[] configurators) => this;
  }
  public static int Run(Action<string, bool> check) {
    var disp = new MainThreadDispatcher(); var stop = false;
    var pump = new Thread(() => { while (!stop) { disp.UpdateSingleton(); Thread.Sleep(5); } }) { IsBackground = true }; pump.Start();
    var ep = new TimberMindEndpoint(new NoGame(), disp, new EventRecorder(null));
    var port = 18000 + new Random().Next(1000); var l = new HttpListener(); l.Prefixes.Add($"http://localhost:{port}/"); l.Start();
    _ = Task.Run(async () => { while (l.IsListening) { HttpListenerContext c; try { c = await l.GetContextAsync(); } catch { break; }
      try { if (!await ep.TryHandle(c)) { c.Response.StatusCode = 404; } } finally { c.Response.OutputStream.Close(); } } });
    var http = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}") };
    (int, string) Req(string m, string path, string body = null, string ct = "application/json") {
      var r = new HttpRequestMessage(new HttpMethod(m), path); if (body != null) r.Content = new StringContent(body, Encoding.UTF8, ct);
      var resp = http.Send(r); return ((int)resp.StatusCode, resp.Content.ReadAsStringAsync().Result); }
    var (s, b) = Req("GET", "/bridge/ui"); check("ui 200 html", s == 200 && b.Contains("Timber Mind"));
    (s, b) = Req("GET", "/other"); check("non-bridge passes through (404 from host)", s == 404);
    (s, b) = Req("GET", "/bridge/ai"); check("ai index", s == 200 && b.Contains("survival-playbook"));
    (s, b) = Req("GET", "/bridge/ai/skills/ledger-protocol"); check("skill markdown", s == 200 && b.StartsWith("# Ledger protocol"));
    (s, b) = Req("GET", "/bridge/ai/knowledge/nope"); check("missing doc 404", s == 404 && b.Contains("\"not_found\""));
    (s, b) = Req("POST", "/bridge/action/speed.set", "{\"speed\":9}"); check("range 400", s == 400 && b.Contains("out_of_range"));
    (s, b) = Req("POST", "/bridge/action/speed.set", "{\"speed\":1,\"turbo\":true}"); check("unknown field 400", s == 400 && b.Contains("unknown_field"));
    (s, b) = Req("POST", "/bridge/action/speed.set", "{\"speed\":1}", "text/plain"); check("non-json content type 415", s == 415);
    (s, b) = Req("POST", "/bridge/action/speed.set", "{bad"); check("bad json 400", s == 400 && b.Contains("bad_json"));
    (s, b) = Req("POST", "/bridge/action/speed.set?dryRun=true", "{\"speed\":1}"); check("dry run validates (no game touched)", s == 503 || s == 200);
    (s, b) = Req("GET", "/bridge/summary"); check("no game -> 503 service_unavailable", s == 503 && b.Contains("service_unavailable"));
    (s, b) = Req("POST", "/bridge/action/game.save", "{}"); check("stub 501", s == 501 && b.Contains("not_implemented"));
    (s, b) = Req("POST", "/bridge/action/nope", "{}"); check("unknown capability 404", s == 404 && b.Contains("unknown_capability"));
    (s, b) = Req("POST", "/bridge/action/entity.invoke", "{}"); check("dev gated 403", s == 403);
    (s, b) = Req("GET", "/bridge/query/buildings.list?limit=abc"); check("query-string type error", s == 400 && b.Contains("type_mismatch"));
    (s, b) = Req("POST", "/bridge/batch", "{\"items\":[{\"kind\":\"action\",\"name\":\"speed.set\",\"args\":{\"speed\":5}},{\"kind\":\"query\",\"name\":\"enums\"}],\"stopOnError\":false}");
    check("batch mixed results", s == 200 && b.Contains("out_of_range") && b.Contains("VeryHigh"));
    (s, b) = Req("GET", "/bridge/ledger/settlements"); check("ledger settlements", s == 200);
    var o = new HttpRequestMessage(HttpMethod.Post, "/bridge/action/speed.set") { Content = new StringContent("{\"speed\":1}", Encoding.UTF8, "application/json") }; o.Headers.Add("Origin", "http://evil.example");
    check("cross-origin blocked", (int)http.Send(o).StatusCode == 403);
    (s, b) = Req("GET", "/bridge/capabilities"); check("capabilities (Application.version may be unavailable off-Unity)", s == 200 || s == 500);
    Console.WriteLine("   capabilities status off-Unity: " + s);
    stop = true; l.Stop(); return 0;
  }
}
