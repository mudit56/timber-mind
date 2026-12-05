"""Timber Mind stdio MCP server (Python 3.9+, stdlib only).

Newline-delimited JSON-RPC. Tools, resources and a play_timberborn prompt.
Skills, knowledge and lessons are live resources from /bridge/ai. Wiki tools
fetch timberborn.wiki.gg (cached) and fall back to bundled knowledge.

Config (after installing the mod):
  command: python3
  args: [ "~/Documents/Timberborn/Mods/TimberMind/mcp/mcp_server.py" ]
"""
from __future__ import annotations

import json
import os
import sys
import urllib.error

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from timbermind import TimberMind, TimberMindError  # noqa: E402
import wiki  # noqa: E402

INSTRUCTIONS = """You are playing Timberborn through Timber Mind. Follow this loop:

1. Before acting, read the start-here skill, the survival-playbook skill, FEEDBACK (human-feedback rules), and the cross-game lessons. Never skip the lessons.
2. For any building or mechanic, check the live wiki first (timbermind_wiki_search / timbermind_wiki_page). Bundled knowledge pages are an offline snapshot; use them only if the wiki is unreachable.
3. Read the colony summary, then plan. Log each non-trivial decision to the ledger BEFORE you act, with reasoning and a measurable expectedImpact.
4. Game speed (human feedback): the default whenever you are not placing or handling an emergency is the FASTEST button — index 3, the UI's "3x", timescale 7 (`speed.set {speed:3}` or {button:"3x"} or {timescale:7}). The in-game buttons are labeled 1x/2x/3x but run at timescale 1/3/7:
index | UI button | timescale
0 | pause | 0
1 | 1x | 1
2 | 2x | 3
3 | 3x | 7
Pause before ANY placement — a building, a path or a road, at any size, even one tile. Dry-run, place, verify (new id, entrance path), then return to speed 3 (UI 3x, timescale 7) right away. Also pause for emergencies (food or water under 2 days, a death, a fire or flood, a badtide or drought starting while unprepared). Never leave the game paused between turns unless the colony is in danger.
5. About every in-game day, or as soon as the effect is visible, fill in observedImpact and outcome on pending ledger entries. The same daily check must track the population trend (human feedback): keep spare housing just ahead of food and water capacity so the population grows steadily and replaces beavers lost to old age.
6. Hazard planning from day 1 (human feedback): on hard difficulty, a badtide or drought can arrive any cycle. Early in the game, scout where water enters the map and the badwater sources, and plan dams, levees and floodgates to divert a badtide away from the pumps and farms before it's needed. Keep the clean-water tanks full. After every hazard, prepare for the next one right away.
7. Badtide from fresh sources (human feedback): during a badtide, the regular fresh water sources ALSO emit badwater, not only the dedicated badwater sources. The main river does not stay clean. From early in the game, use water.sources, water.trace and weather.forecast (thisCycleHazard.type is Drought or Badtide even in temperate weather; do not read cycleLength as the hazard length). Trace the main river from its source(s) to the pumps and farms, and plan a dam or floodgate upstream to cut off or divert that flow during a badtide. Keep a clean reservoir or full tanks. Unlock floodgates early (budget science). Close the gates before the badtide starts, and reopen them once it ends. Default play speed is the fastest button (index 3, UI 3x, timescale 7).
8. Water intake, layout and idle workplaces (human feedback): before placing a building with a water intake, dry-run place and check the noWaterAtIntake warning and intakeDepth (or water.region; use summary=true or step for a whole-map scan). Do not place unless the intake is underwater, or pass force:true if you really mean to. On a dry-run, use pathTilesNeeded and suggestedPath (a straight or L-shaped line) and layout.slots to keep paths short and straight. Build in functional groups (housing, food, water, industry blocks) along a grid or spine; extend existing straight paths; keep the layout symmetric where the terrain allows. Pause finished buildings that cannot currently operate (buildings.idleStaffed) so they do not hold a worker, especially when workers are short. Reasons come from the game's own statuses and component state. Night or commuting is not the same as "can't operate." Use nature.list for crops, trees and bushes (buildings.list excludes them unless includeNatural is true).
9. Hazard readiness (human feedback): fill every tank before a drought. Never pause a working pump within 2 days of a hazard. Size tank capacity to at least 1.3 × beavers × the longest hazard length. Check with hazard.readiness, which alerts when the reserve is short, tanks are not full, or a working pump is paused within 2 days of a hazard (or during one).
10. On a game over or a big mistake, write a lesson with a concrete rule. When the player gives feedback, record a lesson with source="human", importance 95+, pinned.
"""

PROMPT_TEXT = """Start a Timber Mind play session for this Timberborn settlement.

Read these first (MCP resources or tools): timbermind://skill/start-here, timbermind://skill/survival-playbook, timbermind://skill/FEEDBACK, and timbermind://lessons. Then call timbermind_start and read the summary.

Follow the survival playbook (water and food reserves before growth). Check the live wiki (timbermind_wiki_search / timbermind_wiki_page) before relying on bundled knowledge for a building or mechanic.

Log each decision to the ledger before you act. Dry-run every placement.

Game speed (human feedback): the default whenever you are not placing or handling an emergency is the FASTEST button — index 3, the UI's "3x", timescale 7 (`speed.set {speed:3}` or {button:"3x"} or {timescale:7}). The in-game buttons are labeled 1x/2x/3x but run at timescale 1/3/7:
index | UI button | timescale
0 | pause | 0
1 | 1x | 1
2 | 2x | 3
3 | 3x | 7
Pause before any placement (building, path or road), even one tile; dry-run, place, verify, then return to speed 3 (UI 3x, timescale 7) immediately. Pause for emergencies (food or water under 2 days, a death, a fire or flood, an unprepared hazard). Do not leave the game paused between turns unless the colony is in danger.

Close pending ledger outcomes about every in-game day (or when the effect is visible). The same daily check must track the population trend (human feedback): keep spare housing just ahead of food and water capacity so the population grows steadily and replaces beavers lost to old age.

Hazard planning from day 1 (human feedback): on hard difficulty, a badtide or drought can arrive any cycle. Early in the game, scout where water enters the map and the badwater sources, and plan dams, levees and floodgates to divert a badtide away from the pumps and farms before it's needed. Keep the clean-water tanks full. After every hazard, prepare for the next one right away.

Badtide from fresh sources (human feedback): during a badtide, the regular fresh water sources ALSO emit badwater, not only the dedicated badwater sources. The main river does not stay clean. From early in the game, use water.sources, water.trace and weather.forecast (thisCycleHazard.type is Drought or Badtide even in temperate weather; do not read cycleLength as the hazard length). Trace the main river from its source(s) to the pumps and farms, and plan a dam or floodgate upstream to cut off or divert that flow during a badtide. Keep a clean reservoir or full tanks. Unlock floodgates early (budget science). Close the gates before the badtide starts, and reopen them once it ends. Default play speed is the fastest button (index 3, UI 3x, timescale 7).

Water intake, layout and idle workplaces (human feedback): before placing a building with a water intake, dry-run place and check the noWaterAtIntake warning and intakeDepth (or water.region; use summary=true or step for a whole-map scan). Do not place unless the intake is underwater, or pass force:true if you really mean to. Use pathTilesNeeded, suggestedPath and layout.slots. Build in functional groups along a straight path spine; extend existing paths. Pause buildings that cannot operate (buildings.idleStaffed) so they do not hold a worker. Use nature.list for crops, trees and bushes.

Hazard readiness (human feedback): fill every tank before a drought. Never pause a working pump within 2 days of a hazard. Size tank capacity to at least 1.3 × beavers × the longest hazard length. Check with hazard.readiness.

Record player feedback as a lesson with source=human.
"""


def _tools_path():
    for path in (os.path.join(HERE, "tools.json"), os.path.join(HERE, "..", "mcp", "tools.json")):
        if os.path.isfile(path):
            return path
    raise SystemExit("tools.json not found next to mcp_server.py or at ../mcp/tools.json")


with open(_tools_path(), "r", encoding="utf-8") as f:
    TOOLS = json.load(f)["tools"]

tm = TimberMind()


def _dump(obj):
    if isinstance(obj, str):
        return obj
    return json.dumps(obj, ensure_ascii=False, separators=(",", ":"), default=str)


def _offline_bundle_search(query):
    pages = _bundled_pages()
    q = (query or "").lower().split()
    scored = []
    for name, body in pages:
        blob = (name + "\n" + body).lower()
        score = sum(blob.count(w) for w in q if w)
        if score:
            scored.append((score, name, body))
    scored.sort(reverse=True)
    results = []
    for score, name, body in scored[:8]:
        results.append({"title": name, "snippet": body[:280].replace("\n", " "), "url": None, "wordcount": len(body.split())})
    return {
        "ok": True, "source": "offline snapshot", "cached": False, "query": query,
        "results": results, "message": "Wiki unreachable; searched bundled Timber Mind knowledge and skills.",
    }


def _offline_bundle_page(title):
    pages = _bundled_pages()
    want = (title or "").lower().replace(" ", "-").replace("_", "-")
    best = None
    best_score = -1
    for name, body in pages:
        key = name.lower()
        score = 100 if want in key or key in want else 0
        if title and title.lower() in body.lower():
            score += 5 + body.lower().count(title.lower())
        if score > best_score:
            best_score = score
            best = (name, body)
    if not best or best_score <= 0:
        return {
            "ok": False, "source": "offline snapshot", "title": title,
            "message": "Wiki unreachable and no bundled page matched that title. Available: " + ", ".join(n for n, _ in pages),
        }
    return {
        "ok": True, "source": "offline snapshot", "cached": False, "title": best[0],
        "requested": title, "text": best[1], "chars": len(best[1]),
        "message": "Wiki unreachable; this is a bundled knowledge/skill page, not the live wiki.",
    }


def _bundled_pages():
    out = []
    try:
        idx = tm.ai()
        for kind, names in (("knowledge", idx.get("knowledge") or []), ("skills", idx.get("skills") or [])):
            for name in names:
                try:
                    text = tm.knowledge(name) if kind == "knowledge" else tm.skill(name)
                    out.append(("%s/%s" % (kind, name), text if isinstance(text, str) else _dump(text)))
                except Exception:
                    continue
    except Exception:
        pass
    if out:
        return out
    # Repo checkout fallback (developer box, game not running)
    for folder in ("knowledge", "skills"):
        root = os.path.normpath(os.path.join(HERE, "..", "..", "src", "TimberMind", "Resources", folder))
        if not os.path.isdir(root):
            continue
        for fn in sorted(os.listdir(root)):
            if fn.endswith(".md"):
                with open(os.path.join(root, fn), "r", encoding="utf-8") as f:
                    out.append(("%s/%s" % (folder, fn[:-3]), f.read()))
    return out


def _wiki_search(a):
    try:
        return wiki.search(a.get("query") or "", a.get("limit") or 8)
    except (urllib.error.URLError, TimeoutError, OSError, ValueError) as exc:
        r = wiki.wiki_unreachable(exc)
        r.update(_offline_bundle_search(a.get("query") or ""))
        r["ok"] = True
        r["source"] = "offline snapshot"
        r["error"] = "wiki_unreachable"
        return r


def _wiki_page(a):
    try:
        result = wiki.page(a.get("title") or "")
        if result.get("ok") is False and result.get("error") not in (None, "missing_title") and result.get("source") == "live":
            # missingtitle etc. are real wiki answers, not an outage
            return result
        return result
    except (urllib.error.URLError, TimeoutError, OSError, ValueError) as exc:
        r = wiki.wiki_unreachable(exc)
        r.update(_offline_bundle_page(a.get("title") or ""))
        r["source"] = "offline snapshot"
        r["error"] = "wiki_unreachable"
        return r


def call(name, a):
    a = dict(a or {})
    if name == "timbermind_start":
        return {"ai": tm.ai(), "lessons": tm.lessons(), "summary": tm.summary()}
    if name == "timbermind_capabilities":
        return tm.capabilities(a.get("kind"), a.get("tag"), a.get("implemented"))
    if name == "timbermind_query":
        return tm.query(a["name"], **(a.get("args") or {}))
    if name == "timbermind_action":
        return tm.action(a["name"], dry_run=a.get("dryRun", False), **(a.get("args") or {}))
    if name == "timbermind_batch":
        return tm.batch(a["items"], a.get("stopOnError", True), a.get("dryRun", False))
    if name == "timbermind_doc":
        return tm.skill(a["name"]) if a.get("type", "skills") == "skills" else tm.knowledge(a["name"])
    if name == "timbermind_ledger_add":
        return tm.ledger_add(**a)
    if name == "timbermind_ledger_update":
        eid = a.pop("id")
        return tm.ledger_update(eid, **a)
    if name == "timbermind_ledger_list":
        return tm.ledger(**a)
    if name == "timbermind_lesson_add":
        return tm.lesson_add(**a)
    if name == "timbermind_lessons":
        return tm.lessons(**a)
    if name == "timbermind_wiki_search":
        return _wiki_search(a)
    if name == "timbermind_wiki_page":
        return _wiki_page(a)
    raise ValueError("unknown tool " + name)


def list_resources():
    idx = tm.ai()
    resources = []
    for name in idx.get("skills") or []:
        resources.append({
            "uri": "timbermind://skill/" + name,
            "name": "skill: " + name,
            "description": "Timber Mind skill playbook (live from /bridge/ai/skills/%s)" % name,
            "mimeType": "text/markdown",
        })
    for name in idx.get("knowledge") or []:
        resources.append({
            "uri": "timbermind://knowledge/" + name,
            "name": "knowledge: " + name,
            "description": "Bundled wiki snapshot (live from /bridge/ai/knowledge/%s). Prefer timbermind_wiki_page for current articles." % name,
            "mimeType": "text/markdown",
        })
    resources.append({
        "uri": "timbermind://lessons",
        "name": "lessons",
        "description": "Cross-game lessons. Read before playing and after a game over.",
        "mimeType": "application/json",
    })
    return resources


def read_resource(uri):
    if not uri:
        raise ValueError("uri is required")
    if uri == "timbermind://lessons":
        return uri, "application/json", _dump(tm.lessons())
    if uri.startswith("timbermind://skill/"):
        name = uri.split("/", 3)[-1]
        return uri, "text/markdown", tm.skill(name)
    if uri.startswith("timbermind://knowledge/"):
        name = uri.split("/", 3)[-1]
        return uri, "text/markdown", tm.knowledge(name)
    raise ValueError("unknown resource " + uri)


def list_prompts():
    return [{
        "name": "play_timberborn",
        "description": "Start a play session: read skills, human-feedback rules and lessons, then play this settlement through Timber Mind.",
        "arguments": [{
            "name": "goal",
            "description": "Optional focus, e.g. 'survive the next drought' or 'grow without a housing crunch'.",
            "required": False,
        }],
    }]


def get_prompt(name, arguments):
    if name != "play_timberborn":
        raise ValueError("unknown prompt " + str(name))
    goal = (arguments or {}).get("goal")
    text = PROMPT_TEXT
    if goal:
        text += "\nThe player's stated goal: %s\n" % goal
    return {
        "description": "Play this Timberborn settlement through Timber Mind.",
        "messages": [{"role": "user", "content": {"type": "text", "text": text}}],
    }


def send(obj):
    sys.stdout.write(json.dumps(obj, ensure_ascii=False, separators=(",", ":")) + "\n")
    sys.stdout.flush()


def err_result(mid, message, status=None, error=None):
    payload = {"message": message}
    if status is not None:
        payload["status"] = status
    if error:
        payload["error"] = error
    send({"jsonrpc": "2.0", "id": mid, "result": {"isError": True, "content": [{"type": "text", "text": _dump(payload)}]}})


def rpc_error(mid, code, message):
    send({"jsonrpc": "2.0", "id": mid, "error": {"code": code, "message": message}})


def handle(msg):
    mid, method = msg.get("id"), msg.get("method")
    params = msg.get("params") or {}
    if method == "initialize":
        send({"jsonrpc": "2.0", "id": mid, "result": {
            "protocolVersion": "2024-11-05",
            "capabilities": {"tools": {}, "resources": {}, "prompts": {}},
            "serverInfo": {"name": "timber-mind", "version": "0.1.3"},
            "instructions": INSTRUCTIONS,
        }})
        return
    if method == "ping":
        if mid is not None:
            send({"jsonrpc": "2.0", "id": mid, "result": {}})
        return
    if method == "notifications/initialized" or method == "initialized" or method is None:
        return
    if method == "tools/list":
        send({"jsonrpc": "2.0", "id": mid, "result": {"tools": TOOLS}})
        return
    if method == "tools/call":
        try:
            result = call(params.get("name"), dict(params.get("arguments") or {}))
            send({"jsonrpc": "2.0", "id": mid, "result": {"content": [{"type": "text", "text": _dump(result)}]}})
        except TimberMindError as e:
            err_result(mid, e.error.get("message") if isinstance(e.error, dict) else str(e), e.status, e.error)
        except Exception as e:
            err_result(mid, str(e))
        return
    if method == "resources/list":
        try:
            send({"jsonrpc": "2.0", "id": mid, "result": {"resources": list_resources()}})
        except TimberMindError as e:
            rpc_error(mid, -32000, e.error.get("message") if isinstance(e.error, dict) else str(e))
        except Exception as e:
            rpc_error(mid, -32000, str(e))
        return
    if method == "resources/read":
        try:
            uri, mime, text = read_resource(params.get("uri"))
            send({"jsonrpc": "2.0", "id": mid, "result": {"contents": [{"uri": uri, "mimeType": mime, "text": text}]}})
        except TimberMindError as e:
            rpc_error(mid, -32000, e.error.get("message") if isinstance(e.error, dict) else str(e))
        except Exception as e:
            rpc_error(mid, -32002, str(e))
        return
    if method == "prompts/list":
        send({"jsonrpc": "2.0", "id": mid, "result": {"prompts": list_prompts()}})
        return
    if method == "prompts/get":
        try:
            send({"jsonrpc": "2.0", "id": mid, "result": get_prompt(params.get("name"), params.get("arguments") or {})})
        except Exception as e:
            rpc_error(mid, -32602, str(e))
        return
    if mid is not None:
        rpc_error(mid, -32601, "method not found")


def main():
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        try:
            msg = json.loads(line)
        except ValueError:
            continue
        try:
            handle(msg)
        except Exception as e:
            mid = msg.get("id") if isinstance(msg, dict) else None
            if mid is not None:
                rpc_error(mid, -32603, str(e))


if __name__ == "__main__":
    main()
