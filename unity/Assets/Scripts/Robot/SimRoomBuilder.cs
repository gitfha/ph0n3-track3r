using UnityEngine;

namespace PH0N3.Robot
{
    /// <summary>
    /// Builds a test world from primitives: a table (its edges are cliffs), a box
    /// obstacle, a wall, and the simulated robot with a camera on its tilt pivot.
    /// Call SimRoomBuilder.Build() or let RobotDebugPanel do it.
    /// </summary>
    public static class SimRoomBuilder
    {
        public static SimRobot Build()
        {
            var root = new GameObject("SimWorld").transform;

            // table top surface at y = 0, 1.6 m x 1.2 m
            var table = Box("Table", root, new Vector3(0, -0.01f, 0), new Vector3(1.6f, 0.02f, 1.2f), new Color(0.75f, 0.65f, 0.5f));
            Box("Obstacle box", root, new Vector3(0.35f, 0.1f, 0.15f), new Vector3(0.2f, 0.2f, 0.2f), new Color(0.8f, 0.3f, 0.3f));
            Box("Wall", root, new Vector3(0f, 0.15f, 0.55f), new Vector3(1.0f, 0.3f, 0.03f), Color.gray);
            table.isStatic = true;

            // robot: pivot at ground level, facing +z
            var robotGo = new GameObject("SimRobot");
            robotGo.transform.SetParent(root);
            robotGo.transform.position = new Vector3(-0.45f, 0, -0.2f);
            var body = Box("Body", robotGo.transform, new Vector3(0, 0.045f, 0), new Vector3(0.21f, 0.09f, 0.27f), new Color(0.2f, 0.2f, 0.25f));
            Object.Destroy(body.GetComponent<Collider>());   // sensors must not hit the robot itself

            var pivot = new GameObject("TiltPivot").transform;
            pivot.SetParent(robotGo.transform, false);
            pivot.localPosition = new Vector3(0, 0.17f, 0.02f);
            var phone = Box("Phone", pivot, Vector3.zero, new Vector3(0.16f, 0.075f, 0.01f), new Color(0.2f, 0.45f, 0.9f));
            Object.Destroy(phone.GetComponent<Collider>());

            // robot camera renders into a texture (for the future `look` tool), not to the screen
            var camGo = new GameObject("RobotCamera");
            camGo.transform.SetParent(pivot, false);
            camGo.transform.localPosition = new Vector3(0.05f, 0.02f, 0.01f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60;
            cam.nearClipPlane = 0.01f;
            cam.targetTexture = new RenderTexture(640, 480, 16);

            var robot = robotGo.AddComponent<SimRobot>();
            robot.tiltPivot = pivot;

            if (Camera.main == null)
            {
                var mainGo = new GameObject("Main Camera") { tag = "MainCamera" };
                mainGo.AddComponent<Camera>();
                mainGo.transform.position = new Vector3(0, 1.4f, -1.4f);
                mainGo.transform.LookAt(Vector3.zero);
            }
            if (Object.FindFirstObjectByType<Light>() == null)
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50, -30, 0);
            }
            return robot;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().material.color = color;
            return go;
        }
    }
}
