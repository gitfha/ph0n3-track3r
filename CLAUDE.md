# PH0N3 TRACK3R

An LLM-controlled LEGO Mindstorms EV3 robot (set 31313, custom **car-like build**: front-wheel drive + front steering, free-rolling rear wheels). An Android phone rides on the robot and is its brain: camera, microphone, speech output, Claude API calls. The app is built in **Unity 6.6 (6000.6.11f1), C#** and talks to the EV3 over Bluetooth using LEGO **direct commands** on the stock firmware.

## Repository layout

- `unity/` – Unity project (open this folder in Unity Hub)
  - `Assets/Scripts/EV3/` – protocol and transport
    - `EV3Commands.cs`: pure packet builder/parser, unit-tested
    - `EV3Link.cs`: Android Bluetooth transport
    - `EV3LinkTestUI.cs`: raw hardware test screen
  - `Assets/Scripts/Robot/` – robot abstraction
    - `IRobot`, `EV3Robot` (real hardware), `SimRobot` + `SimRoomBuilder` (Editor simulator)
    - `Safety`, `RobotConfig`, `PhoneHeading`, `RobotDebugPanel`
  - `Assets/Plugins/Android/EV3Bluetooth.java` – Bluetooth SPP bridge, compiled by Unity
  - `Assets/Tests/Editor/` – EditMode tests (NUnit)
- `tools/ev3dev-harness/` – older Python path (ev3dev on the brick + laptop agent). Reference only. `robot/ev3_server.py` must stay Python 3.5 compatible (no f-strings).
- `docs/` – hardware build notes, port map, protocol notes

## Architecture rules

- **Everything above `IRobot` must work with both `EV3Robot` and `SimRobot`.** The agent loop, tools and UI never touch `EV3Link` directly. New robot capabilities go into `IRobot` and get both implementations.
- `EV3Commands` stays free of Unity/Android dependencies. Every new opcode gets a byte-level test with hand-derived expected bytes.
- All constants (ports, thresholds, calibration) live in `RobotConfig`. Never hard-code them elsewhere.
- Robot calls run on the Unity main thread with async/await (`Task.Delay`, `Task.Yield`). `AndroidJavaObject` must not be called from worker threads.
- Conventions: cm (+ forward), degrees (+ = left/CCW), tilt degrees (+ = camera up, 0 = level).

## Safety rules (non-negotiable)

1. **Only self-terminating motor commands**: `opOUTPUT_STEP_SPEED` (degrees) or `opOUTPUT_TIME_SPEED` (time). Never open-ended "run until stopped": if the app crashes or Bluetooth drops, the robot must stop by itself.
2. Every motion is clamped by `RobotConfig` limits (100 cm, 360°, 10 s, 60 % speed).
3. Every motion is watched with `Safety.Check` on every poll. Forward moves and turns (forward arcs) stop for the bumper, cliff (floor reflection) and IR proximity.
4. `Stop()` must always work and is called on cancel, hazard, timeout and app quit.
5. When the agent (LLM) gets tools, it gets them only through `IRobot`, so these rules always apply.

## Hardware facts

- **Car-like drivetrain**: A = steering motor (end stops at full lock), B = drive motor (front wheels via differential; the front axle is driven and steered, rear wheels roll freely). C free, D reserved for phone tilt (`HasTiltMotor = false`).
- **The robot cannot turn in place.** `TurnAsync` is a forward arc at full lock (radius `MinTurnRadiusCm`), so turns need space and are checked like forward moves. `DriveAsync` centres the steering first.
- Steering position is tracked in software (motor degrees from centre, + = left) and homed once by pushing gently into the left end stop (timed command).
- Sensors (0-based in code, brick label in brackets): 0 = touch bumper [1], 2 = color facing down [3], 3 = infrared [4]. Brick port 2 is free.
- **31313 has no ultrasonic and no gyro sensor.** IR gives proximity 0–100 %, not cm. Heading comes from the phone gyro (`PhoneHeading`).
- Turn by gyro heading, not by motor degrees: steering geometry and wheel slip make estimates inaccurate.

## How to verify changes

- **Unit tests (always run after changing EV3/ or Safety):**
  `"<Unity editor path>" -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults /tmp/results.xml -logFile -`
  Then check `/tmp/results.xml` for failures. Close the Editor first, or ask the user to run the tests in Window → General → Test Runner.
- **Simulator:** Play Mode with `RobotDebugPanel` builds the sim world automatically.
- **On the phone:** `adb logcat -s Unity` (log lines are prefixed `[Robot]` / `[EV3Link]`). Save the output to a file and read it instead of asking the user to describe errors.
- Hardware can't be tested by you. Say exactly what the user should try on the robot and what result to expect.

## Status / milestones

1. [x] Bluetooth link test (`EV3LinkTestUI`) — verified on real hardware (brick FW V1.01H): connect, beep, motors, battery ping, sensor reads
2. [ ] `IRobot` + `SimRobot` + `EV3Robot` with safety loop (scaffolded, not yet hardware-tested; calibration values are placeholders)
3. [ ] Claude agent loop with tool use (`drive`, `turn`, `tilt`, `sensors`, `speak`, `stop`), text only, tested against `SimRobot`
4. [ ] `look` tool: phone camera (`WebCamTexture`) / sim `RobotCamera` → JPEG → Claude vision
5. [ ] Voice: Android SpeechRecognizer + TextToSpeech via Java bridges
6. [ ] Field testing and calibration on the real robot

## Gotchas

- **Weak brick batteries** cause hard-to-read failures: missing Bluetooth menu options, commands silently ignored, reply timeouts. Brick status light should be green, not solid orange. Check batteries before debugging Bluetooth.
- EV3 Bluetooth menu: the **iPhone/iPad/iPod option must be OFF** for Android to connect. Pairing code 1234.
- Unity ↔ Java byte arrays: pass and receive `sbyte[]`, cast with `(sbyte[])(Array)bytes`.
- Use the **Input System package** (`UnityEngine.InputSystem`) for all input and sensors. The legacy `Input` class is deprecated in Unity 6.6, so don't use it. The `PH0N3` asmdef references `Unity.InputSystem`.
- Avoid deprecated Unity APIs: use `FindAnyObjectByType` (both `FindObjectOfType` and `FindFirstObjectByType` are deprecated in 6.6).
- Feature switches in `RobotConfig` are `static readonly bool`, not `const`, so code behind a disabled switch doesn't trigger CS0162 "unreachable code" warnings. Keep the Console free of warnings.
- Reading a sensor port with nothing plugged in can make `READY_SI` wait and time out. Check the wiring before suspecting code.
- **Never commit API keys.** The Claude API key is entered at runtime and stored on the device, or kept in a git-ignored file.
