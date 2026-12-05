using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mudit.TimberMind.Core {
  public class CapabilityRegistry {
    readonly Dictionary<string, ICapability> _caps = new Dictionary<string, ICapability>(StringComparer.Ordinal);
    public IReadOnlyCollection<ICapability> All => _caps.Values;

    public CapabilityRegistry() {
      Type[] types;
      try { types = typeof(CapabilityRegistry).Assembly.GetTypes(); }
      catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); Debug.LogWarning("[TimberMind] some capability types failed to load: " + e.LoaderExceptions.FirstOrDefault()?.Message); }
      foreach (var t in types) {
        if (t.IsAbstract || t.IsInterface || !typeof(ICapability).IsAssignableFrom(t) || t == typeof(StubCapability)) continue;
        if (t.GetCustomAttribute<HiddenCapabilityAttribute>() != null || t.GetConstructor(Type.EmptyTypes) == null) continue;
        try { Add((ICapability)Activator.CreateInstance(t)); } catch (Exception e) { Debug.LogWarning($"[TimberMind] capability {t.Name} failed: {e.Message}"); }
      }
      foreach (var s in Stubs.All) if (!_caps.ContainsKey(s.Name)) _caps[s.Name] = s;
    }
    void Add(ICapability c) { if (_caps.ContainsKey(c.Name)) Debug.LogWarning("[TimberMind] duplicate capability " + c.Name); _caps[c.Name] = c; }

    public ICapability Find(string name, CapabilityKind? kind = null) {
      if (!_caps.TryGetValue(name ?? "", out var c) || (kind.HasValue && c.Kind != kind.Value))
        throw new BridgeException(404, "unknown_capability", $"unknown {(kind?.ToString().ToLower() ?? "capability")} '{name}'",
          _caps.Values.Where(x => !kind.HasValue || x.Kind == kind).Select(x => x.Name).OrderBy(x => x).ToArray());
      if (c.Dev && !TimberMindConfig.Current.allowDev) throw new BridgeException(403, "dev_disabled", $"'{name}' is a dev capability; set allowDev in config.json");
      return c;
    }

    public JObject Describe(ICapability c) {
      var schema = c.InputType == typeof(JObject) ? new JObject { ["type"] = "object", ["additionalProperties"] = true } : Schema.For(c.InputType);
      var ex = c.Example != null ? JToken.FromObject(c.Example, Json.Serializer) : Schema.ExampleFor(schema);
      return new JObject {
        ["name"] = c.Name, ["kind"] = c.Kind.ToString().ToLower(), ["description"] = c.Description,
        ["tags"] = new JArray(c.Tags), ["cost"] = c.Cost, ["implemented"] = c.Implemented, ["supportsDryRun"] = c.SupportsDryRun,
        ["dev"] = c.Dev, ["mainThread"] = c.MainThread, ["input"] = schema, ["example"] = ex,
        ["output"] = c.OutputShape != null ? JToken.FromObject(c.OutputShape) : null,
        ["route"] = c.Kind == CapabilityKind.Query ? $"GET|POST /bridge/query/{c.Name}" : $"POST /bridge/action/{c.Name}",
      };
    }

    public JObject DescribeAll(string kind = null, string tag = null, bool includeStubs = true) {
      var allow = TimberMindConfig.Current.allowDev;
      var list = _caps.Values.Where(c => (allow || !c.Dev) && (includeStubs || c.Implemented)
        && (kind == null || c.Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase))
        && (tag == null || c.Tags.Contains(tag))).OrderBy(c => c.Kind).ThenBy(c => c.Name).Select(Describe);
      var arr = new JArray(list);
      return new JObject {
        ["mod"] = "Timber Mind", ["id"] = "Mudit.TimberMind", ["version"] = typeof(CapabilityRegistry).Assembly.GetName().Version.ToString(3),
        ["gameVersion"] = Application.version,
        ["counts"] = new JObject { ["queries"] = arr.Count(x => (string)x["kind"] == "query"), ["actions"] = arr.Count(x => (string)x["kind"] == "action"), ["implemented"] = arr.Count(x => (bool)x["implemented"]) },
        ["routes"] = new JObject {
          ["query"] = "GET /bridge/query/{name}?param=value  |  POST /bridge/query/{name} {json}",
          ["action"] = "POST /bridge/action/{name}[?dryRun=true] {json}",
          ["batch"] = "POST /bridge/batch {\"items\":[{\"kind\":\"query\",\"name\":\"summary\",\"args\":{}}],\"stopOnError\":true,\"dryRun\":false}",
          ["fields"] = "?fields=a,b.c projects the result (queries)",
          ["errors"] = "{ok:false,error:{status,code,message,details}}  codes: unknown_field,type_mismatch,bad_enum,out_of_range,missing_field,bad_id,not_found,wrong_entity,invalid_state,not_implemented,game_exception,timeout"
        },
        ["capabilities"] = arr
      };
    }
  }
}
