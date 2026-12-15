# Local test server for the breakpoint test.
# Fix from run 1: HTTP/1.1 keep-alive, so k6 reuses connections instead of opening
# a new one per request (which exhausted the Mac's local ports).
# Run: python3 k6/local/server.py
import json
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler

BODY = json.dumps([{"userId": i % 10 + 1, "id": i, "title": f"post {i}", "body": "x" * 200}
                   for i in range(1, 201)]).encode()

class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"          # keep connections open

    def do_GET(self):
        if self.path != "/posts.json":
            self.send_response(404); self.send_header("Content-Length", "0"); self.end_headers(); return
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(BODY)))
        self.end_headers()
        self.wfile.write(BODY)

    def log_message(self, *args):          # silence per-request logging (it slows the server)
        pass

if __name__ == "__main__":
    print("Serving on http://localhost:8000 (keep-alive on, Ctrl+C to stop)")
    ThreadingHTTPServer(("127.0.0.1", 8000), Handler).serve_forever()
