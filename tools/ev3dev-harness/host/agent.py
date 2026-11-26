#!/usr/bin/env python3
"""
LLM agent that embodies the EV3 robot.

You type (or speak, with --mic) instructions; Claude plans, calls robot tools
(drive, turn, sensors, speak, ...), and its final reply is spoken by the robot.

  pip install anthropic          # required
  pip install SpeechRecognition pyaudio   # optional, for --mic
  export ANTHROPIC_API_KEY=...
  python agent.py --robot 192.168.1.42
  python agent.py --robot 127.0.0.1      # against `ev3_server.py --sim`
"""

import argparse
import json
import sys

import anthropic

from ev3_client import EV3Client, TOOLS

SYSTEM_PROMPT = """You are the mind of a small LEGO Mindstorms EV3 robot on wheels.
You act in the physical world ONLY through your tools. You have:
- two drive wheels (drive / turn), an ultrasonic distance sensor facing forward,
  possibly a touch sensor, gyro, color sensor, and a motor-driven arm on port A
- a speaker (speak) with a robotic voice

Guidelines:
- Check sensors before moving forward into the unknown. Move in modest steps
  (10-40 cm) and re-check; the world is uncertain and your odometry drifts.
- Read each tool result. If a drive returns "obstacle" or "bumped", adapt.
- Use speak for short spoken remarks while working if it helps the human
  follow along. Your final text reply is spoken aloud automatically, so keep
  it to one or two plain sentences: no markdown, lists, or emoji.
- If a request is unsafe or impossible for a small wheeled robot, say so."""


def run_tool(robot: EV3Client, name: str, args: dict):
    try:
        return json.dumps(robot.call(name, **args)), False
    except Exception as e:
        return f"error: {e}", True


def listen_mic():
    import speech_recognition as sr
    r = sr.Recognizer()
    with sr.Microphone() as src:
        print("(listening...)")
        r.adjust_for_ambient_noise(src, duration=0.5)
        audio = r.listen(src, phrase_time_limit=10)
    try:
        return r.recognize_google(audio)
    except sr.UnknownValueError:
        return ""


def agent_turn(client, robot, model, messages, max_steps, verbose):
    """Run the tool-use loop until the model gives a final answer."""
    for _ in range(max_steps):
        resp = client.messages.create(
            model=model, max_tokens=1024, system=SYSTEM_PROMPT,
            tools=TOOLS, messages=messages,
        )
        messages.append({"role": "assistant", "content": resp.content})

        if resp.stop_reason != "tool_use":
            return "".join(b.text for b in resp.content if b.type == "text").strip()

        results = []
        for block in resp.content:
            if block.type == "text" and block.text.strip() and verbose:
                print(f"  [thinking] {block.text.strip()}")
            if block.type == "tool_use":
                out, is_err = run_tool(robot, block.name, block.input)
                print(f"  -> {block.name}({json.dumps(block.input)}) = {out[:200]}")
                results.append({"type": "tool_result", "tool_use_id": block.id,
                                "content": out, "is_error": is_err})
        messages.append({"role": "user", "content": results})

    robot.call("stop")
    return "I hit my step limit for this task and stopped."


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--robot", required=True, help="EV3 IP address")
    ap.add_argument("--port", type=int, default=9000)
    ap.add_argument("--model", default="claude-sonnet-5-5")
    ap.add_argument("--max-steps", type=int, default=25,
                    help="max tool-use rounds per instruction")
    ap.add_argument("--mic", action="store_true", help="voice input via microphone")
    ap.add_argument("--verbose", action="store_true")
    a = ap.parse_args()

    robot = EV3Client(a.robot, a.port)
    info = robot.call("ping")
    print(f"Connected to EV3 ({'simulated' if info.get('simulated') else 'hardware'}). "
          "Type an instruction, 'stop' for emergency stop, Ctrl-C to quit.")
    client = anthropic.Anthropic()
    messages = []

    try:
        while True:
            user = listen_mic() if a.mic else input("\nyou> ").strip()
            if a.mic:
                print(f"\nyou> {user}")
            if not user:
                continue
            if user.lower() in ("stop", "halt"):
                robot.call("stop")
                continue
            messages.append({"role": "user", "content": user})
            try:
                reply = agent_turn(client, robot, a.model, messages, a.max_steps, a.verbose)
            except KeyboardInterrupt:
                robot.call("stop")
                messages.pop()  # drop the unfinished turn
                print("\n(interrupted, motors stopped)")
                continue
            print(f"robot> {reply}")
            if reply:
                robot.call("speak", text=reply, wait=False)
            # keep context bounded (cut only at a plain user text message)
            while len(messages) > 40:
                messages.pop(0)
                while messages and not (messages[0]["role"] == "user"
                                        and isinstance(messages[0]["content"], str)):
                    messages.pop(0)
    except (KeyboardInterrupt, EOFError):
        print()
    finally:
        try:
            robot.call("stop")
        except Exception:
            pass
        robot.close()
        sys.exit(0)


if __name__ == "__main__":
    main()
