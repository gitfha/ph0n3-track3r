#!/usr/bin/env python3
"""
EV3 robot harness server (runs ON the EV3 brick under ev3dev).

Exposes motors, sensors, LEDs and text-to-speech over a tiny JSON-lines TCP
protocol so an LLM agent on another machine can control the robot.

  * Python 3.5 compatible (ev3dev-stretch ships 3.5) -> no f-strings.
  * Only stdlib + python-ev3dev2 (preinstalled on ev3dev).
  * Runs in SIMULATION mode automatically when ev3dev2 is missing, so you
    can test the whole stack on a laptop:  python3 ev3_server.py --sim

Protocol: one JSON object per line.
  -> {"id": 1, "cmd": "drive", "args": {"distance_cm": 20}}
  <- {"id": 1, "ok": true, "result": {...}}

Safety:
  * Every motion is bounded (distance / angle / duration are clamped).
  * Forward drives stop automatically if the ultrasonic sensor sees an
    obstacle closer than OBSTACLE_CM, or the touch sensor is pressed.
  * "stop" interrupts any running motion immediately.
  * Motors are stopped when a client disconnects.
"""

import argparse
import json
import math
import socketserver
import threading
import time

# ---------------------------------------------------------------- config ---
WHEEL_DIAMETER_MM = 56.0     # standard EV3 education-set wheel
TRACK_WIDTH_MM = 120.0       # distance between wheel contact points; calibrate!
MAX_SPEED_PCT = 60
MAX_DISTANCE_CM = 100.0
MAX_TURN_DEG = 360.0
MAX_DURATION_S = 10.0
OBSTACLE_CM = 15.0
DEFAULT_PORT = 9000

# ------------------------------------------------------------- backends ---
try:
    from ev3dev2.motor import (MoveTank, MediumMotor, OUTPUT_A, OUTPUT_B,
                               OUTPUT_C, SpeedPercent)
    from ev3dev2.sound import Sound
    from ev3dev2.led import Leds
    from ev3dev2.power import PowerSupply
    HAVE_EV3 = True
except ImportError:
    HAVE_EV3 = False


def _try(factory):
    """Create a device, return None if it isn't plugged in."""
    try:
        return factory()
    except Exception:
        return None


class EV3Robot(object):
    """Real hardware backend. Drive motors on B (left) and C (right)."""

    def __init__(self):
        from ev3dev2 import sensor as s
        self.tank = MoveTank(OUTPUT_B, OUTPUT_C)
        self.arm = _try(lambda: MediumMotor(OUTPUT_A))
        self.sound = Sound()
        self.leds = Leds()
        self.power = _try(PowerSupply)
        # Sensors auto-detected on any port.
        self.ultrasonic = _try(lambda: s.lego.UltrasonicSensor())
        self.touch = _try(lambda: s.lego.TouchSensor())
        self.color = _try(lambda: s.lego.ColorSensor())
        self.gyro = _try(lambda: s.lego.GyroSensor())
        if self.gyro:
            self.gyro.mode = "GYRO-ANG"

    # -- motion primitives -------------------------------------------------
    def start_tank(self, left_pct, right_pct, motor_degrees):
        self.tank.on_for_degrees(SpeedPercent(left_pct), SpeedPercent(right_pct),
                                 motor_degrees, brake=True, block=False)

    def start_tank_forever(self, left_pct, right_pct):
        self.tank.on(SpeedPercent(left_pct), SpeedPercent(right_pct))

    def is_moving(self):
        return self.tank.left_motor.is_running or self.tank.right_motor.is_running

    def stop(self):
        self.tank.off(brake=True)
        if self.arm:
            self.arm.off(brake=True)

    def move_arm(self, degrees, speed_pct):
        if not self.arm:
            raise RuntimeError("no medium motor on port A")
        self.arm.on_for_degrees(SpeedPercent(speed_pct), degrees, block=True)

    # -- sensors -----------------------------------------------------------
    def distance_cm(self):
        return self.ultrasonic.distance_centimeters if self.ultrasonic else None

    def touched(self):
        return bool(self.touch.is_pressed) if self.touch else False

    def heading(self):
        return self.gyro.angle if self.gyro else None

    def sensors(self):
        out = {
            "distance_cm": self.distance_cm(),
            "touch_pressed": self.touched() if self.touch else None,
            "heading_deg": self.heading(),
            "color": self.color.color_name if self.color else None,
            "ambient_light": self.color.ambient_light_intensity if self.color else None,
        }
        if self.power:
            out["battery_v"] = round(self.power.measured_volts, 2)
        return out

    # -- output ------------------------------------------------------------
    def speak(self, text, wait):
        play_type = Sound.PLAY_WAIT_FOR_COMPLETE if wait else Sound.PLAY_NO_WAIT_FOR_COMPLETE
        self.sound.speak(text, espeak_opts="-a 200 -s 140", play_type=play_type)

    def beep(self):
        self.sound.beep()

    def set_led(self, color):
        self.leds.set_color("LEFT", color.upper())
        self.leds.set_color("RIGHT", color.upper())


class SimRobot(object):
    """Fake robot for testing without hardware. Tracks pose in 2D."""

    def __init__(self):
        self.x = self.y = 0.0
        self.theta = 0.0
        self.obstacle_at_x = 60.0  # pretend wall 60 cm ahead (along +x)
        self.arm = True
        self.gyro = True
        self.ultrasonic = True
        self._pending = None

    def start_tank(self, left_pct, right_pct, motor_degrees):
        # wheel travel in cm, executed at (speed% * 0.5) cm/s, pose integrated live
        cm = motor_degrees / 360.0 * math.pi * WHEEL_DIAMETER_MM / 10.0
        self._pending = {"l": left_pct, "r": right_pct, "left_cm": cm,
                         "rate": abs(left_pct) * 0.5 * 4, "t": time.time()}

    def start_tank_forever(self, left_pct, right_pct):
        self.start_tank(left_pct, right_pct, 360)

    def _integrate(self):
        p = self._pending
        if not p:
            return
        now = time.time()
        step = min(p["left_cm"], (now - p["t"]) * p["rate"])
        p["t"] = now
        p["left_cm"] -= step
        if p["l"] == p["r"]:
            sign = 1 if p["l"] > 0 else -1
            self.x += sign * step * math.cos(math.radians(self.theta))
            self.y += sign * step * math.sin(math.radians(self.theta))
        else:
            deg = step * 10.0 / (math.pi * TRACK_WIDTH_MM) * 360.0
            self.theta += deg if p["r"] > p["l"] else -deg
        if p["left_cm"] <= 1e-6:
            self._pending = None

    def is_moving(self):
        self._integrate()
        return self._pending is not None

    def stop(self):
        self._integrate()
        self._pending = None

    def move_arm(self, degrees, speed_pct):
        time.sleep(0.3)

    def distance_cm(self):
        c = math.cos(math.radians(self.theta))
        if c < 0.2:  # not facing the wall: open space (EV3 sensor maxes at 255)
            return 255.0
        return round(min(255.0, max(0.0, (self.obstacle_at_x - self.x) / c)), 1)

    def touched(self):
        return False

    def heading(self):
        return round(self.theta, 1)

    def sensors(self):
        return {"distance_cm": self.distance_cm(), "touch_pressed": False,
                "heading_deg": self.heading(), "color": "White",
                "ambient_light": 40, "battery_v": 8.1,
                "sim_pose": {"x_cm": round(self.x, 1), "y_cm": round(self.y, 1)}}

    def speak(self, text, wait):
        print("[SIM TTS] " + text)

    def beep(self):
        print("[SIM] beep")

    def set_led(self, color):
        print("[SIM] LEDs -> " + color)


# ------------------------------------------------------------ controller ---
def clamp(v, lo, hi):
    return max(lo, min(hi, v))


class Controller(object):
    """Turns high-level commands into safe, bounded robot actions."""

    def __init__(self, robot):
        self.robot = robot
        self.motion_lock = threading.Lock()
        self.abort = threading.Event()

    def _cm_to_motor_deg(self, cm):
        return cm * 10.0 / (math.pi * WHEEL_DIAMETER_MM) * 360.0

    def _wait_motion(self, timeout, check_obstacle):
        """Poll while moving. Returns reason the motion ended."""
        t_end = time.time() + timeout
        while self.robot.is_moving():
            if self.abort.is_set():
                self.robot.stop()
                return "aborted"
            if check_obstacle:
                d = self.robot.distance_cm()
                if d is not None and d < OBSTACLE_CM:
                    self.robot.stop()
                    return "obstacle"
                if self.robot.touched():
                    self.robot.stop()
                    return "bumped"
            if time.time() > t_end:
                self.robot.stop()
                return "timeout"
            time.sleep(0.03)
        return "aborted" if self.abort.is_set() else "completed"

    # -- commands ------------------------------------------------------------
    def cmd_ping(self):
        return {"pong": True, "simulated": not HAVE_EV3}

    def cmd_sensors(self):
        return self.robot.sensors()

    def cmd_drive(self, distance_cm, speed_pct=30):
        distance_cm = clamp(float(distance_cm), -MAX_DISTANCE_CM, MAX_DISTANCE_CM)
        speed = clamp(abs(int(speed_pct)), 5, MAX_SPEED_PCT)
        forward = distance_cm >= 0
        if forward:
            d = self.robot.distance_cm()
            if d is not None and d < OBSTACLE_CM:
                return {"status": "refused_obstacle", "distance_cm": d}
        sp = speed if forward else -speed
        with self.motion_lock:
            self.abort.clear()
            self.robot.start_tank(sp, sp, self._cm_to_motor_deg(abs(distance_cm)))
            reason = self._wait_motion(MAX_DURATION_S, check_obstacle=forward)
        return {"status": reason, "requested_cm": distance_cm,
                "sensors": self.robot.sensors()}

    def cmd_turn(self, degrees, speed_pct=25):
        """Positive = counter-clockwise (left), negative = right."""
        degrees = clamp(float(degrees), -MAX_TURN_DEG, MAX_TURN_DEG)
        speed = clamp(abs(int(speed_pct)), 5, MAX_SPEED_PCT)
        start_heading = self.robot.heading()
        arc_cm = math.pi * TRACK_WIDTH_MM / 10.0 * abs(degrees) / 360.0
        motor_deg = self._cm_to_motor_deg(arc_cm)
        left, right = (-speed, speed) if degrees > 0 else (speed, -speed)
        with self.motion_lock:
            self.abort.clear()
            self.robot.start_tank(left, right, motor_deg)
            reason = self._wait_motion(MAX_DURATION_S, check_obstacle=False)
        end_heading = self.robot.heading()
        res = {"status": reason, "requested_deg": degrees}
        if start_heading is not None and end_heading is not None:
            # ev3 gyro is clockwise-positive; report CCW-positive like the request
            res["measured_deg"] = round(-(end_heading - start_heading), 1) \
                if HAVE_EV3 else round(end_heading - start_heading, 1)
        return res

    def cmd_arm(self, degrees, speed_pct=30):
        degrees = clamp(float(degrees), -720, 720)
        with self.motion_lock:
            self.robot.move_arm(degrees, clamp(abs(int(speed_pct)), 5, MAX_SPEED_PCT))
        return {"status": "completed", "degrees": degrees}

    def cmd_stop(self):
        self.abort.set()
        self.robot.stop()
        return {"status": "stopped"}

    def cmd_speak(self, text, wait=True):
        text = str(text)[:500]
        self.robot.speak(text, bool(wait))
        return {"spoken": text}

    def cmd_beep(self):
        self.robot.beep()
        return {"status": "beeped"}

    def cmd_led(self, color):
        color = str(color).lower()
        if color not in ("green", "red", "amber", "orange", "yellow", "black"):
            raise ValueError("color must be green/red/amber/orange/yellow/black")
        self.robot.set_led(color)
        return {"led": color}

    def dispatch(self, cmd, args):
        fn = getattr(self, "cmd_" + str(cmd), None)
        if fn is None:
            raise ValueError("unknown command: {}".format(cmd))
        return fn(**(args or {}))


# ---------------------------------------------------------------- server ---
CONTROLLER = None


class Handler(socketserver.StreamRequestHandler):
    def handle(self):
        peer = "{}:{}".format(*self.client_address)
        print("client connected: " + peer)
        try:
            for raw in self.rfile:
                line = raw.decode("utf-8").strip()
                if not line:
                    continue
                req_id = None
                try:
                    req = json.loads(line)
                    req_id = req.get("id")
                    result = CONTROLLER.dispatch(req.get("cmd"), req.get("args"))
                    resp = {"id": req_id, "ok": True, "result": result}
                except Exception as e:  # report errors to the agent, keep running
                    resp = {"id": req_id, "ok": False,
                            "error": "{}: {}".format(type(e).__name__, e)}
                self.wfile.write((json.dumps(resp) + "\n").encode("utf-8"))
                self.wfile.flush()
        finally:
            CONTROLLER.cmd_stop()
            print("client disconnected: " + peer + " (motors stopped)")


class Server(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main():
    global CONTROLLER
    ap = argparse.ArgumentParser(description="EV3 LLM harness server")
    ap.add_argument("--host", default="0.0.0.0")
    ap.add_argument("--port", type=int, default=DEFAULT_PORT)
    ap.add_argument("--sim", action="store_true", help="force simulation mode")
    a = ap.parse_args()

    robot = EV3Robot() if (HAVE_EV3 and not a.sim) else SimRobot()
    CONTROLLER = Controller(robot)
    mode = "SIMULATION" if isinstance(robot, SimRobot) else "HARDWARE"
    print("EV3 harness ({}) listening on {}:{}".format(mode, a.host, a.port))
    try:
        robot.speak("Harness online", False)
    except Exception:
        pass
    srv = Server((a.host, a.port), Handler)
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        robot.stop()


if __name__ == "__main__":
    main()
