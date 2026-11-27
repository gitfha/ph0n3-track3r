using UnityEngine;
using UnityEngine.InputSystem;

namespace PH0N3.Robot
{
    /// <summary>
    /// Robot heading from the phone's gyroscope. The EV3 set has no gyro and
    /// tracks slip when turning, so this replaces wheel odometry for turns.
    /// Projects the rotation rate onto the gravity axis, so it works regardless
    /// of how the phone is mounted. Uses the Input System package (the legacy
    /// Input class is deprecated in Unity 6.6).
    /// </summary>
    public class PhoneHeading : MonoBehaviour
    {
        UnityEngine.InputSystem.Gyroscope gyro;
        GravitySensor gravity;
        Accelerometer accel;
        Vector3 accelLowPass;

        public bool Available => gyro != null && (gravity != null || accel != null);
        public float HeadingDeg { get; private set; }

        void Start()
        {
            gyro = UnityEngine.InputSystem.Gyroscope.current;
            gravity = GravitySensor.current;
            accel = Accelerometer.current;   // fallback if the phone has no gravity sensor
            if (gyro != null) InputSystem.EnableDevice(gyro);
            if (gravity != null) InputSystem.EnableDevice(gravity);
            else if (accel != null) InputSystem.EnableDevice(accel);
            Debug.Log($"[Robot] PhoneHeading: gyro {(gyro != null)}, gravity {(gravity != null)}, accel {(accel != null)}");
        }

        void Update()
        {
            if (!Available) return;

            Vector3 g;
            if (gravity != null) g = gravity.gravity.ReadValue();
            else
            {
                // robot is mostly level and slow: low-passed acceleration ≈ gravity
                accelLowPass = Vector3.Lerp(accelLowPass, accel.acceleration.ReadValue(), 0.1f);
                g = accelLowPass;
            }
            if (g.sqrMagnitude < 0.01f) return;

            // rotation about "up" (= -gravity), rad/s
            float yawRate = Vector3.Dot(gyro.angularVelocity.ReadValue(), -g.normalized);
            HeadingDeg += RobotConfig.TurnSign * yawRate * Mathf.Rad2Deg * Time.deltaTime;
        }
    }
}
