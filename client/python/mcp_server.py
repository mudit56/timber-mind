"""Minimal stdio MCP server exposing Timber Mind to MCP clients (no dependencies).

Tools: one generic tool per kind plus discovery and ledger helpers (stable list; the
live capability registry is read through the `timbermind_capabilities` tool).

Config example (Claude Desktop / any MCP client):
  {"mcpServers": {"timbermind": {"command": "python3", "args": ["/path/to/client/python/mcp_server.py"],
                                  "env": {"TIMBERMIND_URL": "http://localhost:8080"}}}}
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timbermind import TimberMind, TimberMindError  # noqa: E402

TOOLS = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "mcp", "tools.json")))["tools"]
tm = TimberMind()


def call(name, a):
    if name == "timbermind_start": return {"ai": tm.ai(), "lessons": tm.lessons(), "summary": tm.summary()}
    if name == "timbermind_capabilities": return tm.capabilities(a.get("kind"), a.get("tag"), a.get("implemented"))
    if name == "timbermind_query": return tm.query(a["name"], **(a.get("args") or {}))
    if name == "timbermind_action": return tm.action(a["name"], dry_run=a.get("dryRun", False), **(a.get("args") or {}))
    if name == "timbermind_batch": return tm.batch(a["items"], a.get("stopOnError", True), a.get("dryRun", False))
    if name == "timbermind_doc": return tm.skill(a["name"]) if a.get("type", "skills") == "skills" else tm.knowledge(a["name"])
    if name == "timbermind_ledger_add": return tm.ledger_add(**a)
    if name == "timbermind_ledger_update": eid = a.pop("id"); return tm.ledger_update(eid, **a)
    if name == "timbermind_ledger_list": return tm.ledger(**a)
    if name == "timbermind_lessons": return tm.lessons(**a)
    raise ValueError("unknown tool " + name)


def send(o):
    sys.stdout.write(json.dumps(o) + "\n"); sys.stdout.flush()


for line in sys.stdin:
    try:
        msg = json.loads(line)
    except ValueError:
        continue
    mid, method = msg.get("id"), msg.get("method")
    if method == "initialize":
        send({"jsonrpc": "2.0", "id": mid, "result": {"protocolVersion": "2024-11-05", "capabilities": {"tools": {}}, "serverInfo": {"name": "timber-mind", "version": "0.1.0"}}})
    elif method == "tools/list":
        send({"jsonrpc": "2.0", "id": mid, "result": {"tools": TOOLS}})
    elif method == "tools/call":
        p = msg.get("params", {})
        try:
            r = call(p.get("name"), dict(p.get("arguments") or {}))
            send({"jsonrpc": "2.0", "id": mid, "result": {"content": [{"type": "text", "text": r if isinstance(r, str) else json.dumps(r, indent=1)}]}})
        except TimberMindError as e:
            send({"jsonrpc": "2.0", "id": mid, "result": {"isError": True, "content": [{"type": "text", "text": json.dumps({"status": e.status, "error": e.error})}]}})
        except Exception as e:  # noqa: BLE001
            send({"jsonrpc": "2.0", "id": mid, "result": {"isError": True, "content": [{"type": "text", "text": str(e)}]}})
    elif mid is not None:
        send({"jsonrpc": "2.0", "id": mid, "error": {"code": -32601, "message": "method not found"}})
