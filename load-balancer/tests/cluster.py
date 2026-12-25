"""Exercise real .NET servers and proxy on temporary ports, with fake WordPress."""
import argparse
import concurrent.futures
import contextlib
import json
import pathlib
import socket
import subprocess
import sys
import tempfile
import threading
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "socket-server" / "tests"))
from integration import DLL, FakeWordPress, FakeWordPressServer, Peer

PROXY = ROOT / "load-balancer" / "Proxy" / "bin" / "Release" / "net10.0" / "Proxy.dll"


class ClusterWordPress(FakeWordPress):
    # Allow the .NET servers to reuse HTTP connections under concurrent load.
    protocol_version = "HTTP/1.1"

    def handle(self):
        # Killing a node also closes its idle HTTP keep-alive connections.
        with contextlib.suppress(ConnectionResetError, ConnectionAbortedError):
            super().handle()


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def wait_for(check, description):
    deadline = time.monotonic() + 12
    while time.monotonic() < deadline:
        if check():
            return
        time.sleep(0.05)
    raise TimeoutError(description)


def stop(process):
    if process.poll() is None:
        process.terminate()
        process.wait(timeout=6)


def exercise(algorithm, count):
    host = "127.0.0.1"
    with contextlib.ExitStack() as stack:
        folder = pathlib.Path(stack.enter_context(tempfile.TemporaryDirectory()))
        backend = stack.enter_context(FakeWordPressServer((host, 0), ClusterWordPress))
        threading.Thread(target=backend.serve_forever, daemon=True).start()
        stack.callback(backend.shutdown)
        with contextlib.ExitStack() as reservations:
            sockets = [reservations.enter_context(socket.socket()) for _ in range(4)]
            for s in sockets:
                s.bind((host, 0))
            port, *ports = [s.getsockname()[1] for s in sockets]

        def launch(dll, settings):
            config = folder / f"{settings['Port']}.json"
            config.write_text(json.dumps(settings), encoding="utf-8")
            log = folder / f"{settings['Port']}.log"
            output = stack.enter_context(log.open("ab"))
            process = subprocess.Popen(["dotnet", str(dll), str(config)], stdout=output,
                                       stderr=output, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
            stack.callback(stop, process)
            return process, lambda: log.read_text(encoding="utf-8", errors="replace")

        def start_server(p):
            proc, log = launch(DLL, {
                "Port": p, "MaxConnections": count // 3 + 1,
                "WordPressPermissionUrl": f"http://{host}:{backend.server_port}/wp-json/retail/v1/permission-check"
            })
            def ready():
                if proc.poll() is not None:
                    raise RuntimeError(log())
                try:
                    with Peer(p) as probe:
                        probe.send({"type": "health"})
                        return probe.receive()["type"] == "health" and probe.closed()
                except OSError:
                    return False
            wait_for(ready, f"server {p}")
            return proc

        servers = [start_server(p) for p in ports]
        proxy, logs = launch(PROXY, {
            "Port": port, "Algorithm": algorithm, "HealthIntervalMs": 300,
            "Servers": [{"Address": host, "Port": p, "MaxConnections": count // 3} for p in ports]
        })
        wait_for(lambda: "Listening" in logs() or proxy.poll() is not None, "proxy startup")
        require(logs().count(" ONLINE") == 3, logs())

        def authenticate(i):
            peer = Peer(port)
            try:
                peer.send({"type": "auth", "token": f"valid-test-{i}"})
                result = peer.receive()
                require(result["success"], f"auth {i}: {result}, HTTP calls {len(FakeWordPress.requests)}")
                return peer
            except Exception:
                peer.__exit__()
                raise

        # The fourth connection distinguishes least-loaded routing from rotation.
        with contextlib.ExitStack() as sample:
            first = [sample.enter_context(authenticate(i)) for i in range(3)]
            first[1].send({"type": "disconnect"})
            require(first[1].receive()["type"] == "disconnected" and first[1].closed(), "disconnect")
            wait_for(lambda: "#2 closed" in logs(), "released reservation")
            sample.enter_context(authenticate("next"))
            expected = ports[1 if algorithm == "LeastConnections" else 0]
            require(f"#4 -> {host}:{expected}" in logs(), logs())
        wait_for(lambda: logs().count(" closed") == 4, "sample cleanup")
        baseline = [logs().count(f"-> {host}:{p}") for p in ports]

        with concurrent.futures.ThreadPoolExecutor(max_workers=10) as executor:
            clients = [stack.enter_context(peer) for peer in executor.map(authenticate, range(count))]
        distribution = [logs().count(f"-> {host}:{p}") - base for p, base in zip(ports, baseline)]
        require(distribution == [count // 3] * 3, logs())
        with Peer(port) as extra:
            require(extra.closed(), "overflow should close")
        print(f"{algorithm}: {count} connections {distribution}, overflow rejected", flush=True)

        stop(servers[0])
        wait_for(lambda: f":{ports[0]} OFFLINE" in logs(), "offline detection")
        lost = []
        for client in clients:
            try:
                client.send({"type": "ping"})
                result = client.receive()
            except (OSError, AssertionError):
                lost.append(client)
            else:
                require(result["type"] == "pong", result)
        require(len(lost) == count // 3, f"lost {len(lost)} clients")
        # The other nodes are full. Free a slot and reconnect while the first is down.
        survivor = next(c for c in clients if c not in lost)
        survivor.send({"type": "disconnect"})
        require(survivor.receive()["type"] == "disconnected" and survivor.closed(), "disconnect")
        replacement = stack.enter_context(authenticate("fallback"))
        replacement.send({"type": "ping"})
        require(replacement.receive()["type"] == "pong", "fallback")
        start_server(ports[0])
        wait_for(lambda: logs().count(f":{ports[0]} ONLINE") == 2, "online detection")
        with Peer(port) as peer:
            peer.send({"type": "watch", "token": "valid-watch"})
            require(peer.receive()["success"], "watch failed")
            require(peer.receive()["code"] == "order_created", "event forwarding")
            require(peer.receive()["code"] == "invalid_token" and peer.closed(), "revocation")
        require(logs().count(f"-> {host}:{ports[0]}") == baseline[0] + count // 3 + 1,
                "recovered node not selected")
        require("valid-" not in logs(), "unexpected token in proxy log")
        print("PASS: node failure, fallback, recovery, watch, changed, invalid_token", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--clients", type=int, default=90, help="multiple of 3, from 6 to 300")
    args = parser.parse_args()
    if args.clients % 3 or not 6 <= args.clients <= 300:
        parser.error("choose a multiple of 3 between 6 and 300")
    for project in [ROOT / "socket-server" / "Server", ROOT / "load-balancer" / "Proxy"]:
        subprocess.run(["dotnet", "build", str(project), "-c", "Release", "--nologo"], check=True)
    for method in ("LeastConnections", "RoundRobin"):
        exercise(method, args.clients)
