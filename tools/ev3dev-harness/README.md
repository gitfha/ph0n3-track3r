# EV3 LLM Harness

Lets an LLM agent control a LEGO Mindstorms EV3 robot, with speech output on the robot.

```
 you (keyboard / mic)
        │
  host/agent.py  ──Claude API (tool use)──►  Claude
        │  JSON over TCP (Wi-Fi / USB / BT network)
  robot/ev3_server.py   (on the EV3, ev3dev)
        │
  motors B+C (drive), A (arm) · ultrasonic · touch · gyro · color · espeak TTS
```

Instead of `agent.py`, you can also use `host/mcp_server.py`, which lets Claude Desktop (or any MCP client) act as the robot's agent.

## 1. Robot setup

1. Flash **ev3dev** onto a microSD card (ev3dev.org) and boot the EV3 from it.
2. Connect it to your network: a USB Wi-Fi dongle, USB tethering or Bluetooth PAN all work. Note its IP address (shown at the top of the brick's screen).
3. Copy the server over and start it:
   ```bash
   scp robot/ev3_server.py robot@<EV3_IP>:~      # default password: maker
   ssh robot@<EV3_IP>
   python3 ev3_server.py
   ```
   The robot says "Harness online".

Default build: large drive motors on **B (left)** and **C (right)**, and an optional medium motor on **A**. Sensors are detected automatically on any port. All of them are optional, but you should have the ultrasonic sensor, because forward drives use it to stop before obstacles.

**Calibrate** `WHEEL_DIAMETER_MM` and `TRACK_WIDTH_MM` at the top of `ev3_server.py`. Then call `turn(360)`: if the robot turns too little, increase `TRACK_WIDTH_MM`.

## 2. Host setup

```bash
cd host
pip install anthropic
export ANTHROPIC_API_KEY=sk-...
python agent.py --robot <EV3_IP>
```

```
you> look around and drive to the most open direction, then tell me what you found
  -> sensors({}) = {"distance_cm": 34.0, ...}
  -> turn({"degrees": 90}) = ...
  ...
robot> The left side was wide open, so I drove forty centimeters that way.   (spoken by the EV3)
```

- `--mic` uses voice input (`pip install SpeechRecognition pyaudio`).
- `--model` picks the Claude model (default `claude-sonnet-5-5`).
- Type `stop`, or press Ctrl-C during a task, to stop the robot immediately.

### MCP / Claude Desktop

```bash
pip install mcp
```

Then add this to `claude_desktop_config.json`:

```json
"mcpServers": {
  "ev3": { "command": "python", "args": ["/abs/path/host/mcp_server.py"],
           "env": { "EV3_HOST": "<EV3_IP>" } }
}
```

## Test without a robot

```bash
python3 robot/ev3_server.py --sim          # simulated robot, wall 60 cm ahead
python host/agent.py --robot 127.0.0.1
```

## Safety built into the server

- Every move is bounded: at most 100 cm, at most 360° and at most 10 s per command, and speed is capped at 60 %.
- Forward drives stop when an obstacle is closer than 15 cm or the touch sensor is pressed. The server refuses to start a forward drive if something is already that close.
- `stop` interrupts a running move, even from a second connection.
- The motors stop whenever the controlling client disconnects.

## Protocol (to plug in other agents/LLMs)

The protocol is one JSON object per line over TCP on port 9000:

```
-> {"id": 1, "cmd": "drive", "args": {"distance_cm": 20, "speed_pct": 30}}
<- {"id": 1, "ok": true, "result": {"status": "completed", ...}}
```

Commands: `ping`, `sensors`, `drive`, `turn`, `arm`, `stop`, `speak`, `beep`, `led`.
`drive` returns one of these statuses: `completed`, `obstacle`, `bumped`, `timeout`, `aborted` or `refused_obstacle`.

## Ideas for extending it

- Mount a phone or webcam on the robot and add a `look` tool that sends a camera frame to Claude, which accepts images.
- Use better TTS: generate audio on the host and stream a WAV to `aplay` on the EV3. The built-in espeak voice is deliberately robotic.
- Add a `remember` tool, or give the agent a simple occupancy map so it can track where it has been.
