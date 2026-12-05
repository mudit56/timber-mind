using System;
using System.Collections.Generic;

namespace Mudit.TimberMind.Core {
  /// <summary>Pure helpers for speed mapping, weather labels, bbox checks, flow tracing, path lines and compact grids. Safe to unit-test off-game.</summary>
  public static class Planning {
    public static readonly int[] UiTimescales = { 0, 1, 3, 7 };
    public static readonly string[] UiLabels = { "pause", "1x", "2x", "3x" };

    public static int SpeedIndex(float timescale) {
      if (timescale <= 0f) return 0;
      for (int i = 0; i < UiTimescales.Length; i++)
        if (Math.Abs(UiTimescales[i] - timescale) < 0.01f) return i;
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

    public static string UiLabel(int index) => index >= 0 && index < UiLabels.Length ? UiLabels[index] : "custom";
    // Back-compat alias used in older call sites
    public static string SpeedLabel(int index) => UiLabel(index);

    /// <summary>The in-game speed buttons are labeled pause/1x/2x/3x but run at timescale 0/1/3/7.</summary>
    public const string SpeedMappingTable = "index | UI button | timescale\n0 | pause | 0\n1 | 1x | 1\n2 | 2x | 3\n3 | 3x | 7";

    public static object SpeedState(int index, float? appliedTimescale = null) {
      int ts = TimescaleForIndex(index);
      return new { index, uiLabel = UiLabel(index), timescale = ts, timeScale = appliedTimescale ?? ts, paused = index == 0 };
    }

    public static bool TryParseButton(string button, out int index, out string error) {
      index = -1; error = null;
      if (string.IsNullOrWhiteSpace(button)) { error = "button is empty"; return false; }
      var b = button.Trim().ToLowerInvariant();
      if (b.EndsWith("×")) b = b.Substring(0, b.Length - 1) + "x";
      switch (b) {
        case "pause": case "paused": case "0": case "0x": index = 0; return true;
        case "1x": case "1": index = 1; return true;
        case "2x": case "2": index = 2; return true;
        case "3x": case "3": case "7x": case "7": index = 3; return true; // 7x is the timescale of the UI's 3x button
        default:
          error = "unknown button '" + button + "'; use pause, 1x, 2x or 3x (the UI labels). The 3x button runs at timescale 7.";
          return false;
      }
    }

    public static bool TryParseTimescale(int timescale, out int index, out string error) {
      index = -1; error = null;
      for (int i = 0; i < UiTimescales.Length; i++)
        if (UiTimescales[i] == timescale) { index = i; return true; }
      error = "timescale must be 0, 1, 3 or 7 (the 2x button is timescale 3; the 3x button is timescale 7)";
      return false;
    }

    public static bool TryResolveSpeed(int? speedIndex, string button, int? timescale, out int index, out string error) {
      index = -1; error = null;
      var found = new List<int>();
      if (speedIndex.HasValue) {
        if (speedIndex.Value < 0 || speedIndex.Value > 3) { error = "speed (UI index) must be 0..3"; return false; }
        found.Add(speedIndex.Value);
      }
      if (!string.IsNullOrWhiteSpace(button)) {
        if (!TryParseButton(button, out var bi, out error)) return false;
        found.Add(bi);
      }
      if (timescale.HasValue) {
        if (!TryParseTimescale(timescale.Value, out var ti, out error)) return false;
        found.Add(ti);
      }
      if (found.Count == 0) { error = "provide speed (0..3 UI index), button ('3x') or timescale (0, 1, 3 or 7)"; return false; }
      index = found[0];
      for (int i = 1; i < found.Count; i++)
        if (found[i] != index) {
          error = "conflicting speed fields (they do not name the same button). " + SpeedMappingTable.Replace("\n", "; ");
          return false;
        }
      return true;
    }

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

    public const int MaxPathSearch = 80;

    /// <summary>New path tiles from the doorstep to the existing network, preferring a straight or L-shaped line. Empty if the start is already on the network. Null if unreachable within maxSteps.</summary>
    public static List<int[]> PathToNetwork(int sx, int sy, Func<int, int, bool> onNetwork, Func<int, int, bool> canPlace, int maxSteps = MaxPathSearch) {
      if (onNetwork == null) return null;
      if (onNetwork(sx, sy)) return new List<int[]>();
      var nearest = NearestOnNetwork(sx, sy, onNetwork, maxSteps);
      if (nearest != null) {
        foreach (var route in StraightRoutes(sx, sy, nearest[0][0], nearest[0][1])) {
          if (RouteReachable(route, onNetwork, canPlace)) return NewTiles(route, onNetwork);
        }
      }
      return BfsToNetwork(sx, sy, onNetwork, canPlace, maxSteps);
    }

    public static List<int[]> NearestOnNetwork(int sx, int sy, Func<int, int, bool> onNetwork, int maxSteps) {
      int best = int.MaxValue; int bx = 0, by = 0; bool found = false;
      for (int d = 0; d <= maxSteps; d++) {
        for (int x = sx - d; x <= sx + d; x++) {
          int dy = d - Math.Abs(x - sx);
          foreach (int y in new[] { sy - dy, sy + dy }) {
            if (!onNetwork(x, y)) continue;
            int man = Math.Abs(x - sx) + Math.Abs(y - sy);
            if (man < best) { best = man; bx = x; by = y; found = true; }
          }
        }
        if (found && d >= best) break;
      }
      return found ? new List<int[]> { new[] { bx, by } } : null;
    }

    public static List<List<int[]>> StraightRoutes(int sx, int sy, int gx, int gy) {
      var routes = new List<List<int[]>>();
      routes.Add(AxisPath(sx, sy, gx, sy, gx, gy));
      if (sx != gx && sy != gy) routes.Add(AxisPath(sx, sy, sx, gy, gx, gy));
      return routes;
    }

    static List<int[]> AxisPath(int sx, int sy, int mx, int my, int gx, int gy) {
      var r = new List<int[]>();
      int x = sx, y = sy;
      r.Add(new[] { x, y });
      while (x != mx || y != my) {
        if (x < mx) x++; else if (x > mx) x--; else if (y < my) y++; else if (y > my) y--;
        r.Add(new[] { x, y });
      }
      while (x != gx || y != gy) {
        if (x < gx) x++; else if (x > gx) x--; else if (y < gy) y++; else if (y > gy) y--;
        r.Add(new[] { x, y });
      }
      return r;
    }

    static bool RouteReachable(List<int[]> route, Func<int, int, bool> onNetwork, Func<int, int, bool> canPlace) {
      if (route == null || route.Count == 0) return false;
      for (int i = 0; i < route.Count; i++) {
        int x = route[i][0], y = route[i][1];
        if (onNetwork(x, y)) { if (i == 0) return false; return true; }
        if (canPlace != null && !canPlace(x, y)) return false;
      }
      return false;
    }

    static List<int[]> NewTiles(List<int[]> route, Func<int, int, bool> onNetwork) {
      var tiles = new List<int[]>();
      foreach (var t in route) {
        if (onNetwork(t[0], t[1])) break;
        tiles.Add(new[] { t[0], t[1] });
      }
      return tiles;
    }

    static readonly int[] Dx = { 1, -1, 0, 0 };
    static readonly int[] Dy = { 0, 0, 1, -1 };

    static List<int[]> BfsToNetwork(int sx, int sy, Func<int, int, bool> onNetwork, Func<int, int, bool> canPlace, int maxSteps) {
      var q = new Queue<(int x, int y, int d)>();
      var seen = new HashSet<long>();
      var parent = new Dictionary<long, long>();
      long K(int x, int y) => ((long)x << 32) ^ (uint)y;
      q.Enqueue((sx, sy, 0));
      seen.Add(K(sx, sy));
      int gx = 0, gy = 0; bool found = false;
      while (q.Count > 0) {
        var (x, y, d) = q.Dequeue();
        if (d > 0 && onNetwork(x, y)) { gx = x; gy = y; found = true; break; }
        if (d >= maxSteps) continue;
        for (int i = 0; i < 4; i++) {
          int nx = x + Dx[i], ny = y + Dy[i];
          long k = K(nx, ny);
          if (!seen.Add(k)) continue;
          if (onNetwork(nx, ny) || canPlace == null || canPlace(nx, ny)) {
            parent[k] = K(x, y);
            q.Enqueue((nx, ny, d + 1));
          }
        }
      }
      if (!found) return null;
      var rev = new List<int[]>();
      long cur = K(gx, gy);
      long start = K(sx, sy);
      while (cur != start) {
        int cx = (int)(cur >> 32), cy = (int)(long)(uint)cur;
        if (!onNetwork(cx, cy)) rev.Add(new[] { cx, cy });
        if (!parent.TryGetValue(cur, out cur)) break;
      }
      rev.Add(new[] { sx, sy });
      rev.Reverse();
      return rev;
    }

    /// <summary>Higher is better. Rewards sitting on the same row or column as other buildings of the same tool group, especially when adjacent.</summary>
    public static int AlignmentScore(int x, int y, int w, int h, IList<int[]> groupRects) {
      if (groupRects == null || w < 1 || h < 1) return 0;
      int score = 0;
      int x1 = x + w - 1, y1 = y + h - 1;
      foreach (var g in groupRects) {
        if (g == null || g.Length < 4) continue;
        int gx = g[0], gy = g[1], gw = Math.Max(1, g[2]), gh = Math.Max(1, g[3]);
        int gx1 = gx + gw - 1, gy1 = gy + gh - 1;
        bool shareCol = x <= gx1 && x1 >= gx;
        bool shareRow = y <= gy1 && y1 >= gy;
        if (!shareCol && !shareRow) continue;
        int gapX = 0; if (x1 < gx) gapX = gx - x1 - 1; else if (gx1 < x) gapX = x - gx1 - 1;
        int gapY = 0; if (y1 < gy) gapY = gy - y1 - 1; else if (gy1 < y) gapY = y - gy1 - 1;
        int gap = shareCol && shareRow ? 0 : shareCol ? gapY : gapX;
        if (gap <= 0) score += 8;
        else if (gap <= 2) score += 5;
        else if (gap <= 8) score += 3;
        else if (gap <= 16) score += 1;
      }
      return score;
    }
  }
}
