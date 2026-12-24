#if DEBUG
using System.Collections;
using System.Globalization;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Builtin;
using MarcosBodyshop.Fx;
using MelonLoader;
using UnityEngine;

namespace MarcosBodyshop.Debug
{
    /// <summary>
    /// The console side of the effects, the ride height and the hydraulics:
    /// <list type="bullet">
    /// <item><c>bodyshop stand</c> - how the nearest car stands: tilt, speed, each tyre's gap to the ground, the body's clearance.</item>
    /// <item><c>bodyshop exit</c> - get out of the car, then report where the player landed.</item>
    /// <item><c>bodyshop hydro [front|rear|left|right|up|hop] [seconds]</c> - work the hydraulics without keys; no word shows the state.</item>
    /// <item><c>bodyshop hydro watch seconds</c> - how far the car moves in that time.</item>
    /// <item><c>bodyshop fx</c> - running install effects and people watching.</item>
    /// <item><c>bodyshop fx category entry</c> - only the effect of a purchase on the nearest car, without buying.</item>
    /// <item><c>bodyshop hall [height]</c> - the tallest car that goes into the hall; no number is the real door. Also forgets removed cars.</item>
    /// <item><c>bodyshop pad</c> - a flat 300 m square high above the map to drive on; its middle is (0, 120, 0).</item>
    /// <item><c>bodyshop corner [km/h] [seconds]</c> - from inside: speed up, then full lock at that speed; reports the lean.</item>
    /// <item><c>bodyshop roll [km/h]</c> - from inside: roll off at the next real key, or after 4 s; reports the way made in 1.2 s.</item>
    /// <item><c>bodyshop skip</c> - ends the running install effect or show ride, as Space does.</item>
    /// <item><c>bodyshop cue [name]</c> - plays one sound of the table at the nearest car; no name lists them.</item>
    /// </list>
    /// </summary>
    internal static class JuiceCommands
    {
        private static void Say(string s) => Core.Log.Msg("[Console] " + s);
        private static string F(float f) => f.ToString("F3", CultureInfo.InvariantCulture);

        internal static bool Run(string sub, string[] p)
        {
            string a = p.Length > 2 ? p[2].ToLowerInvariant() : "";
            switch (sub)
            {
                case "stand": Say("stand: " + Stand(Near())); return true;
                case "exit": MelonCoroutines.Start(Exit()); return true;
                case "hydro":
                {
                    float s = p.Length > 3 && float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? x : 1f;
                    if (a == "puppet") { Say("hydro: " + Hydraulics.Puppet(Near())); return true; }
                    if (a == "watch") { MelonCoroutines.Start(Watch(Near(), s)); return true; }
                    if (a.Length > 0) Say("hydro: " + Hydraulics.Force(a, s));
                    else Say(Hydraulics.Describe());
                    return true;
                }
                case "fx":
                    if (p.Length > 3) { var v = Near(); if (v == null) { Say("fx: no car near"); return true; } Paintwork.Note(v); Install.Begin(Net.ShopNet.IdOf(v), p[2], p[3], true); }
                    Say(Install.Describe() + "; " + Crowd.Describe());
                    return true;
                case "hall":
                    MarcoGarage.HallHeight = float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float door) ? door : MarcoGarage.DoorHeight;
                    // A car removed by a command inside the hall stays in the game's list as a dead entry and hides the next one.
                    var seen = MarcoGarage.Marco()?.VehicleDetector?.vehicles;
                    if (seen != null) for (int i = seen.Count - 1; i >= 0; i--) if (seen[i] == null) seen.RemoveAt(i);
                    Say("hall: cars up to " + F(MarcoGarage.HallHeight) + " m go inside");
                    return true;
                case "cue":
                    if (a.Length == 0) Say("sounds: " + string.Join(" ", Cues.Names));
                    else if (a.StartsWith("ui-", System.StringComparison.Ordinal)) Cues.Ui(a);
                    else { var at = Near(); if (at == null) Say("cue: no car near"); else Cues.Play(a, at.transform.position, 1f, 1f, 2f); }
                    return true;
                case "pad": Say("pad: " + Pad()); return true;
                case "corner": MelonCoroutines.Start(Corner(Number(p, 2, 45f), Number(p, 3, 4f))); return true;
                case "roll": MelonCoroutines.Start(Roll(Number(p, 2, 9f))); return true;
                case "skip":
                    if (ShowRide.On) ShowRide.Skip(); else Install.Finish(Near());
                    Say("skipped");
                    return true;
                default: return false;
            }
        }

        private static float Number(string[] p, int i, float other) =>
            p.Length > i && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : other;

        private static GameObject _pad;

        private static string Pad()
        {
            if (_pad == null)
            {
                _pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _pad.name = "bodyshop_pad";
                _pad.transform.position = new Vector3(0f, 119.5f, 0f);
                _pad.transform.localScale = new Vector3(300f, 1f, 300f);
            }
            return "top at 120, 300 x 300 m";
        }

        private static IEnumerator Corner(float speed, float seconds)
        {
            var v = Nitro.Driven();
            if (v == null) { Say("corner: not driving"); yield break; }
            float t = 0f;
            for (; t < 15f && v != null && v.Speed_Kmh < speed; t += Time.deltaTime)
            {
                Il2CppScheduleOne.Console.SubmitCommand("chassis drive 1 0 0.5");
                for (float w = 0f; w < 0.1f; w += Time.deltaTime) yield return null;
                t += 0.1f;
            }
            if (v == null) { Say("corner: the car is gone"); yield break; }
            float entry = v.Speed_Kmh, lean = 0f, low = entry;
            string c = "chassis drive 0.5 1 " + F(seconds);
            Il2CppScheduleOne.Console.SubmitCommand(c);
            for (t = 0f; t < seconds && v != null; t += Time.deltaTime)
            {
                lean = Mathf.Max(lean, Vector3.Angle(v.transform.up, Vector3.up));
                low = Mathf.Min(low, v.Speed_Kmh);
                yield return null;
            }
            for (t = 0f; t < 2.5f && v != null; t += Time.deltaTime) { lean = Mathf.Max(lean, Vector3.Angle(v.transform.up, Vector3.up)); yield return null; }
            if (v == null) { Say("corner: the car is gone"); yield break; }
            Say("corner: entry " + F(entry) + " slowest " + F(low) + " lean " + F(lean) + " after " + F(Vector3.Angle(v.transform.up, Vector3.up)) + " y " + F(v.transform.position.y));
        }

        private static IEnumerator Roll(float speed)
        {
            var v = Nitro.Driven();
            if (v == null || v.Rb == null) { Say("roll: not driving"); yield break; }
            float t = 0f;
            for (; t < 4f && !Input.anyKey; t += Time.deltaTime) yield return null;
            bool key = t < 4f;
            v.Rb.velocity = v.transform.forward * (speed / 3.6f);
            Vector3 from = v.transform.position;
            for (t = 0f; t < 1.2f && v != null; t += Time.deltaTime) yield return null;
            if (v == null) { Say("roll: the car is gone"); yield break; }
            var d = v.transform.position - from;
            Say("roll: key " + key + " way " + F(new Vector2(d.x, d.z).magnitude));
        }

        private static LandVehicle Near()
        {
            var driven = Nitro.Driven();
            if (driven != null) return driven;
            if (Player.Local == null) return null;
            LandVehicle best = null;
            float d = 30f;
            foreach (var v in UnityEngine.Object.FindObjectsOfType<LandVehicle>())
            {
                float x = Vector3.Distance(v.transform.position, Player.Local.transform.position);
                if (x < d) { d = x; best = v; }
            }
            return best;
        }

        private static bool Ground(Vector3 at, LandVehicle v, out float y)
        {
            y = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && !h.collider.transform.IsChildOf(v.transform) && (Player.Local == null || !h.collider.transform.IsChildOf(Player.Local.transform))) y = Mathf.Max(y, h.point.y);
            return !float.IsNegativeInfinity(y);
        }

        private static string Stand(LandVehicle v)
        {
            if (v == null) return "no car near";
            string s = v.VehicleName + " tilt " + F(Vector3.Angle(v.transform.up, Vector3.up)) + " speed " + F(v.Rb != null ? v.Rb.velocity.magnitude : 0f) + " y " + F(v.transform.position.y);
            float worst = 0f, size = 0f;
            foreach (var w in v.AllWheels())
            {
                if (w == null || w.wheelModel == null) continue;
                // Radius from the mesh, not from the world box: a turned wheel's box is larger than the wheel.
                float radius = 0f;
                foreach (var r in w.wheelModel.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var mb = r.localBounds;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 e = Vector3.zero;
                        e[i] = mb.extents[i];
                        e = r.transform.TransformVector(e);
                        if (Mathf.Abs(Vector3.Dot(e.normalized, w.wheelModel.right)) > 0.5f) continue;
                        radius = Mathf.Max(radius, e.magnitude);
                    }
                }
                if (radius == 0f || !Ground(w.wheelModel.position, v, out float y)) continue;
                float gap = w.wheelModel.position.y - radius - y;
                if (Mathf.Abs(gap) > Mathf.Abs(worst)) worst = gap;
                size = Mathf.Max(size, radius * 2f);
            }
            float body = float.MaxValue;
            foreach (var c in v.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && c.TryCast<WheelCollider>() == null) body = Mathf.Min(body, c.bounds.min.y);
            return s + " wheelgap " + F(worst) + " wheel " + F(size) + " clearance " + (Ground(v.transform.position, v, out float g) ? F(body - g) : "?")
                + " fits " + MarcoGarage.Fits(v);
        }

        private static IEnumerator Exit()
        {
            var v = Nitro.Driven();
            if (v == null) { Say("exit: not driving"); yield break; }
            v.ExitVehicle();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null;
            if (v == null) { Say("exit: out, the car is gone"); yield break; }
            var at = Player.Local.transform.position;
            Say("exit: out " + (Player.Local.CurrentVehicle == null) + ", over ground " + (Ground(at, v, out float y) ? F(at.y - y) : "?") + ", from the car " + F(Vector3.Distance(at, v.transform.position)));
        }

        private static IEnumerator Watch(LandVehicle v, float seconds)
        {
            if (v == null) { Say("hydro watch: no car near"); yield break; }
            Vector3 from = v.transform.position;
            float low = 0f, high = 0f, pitch = 0f, roll = 0f, far = 0f, top = 0f;
            for (float t = 0f; t < seconds && v != null; t += Time.deltaTime)
            {
                var d = v.transform.position - from;
                low = Mathf.Min(low, d.y); high = Mathf.Max(high, d.y);
                far = Mathf.Max(far, new Vector2(d.x, d.z).magnitude);
                top = Mathf.Max(top, Mathf.Abs(v.Speed_Kmh));
                pitch = Mathf.Max(pitch, Mathf.Abs(Mathf.DeltaAngle(0f, v.transform.eulerAngles.x)));
                roll = Mathf.Max(roll, Mathf.Abs(Mathf.DeltaAngle(0f, v.transform.eulerAngles.z)));
                yield return null;
            }
            Say("hydro watch: up " + F(high) + " down " + F(low) + " pitch " + F(pitch) + " roll " + F(roll) + " moved " + F(far) + " top " + F(top) + "; " + Crowd.Describe());
        }
    }
}
#endif
