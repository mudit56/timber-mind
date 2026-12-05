using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace Mudit.TimberMind.Http {
  static class HttpUtil {
    public const int MaxBody = 1 << 20;
    public static async Task Write(HttpListenerContext ctx, int status, string contentType, string body) {
      var bytes = Encoding.UTF8.GetBytes(body ?? "");
      var r = ctx.Response;
      r.StatusCode = status; r.ContentType = contentType + "; charset=utf-8"; r.ContentLength64 = bytes.Length;
      r.Headers["Cache-Control"] = "no-store"; r.Headers["X-Content-Type-Options"] = "nosniff";
      await r.OutputStream.WriteAsync(bytes, 0, bytes.Length);
    }
    public static async Task<string> ReadBody(HttpListenerRequest req) {
      if (!req.HasEntityBody) return "";
      if (req.ContentLength64 > MaxBody) throw new Core.BridgeException(413, "too_large", "body exceeds 1 MB");
      using (var sr = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8)) {
        var buf = new char[MaxBody + 1]; int total = 0, n;
        while ((n = await sr.ReadAsync(buf, total, buf.Length - total)) > 0) { total += n; if (total > MaxBody) throw new Core.BridgeException(413, "too_large", "body exceeds 1 MB"); }
        return new string(buf, 0, total);
      }
    }
    public static Dictionary<string, string> Query(HttpListenerRequest req) {
      var d = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var k in req.QueryString.AllKeys) if (k != null) d[k] = req.QueryString[k];
      return d;
    }
  }
}
