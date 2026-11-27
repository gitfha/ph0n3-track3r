using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;

namespace PH0N3.EV3
{
    /// <summary>
    /// Transport: sends EV3Commands packets over Bluetooth via the Java bridge
    /// (Assets/Plugins/Android/EV3Bluetooth.java). Android only.
    /// Calls are synchronous and should run on the Unity main thread.
    /// </summary>
    public class EV3Link : IDisposable
    {
        const string BluetoothConnect = "android.permission.BLUETOOTH_CONNECT";

        readonly AndroidJavaObject bt;
        ushort counter;

        public EV3Link() => bt = new AndroidJavaObject("com.ph0n3.ev3.EV3Bluetooth");

        // ------------------------------------------------------------ connection
        public static bool HasPermission() => Permission.HasUserAuthorizedPermission(BluetoothConnect);
        public static void RequestPermission() => Permission.RequestUserPermission(BluetoothConnect);

        /// <summary>Paired devices as "name|MAC".</summary>
        public string[] PairedDevices() => bt.Call<string[]>("pairedNames");
        public void ConnectAsync(string nameOrMac) => bt.Call("connectAsync", nameOrMac);
        public string State => bt.Call<string>("getState");
        public bool Connected => State == "connected";
        public void Dispose() => bt.Call("close");

        // ------------------------------------------------------------ raw
        public void Send(IList<byte> body)
        {
            var p = EV3Commands.Packet(++counter, false, 0, body);
            bt.Call("write", ToJava(p));
        }

        public byte[] Request(IList<byte> body, int globalBytes, int timeoutMs = 1000)
        {
            var p = EV3Commands.Packet(++counter, true, globalBytes, body);
            return (byte[])(Array)bt.Call<sbyte[]>("request", ToJava(p), timeoutMs);
        }

        // ------------------------------------------------------------ convenience
        public void Beep(int freqHz = 1000, int ms = 300, int volumePct = 50) => Send(EV3Commands.Tone(volumePct, freqHz, ms));
        public void RunTimed(byte ports, int speedPct, int ms) => Send(EV3Commands.TimeSpeed(ports, speedPct, ms));
        public void RunDegrees(byte ports, int speedPct, int degrees) => Send(EV3Commands.StepSpeed(ports, speedPct, degrees));
        public void Stop(byte ports = EV3Commands.AllMotors) => Send(EV3Commands.Stop(ports));

        public float ReadBatteryVolts() =>
            EV3Commands.ParseFloat(Request(EV3Commands.BatteryVoltage(0), 4));

        public float ReadSensor(int sensorPort, int mode = 0) =>
            EV3Commands.ParseFloat(Request(EV3Commands.ReadSi(sensorPort, mode, 0), 4));

        public EV3Snapshot Snapshot(int irPort, int touchPort, int colorPort, byte busyPorts) =>
            EV3Commands.ParseSnapshot(Request(EV3Commands.Snapshot(irPort, touchPort, colorPort, busyPorts),
                                              EV3Commands.SnapshotGlobalBytes));

        // Unity marshals sbyte[] <-> Java byte[]
        static sbyte[] ToJava(byte[] b) => (sbyte[])(Array)b;
    }
}
