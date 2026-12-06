#!/usr/bin/env python3
"""Off-game tests for the Timber Mind MCP server (Python 3.9+, stdlib)."""
from __future__ import annotations

import json
import os
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SERVER = os.path.join(ROOT, "client", "python", "mcp_server.py")
FAILED = 0
RAN = 0


def check(name, cond, detail=""):
    global FAILED, RAN
    RAN += 1
    if cond:
        print("  ok  %s" % name)
    else:
        FAILED += 1
        print("  FAIL  %s%s" % (name, (" — " + detail) if detail else ""))


def unused_port():
    s = socket.socket()
    s.bind(("127.0.0.1", 0))
    port = s.getsockname()[1]
    s.close()
    return port


class Mcp:
    def __init__(self, script=None, env=None):
        e = os.environ.copy()
        if env:
            e.update(env)
        self.proc = subprocess.Popen(
            [sys.executable, script or SERVER],
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            env=e,
        )

    def rpc(self, method, params=None, mid=1):
        msg = {"jsonrpc": "2.0", "id": mid, "method": method}
        if params is not None:
            msg["params"] = params
        self.proc.stdin.write(json.dumps(msg) + "\n")
        self.proc.stdin.flush()
        line = self.proc.stdout.readline()
        if not line:
            err = self.proc.stderr.read()
            raise RuntimeError("MCP server closed stdout. stderr=%s" % err)
        return json.loads(line)

    def close(self):
        try:
            self.proc.stdin.close()
        except Exception:
            pass
        try:
            self.proc.terminate()
            self.proc.wait(timeout=3)
        except Exception:
            self.proc.kill()


def test_initialize_and_prompts():
    print("initialize / prompts / tools/list")
    mcp = Mcp()
    try:
        r = mcp.rpc("initialize", {"protocolVersion": "2024-11-05", "capabilities": {}, "clientInfo": {"name": "test", "version": "0"}})
        result = r["result"]
        inst = result["instructions"]
        check("protocolVersion", result.get("protocolVersion") == "2024-11-05")
        caps = result.get("capabilities") or {}
        check("advertises tools", "tools" in caps)
        check("advertises resources", "resources" in caps)
        check("advertises prompts", "prompts" in caps)
        check("instructions mention start-here", "start-here" in inst)
        check("instructions mention lessons", "lessons" in inst.lower())
        check("instructions mention live wiki", "wiki" in inst.lower() and "timbermind_wiki_" in inst)
        check("instructions mention human feedback", "human" in inst.lower() and "FEEDBACK" in inst)
        check(
            "instructions: pause before any placement even one tile",
            "ANY placement" in inst and "even one tile" in inst and "path or a road" in inst,
            inst[inst.find("Game speed"):inst.find("Game speed")+400] if "Game speed" in inst else inst,
        )
        check("instructions: dry-run, place, verify, return to speed 3", "Dry-run, place, verify" in inst and "speed 3" in inst and "right away" in inst)
        check("instructions: fastest button is UI 3x at timescale 7", "FASTEST button" in inst and "3x" in inst and "timescale 7" in inst)
        check("instructions include the 1x/2x/3x mapping table", "2 | 2x | 3" in inst and "3 | 3x | 7" in inst)
        check("instructions: never leave paused", "Never leave the game paused" in inst)
        check("instructions: population planning (human feedback)", "spare housing" in inst and "population trend" in inst)
        check("instructions: hazard planning from day 1", "Hazard planning from day 1" in inst and "badwater sources" in inst and "Keep the clean-water tanks full" in inst)
        check("instructions: intake, layout.slots, idleStaffed", "noWaterAtIntake" in inst and "layout.slots" in inst and "buildings.idleStaffed" in inst)
        check("instructions: hazard readiness lesson", "Fill every tank before a drought" in inst or "fill every tank before a drought" in inst)
        check("instructions: hazard.readiness and tank 1.3", "hazard.readiness" in inst and "1.3" in inst and "working pump" in inst)
        check(
            "instructions: badtide from fresh sources",
            "fresh water sources ALSO emit badwater" in inst and "not only the dedicated badwater sources" in inst and "Close the gates before the badtide starts" in inst,
        )

        check("instructions: one-call turn loop", "timbermind_turn" in inst and "nextSteps" in inst)
        check("instructions: structured expectations", "expect" in inst and "withinDays" in inst)
        check("instructions: plan for the hazard ramp", "planningDays" in inst and "ramp" in inst)
        check("instructions: game data before wiki for numbers", "specs.goods" in inst)
        check("instructions: speed table appears once", inst.count("3 | 3x | 7") == 1)

        tools = mcp.rpc("tools/list")["result"]["tools"]
        names = [t["name"] for t in tools]
        la = next(t for t in tools if t["name"] == "timbermind_ledger_add")
        check("ledger_add tool accepts expect", "expect" in la["inputSchema"]["properties"])
        lt = next(t for t in tools if t["name"] == "timbermind_lessons")
        check("lessons tool filters by faction and difficulty", "faction" in lt["inputSchema"]["properties"] and "difficulty" in lt["inputSchema"]["properties"])
        for need in ("timbermind_start", "timbermind_turn", "timbermind_query", "timbermind_action", "timbermind_lesson_add", "timbermind_wiki_search", "timbermind_wiki_page"):
            check("tools/list has " + need, need in names)

        prompts = mcp.rpc("prompts/list")["result"]["prompts"]
        check("prompts/list has play_timberborn", any(p["name"] == "play_timberborn" for p in prompts))
        got = mcp.rpc("prompts/get", {"name": "play_timberborn", "arguments": {"goal": "survive the next drought"}})["result"]
        text = got["messages"][0]["content"]["text"]
        check("prompt includes goal", "survive the next drought" in text)
        check("prompt includes wiki", "timbermind_wiki_search" in text)
        check("prompt includes pause-before-place rule", "even one tile" in text and "speed 3" in text)
        check("prompt includes speed mapping and fastest 3x/7", "2 | 2x | 3" in text and "3 | 3x | 7" in text and "FASTEST button" in text)
        check("prompt mentions human feedback", "source=human" in text or "source = human" in text or "source=human" in text)
        check("prompt includes population planning", "spare housing" in text and "population trend" in text)
        check("prompt includes hazard planning from day 1", "Hazard planning from day 1" in text and "badwater sources" in text)
        check("prompt includes badtide from fresh sources", "fresh water sources ALSO emit badwater" in text and "Close the gates before the badtide starts" in text)
        check("prompt includes layout and idleStaffed", "layout.slots" in text and "buildings.idleStaffed" in text)
        check("prompt includes hazard readiness", "hazard.readiness" in text and "fill every tank before a drought" in text)

        ping = mcp.rpc("ping")
        check("ping", ping.get("result") == {})
    finally:
        mcp.close()


def test_compact_json_and_offline():
    print("compact JSON + game-not-running")
    port = unused_port()
    url = "http://127.0.0.1:%s" % port
    mcp = Mcp(env={"TIMBERMIND_URL": url})
    try:
        raw_line = _raw_call(mcp, "tools/call", {"name": "timbermind_start", "arguments": {}}, mid=7)
        check("tool result is one line", raw_line.count("\n") == 1 and raw_line.endswith("\n"))
        compact = json.dumps(json.loads(raw_line), ensure_ascii=False, separators=(",", ":"))
        check("compact JSON (no pretty-print)", raw_line.strip() == compact, raw_line[:200])
        msg = json.loads(raw_line)
        check("tools/call error uses isError result", msg["result"]["isError"] is True)
        body = json.loads(msg["result"]["content"][0]["text"])
        text = json.dumps(body)
        check(
            "connection refused mentions Start Timberborn and load a save",
            "Start Timberborn" in text and "load a save" in text,
            text,
        )

        rlist = mcp.rpc("resources/list", mid=8)
        err = (rlist.get("error") or {}).get("message") or json.dumps(rlist)
        check("resources/list offline message", "Start Timberborn" in err, err)
    finally:
        mcp.close()


def _raw_call(mcp, method, params, mid=1):
    msg = {"jsonrpc": "2.0", "id": mid, "method": method, "params": params}
    mcp.proc.stdin.write(json.dumps(msg) + "\n")
    mcp.proc.stdin.flush()
    return mcp.proc.stdout.readline()


def test_packaged_layout():
    print("packaged mcp/ layout (tools.json beside the script)")
    tmp = tempfile.mkdtemp(prefix="tm-mcp-")
    try:
        for name in ("mcp_server.py", "timbermind.py", "wiki.py"):
            shutil.copy(os.path.join(ROOT, "client", "python", name), os.path.join(tmp, name))
        shutil.copy(os.path.join(ROOT, "client", "mcp", "tools.json"), os.path.join(tmp, "tools.json"))
        mcp = Mcp(script=os.path.join(tmp, "mcp_server.py"))
        try:
            r = mcp.rpc("initialize", {"protocolVersion": "2024-11-05", "capabilities": {}, "clientInfo": {"name": "t", "version": "0"}})
            check("packaged initialize works", "instructions" in r["result"])
            names = [t["name"] for t in mcp.rpc("tools/list")["result"]["tools"]]
            check("packaged tools.json includes wiki tools", "timbermind_wiki_page" in names)
        finally:
            mcp.close()
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def test_wiki_live_and_cache():
    print("live wiki + cache")
    cache = tempfile.mkdtemp(prefix="tm-wiki-test-")
    os.environ["TIMBERMIND_WIKI_CACHE"] = cache
    sys.path.insert(0, os.path.join(ROOT, "client", "python"))
    if "wiki" in sys.modules:
        del sys.modules["wiki"]
    import wiki
    try:
        hits = wiki.search("Floodgate", 3)
        check("live search ok", hits.get("ok") is True and hits.get("source") == "live", str(hits)[:300])
        check("live search has hits", len(hits.get("results") or []) >= 1, str(hits)[:300])
        page = wiki.page("Floodgate")
        text = page.get("text") or ""
        check("live page ok", page.get("ok") is True and page.get("source") in ("live", "cache"), str(page)[:200])
        check("live page has body", len(text) > 400 and "Floodgate" in text, "chars=%s" % len(text))
        check("html entities unescaped", "&#160;" not in text and "&amp;" not in text)
        t0 = time.time()
        again = wiki.page("Floodgate")
        elapsed = time.time() - t0
        check("cache hit is flagged", again.get("cached") is True, str(again)[:200])
        check("cache hit is fast", elapsed < 1.0, "elapsed=%.3f" % elapsed)
        missing = wiki.page("ThisPageDoesNotExistOnTheTimberbornWikiXYZ")
        check("missing title is reported, not an outage", missing.get("ok") is False or missing.get("error") in ("missing_title", "missingtitle"), str(missing)[:300])
    except (urllib.error.URLError, TimeoutError, OSError) as exc:
        check("live wiki reachable (skipped on outage would fail)", False, str(exc))
    finally:
        shutil.rmtree(cache, ignore_errors=True)


def test_wiki_offline_fallback():
    print("wiki offline snapshot fallback")
    sys.path.insert(0, os.path.join(ROOT, "client", "python"))
    # Import mcp_server after tools.json is resolvable from the repo checkout.
    os.chdir(os.path.join(ROOT, "client", "python"))
    import mcp_server as srv

    def boom(*_a, **_k):
        raise urllib.error.URLError("simulated wiki down")

    orig_search, orig_page = srv.wiki.search, srv.wiki.page
    srv.wiki.search = boom
    srv.wiki.page = boom
    try:
        s = srv._wiki_search({"query": "Floodgate"})
        check("search fallback source", s.get("source") == "offline snapshot", str(s)[:300])
        check("search fallback labelled", "offline" in (s.get("message") or "").lower() or s.get("error") == "wiki_unreachable")
        check("search fallback has bundled hits", len(s.get("results") or []) >= 1, str(s)[:400])
        p = srv._wiki_page({"title": "Floodgate"})
        check("page fallback source", p.get("source") == "offline snapshot", str(p)[:300])
        check("page fallback labelled offline snapshot", "offline snapshot" in (p.get("message") or "").lower() or p.get("source") == "offline snapshot")
        check("page fallback has text", len(p.get("text") or "") > 40, str(p)[:400])
    finally:
        srv.wiki.search = orig_search
        srv.wiki.page = orig_page


def test_lan_strips_origin():
    print("timbermind_lan.py strips Origin")
    import http.server
    import threading

    seen = {}

    class Upstream(http.server.BaseHTTPRequestHandler):
        def log_message(self, fmt, *args):
            pass

        def do_GET(self):
            seen["origin"] = self.headers.get("Origin")
            seen["path"] = self.path
            body = b'{"ok":true}'
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    up_port = unused_port()
    listen_port = unused_port()
    httpd = http.server.ThreadingHTTPServer(("127.0.0.1", up_port), Upstream)
    threading.Thread(target=httpd.serve_forever, daemon=True).start()
    lan = os.path.join(ROOT, "client", "timbermind_lan.py")
    proc = subprocess.Popen(
        [sys.executable, lan, "--listen", "127.0.0.1:%s" % listen_port, "--target", "127.0.0.1:%s" % up_port],
        stdout=subprocess.DEVNULL,
        stderr=subprocess.PIPE,
        text=True,
    )
    try:
        deadline = time.time() + 3
        last = None
        while time.time() < deadline:
            try:
                req = urllib.request.Request(
                    "http://127.0.0.1:%s/bridge/summary" % listen_port,
                    headers={"Origin": "http://evil.example"},
                )
                with urllib.request.urlopen(req, timeout=1) as resp:
                    last = json.loads(resp.read().decode())
                    break
            except Exception:
                time.sleep(0.05)
        check("lan proxy forwards", last == {"ok": True}, str(last))
        check("lan proxy strips Origin", seen.get("origin") is None, "origin=%r path=%r" % (seen.get("origin"), seen.get("path")))
        check("lan proxy kept path", seen.get("path") == "/bridge/summary")
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=2)
        except Exception:
            proc.kill()
        httpd.shutdown()


def test_turn_and_start_with_fake_game():
    print("turn cursor + start filters lessons (fake game)")
    import http.server
    import threading
    import urllib.parse

    seen = []

    class Game(http.server.BaseHTTPRequestHandler):
        def log_message(self, *a):
            pass

        def _send(self, obj):
            body = json.dumps(obj).encode()
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def _body(self):
            n = int(self.headers.get("Content-Length") or 0)
            return json.loads(self.rfile.read(n) or b"{}") if n else {}

        def do_GET(self):
            u = urllib.parse.urlparse(self.path)
            seen.append(("GET", u.path, dict(urllib.parse.parse_qsl(u.query))))
            if u.path == "/bridge/ai":
                self._send({"ok": True, "skills": ["start-here"], "knowledge": []})
            elif u.path == "/bridge/ledger/lessons":
                self._send({"ok": True, "result": {"lessons": [], "context": dict(urllib.parse.parse_qsl(u.query))}})
            else:
                self._send({"ok": False, "error": {"code": "unknown_route", "message": u.path}})

        def do_POST(self):
            u = urllib.parse.urlparse(self.path)
            body = self._body()
            seen.append(("POST", u.path, body))
            name = u.path.rsplit("/", 1)[-1]
            if name == "summary":
                self._send({"ok": True, "result": {"settlement": "Test", "faction": {"id": "Folktails"}, "hazardOutlook": {"difficulty": "Hard"}}})
            elif name == "turn.status":
                self._send({"ok": True, "result": {"eventSeq": 41 + len([x for x in seen if x[1].endswith("turn.status")]), "nextSteps": ["x"]}})
            elif name in ("ledger.calibration", "hazard.outlook"):
                self._send({"ok": True, "result": {"name": name}})
            else:
                self._send({"ok": False, "error": {"code": "not_found", "message": name}})

    port = unused_port()
    httpd = http.server.ThreadingHTTPServer(("127.0.0.1", port), Game)
    threading.Thread(target=httpd.serve_forever, daemon=True).start()
    mcp = Mcp(env={"TIMBERMIND_URL": "http://127.0.0.1:%s" % port})
    try:
        r = mcp.rpc("tools/call", {"name": "timbermind_start", "arguments": {}}, mid=2)["result"]
        body = json.loads(r["content"][0]["text"])
        check("start returns context from summary", body.get("context", {}).get("faction") == "Folktails" and body["context"].get("difficulty") == "Hard", json.dumps(body)[:300])
        lq = [x for x in seen if x[1] == "/bridge/ledger/lessons"]
        check("start asks only for lessons of this faction and difficulty", lq and lq[-1][2].get("faction") == "Folktails" and lq[-1][2].get("difficulty") == "Hard" and lq[-1][2].get("limit") == "30", str(lq))
        check("start includes calibration, outlook and the first turn", "calibration" in body and "outlook" in body and "turn" in body)
        first_turn_since = [x for x in seen if x[1].endswith("turn.status")][0][2].get("since")
        check("first turn starts from event 0", first_turn_since == 0)
        mcp.rpc("tools/call", {"name": "timbermind_turn", "arguments": {}}, mid=3)
        turns = [x for x in seen if x[1].endswith("turn.status")]
        check("turn remembers the event cursor", turns[-1][2].get("since") == 42, str(turns))
        mcp.rpc("tools/call", {"name": "timbermind_turn", "arguments": {"since": 5}}, mid=4)
        turns = [x for x in seen if x[1].endswith("turn.status")]
        check("explicit since overrides the cursor", turns[-1][2].get("since") == 5)
    finally:
        mcp.close()
        httpd.shutdown()


def main():
    print("Timber Mind MCP tests")
    test_initialize_and_prompts()
    test_compact_json_and_offline()
    test_packaged_layout()
    test_wiki_live_and_cache()
    test_wiki_offline_fallback()
    test_lan_strips_origin()
    test_turn_and_start_with_fake_game()
    print("%s checks, %s failed" % (RAN, FAILED))
    return 1 if FAILED else 0


if __name__ == "__main__":
    sys.exit(main())
