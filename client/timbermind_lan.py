#!/usr/bin/env python3
"""Stdlib HTTP proxy: listen on 0.0.0.0:8090 and forward to localhost:8080,
stripping the Origin header so a phone or other LAN client can open the
Timber Mind console (the game rejects non-localhost Origin).

    python3 timbermind_lan.py
    python3 timbermind_lan.py --listen 0.0.0.0:8090 --target 127.0.0.1:8080

SECURITY: this exposes the game API to every device on the network. Anyone
who can reach this port can read and change your colony. Use it only on a
trusted LAN, and consider setting a token in
~/Documents/Timberborn/TimberMind/config.json.
"""
from __future__ import annotations

import argparse
import http.server
import sys
import urllib.error
import urllib.request

TARGET_HOST = "127.0.0.1"
TARGET_PORT = 8080
SKIP_REQ = frozenset(("host", "origin", "content-length", "connection", "transfer-encoding", "keep-alive", "te", "trailer", "upgrade"))
SKIP_RES = frozenset(("transfer-encoding", "connection", "keep-alive", "content-encoding"))


class Handler(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, fmt, *args):
        sys.stderr.write("timbermind_lan: " + (fmt % args) + "\n")

    def do_GET(self):
        self.forward()

    def do_POST(self):
        self.forward()

    def do_PATCH(self):
        self.forward()

    def do_PUT(self):
        self.forward()

    def do_DELETE(self):
        self.forward()

    def do_HEAD(self):
        self.forward()

    def do_OPTIONS(self):
        self.forward()

    def forward(self):
        length = int(self.headers.get("Content-Length") or 0)
        body = self.rfile.read(length) if length else None
        url = "http://%s:%s%s" % (TARGET_HOST, TARGET_PORT, self.path)
        req = urllib.request.Request(url, data=body, method=self.command)
        for key, value in self.headers.items():
            if key.lower() in SKIP_REQ:
                continue
            req.add_header(key, value)
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
                self.send_response(resp.status)
                for key, value in resp.headers.items():
                    if key.lower() in SKIP_RES:
                        continue
                    if key.lower() == "content-length":
                        continue
                    self.send_header(key, value)
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                if self.command != "HEAD":
                    self.wfile.write(data)
        except urllib.error.HTTPError as exc:
            data = exc.read()
            self.send_response(exc.code)
            ctype = exc.headers.get("Content-Type") if exc.headers else None
            if ctype:
                self.send_header("Content-Type", ctype)
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(data)
        except urllib.error.URLError as exc:
            msg = (
                b"Upstream is not reachable at http://%s:%s. "
                b"Start Timberborn, enable Timber Mind, and load a save. (%s)"
                % (TARGET_HOST.encode(), str(TARGET_PORT).encode(), str(exc).encode())
            )
            self.send_response(502)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(msg)))
            self.end_headers()
            self.wfile.write(msg)


def main(argv=None):
    global TARGET_HOST, TARGET_PORT
    parser = argparse.ArgumentParser(description="LAN proxy for the Timber Mind HTTP API (strips Origin).")
    parser.add_argument("--listen", default="0.0.0.0:8090", help="bind address (default 0.0.0.0:8090)")
    parser.add_argument("--target", default="127.0.0.1:8080", help="game HTTP API (default 127.0.0.1:8080)")
    args = parser.parse_args(argv)
    listen_host, listen_port = _split(args.listen, "0.0.0.0", 8090)
    TARGET_HOST, TARGET_PORT = _split(args.target, "127.0.0.1", 8080)
    httpd = http.server.ThreadingHTTPServer((listen_host, listen_port), Handler)
    sys.stderr.write(
        "timbermind_lan: http://%s:%s -> http://%s:%s (Origin stripped). "
        "Open the console at http://<this-machine>:%s/bridge/ui\n"
        % (listen_host, listen_port, TARGET_HOST, TARGET_PORT, listen_port)
    )
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        sys.stderr.write("\ntimbermind_lan: stopped\n")
    finally:
        httpd.server_close()


def _split(value, default_host, default_port):
    if ":" not in value:
        return value, default_port
    host, port = value.rsplit(":", 1)
    return (host or default_host), int(port)


if __name__ == "__main__":
    main()
