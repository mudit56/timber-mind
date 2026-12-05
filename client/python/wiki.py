"""Live Timberborn wiki client (stdlib only, Python 3.9+).

Fetches timberborn.wiki.gg through the MediaWiki API, returns cleaned plain text,
and caches results for about a day under ~/Documents/Timberborn/TimberMind/wiki-cache/
(override with TIMBERMIND_WIKI_CACHE). If the wiki is unreachable, callers should
fall back to bundled knowledge pages and label the result "offline snapshot".
"""
from __future__ import annotations

import hashlib
import html
import json
import os
import re
import time
import urllib.error
import urllib.parse
import urllib.request
from typing import Any, Dict, List, Optional

API = "https://timberborn.wiki.gg/api.php"
WIKI = "https://timberborn.wiki.gg/wiki/"
TTL_SECONDS = 24 * 60 * 60
USER_AGENT = "TimberMind/0.1.2 (https://github.com/mudit56/timber-mind; wiki cache for a Timberborn mod)"
MAX_TEXT = 20000


def cache_dir():
    override = os.environ.get("TIMBERMIND_WIKI_CACHE")
    if override:
        return override
    return os.path.join(os.path.expanduser("~"), "Documents", "Timberborn", "TimberMind", "wiki-cache")


def _cache_path(kind, key):
    safe = re.sub(r"[^A-Za-z0-9._-]+", "_", key).strip("_")[:80] or "x"
    digest = hashlib.sha1((kind + "\0" + key).encode("utf-8")).hexdigest()[:10]
    return os.path.join(cache_dir(), "%s-%s-%s.json" % (kind, safe, digest))


def _read_cache(kind, key, ttl=TTL_SECONDS):
    path = _cache_path(kind, key)
    try:
        with open(path, "r", encoding="utf-8") as f:
            data = json.load(f)
        fetched = float(data.get("fetchedEpoch") or 0)
        if fetched and (time.time() - fetched) < ttl:
            data["cached"] = True
            return data
    except (OSError, ValueError, TypeError):
        return None
    return None


def _write_cache(kind, key, data):
    path = _cache_path(kind, key)
    try:
        os.makedirs(os.path.dirname(path), exist_ok=True)
        tmp = path + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False, indent=0)
        os.replace(tmp, path)
    except OSError:
        pass
    return data


def _get(params, timeout=20):
    qs = urllib.parse.urlencode(params)
    req = urllib.request.Request(API + "?" + qs, headers={"User-Agent": USER_AGENT, "Accept": "application/json"})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def _strip_html(text):
    text = re.sub(r"(?is)<script[^>]*>.*?</script>", " ", text)
    text = re.sub(r"(?is)<style[^>]*>.*?</style>", " ", text)
    text = re.sub(r"(?is)<br\s*/?>", "\n", text)
    text = re.sub(r"(?is)</p>", "\n\n", text)
    text = re.sub(r"(?is)</tr>", "\n", text)
    text = re.sub(r"(?is)</(h[1-6]|div|li|ul|ol)>", "\n", text)
    text = re.sub(r"(?is)<[^>]+>", "", text)
    text = html.unescape(text)
    text = re.sub(r"\[edit[^\]]*\]", "", text)
    text = re.sub(r"[ \t]+", " ", text)
    text = re.sub(r" *\n *", "\n", text)
    text = re.sub(r"\n{3,}", "\n\n", text)
    return text.strip()


def _clean_wikitext(text):
    if not text:
        return ""
    text = re.sub(r"(?s)<!--.*?-->", " ", text)
    text = re.sub(r"(?is)<ref[^>]*>.*?</ref>", " ", text)
    text = re.sub(r"(?is)<ref[^>]*/>", " ", text)
    # drop files and categories
    text = re.sub(r"\[\[(?:File|Image|Category|Cat):[^\]]*\]\]", " ", text, flags=re.I)
    # nested templates: a few passes
    for _ in range(8):
        nxt = re.sub(r"\{\{[^{}]*\}\}", " ", text)
        if nxt == text:
            break
        text = nxt
    text = re.sub(r"\[\[([^|\]]+)\|([^\]]+)\]\]", r"\2", text)
    text = re.sub(r"\[\[([^\]]+)\]\]", r"\1", text)
    text = re.sub(r"\[https?://\S+\s+([^\]]+)\]", r"\1", text)
    text = re.sub(r"'{2,}", "", text)
    text = re.sub(r"^={1,6}\s*(.*?)\s*={1,6}\s*$", r"\n\1\n", text, flags=re.M)
    text = re.sub(r"^[*#:]+\s?", "", text, flags=re.M)
    text = re.sub(r"(?is)<[^>]+>", "", text)
    text = re.sub(r"[ \t]+", " ", text)
    text = re.sub(r"\n{3,}", "\n\n", text)
    return text.strip()


def _trim(text):
    text = (text or "").strip()
    if len(text) > MAX_TEXT:
        return text[:MAX_TEXT].rstrip() + "\n\n[truncated]"
    return text


def wiki_unreachable(exc):
    return {
        "ok": False,
        "source": "offline snapshot",
        "error": "wiki_unreachable",
        "message": "Could not reach timberborn.wiki.gg (%s). Using bundled knowledge pages as an offline snapshot." % exc,
    }


def search(query, limit=8):
    query = (query or "").strip()
    if not query:
        return {"ok": False, "error": "missing_query", "message": "query is required"}
    cached = _read_cache("search", query.lower())
    if cached:
        return cached
    raw = _get({
        "action": "query", "list": "search", "srsearch": query,
        "srlimit": max(1, min(int(limit), 20)), "srprop": "snippet|wordcount|size|timestamp",
        "format": "json", "utf8": "1",
    })
    hits = (((raw or {}).get("query") or {}).get("search")) or []
    results = []
    for h in hits:
        title = h.get("title") or ""
        results.append({
            "title": title,
            "snippet": _trim(_strip_html(h.get("snippet") or "")),
            "wordcount": h.get("wordcount"),
            "url": WIKI + urllib.parse.quote(title.replace(" ", "_")),
        })
    data = {
        "ok": True, "source": "live", "cached": False, "query": query,
        "fetched": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "fetchedEpoch": time.time(),
        "total": ((raw.get("query") or {}).get("searchinfo") or {}).get("totalhits"),
        "results": results,
        "wiki": "https://timberborn.wiki.gg",
    }
    return _write_cache("search", query.lower(), data)


def page(title):
    title = (title or "").strip()
    if not title:
        return {"ok": False, "error": "missing_title", "message": "title is required"}
    cached = _read_cache("page", title)
    if cached:
        return cached
    raw = _get({
        "action": "parse", "page": title, "prop": "text",
        "redirects": "1", "disablelimitreport": "1", "format": "json", "utf8": "1",
    })
    if raw.get("error"):
        code = (raw["error"] or {}).get("code") or "error"
        msg = (raw["error"] or {}).get("info") or str(raw["error"])
        return {"ok": False, "error": code, "message": msg, "title": title, "source": "live"}
    parsed = raw.get("parse") or {}
    resolved = parsed.get("title") or title
    html = ""
    tx = parsed.get("text")
    if isinstance(tx, dict):
        html = tx.get("*") or ""
    elif isinstance(tx, str):
        html = tx
    # Prefer rendered HTML so infobox/templates expand; fall back to cleaned wikitext.
    text = _trim(_strip_html(html))
    if len(text) < 80:
        raw2 = _get({
            "action": "parse", "page": title, "prop": "wikitext",
            "redirects": "1", "format": "json", "utf8": "1",
        })
        wt = ((raw2.get("parse") or {}).get("wikitext")) or {}
        wikitext = wt.get("*") if isinstance(wt, dict) else (wt or "")
        alt = _trim(_clean_wikitext(wikitext))
        if len(alt) > len(text):
            text = alt
    data = {
        "ok": True, "source": "live", "cached": False, "title": resolved,
        "requested": title,
        "url": WIKI + urllib.parse.quote(resolved.replace(" ", "_")),
        "text": text,
        "chars": len(text),
        "fetched": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "fetchedEpoch": time.time(),
        "wiki": "https://timberborn.wiki.gg",
    }
    return _write_cache("page", title, data)
