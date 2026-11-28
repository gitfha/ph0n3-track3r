using System;
using System.Collections.Generic;
using PH0N3.Robot;
using UnityEngine;

namespace PH0N3.EV3
{
    /// <summary>
    /// Lowest-level hardware test (no IRobot, no safety loop): connect, beep,
    /// timed motor runs, raw sensor reads. Use this first on a new phone/brick.
    /// Android only.
    /// </summary>
    public class EV3LinkTestUI : MonoBehaviour
    {
        EV3Link ev3;
        string[] devices = new string[0];
        readonly List<string> log = new List<string>();
        string lastState = "";
        bool live;
        float nextPoll;
        Vector2 scroll;

        void Start()
        {
            EnsureCamera();
            if (Application.platform != RuntimePlatform.Android) { Log("Android only: build to the phone."); return; }
            ev3 = new EV3Link();
            if (!EV3Link.HasPermission()) EV3Link.RequestPermission();
        }

        void Update()
        {
            if (ev3 == null) return;
            var s = ev3.State;
            if (s != lastState) { Log("state: " + s); lastState = s; }
            if (live && s == "connected" && Time.time > nextPoll)
            {
                nextPoll = Time.time + 0.25f;
                TryOrStopLive(() =>
                {
                    var snap = ev3.Snapshot(RobotConfig.IrPort, RobotConfig.TouchPort, RobotConfig.ColorPort, RobotConfig.DriveMotor);
                    Log($"IR {snap.IrProximityPct:0}%  touch {snap.Touch:0}  floor {snap.ReflectedPct:0}%  busy {snap.MotorsBusy}");
                    if (snap.Touch > 0.5f || snap.IrProximityPct < RobotConfig.IrStopPct) ev3.Stop();
                });
            }
        }

        void OnGUI()
        {
            int fs = Mathf.Max(14, Screen.width / 30);
            GUI.skin.button.fontSize = GUI.skin.label.fontSize = GUI.skin.toggle.fontSize = fs;
            float h = fs * 2.6f;
            GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, Screen.height - 20));
            if (ev3 != null)
            {
                if (!EV3Link.HasPermission() && GUILayout.Button("Grant Bluetooth permission", GUILayout.Height(h)))
                    EV3Link.RequestPermission();
                if (ev3.State != "connected")
                {
                    if (GUILayout.Button("List paired devices", GUILayout.Height(h)))
                        Try(() => { devices = ev3.PairedDevices(); Log(devices.Length + " paired"); });
                    foreach (var d in devices)
                    {
                        var p = d.Split('|');
                        if (GUILayout.Button("Connect: " + p[0], GUILayout.Height(h))) Try(() => ev3.ConnectAsync(p[1]));
                    }
                }
                else
                {
                    if (GUILayout.Button("1. Beep", GUILayout.Height(h))) Try(() => ev3.Beep(volumePct: RobotConfig.BeepVolumePct));
                    if (GUILayout.Button("1b. Ping (battery voltage, no sensors needed)", GUILayout.Height(h)))
                        Try(() => Log($"reply OK: battery {ev3.ReadBatteryVolts():0.00} V"));
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("2. Drive fwd 1 s", GUILayout.Height(h))) Try(() => ev3.RunTimed(RobotConfig.DriveMotor, RobotConfig.DriveMotorSign * 30, 1000));
                    if (GUILayout.Button("Back 1 s", GUILayout.Height(h))) Try(() => ev3.RunTimed(RobotConfig.DriveMotor, -RobotConfig.DriveMotorSign * 30, 1000));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    // short, gentle timed nudges: safe even against the steering end stop
                    if (GUILayout.Button("Steer left", GUILayout.Height(h))) Try(() => ev3.RunTimed(RobotConfig.SteerMotor, RobotConfig.SteerSign * 20, 300));
                    if (GUILayout.Button("Steer right", GUILayout.Height(h))) Try(() => ev3.RunTimed(RobotConfig.SteerMotor, -RobotConfig.SteerSign * 20, 300));
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("3. Read sensors", GUILayout.Height(h)))
                        Try(() => Log($"IR {ev3.ReadSensor(RobotConfig.IrPort):0}%  touch {ev3.ReadSensor(RobotConfig.TouchPort):0}  floor {ev3.ReadSensor(RobotConfig.ColorPort):0}%"));
                    live = GUILayout.Toggle(live, " 4. Live snapshot + auto-stop", GUILayout.Height(h));
                    if (GUILayout.Button("STOP", GUILayout.Height(h * 1.3f))) Try(() => ev3.Stop(RobotConfig.AllMotors));
                    if (GUILayout.Button("Disconnect", GUILayout.Height(h))) Try(ev3.Dispose);
                }
            }
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(string.Join("\n", log));
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Try(Action a)
        {
            try { a(); } catch (Exception e) { Log("failed: " + e.Message); }
        }

        void TryOrStopLive(Action a)
        {
            try { a(); }
            catch (Exception e)
            {
                live = false;   // don't flood the log with the same error
                Log("live snapshot stopped: " + e.Message + " (check sensors on ports 1, 3, 4)");
            }
        }

        // IMGUI needs a camera that clears the screen, otherwise old text smears
        public static void EnsureCamera()
        {
            if (Camera.main != null) return;
            var go = new GameObject("UI Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        void Log(string m)
        {
            log.Insert(0, DateTime.Now.ToString("HH:mm:ss ") + m);
            if (log.Count > 40) log.RemoveAt(log.Count - 1);
            Debug.Log("[EV3Link] " + m);
        }

        void OnApplicationQuit()
        {
            try { ev3?.Stop(); ev3?.Dispose(); } catch { }
        }
    }
}
