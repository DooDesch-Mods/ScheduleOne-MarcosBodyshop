using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// Moves what is seen of a car without moving the car: right before a frame is drawn every child of the car's root is
    /// shifted, and before anything else runs again (<see cref="Undo"/>) it is back. Physics, network and saves never see
    /// it, so an effect that is cut short leaves nothing behind.
    /// </summary>
    internal static class BodyMotion
    {
        internal sealed class Pose
        {
            /// <summary>Metres the whole car hangs higher.</summary>
            internal float Up;
            /// <summary>Degrees: nose up, and right side down.</summary>
            internal float Pitch, Roll;
            /// <summary>Metres the wheels hang below their place, against the body.</summary>
            internal float Droop;
            /// <summary>Degrees the wheels have turned forward, and the front wheels to the right.</summary>
            internal float Spin, Steer;
            /// <summary>Only these wheels spin; null for all.</summary>
            internal Func<int, bool> SpinOnly;
        }

        private struct Moved { internal Transform T; internal Vector3 Pos; internal Quaternion Rot; }

        private static readonly Dictionary<int, (LandVehicle v, Pose p)> _poses = new Dictionary<int, (LandVehicle, Pose)>();
        private static readonly List<Moved> _moved = new List<Moved>();
        private static bool _failed;

        internal static Pose Hold(LandVehicle v)
        {
            int key = v.GetInstanceID();
            if (_poses.TryGetValue(key, out var x)) return x.p;
            var p = new Pose();
            _poses[key] = (v, p);
            return p;
        }

        internal static void Release(LandVehicle v)
        {
            if (v != null) _poses.Remove(v.GetInstanceID());
        }

        internal static void Clear()
        {
            Undo();
            _poses.Clear();
        }

        /// <summary>After everything else moved for this frame.</summary>
        internal static void Apply()
        {
            if (_poses.Count == 0 || _failed) return;
            Undo();
            try
            {
                foreach (var x in _poses.Values) if (x.v != null) Move(x.v, x.p);
            }
            catch (Exception e)
            {
                _failed = true;
                Undo();
                Core.Log.Error("[Fx] moving a car's body for an effect failed - cars stay still during effects from now on: " + e);
            }
        }

        private static void Move(LandVehicle v, Pose p)
        {
            var root = v.transform;
            Vector3 up = root.up, pivot = root.position;
            var turn = Quaternion.AngleAxis(-p.Pitch, root.right) * Quaternion.AngleAxis(-p.Roll, root.forward);
            if (p.Up != 0f || p.Pitch != 0f || p.Roll != 0f)
                for (int i = 0; i < root.childCount; i++)
                {
                    var c = root.GetChild(i);
                    if (c == null || !c.gameObject.activeSelf) continue;
                    Keep(c);
                    c.SetPositionAndRotation(pivot + up * p.Up + turn * (c.position - pivot), turn * c.rotation);
                }
            if (v.AllWheels() == null || (p.Droop == 0f && p.Spin == 0f && p.Steer == 0f)) return;
            for (int i = 0; i < v.AllWheels().Count; i++)
            {
                var w = v.AllWheels()[i];
                var m = w != null ? w.wheelModel : null;
                if (m == null) continue;
                Keep(m);
                var rot = m.rotation;
                if (p.Spin != 0f && (p.SpinOnly == null || p.SpinOnly(i))) rot = Quaternion.AngleAxis(p.Spin, turn * root.right) * rot;
                if (p.Steer != 0f && root.InverseTransformPoint(w.transform.position).z > 0f) rot = Quaternion.AngleAxis(p.Steer, turn * up) * rot;
                m.SetPositionAndRotation(m.position - turn * up * p.Droop, rot);
            }
        }

        private static void Keep(Transform t) => _moved.Add(new Moved { T = t, Pos = t.localPosition, Rot = t.localRotation });

        /// <summary>Everything back to where the game has it. Runs before the game's next step of any kind.</summary>
        internal static void Undo()
        {
            if (_moved.Count == 0) return;
            for (int i = _moved.Count - 1; i >= 0; i--)
            {
                var m = _moved[i];
                if (m.T == null) continue;
                m.T.localPosition = m.Pos;
                m.T.localRotation = m.Rot;
            }
            _moved.Clear();
        }
    }

    /// <summary>A damped spring around zero: hit it and it swings out.</summary>
    internal sealed class Spring
    {
        internal float Value, Speed;
        private readonly float _stiff, _damp;

        internal Spring(float stiffness, float damping) { _stiff = stiffness; _damp = damping; }

        internal void Hit(float speed) => Speed += speed;

        internal float Step(float dt)
        {
            // Small steps keep a stiff spring from exploding on a slow frame.
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                Speed += (-_stiff * Value - _damp * Speed) * h;
                Value += Speed * h;
            }
            return Value;
        }
    }

    /// <summary>
    /// The menu camera is alive: it breathes, and takes a knock when something heavy happens. Both sit on top of the
    /// held camera and are gone the moment the menu closes.
    /// </summary>
    internal static class CameraFeel
    {
        private static readonly Spring _tilt = new Spring(190f, 15f), _turn = new Spring(190f, 15f);
        private static float _shake;
        private static bool _touched;

        internal static bool On;

        /// <summary>A knock, 0 to 1.</summary>
        internal static void Knock(float strength)
        {
            if (!On) return;
            _tilt.Hit(-14f * strength);
            _turn.Hit((UnityEngine.Random.value < 0.5f ? -1f : 1f) * 7f * strength);
            _shake = Mathf.Max(_shake, strength);
        }

        /// <summary>A shiver that holds as long as it is set every frame.</summary>
        internal static void Tremble(float strength) { if (On) _shake = Mathf.Max(_shake, strength); }

        internal static void Tick()
        {
            if (!On) return;
            var pc = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerCamera>.Instance;
            if (pc == null) return;
            float t = Time.unscaledTime;
            // The game adds this to the camera in its LateUpdate and clears it.
            pc.cameraLocalPos += new Vector3(Mathf.Sin(t * 0.43f) * 0.014f, Mathf.Sin(t * 0.71f + 1f) * 0.011f, Mathf.Sin(t * 0.31f + 2f) * 0.012f)
                + new Vector3(Mathf.PerlinNoise(t * 24f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 27f) - 0.5f, 0f) * (_shake * 0.05f);
        }

        internal static void LateTick()
        {
            var pc = On || _touched ? Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerCamera>.Instance : null;
            if (pc == null || pc.Camera == null) return;
            if (!On)
            {
                _touched = false;
                pc.Camera.transform.localRotation = Quaternion.identity;
                return;
            }
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.6f);
            pc.Camera.transform.localRotation = Quaternion.Euler(_tilt.Step(dt) + Mathf.Sin(t * 0.53f) * 0.16f, _turn.Step(dt) + Mathf.Sin(t * 0.37f + 0.8f) * 0.2f, 0f);
            _touched = true;
        }

        internal static void Stop()
        {
            On = false;
            _shake = 0f;
            _tilt.Value = _tilt.Speed = _turn.Value = _turn.Speed = 0f;
            LateTick();
        }
    }
}
