"""Client for the EV3 harness server + LLM tool definitions (shared by agent & MCP)."""

import json
import socket
import threading


class EV3Client:
    def __init__(self, host: str, port: int = 9000, timeout: float = 30.0):
        self.sock = socket.create_connection((host, port), timeout=timeout)
        self.file = self.sock.makefile("rwb")
        self._id = 0
        self._lock = threading.Lock()

    def call(self, cmd: str, **args):
        with self._lock:
            self._id += 1
            msg = {"id": self._id, "cmd": cmd, "args": args}
            self.file.write((json.dumps(msg) + "\n").encode())
            self.file.flush()
            line = self.file.readline()
        if not line:
            raise ConnectionError("EV3 closed the connection")
        resp = json.loads(line)
        if not resp.get("ok"):
            raise RuntimeError(resp.get("error", "unknown robot error"))
        return resp["result"]

    def close(self):
        try:
            self.sock.close()
        except OSError:
            pass


# Tool schemas in Anthropic tool-use format. Each maps 1:1 to a robot command.
TOOLS = [
    {
        "name": "drive",
        "description": "Drive straight. Positive distance = forward, negative = backward. "
                       "Max 100 cm per call. Forward motion stops automatically near "
                       "obstacles; check the returned status.",
        "input_schema": {
            "type": "object",
            "properties": {
                "distance_cm": {"type": "number"},
                "speed_pct": {"type": "integer", "minimum": 5, "maximum": 60, "default": 30},
            },
            "required": ["distance_cm"],
        },
    },
    {
        "name": "turn",
        "description": "Turn in place. Positive degrees = left (counter-clockwise), "
                       "negative = right.",
        "input_schema": {
            "type": "object",
            "properties": {
                "degrees": {"type": "number"},
                "speed_pct": {"type": "integer", "minimum": 5, "maximum": 60, "default": 25},
            },
            "required": ["degrees"],
        },
    },
    {
        "name": "sensors",
        "description": "Read all sensors: ultrasonic distance ahead (cm), touch, gyro "
                       "heading, color/light, battery voltage.",
        "input_schema": {"type": "object", "properties": {}},
    },
    {
        "name": "speak",
        "description": "Say something out loud through the robot's speaker (espeak TTS). "
                       "Keep it short.",
        "input_schema": {
            "type": "object",
            "properties": {"text": {"type": "string"}},
            "required": ["text"],
        },
    },
    {
        "name": "arm",
        "description": "Rotate the medium motor on port A (e.g. a gripper or arm) by degrees.",
        "input_schema": {
            "type": "object",
            "properties": {
                "degrees": {"type": "number"},
                "speed_pct": {"type": "integer", "minimum": 5, "maximum": 60, "default": 30},
            },
            "required": ["degrees"],
        },
    },
    {
        "name": "led",
        "description": "Set both brick LEDs to a color.",
        "input_schema": {
            "type": "object",
            "properties": {"color": {"type": "string",
                                     "enum": ["green", "red", "amber", "orange", "yellow", "black"]}},
            "required": ["color"],
        },
    },
    {
        "name": "beep",
        "description": "Play a short beep.",
        "input_schema": {"type": "object", "properties": {}},
    },
    {
        "name": "stop",
        "description": "Immediately stop all motors.",
        "input_schema": {"type": "object", "properties": {}},
    },
]
