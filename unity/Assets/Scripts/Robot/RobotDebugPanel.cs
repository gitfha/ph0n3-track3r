using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PH0N3.EV3;
using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Manual test panel for any IRobot. Put it on an empty GameObject.
    /// In the Editor (or with useSimulator) it builds the sim world; on Android
    /// it connects to the paired EV3. Same buttons either way.
    /// </summary>
    public class RobotDebugPanel : MonoBehaviour
    {
        public bool useSimulator = true;

        IRobot robot;
        EV3Link link;
        PhoneHeading heading;
        string[] devices = new string[0];
        readonly List<string> log = new List<string>();
        CancellationTokenSource cts;
        bool busy;
        Vector2 scroll;

        void Start()
        {
            bool onPhone = Application.platform == RuntimePlatform.Android;
            if (useSimulator || !onPhone)
            {
                robot = FindFirstObjectByType<SimRobot>() ?? SimRoomBuilder.Build();
                Log("Simulator ready");
            }
            else
            {
                EV3LinkTestUI.EnsureCamera();
                link = new EV3Link();
                heading = gameObject.AddComponent<PhoneHeading>();
                if (!EV3Link.HasPermission()) EV3Link.RequestPermission();
            }
        }

        void Update()
        {
            if (robot == null && link != null && link.Connected)
            {
                robot = new EV3Robot(link, heading);
                Log("EV3 connected" + (heading.Available ? " (phone gyro OK)" : " (no gyro!)"));
            }
        }

        void OnGUI()
        {
            int fs = Mathf.Max(14, Screen.width / 40);
            GUI.skin.button.fontSize = GUI.skin.label.fontSize = fs;
            float h = fs * 2.6f;
            GUILayout.BeginArea(new Rect(10, 10, Mathf.Min(Screen.width - 20, fs * 30), Screen.height - 20));

            if (robot == null) ConnectionUI(h);
            else
            {
                GUILayout.Label($"{robot.Name}{(busy ? " — moving…" : "")}");
                Row(h, ("Fwd 20", c => robot.DriveAsync(20, 30, c)), ("Back 20", c => robot.DriveAsync(-20, 30, c)));
                Row(h, ("Left 90 (arc)", c => robot.TurnAsync(90, 25, c)), ("Right 90 (arc)", c => robot.TurnAsync(-90, 25, c)));
                if (RobotConfig.HasTiltMotor)
                    Row(h, ("Tilt -20", c => robot.TiltAsync(-20, c)), ("Tilt 0", c => robot.TiltAsync(0, c)), ("Tilt +15", c => robot.TiltAsync(15, c)));
                if (GUILayout.Button("Sensors", GUILayout.Height(h))) Safe(() => Log(robot.ReadSensors().ToString()));
                if (GUILayout.Button("STOP", GUILayout.Height(h * 1.3f)))
                {
                    cts?.Cancel();
                    Safe(robot.Stop);
                }
            }

            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(string.Join("\n", log));
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void ConnectionUI(float h)
        {
            if (link == null) return;
            GUILayout.Label("EV3: " + link.State);
            if (!EV3Link.HasPermission() && GUILayout.Button("Grant Bluetooth permission", GUILayout.Height(h)))
                EV3Link.RequestPermission();
            if (GUILayout.Button("List paired devices", GUILayout.Height(h)))
                Safe(() => devices = link.PairedDevices());
            foreach (var d in devices)
            {
                var parts = d.Split('|');
                if (GUILayout.Button("Connect: " + parts[0], GUILayout.Height(h)))
                    Safe(() => link.ConnectAsync(parts[1]));
            }
        }

        void Row(float h, params (string label, Func<CancellationToken, Task<MoveResult>> action)[] buttons)
        {
            GUILayout.BeginHorizontal();
            foreach (var (label, action) in buttons)
                if (GUILayout.Button(label, GUILayout.Height(h)) && !busy) _ = Execute(label, action);
            GUILayout.EndHorizontal();
        }

        async Task Execute(string label, Func<CancellationToken, Task<MoveResult>> action)
        {
            busy = true;
            cts = new CancellationTokenSource();
            try { Log($"{label}: {await action(cts.Token)}"); }
            catch (Exception e) { Log($"{label} failed: {e.Message}"); }
            finally { busy = false; }
        }

        void Safe(Action a)
        {
            try { a(); } catch (Exception e) { Log("error: " + e.Message); }
        }

        void Log(string msg)
        {
            log.Insert(0, DateTime.Now.ToString("HH:mm:ss ") + msg);
            if (log.Count > 50) log.RemoveAt(log.Count - 1);
            Debug.Log("[Robot] " + msg);   // shows in adb logcat -s Unity
        }

        void OnDestroy()
        {
            cts?.Cancel();
            try { robot?.Stop(); link?.Dispose(); } catch { }
        }
    }
}
