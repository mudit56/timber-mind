using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.SingletonSystem;
using Timberborn.HazardousWeatherSystem;
using Timberborn.TimeSystem;
using Timberborn.GameCycleSystem;
using Timberborn.GameOver;
using Timberborn.BlockSystem;
using Timberborn.EntitySystem;

namespace Mudit.TimberMind.Core {
  /// <summary>Ring buffer of notable game events for /bridge/events?since=seq.</summary>
  public class EventRecorder : ILoadableSingleton {
    readonly EventBus _bus;
    public class Ev { public long seq; public string type; public string ts; public object data; }
    readonly LinkedList<Ev> _ring = new LinkedList<Ev>();
    long _seq;
    const int Max = 1000;
    public EventRecorder(EventBus bus) { _bus = bus; }
    public void Load() { _bus.Register(this); Add("game.loaded", null); }

    public void Add(string type, object data) {
      lock (_ring) {
        _seq++;
        _ring.AddLast(new Ev { seq = _seq, type = type, ts = DateTime.UtcNow.ToString("o"), data = data });
        while (_ring.Count > Max) _ring.RemoveFirst();
      }
    }
    public List<Ev> SinceList(long since, int limit, out long latest) {
      lock (_ring) {
        latest = _seq;
        var items = _ring.Where(x => x.seq > since).ToList();
        return items.Skip(Math.Max(0, items.Count - limit)).ToList();
      }
    }
    public object Since(long since, int limit) {
      lock (_ring) {
        var items = _ring.Where(x => x.seq > since).ToList();
        return new { latest = _seq, events = items.Skip(Math.Max(0, items.Count - limit)).ToList() };
      }
    }

    [OnEvent] public void OnHazardStarted(HazardousWeatherStartedEvent e) => Add("hazard.started", new { hazard = e.HazardousWeather?.GetType().Name });
    [OnEvent] public void OnHazardEnded(HazardousWeatherEndedEvent e) => Add("hazard.ended", new { hazard = e.HazardousWeather?.GetType().Name });
    [OnEvent] public void OnCycleStarted(CycleStartedEvent e) => Add("cycle.started", new { cycle = e.Cycle });
    [OnEvent] public void OnDayStarted(DaytimeStartEvent e) => Add("day.started", null);
    [OnEvent] public void OnGameOver(GameOverEvent e) => Add("game.over", new { hint = "Record a ledger entry kind=gameover with the cause, then add a lesson." });
    [OnEvent] public void OnEntityCreated(EntityInitializedEvent e) { if (e.Entity && e.Entity.GetComponent<BlockObject>()) Add("entity.created", BridgeContext.Ref(e.Entity)); }
    [OnEvent] public void OnEntityDeleted(EntityDeletedEvent e) { if (e.Entity && e.Entity.GetComponent<BlockObject>()) Add("entity.deleted", BridgeContext.Ref(e.Entity)); }
  }
}
