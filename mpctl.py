#!/usr/bin/env python3
"""Tiny CLI for the Train Goes Right multiplayer mod (ModKit port 27016)."""

import argparse
import json
import socket
import sys


def main():
    parser = argparse.ArgumentParser(description="Control the Train Goes Right multiplayer mod.")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=27016)
    parser.add_argument("command", choices=["status", "host", "join", "invite", "leave", "lobby"])
    parser.add_argument("value", nargs="?")
    args = parser.parse_args()

    if args.command == "host":
        text = "mp.host " + (args.value or "4")
    elif args.command == "join":
        if not args.value:
            parser.error("join requires a lobby ID")
        text = "mp.join " + args.value
    else:
        text = "mp." + args.command

    try:
        sock = socket.create_connection((args.host, args.port), timeout=10)
        file = sock.makefile("rwb", buffering=0)
        file.write((json.dumps({"id": 1, "command": text}) + "\n").encode())
        response = json.loads(file.readline())
        print(response.get("output", ""))
        sock.close()
        return 0 if response.get("ok") else 1
    except Exception as exc:
        print("mpctl: " + str(exc), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
