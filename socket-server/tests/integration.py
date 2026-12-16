"""Network integration tests with a fake WordPress endpoint; no real credentials needed."""

import argparse
import concurrent.futures
import json
import pathlib
import socket
import subprocess
import tempfile
import threading
import time
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


ROOT = pathlib.Path(__file__).resolve().parents[1]
PROJECT = ROOT / "Server" / "Server.csproj"
DLL = ROOT / "Server" / "bin" / "Release" / "net10.0" / "Server.dll"


class FakeWordPressServer(ThreadingHTTPServer):
    request_queue_size = 64


class FakeWordPress(BaseHTTPRequestHandler):
    requests = []
    lock = threading.Lock()

    def do_GET(self):
        token = self.headers.get("Authorization", "")
        with self.lock:
            self.requests.append((self.path, token))
        status, body = 200, b'{"success":true}'
        if token == "Bearer valid-watch" and "/socket-events" in self.path:
            if self.path.endswith("after=40"):
                body = b'{"success":true,"cursor":41,"events":[{"type":"order_created"}]}'
            elif self.path.endswith("after=41"):
                status, body = 401, b'{"code":"revoked_token"}'
            else:
                body = b'{"success":true,"cursor":40,"events":[]}'
        elif token == "Bearer denied":
            status, body = 403, b'{"code":"forbidden"}'
        elif token == "Bearer invalid":
            status, body = 401, b'{"code":"invalid_token"}'
        elif token == "Bearer revoked":
            status, body = 401, b'{"code":"revoked_token"}'
        elif token == "Bearer failed":
            status, body = 500, b'{"success":true}'
        elif token == "Bearer redirect":
            status = 302
        elif token == "Bearer html":
            body = b'<html>WordPress error</html>'
        elif token == "Bearer false":
            body = b'{"success":false}'
        elif token == "Bearer string":
            body = b'{"success":"true"}'
        elif token == "Bearer no-success":
            body = b'{}'
        elif token == "Bearer array":
            body = b'[]'
        elif token == "Bearer oversized":
            body = b'{"success":true,"padding":"' + b'x' * 17000 + b'"}'
        elif token == "Bearer slow":
            time.sleep(3.5)
        elif token == "Bearer disconnected":
            self.close_connection = True
            return
        elif token == "Bearer delayed-body":
            self.send_response(200)
            self.end_headers()
            time.sleep(3.5)
            self.safe_write(body)
            return
        elif not token.startswith("Bearer valid"):
            status, body = 401, b'{"code":"invalid_token"}'

        self.send_response(status)
        if status == 302:
            self.send_header("Location", "/must-not-follow")
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.safe_write(body)

    def safe_write(self, body):
        try:
            self.wfile.write(body)
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError):
            pass

    def log_message(self, *_):
        pass


class Peer:
    def __init__(self, port):
        self.socket = socket.create_connection(("127.0.0.1", port), timeout=6)
        self.reader = self.socket.makefile("rb")

    def send(self, message):
        self.socket.sendall(json.dumps(message).encode() + b"\n")

    def receive(self):
        line = self.reader.readline()
        if not line:
            raise AssertionError("Server closed before sending a response")
        return json.loads(line)

    def closed(self):
        try:
            return self.reader.read(1) == b""
        except (ConnectionResetError, ConnectionAbortedError):
            return True

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.reader.close()
        self.socket.close()


class IntegrationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.backend = FakeWordPressServer(("127.0.0.1", 0), FakeWordPress)
        cls.thread = threading.Thread(target=cls.backend.serve_forever, daemon=True)
        cls.thread.start()
        with socket.socket() as probe:
            probe.bind(("127.0.0.1", 0))
            cls.port = probe.getsockname()[1]

        cls.temporary = tempfile.TemporaryDirectory(prefix="retail-socket-tests-")
        cls.log_path = pathlib.Path(cls.temporary.name) / "server.log"
        cls.log = cls.log_path.open("w", encoding="utf-8")
        config = pathlib.Path(cls.temporary.name) / "appsettings.json"
        config.write_text(json.dumps({
            "ListenAddress": "127.0.0.1",
            "Port": cls.port,
            "WordPressPermissionUrl": (
                f"http://127.0.0.1:{cls.backend.server_port}/wp-json/retail/v1/permission-check"
            ),
            "AuthenticationTimeoutSeconds": 5,
            "BackendTimeoutSeconds": 3,
            "IdleTimeoutSeconds": 2,
            "MaxMessageBytes": 1024,
            "MaxConnections": 10,
        }), encoding="utf-8")
        cls.process = subprocess.Popen(
            ["dotnet", str(DLL), str(config)], stdout=cls.log, stderr=cls.log,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
        )
        cls.addClassCleanup(cls.cleanup)
        deadline = time.monotonic() + 10
        while time.monotonic() < deadline:
            if cls.process.poll() is not None:
                raise RuntimeError(cls.log_path.read_text(encoding="utf-8"))
            try:
                with socket.create_connection(("127.0.0.1", cls.port), timeout=0.1):
                    return
            except OSError:
                time.sleep(0.05)
        raise RuntimeError("TCP server did not start")

    @classmethod
    def cleanup(cls):
        cls.process.terminate()
        try:
            cls.process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            cls.process.kill()
            cls.process.wait(timeout=5)
        cls.log.close()
        cls.backend.shutdown()
        cls.backend.server_close()
        cls.thread.join(timeout=5)
        cls.temporary.cleanup()

    def assert_rejected(self, message, code):
        with Peer(self.port) as peer:
            peer.send(message)
            result = peer.receive()
            self.assertEqual(result["type"], "auth_result")
            self.assertFalse(result["success"])
            self.assertEqual(result["code"], code)
            self.assertTrue(peer.closed())

    def test_success_ping_disconnect_and_forwarding(self):
        with Peer(self.port) as peer:
            peer.send({"type": "auth", "token": "valid-forwarded"})
            self.assertTrue(peer.receive()["success"])
            peer.send({"type": "ping"})
            self.assertEqual(peer.receive()["type"], "pong")
            peer.send({"type": "disconnect"})
            self.assertEqual(peer.receive()["type"], "disconnected")
            self.assertTrue(peer.closed())
        with FakeWordPress.lock:
            self.assertIn(("/wp-json/retail/v1/permission-check", "Bearer valid-forwarded"),
                          FakeWordPress.requests)

    def test_watch_forwards_updates_and_revalidates_session(self):
        with Peer(self.port) as peer:
            peer.send({"type": "watch", "token": "valid-watch"})
            self.assertTrue(peer.receive()["success"])
            changed = peer.receive()
            self.assertEqual((changed["type"], changed["code"]), ("changed", "order_created"))
            expired = peer.receive()
            self.assertEqual((expired["type"], expired["code"]), ("error", "invalid_token"))
            self.assertTrue(peer.closed())

        with FakeWordPress.lock:
            calls = [path for path, token in FakeWordPress.requests if token == "Bearer valid-watch"]
        self.assertEqual(calls, [
            "/wp-json/retail/v1/socket-events",
            "/wp-json/retail/v1/socket-events?after=40",
            "/wp-json/retail/v1/socket-events?after=41",
        ])

    def test_wordpress_rejections(self):
        for token, code in [("invalid", "invalid_token"), ("revoked", "invalid_token"),
                            ("denied", "forbidden")]:
            with self.subTest(token=token):
                self.assert_rejected({"type": "auth", "token": token}, code)

    def test_fail_closed_on_backend_failures(self):
        for token in ["failed", "redirect", "html", "false", "string", "no-success",
                      "array", "oversized", "slow", "disconnected", "delayed-body"]:
            with self.subTest(token=token):
                self.assert_rejected({"type": "auth", "token": token}, "backend_unavailable")
        with FakeWordPress.lock:
            self.assertFalse(any(path == "/must-not-follow" for path, _ in FakeWordPress.requests))

    def test_auth_required_and_missing_tokens(self):
        self.assert_rejected({"type": "ping"}, "auth_required")
        for token in [None, "", " ", "Bearer valid", "bad\r\nheader", "bad\u007f"]:
            with self.subTest(token=token):
                self.assert_rejected({"type": "auth", "token": token}, "missing_token")

    def test_malformed_frames(self):
        for payload in [b'{invalid}\n', b'[]\n', b'null\n', b'{}\n', b'\n',
                        b'{"type":123}\n', b'{"type":"auth","token":123}\n',
                        b'\xff\n', b'x' * 1025 + b'\n']:
            with self.subTest(payload=payload[:80]):
                with Peer(self.port) as peer:
                    peer.socket.sendall(payload)
                    self.assertEqual(peer.receive()["code"], "invalid_message")
                    self.assertTrue(peer.closed())

    def test_partial_frame_at_eof(self):
        with Peer(self.port) as peer:
            peer.socket.sendall(b'{"type":"auth"}')
            peer.socket.shutdown(socket.SHUT_WR)
            self.assertEqual(peer.receive()["code"], "invalid_message")
            self.assertTrue(peer.closed())

    def test_fragmented_and_coalesced_frames(self):
        with Peer(self.port) as peer:
            peer.socket.sendall(b'{"type":"au')
            time.sleep(0.05)
            peer.socket.sendall(b'th","token":"valid"}\r\n{"type":"ping"}\n{"type":"ping"}\n')
            self.assertTrue(peer.receive()["success"])
            self.assertEqual(peer.receive()["type"], "pong")
            self.assertEqual(peer.receive()["type"], "pong")

    def test_auth_and_idle_timeouts(self):
        with Peer(self.port) as peer:
            self.assertEqual(peer.receive()["code"], "auth_timeout")
            self.assertTrue(peer.closed())
        with Peer(self.port) as peer:
            peer.send({"type": "auth", "token": "valid"})
            self.assertTrue(peer.receive()["success"])
            self.assertEqual(peer.receive()["code"], "idle_timeout")
            self.assertTrue(peer.closed())

    def test_parallel_clients_do_not_share_tokens(self):
        def check(index):
            token = f"valid-parallel-{index}" if index % 2 else "denied"
            with Peer(self.port) as peer:
                peer.send({"type": "auth", "token": token})
                result = peer.receive()
                self.assertEqual(result["success"], bool(index % 2),
                    (index, result, self.log_path.read_text(encoding="utf-8")))
                return True

        with concurrent.futures.ThreadPoolExecutor(max_workers=6) as executor:
            self.assertTrue(all(executor.map(check, range(18))))

    def test_invalid_message_after_auth_closes_connection(self):
        with Peer(self.port) as peer:
            peer.send({"type": "auth", "token": "valid"})
            self.assertTrue(peer.receive()["success"])
            peer.socket.sendall(b'bad-json\n')
            self.assertEqual(peer.receive()["type"], "error")
            self.assertTrue(peer.closed())

    def test_unsupported_message_does_not_break_session(self):
        with Peer(self.port) as peer:
            peer.send({"type": "auth", "token": "valid"})
            self.assertTrue(peer.receive()["success"])
            peer.send({"type": "unknown"})
            self.assertEqual(peer.receive()["code"], "unsupported_message")
            peer.send({"type": "ping"})
            self.assertEqual(peer.receive()["type"], "pong")

    def test_logs_do_not_contain_tokens(self):
        token = "valid-secret-never-log-this"
        with Peer(self.port) as peer:
            peer.send({"type": "auth", "token": token})
            self.assertTrue(peer.receive()["success"])
        self.assertNotIn(token, self.log_path.read_text(encoding="utf-8"))

    def test_connection_limit(self):
        peers = []
        try:
            for _ in range(10):
                peer = Peer(self.port)
                peers.append(peer)
                peer.send({"type": "auth", "token": "valid-limit"})
                self.assertTrue(peer.receive()["success"])
            with Peer(self.port) as extra:
                self.assertTrue(extra.closed())
        finally:
            for peer in peers:
                peer.__exit__()

    def test_startup_failure_reports_endpoint_and_remedy(self):
        with socket.socket() as occupied:
            if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):
                occupied.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
            occupied.bind(("127.0.0.1", 0))
            occupied.listen(1)
            port = occupied.getsockname()[1]
            config = pathlib.Path(self.temporary.name) / "occupied-port.json"
            config.write_text(json.dumps({"Port": port}), encoding="utf-8")
            result = subprocess.run(
                ["dotnet", str(DLL), str(config)], capture_output=True, text=True,
                timeout=10, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
            )
            self.assertEqual(result.returncode, 1)
            self.assertIn(f"127.0.0.1:{port}", result.stderr)
            self.assertIn("Doi Port", result.stderr)
            self.assertTrue("AccessDenied" in result.stderr or "AddressAlreadyInUse" in result.stderr)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--no-build", action="store_true")
    args, remaining = parser.parse_known_args()
    if not args.no_build:
        subprocess.run(["dotnet", "build", str(PROJECT), "-c", "Release", "--nologo"], check=True)
    unittest.main(argv=[__file__, *remaining], verbosity=2)
