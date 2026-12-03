"""Serves Builds/Web at http://localhost:8123 with the headers itch.io uses for .gz files.

    python Tools/web/serve.py
"""
import functools
import http.server
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2] / "Builds" / "Web"


class Handler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        path = self.path.split("?")[0]
        if path.endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def guess_type(self, path):
        p = str(path)
        if p.endswith(".wasm.gz"):
            return "application/wasm"
        if p.endswith(".js.gz"):
            return "application/javascript"
        return super().guess_type(path)


http.server.ThreadingHTTPServer(("127.0.0.1", 8123), functools.partial(Handler, directory=str(ROOT))).serve_forever()
