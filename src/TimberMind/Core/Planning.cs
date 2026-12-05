using System;
using System.Collections.Generic;

namespace Mudit.TimberMind.Core {
  /// <summary>Pure helpers for speed mapping, weather labels, bbox checks, flow tracing and compact grids. Safe to unit-test off-game.</summary>
  public static class Planning {
    public static readonly int[] UiTimescales = { 0, 1, 3, 7 };
    public static readonly string[] UiLabels = { "paused", "1x", "3x", "7x" };

    public static int SpeedIndex(float timescale) {
      if (timescale <= 0f) return 0;
      int best = 0; var bestD = float.MaxValue;
      for (int i = 0; i < UiTimescales.Length; i++) {
        var d = Math.Abs(UiTimescales[i] - timescale);
        if (d < bestD) { bestD = d; best = i; }
      }
      return best;
    }

    public static int TimescaleForIndex(int index) {
      if (index < 0) index = 0;
      if (index > 3) index = 3;
      return UiTimescales[index];
    }

    public static string SpeedLabel(int index) => index >= 0 && index < UiLabels.Length ? UiLabels[index] : "custom";

    public static string HazardKind(string id) {
      if (string.IsNullOrEmpty(id)) return null;
      if (id.IndexOf("badtide", StringComparison.OrdinalIgnoreCase) >= 0) return "Badtide";
      if (id.IndexOf("drought", StringComparison.OrdinalIgnoreCase) >= 0) return "Drought";
      return id;
    }

    /// <summary>Days from <paramref name="partialCycleDay"/> until an exclusive end cycle-day number (e.g. startDay, or cycleLength+1).</summary>
    public static float DaysUntil(float exclusiveEndCycleDay, float partialCycleDay) =>
      (float)Math.Round(Math.Max(0, exclusiveEndCycleDay - partialCycleDay), 2);

    public static bool TryBbox(int[] bbox, int mapX, int mapY, int maxCells, out int x0, out int y0, out int x1, out int y1, out string error) {
      x0 = y0 = x1 = y1 = 0; error = null;
      if (bbox == null || bbox.Length != 4) { error = "bbox must be [x0,y0,x1,y1]"; return false; }
      x0 = Math.Min(bbox[0], bbox[2]); x1 = Math.Max(bbox[0], bbox[2]);
      y0 = Math.Min(bbox[1], bbox[3]); y1 = Math.Max(bbox[1], bbox[3]);
      if (mapX > 0) { x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(mapX - 1, x1); y1 = Math.Min(mapY - 1, y1); }
      if (x1 < x0 || y1 < y0) { error = "bbox is empty after clamping to the map"; return false; }
      int cells = Width(x0, x1) * Width(y0, y1);
      if (maxCells > 0 && cells > maxCells) { error = $"bbox covers {cells} cells; split it (max {maxCells})"; return false; }
      return true;
    }

    public static int Width(int a, int b) => b - a + 1;

    public static int Index(int x, int y, int x0, int y0, int width) => (y - y0) * width + (x - x0);

    /// <summary>Step to the neighbor most aligned with a flow vector. Returns false if the flow is ~0.</summary>
    public static bool FlowStep(float fx, float fy, out int dx, out int dy) {
      dx = dy = 0;
      var ax = Math.Abs(fx); var ay = Math.Abs(fy);
      if (ax < 1e-4f && ay < 1e-4f) return false;
      if (ax >= ay * 0.4f) dx = Math.Sign(fx);
      if (ay >= ax * 0.4f) dy = Math.Sign(fy);
      if (dx == 0 && dy == 0) { if (ax >= ay) dx = Math.Sign(fx); else dy = Math.Sign(fy); }
      return dx != 0 || dy != 0;
    }

    /// <summary>Follow a flow field from (x,y). <paramref name="sample"/> returns (fx,fy,depth); depth &lt;= 0 or a loop ends the path.</summary>
    public static List<int[]> FollowFlow(int startX, int startY, Func<int, int, float[]> sample, int maxSteps = 1024) {
      var path = new List<int[]>();
      var seen = new HashSet<long>();
      int x = startX, y = startY;
      for (int step = 0; step < maxSteps; step++) {
        long key = ((long)x << 32) ^ (uint)y;
        if (!seen.Add(key)) break;
        var s = sample(x, y);
        if (s == null || s.Length < 3 || s[2] <= 0.001f) break;
        path.Add(new[] { x, y });
        if (!FlowStep(s[0], s[1], out var dx, out var dy)) break;
        int nx = x + dx, ny = y + dy;
        // if a diagonal step is dry, try the stronger cardinal
        var nxt = sample(nx, ny);
        if ((nxt == null || nxt.Length < 3 || nxt[2] <= 0.001f) && dx != 0 && dy != 0) {
          if (Math.Abs(s[0]) >= Math.Abs(s[1])) { nx = x + dx; ny = y; }
          else { nx = x; ny = y + dy; }
          nxt = sample(nx, ny);
          if (nxt == null || nxt.Length < 3 || nxt[2] <= 0.001f) break;
        }
        if (nxt == null || nxt.Length < 3 || nxt[2] <= 0.001f) break;
        x = nx; y = ny;
      }
      return path;
    }

    /// <summary>Run-length encode a sequence of ints. Each pair is [value, count].</summary>
    public static List<int> Rle(IList<int> values) {
      var r = new List<int>();
      if (values == null || values.Count == 0) return r;
      int cur = values[0], n = 1;
      for (int i = 1; i < values.Count; i++) {
        if (values[i] == cur) n++;
        else { r.Add(cur); r.Add(n); cur = values[i]; n = 1; }
      }
      r.Add(cur); r.Add(n);
      return r;
    }
  }
}
