using System;
using System.Collections.Generic;
using System.Linq;
using Bindito.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.TemplateSystem;
using Timberborn.EntityNaming;
using Timberborn.BlockSystem;

namespace Mudit.TimberMind.Core {
  /// <summary>Lazy, fault-tolerant access to game services (a missing binding only breaks the capability that needs it).</summary>
  public class BridgeContext {
    readonly IContainer _container;
    readonly Dictionary<Type, object> _cache = new Dictionary<Type, object>();
    public CapabilityRegistry Registry { get; internal set; }
    /// <summary>Per-game-session scratch cache (e.g. preview placers). Main thread only.</summary>
    public readonly Dictionary<string, object> SessionCache = new Dictionary<string, object>();
    public BridgeContext(IContainer container) { _container = container; }

    public T Get<T>() where T : class {
      lock (_cache) {
        if (_cache.TryGetValue(typeof(T), out var o)) return (T)o;
        try { o = _container.GetInstance<T>(); }
        catch (Exception e) { throw new BridgeException(503, "service_unavailable", $"Game service {typeof(T).Name} unavailable: {e.Message}"); }
        if (o == null) throw new BridgeException(503, "service_unavailable", $"Game service {typeof(T).Name} unavailable");
        _cache[typeof(T)] = o; return (T)o;
      }
    }
    public T TryGet<T>() where T : class { try { return Get<T>(); } catch { return null; } }
    public IEnumerable<T> GetAll<T>() where T : class { try { return _container.GetInstances<T>(); } catch { return Enumerable.Empty<T>(); } }

    public EntityComponent Entity(string id) {
      if (!Guid.TryParse(id, out var g)) throw new BridgeException(400, "bad_id", $"'{id}' is not a valid entity id");
      var e = Get<EntityRegistry>().GetEntity(g);
      if (e == null || e.Deleted) throw new BridgeException(404, "not_found", $"entity {id} not found");
      return e;
    }
    public T Comp<T>(string id) where T : class {
      var e = Entity(id); var c = e.GetComponent<T>();
      if (c == null) throw new BridgeException(409, "wrong_entity", $"entity {id} ({TemplateName(e)}) has no {typeof(T).Name}");
      return c;
    }
    public IEnumerable<EntityComponent> Entities() => Get<EntityRegistry>().Entities.Where(e => e && !e.Deleted);

    public static string TemplateName(BaseComponent c) { try { return c.GetComponent<TemplateSpec>()?.TemplateName ?? c.Name; } catch { return null; } }
    public static string DisplayName(BaseComponent c) {
      try { var n = c.GetComponent<NamedEntity>(); if (n != null && !string.IsNullOrEmpty(n.EntityName)) return n.EntityName; } catch { }
      try { return c.GetComponent<LabeledEntity>()?.DisplayName; } catch { return null; }
    }
    public static string Id(BaseComponent c) { try { return c?.GetComponent<EntityComponent>()?.EntityId.ToString(); } catch { return null; } }
    public static object Ref(BaseComponent c) => c ? new { id = Id(c), template = TemplateName(c), name = DisplayName(c) } : null;
    public static int[] Coords(BaseComponent c) { var b = c?.GetComponent<BlockObject>(); return b ? new[] { b.Coordinates.x, b.Coordinates.y, b.Coordinates.z } : null; }
  }
}
