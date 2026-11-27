# PH0N3 TRACK3R

A LEGO Mindstorms EV3 robot (set 31313) driven by an LLM agent running on an Android phone mounted on the robot. Unity app, Bluetooth direct commands, phone camera, voice and gyro.

## Setup

1. **Unity:** this project uses **Unity 6.6 (6000.6.11f1)** with Android Build Support, plus the **Input System** package (included by default in new Unity 6 projects; otherwise add it in Package Manager).
2. In Unity Hub, choose **Add → Add project from disk** and select the `unity/` folder. Unity generates the missing project files on first open.
3. **File → Build Settings → Android → Switch Platform**.
4. **Player Settings → Android:**
   - Set Minimum API Level to 23 or higher.
   - Leave Active Input Handling on **Input System Package (New)**.
   - Under Publishing Settings, tick **Custom Main Manifest** and add these inside `<manifest>`:
     ```xml
     <uses-permission android:name="android.permission.BLUETOOTH" android:maxSdkVersion="30"/>
     <uses-permission android:name="android.permission.BLUETOOTH_ADMIN" android:maxSdkVersion="30"/>
     <uses-permission android:name="android.permission.BLUETOOTH_CONNECT"/>
     ```
5. **Project Settings → Editor:** set Version Control to Visible Meta Files and Asset Serialization to Force Text.
6. Commit the generated `ProjectSettings/` (including `ProjectVersion.txt`, which pins the Unity version) and `Packages/`, but not `Library/`. The `.gitignore` takes care of that.

## Try it

- **Simulator (Editor):** in a new scene, add an empty GameObject with **RobotDebugPanel** and press Play. A table, an obstacle, a wall and the robot appear. Drive into the box or off the table edge, and the robot should stop by itself.
- **Hardware link test (phone):** in a scene with **EV3LinkTestUI**, build and run. Pair the EV3 first, with the code 1234 and the brick's iPhone/iPad option turned off.
- **Robot on hardware (phone):** in a scene with **RobotDebugPanel**, untick *Use Simulator*, then build and run.
- **Tests:** open Window → General → Test Runner and run everything under EditMode.

## Docs

- `docs/hardware.md`: build notes and port map
- `docs/ev3-direct-commands.md`: protocol notes
- `CLAUDE.md`: architecture, safety rules and workflow (read by Claude Code)
