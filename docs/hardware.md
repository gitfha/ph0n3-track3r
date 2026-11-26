# Hardware

The full build guide is the PH0N3 TRACK3R doc. Export it to `docs/` as Markdown or PDF and commit it alongside this file.

## Summary

- **Chassis:** the official TRACK3R body (31313 instructions), without a tool at the front.
- **Phone cradle:** landscape, rear camera facing forward, screen facing back. It pivots between two braced posts above the middle of the tracks.
- **Tilt:** the medium motor on one post drives a worm into a 24-tooth gear on the pivot axle. That's 24:1 and holds its angle unpowered. Hard stops at about -30° and +20°.
- **Front sensors:** infrared 3–5 cm above the floor, a bumper on the touch sensor, and the color sensor facing down 5–10 mm above the floor (table-edge detection).

## Port map

| Brick port | Code | Device |
|---|---|---|
| A | `PortA` (0x01) | Medium motor, phone tilt |
| B | `PortB` (0x02) | Large motor, left track |
| C | `PortC` (0x04) | Large motor, right track |
| D | — | free |
| 1 | sensor 0 | Touch sensor (bumper) |
| 2 | sensor 1 | free |
| 3 | sensor 2 | Color sensor (facing down) |
| 4 | sensor 3 | Infrared sensor |

## Calibration checklist

The values to tune are in `RobotConfig.cs`; all of them are placeholders until measured.

- [ ] `TrackDegPerCm`: drive 100 cm on the floor, measure the real distance, scale the value.
- [ ] `TurnSign`: a +90 turn must turn left. If it turns right, flip the sign.
- [ ] `TiltMotorSign`: tilting to +15 must raise the camera.
- [ ] `IrStopPct`: read the IR value with a wall 15 cm away, light and dark surfaces.
- [ ] `FloorCliffPct`: read the floor value on your table, then with the sensor over the edge. Set the threshold in between.
