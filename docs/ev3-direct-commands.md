# EV3 direct commands (stock firmware)

The authoritative references are LEGO's **EV3 Communication Developer Kit** and **EV3 Firmware Developer Kit** (PDFs, downloadable from LEGO). The implementation is `unity/Assets/Scripts/EV3/EV3Commands.cs`.

## Transport

Bluetooth Classic SPP, UUID `00001101-0000-1000-8000-00805F9B34FB`, after normal pairing (code 1234).

## Packet

```
[len:2 LE][counter:2 LE][type:1][globals:1][locals<<2 | globals>>8 :1][opcodes...]
type: 0x00 = reply wanted, 0x80 = no reply
reply: [len:2][counter:2][type: 0x02 OK / 0x04 error][global variable bytes]
```

## Parameter encoding

| Form | Bytes | Range |
|---|---|---|
| LC0 | `v & 0x3F` | -31..31 |
| LC1 | `81 vv` | -127..127 |
| LC2 | `82 lo hi` | 16-bit |
| LC4 | `83 b0 b1 b2 b3` | 32-bit |
| GV0 (global var) | `60 \| offset` | offset < 32 |

## Opcodes used

| Opcode | Name | Parameters |
|---|---|---|
| `94 01` | opSOUND TONE | volume, freq Hz, ms |
| `AE` | opOUTPUT_STEP_SPEED | layer, ports mask, speed, ramp-up°, steady°, ramp-down°, brake |
| `AF` | opOUTPUT_TIME_SPEED | layer, ports mask, speed, ramp-up ms, steady ms, ramp-down ms, brake |
| `A3` | opOUTPUT_STOP | layer, ports mask, brake |
| `A9` | opOUTPUT_TEST | layer, ports mask, → busy (1 byte) |
| `99 1D` | opINPUT_DEVICE READY_SI | layer, port 0–3, type (0 = keep), mode, count, → float(s) |

## Examples (verified by unit tests)

```
B+C at 50 % for 1000 ms, brake, no reply:
10 00 00 00 80 00 00 AF 00 06 81 32 00 82 E8 03 00 01

Read port 4 (IR, mode 0) as float, reply with 4 global bytes:
0D 00 01 00 00 04 00 99 1D 00 03 00 00 01 60

Snapshot (IR, touch, color, busy B+C) in one round trip, 13 global bytes:
99 1D 00 03 00 00 01 60  99 1D 00 00 00 00 01 64  99 1D 00 02 00 00 01 68  A9 00 06 6C
```

## Sensor modes

- IR: mode 0 = proximity (0–100 %)
- Touch: mode 0 = pressed (0/1)
- Color: mode 0 = reflected light %, mode 2 = color ID
