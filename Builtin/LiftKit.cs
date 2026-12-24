using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Fx;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// What holds the monster truck's body over its wheels: per axle a tube with a differential, two coil springs with
    /// their dampers and two rods to the frame. It follows the wheels every frame and goes with them.
    /// </summary>
    internal static class LiftKit
    {
        private sealed class Kit
        {
            internal LandVehicle V;
            /// <summary>The wheel models, centred on their hubs. They vanish with the part.</summary>
            internal readonly List<GameObject> Wheels = new List<GameObject>();
            internal readonly List<Axle> Axles = new List<Axle>();
            internal GameObject Root;
            internal bool Failed;
        }

        private sealed class Axle
        {
            internal Transform Left, Right, Tube, Diff;
            internal readonly Transform[] Coils = new Transform[2], Shocks = new Transform[2], Rods = new Transform[2];
            /// <summary>The body's underside over the left and the right spring, in the car's space.</summary>
            internal readonly float[] Floor = new float[2];
            /// <summary>Which way the rods lead along the car: towards its middle.</summary>
            internal float Inwards;
        }

        private static readonly List<Kit> _kits = new List<Kit>();
        private static Material _steel, _spring, _chrome;

        /// <summary>A wheel of the part was made for this car; with four of them the axles follow.</summary>
        internal static void Add(LandVehicle v, GameObject wheel)
        {
            foreach (var k in _kits)
                if (k.V == v && k.Root == null && !k.Failed && k.Wheels.Count < v.AllWheels().Count) { k.Wheels.Add(wheel); return; }
            var made = new Kit { V = v };
            made.Wheels.Add(wheel);
            _kits.Add(made);
        }

        internal static void LateTick()
        {
            for (int i = _kits.Count - 1; i >= 0; i--)
            {
                var k = _kits[i];
                bool gone = k.V == null;
                foreach (var w in k.Wheels) gone |= w == null;
                if (gone) { Remove(k); _kits.RemoveAt(i); continue; }
                if (k.Failed) continue;
                try
                {
                    if (k.Root == null) Make(k);
                    if (k.Root == null) continue;
                    bool on = k.V.gameObject.activeInHierarchy;
                    if (k.Root.activeSelf != on) k.Root.SetActive(on);
                    if (on) foreach (var a in k.Axles) Follow(k, a);
                }
                catch (Exception e) { k.Failed = true; Remove(k); Core.Log.Error("[Ride] the axles of " + k.V.VehicleName + " failed - the car goes without them: " + e); }
            }
        }

        internal static void Reset()
        {
            foreach (var k in _kits) Remove(k);
            _kits.Clear();
        }

        private static void Remove(Kit k)
        {
            if (k.Root != null) UnityEngine.Object.Destroy(k.Root);
            k.Root = null;
            k.Axles.Clear();
        }

        private static void Make(Kit k)
        {
            if (k.Wheels.Count < 4) return;
            var prefab = FxBundle.Prefab("LiftKit");
            if (prefab == null || !Materials()) { k.Failed = true; return; }
            var car = k.V.transform;
            var left = new List<Transform>();
            var right = new List<Transform>();
            foreach (var w in k.Wheels) (car.InverseTransformPoint(w.transform.position).x < 0f ? left : right).Add(w.transform);
            if (left.Count != right.Count) { k.Failed = true; Core.Log.Warning("[Ride] " + k.V.VehicleName + " has " + left.Count + " wheels left and " + right.Count + " right - no axles."); return; }
            Comparison<Transform> alongCar = (a, b) => car.InverseTransformPoint(a.position).z.CompareTo(car.InverseTransformPoint(b.position).z);
            left.Sort(alongCar);
            right.Sort(alongCar);

            k.Root = new GameObject("bodyshop_lift_kit");
            float low = Shop.Session.BodyBox(k.V).min.y;
            var body = k.V.GetComponentsInChildren<Collider>();
            for (int i = 0; i < left.Count; i++)
            {
                var a = new Axle { Left = left[i], Right = right[i], Inwards = i < left.Count / 2 ? 1f : -1f };
                a.Tube = Piece(k, prefab, "Tube", _steel);
                a.Diff = Piece(k, prefab, "Diff", _steel);
                for (int s = 0; s < 2; s++)
                {
                    a.Coils[s] = Piece(k, prefab, "Coil", _spring);
                    a.Shocks[s] = Piece(k, prefab, "Tube", _chrome);
                    a.Rods[s] = Piece(k, prefab, "Tube", _steel);
                    a.Floor[s] = Underside(k.V, body, Vector3.Lerp(a.Left.position, a.Right.position, 0.5f + Beside(s)), low);
                }
                k.Axles.Add(a);
            }
        }

        private static Transform Piece(Kit k, GameObject prefab, string name, Material material)
        {
            var from = prefab.transform.Find(name);
            if (from == null) throw new InvalidOperationException("the bundle's LiftKit has no '" + name + "'");
            var go = UnityEngine.Object.Instantiate(from.gameObject, k.Root.transform, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private static void Follow(Kit k, Axle a)
        {
            var car = k.V.transform;
            Vector3 l = a.Left.position, r = a.Right.position, across = r - l, mid = (l + r) * 0.5f;
            Vector3 up = car.up, ahead = car.forward;
            Span(a.Tube, l, r, 0.055f);
            a.Diff.position = mid;
            a.Diff.rotation = Quaternion.LookRotation(Vector3.Cross(across, up), up);
            for (int s = 0; s < 2; s++)
            {
                float side = Beside(s);
                // The upper ends reach a little into the body.
                float rise = Mathf.Max(0.12f, Vector3.Dot(car.TransformPoint(new Vector3(0f, a.Floor[s], 0f)) - mid, up) + 0.14f);
                Vector3 seat = mid + across * side + up * 0.05f, top = seat + up * rise - across * (side * 0.12f);
                Span(a.Coils[s], seat, top, 0.075f);
                Span(a.Shocks[s], seat + ahead * (0.13f * a.Inwards), top + ahead * (0.10f * a.Inwards), 0.026f);
                Span(a.Rods[s], mid + across * (side * 1.15f), mid + across * (side * 0.45f) + ahead * (0.75f * a.Inwards) + up * rise, 0.03f);
            }
        }

        /// <summary>Where a spring stands on its axle, as a share of the axle's length from its middle.</summary>
        private static float Beside(int s) => s == 0 ? -0.24f : 0.24f;

        /// <summary>Height of the lowest solid piece of the body straight above a point, in the car's space.</summary>
        private static float Underside(LandVehicle v, Collider[] body, Vector3 at, float otherwise)
        {
            Vector3 up = v.transform.up;
            var ray = new Ray(at - up * 0.6f, up);
            float best = float.MaxValue;
            foreach (var c in body)
            {
                if (c == null || !c.enabled || c.isTrigger || c.TryCast<WheelCollider>() != null || c.Pointer == v.boundingBox?.Pointer) continue;
                if (c.Raycast(ray, out RaycastHit hit, 4f) && hit.distance > 0.65f) best = Mathf.Min(best, v.transform.InverseTransformPoint(hit.point).y);
            }
            return best == float.MaxValue ? otherwise : best;
        }

        /// <summary>Lays a model that runs along its X from 0 to 1 between two points.</summary>
        private static void Span(Transform t, Vector3 from, Vector3 to, float radius)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.001f) return;
            t.position = from;
            t.rotation = Quaternion.FromToRotation(Vector3.right, d / length);
            t.localScale = new Vector3(length, radius, radius);
        }

        private static bool Materials()
        {
            if (_steel != null && _spring != null && _chrome != null) return true;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Core.Log.Error("[Ride] the game's Lit shader is missing - the monster truck goes without axles."); return false; }
            _steel = RideHeight.Mat(lit, "bodyshop_axle", new Color(0.09f, 0.09f, 0.10f), 0.6f, 0.4f);
            _spring = RideHeight.Mat(lit, "bodyshop_spring", new Color(0.93f, 0.45f, 0.08f), 0.1f, 0.55f);
            _chrome = RideHeight.Mat(lit, "bodyshop_damper", new Color(0.75f, 0.76f, 0.78f), 0.95f, 0.75f);
            return true;
        }
    }
}
