# Hardware

The full build guide is the PH0N3 TRACK3R doc. Export it to `docs/` as Markdown or PDF and commit it alongside this file.

## Summary (current build: car)

The tracked TRACK3R design was replaced by a **car-like build**:

- **Front axle:** driven *and* steered. One motor drives both front wheels through a differential; a second motor steers them. There are end stops at full left and right lock.
- **Rear wheels:** roll freely (not driven).
- **Turning:** the car can't turn in place. Every turn is a forward arc at full lock. The minimum turn radius matters for planning in tight spaces.
- **Phone tilt:** none yet (`HasTiltMotor = false`). The third motor (port D) could add it later.
- **Sensors:** same as before: IR facing forward, a bumper on the touch sensor, and the color sensor facing down at the front.

## Port map

Check these against your wiring; they're set in `RobotConfig.cs`.

| Brick port | Code | Device |
|---|---|---|
| A | `SteerMotor` (0x01) | Steering motor |
| B | `DriveMotor` (0x02) | Drive motor, front wheels |
| C | — | free |
| D | `TiltMotor` (0x08) | free (phone tilt later) |
| 1 | sensor 0 | Touch sensor (bumper) |
| 2 | sensor 1 | free |
| 3 | sensor 2 | Color sensor (facing down) |
| 4 | sensor 3 | Infrared sensor |

## Calibration checklist

All values are in `RobotConfig.cs` and are placeholders until measured. Use `EV3LinkTestUI` for the directions, then `RobotDebugPanel` (with the simulator off) for the rest.

- [x] `DriveMotorSign` (= -1): "Drive fwd 1 s" must drive forward. If it goes backward, flip the sign.
- [ ] `SteerSign`: "Steer left" must turn the front wheels left. If they turn right, flip the sign.
- [ ] `SteerRangeMotorDeg`: steer by hand to full left, mark the motor hub, steer to full right, and count the motor degrees in between. If the motor is geared down, it can be more than one turn.
- [ ] `DriveDegPerCm`: drive 100 cm (Fwd 20 five times), measure the real distance, then new value = old value × 100 ÷ measured cm.
- [ ] `MinTurnRadiusCm`: do a full-lock "Left 90", then measure the radius of the arc.
- [ ] `TurnSign`: after "Left 90", the logged heading change must be positive.
- [ ] `IrStopPct`: read the IR value with an obstacle 15 cm away, light and dark surfaces, and use the lower one.
- [ ] `FloorCliffPct`: read the floor value on the table, then over the edge, and set the threshold halfway between.
