using System;
using System.Collections.Generic;

namespace Mudit.TimberMind.Core {
  /// <summary>Estimate how much clean water a pond or dammed reservoir holds, as water goods. Pure.</summary>
  public static class Reservoir {
    public sealed class Estimate {
      public int cells;
      public float totalDepth, meanDepth, maxDepth;
      public float goodsNow;
      /// <summary>Goods still above the pump floor after evaporating for the given days.</summary>
      public float goodsUsable;
      public int contaminatedCells;
      public bool truncated;
      /// <summary>Some connected cells were already counted for another pump (same water body).</summary>
      public bool shared;
    }

    public static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

    /// <summary>
    /// Flood-fill wet, clean cells connected to the seeds (4-neighbour) within maxRadius of the first seed.
    /// sample(x,y) returns {depth, contamination} or null for off-map. Cells over contaminationLimit are counted but excluded.
    /// floorDepth is water a pump can't take (it needs the intake underwater).
    /// </summary>
    public static Estimate Fill(IList<int[]> seeds, Func<int, int, float[]> sample, int maxCells = 4096, int maxRadius = 40,
                                float evaporationDays = 0f, float floorDepth = 0.25f, float contaminationLimit = 0.05f, ISet<long> claimed = null) {
      var r = new Estimate();
      if (seeds == null || seeds.Count == 0 || sample == null) return r;
      int ox = seeds[0][0], oy = seeds[0][1];
      var seen = new HashSet<long>(); var q = new Queue<int[]>();
      foreach (var s in seeds) if (seen.Add(Key(s[0], s[1]))) q.Enqueue(new[] { s[0], s[1] });
      float evap = Math.Max(0f, evaporationDays) * SurvivalConstants.EvaporationPerDay;
      int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
      while (q.Count > 0) {
        var c = q.Dequeue();
        var v = sample(c[0], c[1]);
        if (v == null || v.Length < 2 || v[0] <= 0.02f) continue;
        if (v[1] > contaminationLimit) { r.contaminatedCells++; continue; }
        if (r.cells >= maxCells) { r.truncated = true; break; }
        if (claimed != null && !claimed.Add(Key(c[0], c[1]))) { r.shared = true; continue; }
        r.cells++; r.totalDepth += v[0]; if (v[0] > r.maxDepth) r.maxDepth = v[0];
        r.goodsUsable += Math.Max(0f, v[0] - evap - floorDepth) * SurvivalConstants.GoodsPerTileMeter;
        for (int i = 0; i < 4; i++) {
          int nx = c[0] + dx[i], ny = c[1] + dy[i];
          if (Math.Abs(nx - ox) > maxRadius || Math.Abs(ny - oy) > maxRadius) {
            var o = sample(nx, ny); if (o != null && o.Length >= 2 && o[0] > 0.02f) r.truncated = true;
            continue;
          }
          if (seen.Add(Key(nx, ny))) q.Enqueue(new[] { nx, ny });
        }
      }
      r.goodsNow = (float)Math.Round(r.totalDepth * SurvivalConstants.GoodsPerTileMeter, 1);
      r.goodsUsable = (float)Math.Round(r.goodsUsable, 1);
      r.meanDepth = r.cells > 0 ? (float)Math.Round(r.totalDepth / r.cells, 2) : 0f;
      r.totalDepth = (float)Math.Round(r.totalDepth, 2);
      return r;
    }
  }

  /// <summary>Expand drag-tool shapes into placement cells. Pure.</summary>
  public static class Shapes {
    public const int MaxCells = 500;
    /// <summary>Axis-aligned line (like the path drag tool). Diagonals become an L: along x first, then y.</summary>
    public static List<int[]> Line(int x0, int y0, int x1, int y1) {
      var r = new List<int[]>();
      int x = x0, y = y0; r.Add(new[] { x, y });
      while (x != x1) { x += Math.Sign(x1 - x); r.Add(new[] { x, y }); }
      while (y != y1) { y += Math.Sign(y1 - y); r.Add(new[] { x, y }); }
      return r;
    }
    /// <summary>Filled rectangle, or only its outline when hollow (e.g. a levee ring).</summary>
    public static List<int[]> Rect(int x0, int y0, int x1, int y1, bool hollow) {
      int ax = Math.Min(x0, x1), bx = Math.Max(x0, x1), ay = Math.Min(y0, y1), by = Math.Max(y0, y1);
      var r = new List<int[]>();
      for (int y = ay; y <= by; y++)
        for (int x = ax; x <= bx; x++)
          if (!hollow || x == ax || x == bx || y == ay || y == by) r.Add(new[] { x, y });
      return r;
    }
  }
}
