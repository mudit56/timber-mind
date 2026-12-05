"""Timber Mind Python client (stdlib only).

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
import urllib.error
import urllib.parse
import urllib.request


class TimberMindError(Exception):
    def __init__(self, status, error):
        self.status, self.error = status, error or {}
        super().__init__(f"{status} {self.error.get('code')}: {self.error.get('message')}")


class TimberMind:
    def __init__(self, base_url=None, token=None, timeout=30):
        self.base = (base_url or os.environ.get("TIMBERMIND_URL", "http://localhost:8080")).rstrip("/") + "/bridge"
        self.token = token or os.environ.get("TIMBERMIND_TOKEN")
        self.timeout = timeout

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
            raise TimberMindError(e.code, j.get("error"))

    @staticmethod
    def _result(j):
        return j.get("result", j) if isinstance(j, dict) else j

    # discovery / docs
    def ai(self): return self._req("GET", "/ai")
    def capabilities(self, kind=None, tag=None, implemented=None):
        p = {k: v for k, v in {"kind": kind, "tag": tag, "implemented": "true" if implemented else None}.items() if v}
        return self._req("GET", "/capabilities", params=p or None)
    def skill(self, name): return self._req("GET", f"/ai/skills/{name}", raw=True)
    def knowledge(self, name): return self._req("GET", f"/ai/knowledge/{name}", raw=True)

    # core
    def query(self, name, **args): return self._result(self._req("POST", f"/query/{name}", args))
    def action(self, name, dry_run=False, **args):
        return self._result(self._req("POST", f"/action/{name}", args, {"dryRun": "true"} if dry_run else None))
    def batch(self, items, stop_on_error=True, dry_run=False):
        return self._req("POST", "/batch", {"items": items, "stopOnError": stop_on_error, "dryRun": dry_run})
    def summary(self): return self.query("summary")
    def events(self, since=0): return self._result(self._req("GET", "/events", params={"since": since}))

    # ledger
    def ledger(self, **filters): return self._result(self._req("GET", "/ledger", params=filters or None))
    def ledger_add(self, **entry): return self._result(self._req("POST", "/ledger/entry", entry))
    def ledger_update(self, entry_id, **fields): return self._result(self._req("PATCH", f"/ledger/entry/{entry_id}", fields))
    def lessons(self, **filters): return self._result(self._req("GET", "/ledger/lessons", params=filters or None))
    def lesson_add(self, **lesson): return self._result(self._req("POST", "/ledger/lessons", lesson))


if __name__ == "__main__":
    tm = TimberMind()
    print(json.dumps(tm.summary(), indent=2))
