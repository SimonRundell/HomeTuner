"""A tiny stand-in for an Xtream Codes server, for testing HomeTuner without an account.

Usage: python mock_xtream.py clip.ts [port]
Log in with server http://127.0.0.1:8099, user "demo", password "demo-pass".
The clip is sent over and over at about real-time speed, like a live channel.
Make one with: ffmpeg -f lavfi -i testsrc=size=640x360:rate=25 -f lavfi -i sine
               -t 20 -c:v mpeg2video -b:v 800k -c:a mp2 clip.ts
"""
import datetime as dt
import json
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

USER, PASSWORD = "demo", "demo-pass"
CLIP = sys.argv[1]
SECONDS = 20


def guide() -> str:
    """Half-hour programmes from three hours ago to a day ahead."""
    now = dt.datetime.now(dt.timezone.utc).replace(minute=0, second=0, microsecond=0)
    out = ['<?xml version="1.0"?><tv><channel id="Mock.One.uk"><display-name>Mock One</display-name></channel>']
    for i in range(-6, 48):
        start = now + dt.timedelta(minutes=30 * i)
        stop = start + dt.timedelta(minutes=30)
        out.append(f'<programme channel="Mock.One.uk" start="{start:%Y%m%d%H%M%S} +0000" '
                   f'stop="{stop:%Y%m%d%H%M%S} +0000"><title>Mock show {i + 7}</title>'
                   f'<desc>Test programme number {i + 7}.</desc></programme>')
    return "".join(out) + "</tv>"


class Handler(BaseHTTPRequestHandler):
    """Answers the few calls HomeTuner makes."""

    def reply(self, body: str, kind: str = "application/json") -> None:
        data = body.encode()
        self.send_response(200)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self) -> None:
        url = urlparse(self.path)
        query = {k: v[0] for k, v in parse_qs(url.query).items()}
        if url.path.startswith(f"/live/{USER}/{PASSWORD}/"):
            return self.stream()
        if (query.get("username"), query.get("password")) != (USER, PASSWORD):
            return self.reply(json.dumps({"user_info": {"auth": 0}}))
        if url.path == "/xmltv.php":
            return self.reply(guide(), "application/xml")
        action = query.get("action", "")
        if action == "get_live_categories":
            return self.reply(json.dumps([{"category_id": "1", "category_name": "Mock News"}]))
        if action == "get_live_streams":
            return self.reply(json.dumps([
                {"stream_id": 1, "name": "Mock One", "category_id": "1", "epg_channel_id": "Mock.One.uk"},
                {"stream_id": 2, "name": "Mock Two", "category_id": "1", "epg_channel_id": ""},
            ]))
        return self.reply(json.dumps({"user_info": {
            "auth": 1, "status": "Active", "exp_date": str(int(time.time()) + 86400 * 90), "max_connections": "1"}}))

    def stream(self) -> None:
        with open(CLIP, "rb") as clip:
            data = clip.read()
        step = max(188, len(data) // (SECONDS * 10) // 188 * 188)
        self.send_response(200)
        self.send_header("Content-Type", "video/mp2t")
        self.end_headers()
        try:
            while True:
                for i in range(0, len(data), step):
                    self.wfile.write(data[i:i + step])
                    time.sleep(0.095)
        except (BrokenPipeError, ConnectionResetError):
            pass


if __name__ == "__main__":
    port = int(sys.argv[2]) if len(sys.argv) > 2 else 8099
    ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
