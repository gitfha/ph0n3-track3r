#!/usr/bin/env python3
"""
MCP server exposing the EV3 robot as tools, so any MCP client
(Claude Desktop, Claude Code, ...) can act as the robot's agent.

  pip install mcp
  EV3_HOST=192.168.1.42 python mcp_server.py

Claude Desktop config (claude_desktop_config.json):
  "mcpServers": {
    "ev3": {
      "command": "python",
      "args": ["/path/to/host/mcp_server.py"],
      "env": {"EV3_HOST": "192.168.1.42"}
    }
  }
"""

import json
import os

from mcp.server.fastmcp import FastMCP

from ev3_client import EV3Client

mcp = FastMCP("ev3-robot")
_robot = None


def robot() -> EV3Client:
    global _robot
    if _robot is None:
        _robot = EV3Client(os.environ.get("EV3_HOST", "127.0.0.1"),
                           int(os.environ.get("EV3_PORT", "9000")))
    return _robot


def _call(cmd, **args) -> str:
    global _robot
    try:
        return json.dumps(robot().call(cmd, **args))
    except (ConnectionError, OSError):
        _robot = None  # reconnect next time
        raise


@mcp.tool()
def drive(distance_cm: float, speed_pct: int = 30) -> str:
    """Drive straight (positive = forward, negative = back, max 100 cm). Stops near obstacles."""
    return _call("drive", distance_cm=distance_cm, speed_pct=speed_pct)


@mcp.tool()
def turn(degrees: float, speed_pct: int = 25) -> str:
    """Turn in place. Positive = left (CCW), negative = right."""
    return _call("turn", degrees=degrees, speed_pct=speed_pct)


@mcp.tool()
def sensors() -> str:
    """Read distance ahead (cm), touch, gyro heading, color/light and battery."""
    return _call("sensors")


@mcp.tool()
def speak(text: str) -> str:
    """Say something out loud through the robot speaker."""
    return _call("speak", text=text)


@mcp.tool()
def arm(degrees: float, speed_pct: int = 30) -> str:
    """Rotate the medium motor on port A (arm/gripper)."""
    return _call("arm", degrees=degrees, speed_pct=speed_pct)


@mcp.tool()
def led(color: str) -> str:
    """Set brick LEDs: green, red, amber, orange, yellow or black (off)."""
    return _call("led", color=color)


@mcp.tool()
def stop() -> str:
    """Immediately stop all motors."""
    return _call("stop")


if __name__ == "__main__":
    mcp.run()
