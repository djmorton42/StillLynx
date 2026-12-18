#!/usr/bin/env python3
"""Minimal FinishLynx remote-control client. Usage: lynxrc.py HOST PORT 'Command=...;' ['Command=...;' ...]"""
import socket
import sys
import time


def send(sock, cmd, timeout=30.0):
    sock.sendall(cmd.encode("ascii") + b"\r\n")
    buf = b""
    deadline = time.time() + timeout
    while time.time() < deadline:
        sock.settimeout(max(0.1, deadline - time.time()))
        try:
            chunk = sock.recv(4096)
        except socket.timeout:
            break
        if not chunk:
            break
        buf += chunk
        # Done once a complete line containing Reply= has arrived.
        lines = buf.split(b"\r\n")
        if any(l.startswith(b"Reply=") or b"Reply=" in l for l in lines[:-1]):
            break
    return buf


def main():
    host, port, cmds = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
    with socket.create_connection((host, port), timeout=5) as sock:
        # Drain any banner.
        sock.settimeout(0.5)
        try:
            banner = sock.recv(4096)
            if banner:
                print(f"BANNER: {banner!r}")
        except socket.timeout:
            pass
        for cmd in cmds:
            t0 = time.time()
            raw = send(sock, cmd)
            print(f">>> {cmd}")
            print(f"<<< {raw!r}  ({time.time() - t0:.2f}s)")


if __name__ == "__main__":
    main()
