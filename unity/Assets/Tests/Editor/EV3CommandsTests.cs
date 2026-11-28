using System;
using System.Linq;
using NUnit.Framework;
using PH0N3.EV3;

namespace PH0N3.Tests
{
    /// <summary>
    /// Byte-level checks of the direct-command encoding. Expected bytes are
    /// hand-derived from the LEGO EV3 Communication/Firmware Developer Kits.
    /// </summary>
    public class EV3CommandsTests
    {
        static string Hex(byte[] b) => string.Join(" ", b.Select(x => x.ToString("X2")));

        [TestCase(0, "00")]
        [TestCase(-1, "3F")]
        [TestCase(31, "1F")]
        [TestCase(50, "81 32")]
        [TestCase(-50, "81 CE")]
        [TestCase(1000, "82 E8 03")]
        [TestCase(-1000, "82 18 FC")]
        [TestCase(100000, "83 A0 86 01 00")]
        public void Par_UsesShortestEncoding(int v, string expected)
        {
            Assert.AreEqual(expected, Hex(EV3Commands.Par(v)));
        }

        [Test]
        public void TimeSpeed_BC_50pct_1s_NoReply()
        {
            var p = EV3Commands.Packet(0, false, 0, EV3Commands.TimeSpeed(EV3Commands.PortB | EV3Commands.PortC, 50, 1000));
            Assert.AreEqual("10 00 00 00 80 00 00 AF 00 06 81 32 00 82 E8 03 00 01", Hex(p));
        }

        [Test]
        public void ReadSi_Port4_WithReply_FourGlobalBytes()
        {
            var p = EV3Commands.Packet(1, true, 4, EV3Commands.ReadSi(3, 0, 0));
            Assert.AreEqual("0D 00 01 00 00 04 00 99 1D 00 03 00 00 01 60", Hex(p));
        }

        [Test]
        public void BatteryVoltage_WithReply_FourGlobalBytes()
        {
            var p = EV3Commands.Packet(2, true, 4, EV3Commands.BatteryVoltage(0));
            Assert.AreEqual("08 00 02 00 00 04 00 81 01 60", Hex(p));
        }

        [Test]
        public void Snapshot_UsesDistinctGlobalOffsets()
        {
            var body = EV3Commands.Snapshot(3, 0, 2, EV3Commands.PortB | EV3Commands.PortC);
            // GV0, GV4, GV8 for the three floats, GV12 for the busy byte
            CollectionAssert.IsSubsetOf(new byte[] { 0x60, 0x64, 0x68, 0x6C }, body);
            Assert.AreEqual(0xA9, body[body.Count - 4]);   // opOUTPUT_TEST
        }

        [Test]
        public void ParseSnapshot_ReadsFloatsAndBusyFlag()
        {
            var reply = new byte[3 + EV3Commands.SnapshotGlobalBytes];
            reply[2] = EV3Commands.ReplyOk;
            BitConverter.GetBytes(42f).CopyTo(reply, 3);
            BitConverter.GetBytes(1f).CopyTo(reply, 7);
            BitConverter.GetBytes(37.5f).CopyTo(reply, 11);
            reply[15] = 1;

            var s = EV3Commands.ParseSnapshot(reply);
            Assert.AreEqual(42f, s.IrProximityPct);
            Assert.AreEqual(1f, s.Touch);
            Assert.AreEqual(37.5f, s.ReflectedPct);
            Assert.IsTrue(s.MotorsBusy);
        }

        [Test]
        public void ErrorReply_Throws()
        {
            var reply = new byte[] { 1, 0, EV3Commands.ReplyError, 0, 0, 0, 0 };
            Assert.Throws<EV3Exception>(() => EV3Commands.ParseFloat(reply));
        }
    }
}
