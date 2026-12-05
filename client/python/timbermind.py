"""Timber Mind Python client (stdlib only, Python 3.9+).

    from timbermind import TimberMind
    tm = TimberMind()                      # http://localhost:8080
    print(tm.summary()["weather"])
    tm.action("speed.set", speed=0)
    tm.action("place", dry_run=True, template="Path", placements=[{"x": 10, "y": 10, "z": 2}])
    eid = tm.ledger_add(kind="decision", title="...", reasoning="...", expectedImpact="...")["entry"]["id"]
    tm.ledger_update(eid, observedImpact="...", outcome="success")
"""
import json
import os
import socket
import urllib.error
import urllib.parse
import urllib.request

OFFLINE_MESSAGE = (
    "Cannot reach Timber Mind at {url}. Start Timberborn, enable the Timber Mind mod, "
    "and load a save. The HTTP API starts with the save (default http://localhost:8080). "
    "If you changed the port, set TIMBERMIND_URL."
)
TIMEOUT_MESSAGE = (
    "Timed out talking to Timber Mind at {url}. Is Timberborn running with a save loaded, "
    "and is the HTTP API started?"
)


def _is_unreachable(exc):
    reason = getattr(exc, "reason", exc)
    if isinstance(reason, (ConnectionRefusedError, ConnectionResetError, BrokenPipeError)):
        return True
    errno = getattr(reason, "errno", None) or getattr(exc, "errno", None)
    if errno in (61, 111, 10061, 10060, 51, 64, 65):
        return True
    text = ("%s %s" % (exc, reason)).lower()
    needles = (
        "connection refused", "actively refused", "errno 61", "errno 111",
        "10061", "10060", "failed to establish", "network is unreachable",
        "name or service not known", "nodename nor servname", "no route to host",
    )
    return any(n in text for n in needles)


class TimberMindError(Exception):
    def __init__(self, status, error):
        self.status, self.error = status, error or {}
        super(TimberMindError, self).__init__(
            "%s %s: %s" % (status, self.error.get("code"), self.error.get("message"))
        )


class TimberMind:
    def __init__(self, base_url=None, token=None, timeout=30):
        self.origin = (base_url or os.environ.get("TIMBERMIND_URL") or "http://localhost:8080").rstrip("/")
        self.base = self.origin + "/bridge"
        self.token = token or os.environ.get("TIMBERMIND_TOKEN")
        self.timeout = timeout

    def _offline(self, template, exc=None):
        msg = template.format(url=self.origin)
        if exc is not None:
            msg = "%s (%s)" % (msg, exc)
        return TimberMindError(0, {"code": "game_not_running", "message": msg})

    def _req(self, method, path, body=None, params=None, raw=False):
        url = self.base + path + ("?" + urllib.parse.urlencode(params) if params else "")
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(url, data=data, method=method)
        req.add_header("Content-Type", "application/json")
        if self.token:
            req.add_header("X-TimberMind-Token", self.token)
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as r:
                text = r.read().decode()
                return text if raw else json.loads(text)
        except urllib.error.HTTPError as e:
            text = e.read().decode()
            try:
                j = json.loads(text)
            except ValueError:
                raise TimberMindError(e.code, {"message": text})
            raise TimberMindError(e.code, j.get("error") or {"message": text})
        except socket.timeout as e:
            raise self._offline(TIMEOUT_MESSAGE, e)
        except urllib.error.URLError as e:
            reason = getattr(e, "reason", e)
            if isinstance(reason, socket.timeout) or _is_unreachable(e):
                template = TIMEOUT_MESSAGE if isinstance(reason, socket.timeout) else OFFLINE_MESSAGE
                raise self._offline(template, e)
            raise TimberMindError(0, {"code": "network_error", "message": "Network error talking to Timber Mind at %s: %s" % (self.origin, e)})

    @staticmethod
    def _result(j):
        return j.get("result", j) if isinstance(j, dict) else j

    # discovery / docs
    def ai(self):
        return self._req("GET", "/ai")

    def capabilities(self, kind=None, tag=None, implemented=None):
        p = {k: v for k, v in {"kind": kind, "tag": tag, "implemented": "true" if implemented else None}.items() if v}
        return self._req("GET", "/capabilities", params=p or None)

    def skill(self, name):
        return self._req("GET", "/ai/skills/%s" % name, raw=True)

    def knowledge(self, name):
        return self._req("GET", "/ai/knowledge/%s" % name, raw=True)

    def skills_index(self):
        return self._result(self._req("GET", "/ai/skills"))

    def knowledge_index(self):
        return self._result(self._req("GET", "/ai/knowledge"))

    # core
    def query(self, name, **args):
        return self._result(self._req("POST", "/query/%s" % name, args))

    def action(self, name, dry_run=False, **args):
        return self._result(self._req("POST", "/action/%s" % name, args, {"dryRun": "true"} if dry_run else None))

    def batch(self, items, stop_on_error=True, dry_run=False):
        return self._req("POST", "/batch", {"items": items, "stopOnError": stop_on_error, "dryRun": dry_run})

    def summary(self):
        return self.query("summary")

    def events(self, since=0):
        return self._result(self._req("GET", "/events", params={"since": since}))

    # ledger
    def ledger(self, **filters):
        return self._result(self._req("GET", "/ledger", params=filters or None))

    def ledger_add(self, **entry):
        return self._result(self._req("POST", "/ledger/entry", entry))

    def ledger_update(self, entry_id, **fields):
        return self._result(self._req("PATCH", "/ledger/entry/%s" % entry_id, fields))

    def lessons(self, **filters):
        return self._result(self._req("GET", "/ledger/lessons", params=filters or None))

    def lesson_add(self, **lesson):
        return self._result(self._req("POST", "/ledger/lessons", lesson))


if __name__ == "__main__":
    tm = TimberMind()
    print(json.dumps(tm.summary(), indent=2))
