using System;
using System.Collections.Generic;

namespace PH0N3.EV3
{
    /// <summary>
    /// Pure builders/parsers for LEGO EV3 "direct commands" (stock firmware).
    /// No Unity or Android dependencies, so everything here is covered by EditMode tests.
    ///
    /// Packet layout:
    ///   [len:2 LE][counter:2 LE][type:1][globals low:1][locals&lt;&lt;2 | globals&gt;&gt;8 :1][opcodes...]
    ///   len counts everything after the length field.
    /// Reply layout (after the 2-byte length is stripped by the transport):
    ///   [counter:2][type:1][global variable bytes...]
    /// Reference: LEGO EV3 Communication Developer Kit + Firmware Developer Kit.
    /// </summary>
    public static class EV3Commands
    {
        // Motor port bit masks
        public const byte PortA = 0x01, PortB = 0x02, PortC = 0x04, PortD = 0x08;
        public const byte AllMotors = PortA | PortB | PortC | PortD;

        public const byte DirectReply = 0x00, DirectNoReply = 0x80;
        public const byte ReplyOk = 0x02, ReplyError = 0x04;

        // ---------------------------------------------------------- packets
        public static byte[] Packet(ushort counter, bool wantReply, int globalBytes, IList<byte> body)
        {
            if (globalBytes < 0 || globalBytes > 1023) throw new ArgumentOutOfRangeException(nameof(globalBytes));
            int len = body.Count + 5;
            var p = new byte[len + 2];
            p[0] = (byte)len; p[1] = (byte)(len >> 8);
            p[2] = (byte)counter; p[3] = (byte)(counter >> 8);
            p[4] = wantReply ? DirectReply : DirectNoReply;
            p[5] = (byte)globalBytes;
            p[6] = (byte)((globalBytes >> 8) & 0x03);    // no local variables
            for (int i = 0; i < body.Count; i++) p[7 + i] = body[i];
            return p;
        }

        /// <summary>Encode an integer constant parameter in the shortest form (LC0/LC1/LC2/LC4).</summary>
        public static byte[] Par(int v)
        {
            if (v >= -31 && v <= 31) return new[] { (byte)(v & 0x3F) };
            if (v >= -127 && v <= 127) return new byte[] { 0x81, (byte)(sbyte)v };
            if (v >= -32767 && v <= 32767) return new byte[] { 0x82, (byte)v, (byte)(v >> 8) };
            return new byte[] { 0x83, (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24) };
        }

        /// <summary>Address of a global variable at byte offset i (where results are written).</summary>
        public static byte[] GV(int offset)
        {
            if (offset < 0 || offset > 255) throw new ArgumentOutOfRangeException(nameof(offset));
            return offset < 32 ? new[] { (byte)(0x60 | offset) } : new byte[] { 0xE1, (byte)offset };
        }

        // ---------------------------------------------------------- opcodes
        /// <summary>opSOUND TONE: beep.</summary>
        public static List<byte> Tone(int volumePct, int freqHz, int ms) =>
            Body(new byte[] { 0x94, 0x01 }, Par(volumePct), Par(freqHz), Par(ms));

        /// <summary>opOUTPUT_TIME_SPEED: run for a fixed time, then stop by itself.</summary>
        public static List<byte> TimeSpeed(byte ports, int speedPct, int ms, bool brake = true) =>
            Body(new byte[] { 0xAF }, Par(0), Par(ports), Par(Clamp(speedPct, -100, 100)),
                 Par(0), Par(ms), Par(0), Par(brake ? 1 : 0));

        /// <summary>opOUTPUT_STEP_SPEED: run for a fixed number of motor degrees, then stop by itself.</summary>
        public static List<byte> StepSpeed(byte ports, int speedPct, int degrees, bool brake = true) =>
            Body(new byte[] { 0xAE }, Par(0), Par(ports), Par(Clamp(speedPct, -100, 100)),
                 Par(0), Par(Math.Abs(degrees)), Par(0), Par(brake ? 1 : 0));

        /// <summary>opOUTPUT_STOP.</summary>
        public static List<byte> Stop(byte ports = AllMotors, bool brake = true) =>
            Body(new byte[] { 0xA3 }, Par(0), Par(ports), Par(brake ? 1 : 0));

        /// <summary>opINPUT_DEVICE READY_SI: one sensor value as float (4 bytes) into global offset.</summary>
        public static List<byte> ReadSi(int sensorPort, int mode, int gvOffset) =>
            Body(new byte[] { 0x99, 0x1D }, Par(0), Par(sensorPort), Par(0), Par(mode), Par(1), GV(gvOffset));

        /// <summary>
        /// opUI_READ GET_VBATT: battery voltage as float (4 bytes) into global offset.
        /// Needs no sensors, so it isolates "do replies work at all?" from wiring problems.
        /// </summary>
        public static List<byte> BatteryVoltage(int gvOffset) =>
            Body(new byte[] { 0x81, 0x01 }, GV(gvOffset));

        /// <summary>opOUTPUT_TEST: busy flag (1 byte) into global offset.</summary>
        public static List<byte> TestBusy(byte ports, int gvOffset) =>
            Body(new byte[] { 0xA9 }, Par(0), Par(ports), GV(gvOffset));

        // ---------------------------------------------------------- snapshot
        public const int SnapshotGlobalBytes = 13;

        /// <summary>
        /// One round trip: IR proximity, touch, floor reflection and motor busy flag.
        /// Globals: [0..3] IR float, [4..7] touch float, [8..11] color float, [12] busy byte.
        /// </summary>
        public static List<byte> Snapshot(int irPort, int touchPort, int colorPort, byte busyPorts)
        {
            var b = new List<byte>();
            b.AddRange(ReadSi(irPort, 0, 0));      // IR mode 0 = proximity %
            b.AddRange(ReadSi(touchPort, 0, 4));   // touch mode 0 = pressed 0/1
            b.AddRange(ReadSi(colorPort, 0, 8));   // color mode 0 = reflected light %
            b.AddRange(TestBusy(busyPorts, 12));
            return b;
        }

        public static EV3Snapshot ParseSnapshot(byte[] reply)
        {
            CheckReply(reply, SnapshotGlobalBytes);
            return new EV3Snapshot
            {
                IrProximityPct = BitConverter.ToSingle(reply, 3),
                Touch = BitConverter.ToSingle(reply, 7),
                ReflectedPct = BitConverter.ToSingle(reply, 11),
                MotorsBusy = reply[15] != 0,
            };
        }

        public static float ParseFloat(byte[] reply, int gvOffset = 0)
        {
            CheckReply(reply, gvOffset + 4);
            return BitConverter.ToSingle(reply, 3 + gvOffset);
        }

        public static void CheckReply(byte[] reply, int expectedGlobals)
        {
            if (reply == null || reply.Length < 3) throw new EV3Exception("empty reply");
            if (reply[2] != ReplyOk) throw new EV3Exception($"EV3 replied with error (type 0x{reply[2]:X2})");
            if (reply.Length < 3 + expectedGlobals)
                throw new EV3Exception($"reply too short: {reply.Length} bytes, expected {3 + expectedGlobals}");
        }

        // ---------------------------------------------------------- helpers
        static List<byte> Body(params byte[][] parts)
        {
            var b = new List<byte>();
            foreach (var p in parts) b.AddRange(p);
            return b;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }

    public struct EV3Snapshot
    {
        public float IrProximityPct;
        public float Touch;
        public float ReflectedPct;
        public bool MotorsBusy;
    }

    public class EV3Exception : Exception
    {
        public EV3Exception(string msg) : base(msg) { }
    }
}
