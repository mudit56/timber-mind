using System;
using System.Collections.Generic;
using System.Linq;

namespace Mudit.TimberMind.Core {
  /// <summary>Time series of one stock, sampled in game days. Net change per day by least squares over a window.</summary>
  public sealed class StockSeries {
    readonly List<(double day, float value)> _s = new List<(double, float)>();
    public int MaxSamples { get; }
    public StockSeries(int maxSamples = 24 * 8) { MaxSamples = Math.Max(4, maxSamples); }
    public int Count => _s.Count;
    public IReadOnlyList<(double day, float value)> Samples => _s;

    public void Add(double day, float value) {
      if (_s.Count > 0 && day <= _s[_s.Count - 1].day) {
        if (day < _s[_s.Count - 1].day - 0.5) _s.Clear(); // time went backwards (save reload)
        else { _s[_s.Count - 1] = (_s[_s.Count - 1].day, value); return; }
      }
      _s.Add((day, value));
      while (_s.Count > MaxSamples) _s.RemoveAt(0);
    }

    /// <summary>Least-squares slope (per day) of samples within the last windowDays. null if under minSpanDays of data.</summary>
    public float? NetPerDay(double windowDays = 2, double minSpanDays = 0.5) {
      if (_s.Count < 3) return null;
      double end = _s[_s.Count - 1].day, start = end - windowDays;
      var pts = _s.Where(p => p.day >= start).ToList();
      if (pts.Count < 3 || pts[pts.Count - 1].day - pts[0].day < minSpanDays) return null;
      double mx = pts.Average(p => p.day), my = pts.Average(p => (double)p.value), sxx = 0, sxy = 0;
      foreach (var p in pts) { sxx += (p.day - mx) * (p.day - mx); sxy += (p.day - mx) * (p.value - my); }
      if (sxx <= 1e-9) return null;
      return (float)Math.Round(sxy / sxx, 2);
    }

    public float? Min(double sinceDay) { var v = _s.Where(p => p.day >= sinceDay).Select(p => p.value).ToList(); return v.Count == 0 ? (float?)null : v.Min(); }
  }

  /// <summary>Days-left estimates in the style of the Supply Alert mod: total stock ÷ the summed drop of the goods that are falling.</summary>
  public static class Trend {
    /// <summary>netPerDay values per good; only negative ones (falling stocks) count as drain. null when nothing is falling.</summary>
    public static float? DaysLeftFromDrops(float totalStock, IEnumerable<float?> netPerDayPerGood) {
      float drain = 0f;
      foreach (var n in netPerDayPerGood) if (n.HasValue && n.Value < 0) drain += -n.Value;
      if (drain <= 1e-4f) return null;
      return (float)Math.Round(totalStock / drain, 1);
    }

    /// <summary>The more pessimistic of the need-based estimate and the measured trend.</summary>
    public static float Pessimistic(float estimateDays, float? trendDays) => trendDays.HasValue ? Math.Min(estimateDays, trendDays.Value) : estimateDays;
  }

  /// <summary>Thread-safe registry of named series (water, food total, each food good, population).</summary>
  public sealed class TrendBook {
    readonly Dictionary<string, StockSeries> _series = new Dictionary<string, StockSeries>();
    readonly object _lock = new object();
    public void Add(string key, double day, float value) { lock (_lock) { if (!_series.TryGetValue(key, out var s)) _series[key] = s = new StockSeries(); s.Add(day, value); } }
    public float? Net(string key, double windowDays = 2) { lock (_lock) return _series.TryGetValue(key, out var s) ? s.NetPerDay(windowDays) : null; }
    public List<string> Keys(string prefix = null) { lock (_lock) return _series.Keys.Where(k => prefix == null || k.StartsWith(prefix)).ToList(); }
    public List<double[]> Samples(string key, int max = 48) {
      lock (_lock) {
        if (!_series.TryGetValue(key, out var s)) return new List<double[]>();
        return s.Samples.Skip(Math.Max(0, s.Count - max)).Select(p => new[] { Math.Round(p.day, 3), p.value }).ToList();
      }
    }
    public void Clear() { lock (_lock) _series.Clear(); }
  }
}
