using System;
using System.Collections;
using System.Collections.Generic;
using Chassis.Api;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Builtin;
using MarcosBodyshop.Net;
using MarcosBodyshop.Shop;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// A bought part goes in while you watch: two to three seconds of paint wave, wrench and sparks, a car on the jack or
    /// the new part showing itself. The host has booked the purchase before it starts and nothing here changes the car,
    /// so it can stop at any moment. It runs on every machine near the car, from the host's <c>settle</c>.
    /// </summary>
    internal static class Install
    {
        private const float WatchDistance = 45f;

        private sealed class Job
        {
            internal LandVehicle V;
            internal int Id;
            internal string What;
            internal bool Mine;
            internal BodyMotion.Pose Pose;
            internal IEnumerator Steps;
            internal float Start;
            /// <summary>Ended before its time.</summary>
            internal bool Cut;
            /// <summary>Undone in reverse when the effect ends, whether it ran through or was cut.</summary>
            internal readonly List<Action> Undo = new List<Action>();
            /// <summary>Middle and half size of the car's body in its own space.</summary>
            internal Vector3 C, H;

            internal float T => Time.time - Start;
            internal Vector3 At(float x, float y, float z) => V.transform.TransformPoint(C + new Vector3(x * H.x, y * H.y, z * H.z));
            internal Vector3 Way(float x, float y, float z) => V.transform.TransformDirection(new Vector3(x, y, z));
        }

        private static readonly Dictionary<int, Job> _jobs = new Dictionary<int, Job>();
        private static readonly List<int> _ids = new List<int>();

        internal static bool Running(LandVehicle v) => v != null && _jobs.ContainsKey(ShopNet.IdOf(v));

        internal static string Describe()
        {
            if (_jobs.Count == 0) return "no install effect runs";
            var s = "";
            foreach (var j in _jobs.Values) s += (s.Length > 0 ? ", " : "") + "net " + j.Id + " " + j.What + " at " + j.T.ToString("F1") + " s";
            return "install effects: " + s;
        }

        /// <summary>Everyone: the host settled a purchase on this car.</summary>
        internal static void Begin(int vehicleId, string category, string entry, bool mine)
        {
            var v = ShopNet.VehicleById(vehicleId);
            if (v == null) { Core.Log.Warning("[Fx] " + category + "/" + entry + " went into net " + vehicleId + ", which is not here - no effect."); return; }
            Finish(v);
            var cam = Camera.main;
            if (!mine && (cam == null || (cam.transform.position - v.transform.position).sqrMagnitude > WatchDistance * WatchDistance))
            {
                Core.Log.Msg("[Fx] " + category + "/" + entry + " went into net " + vehicleId + " too far away to see.");
                Later.Frames(10, () => Paintwork.Note(v));
                return;
            }
            var box = Session.BodyBox(v);
            var j = new Job { V = v, Id = vehicleId, What = category + "/" + entry, Mine = mine, C = box.center, H = box.extents, Start = Time.time };
            j.Pose = BodyMotion.Hold(v);
            try { j.Steps = Choose(j, category ?? "", entry ?? ""); }
            catch (Exception e) { Core.Log.Error("[Fx] choosing the effect of " + j.What + " failed: " + e); }
            _jobs[vehicleId] = j;
            Core.Log.Msg("[Fx] install effect " + j.What + " on net " + vehicleId + (mine ? "." : " (watching)."));
            Step(j);
        }

        private static IEnumerator Choose(Job j, string category, string entry)
        {
            bool stock = entry == "stock" || entry.EndsWith("_stock", StringComparison.Ordinal);
            if (category.IndexOf("paint", StringComparison.OrdinalIgnoreCase) >= 0) return Spray(j);
            switch (category)
            {
                case "engine": case "turbo": case "transmission": return Engine(j, category, stock, Stage(entry));
                case "tyres": case "brakes": case "suspension": return Wheels(j, category, stock, "");
                case RideHeight.Slot: return Wheels(j, category, stock, entry);
                case Hydraulics.Slot: return stock ? Wheels(j, category, true, "") : Hop(j);
                case "horn": return Honk(j, entry);
                case "booster": return stock ? Bolt(j, true) : Nitro(j);
                case "trunk": return stock ? Bolt(j, true) : Load(j);
                case "steering": return Steer(j);
                case "weight": return stock ? Bolt(j, true) : Light(j);
                case "looks":
                    if (entry.StartsWith("xenon", StringComparison.Ordinal)) return Lamps(j, stock);
                    if (entry.StartsWith("neon", StringComparison.Ordinal)) return Neon(j, stock);
                    if (entry.StartsWith("tint", StringComparison.Ordinal)) return Sheen(j, new Color(0.55f, 0.65f, 0.8f));
                    if (entry.StartsWith("rims", StringComparison.Ordinal)) return Rims(j);
                    if (entry.StartsWith("smoke", StringComparison.Ordinal)) return Smoke(j);
                    break;
            }
            return Bolt(j, stock);
        }

        /// <summary>Per frame, before the game's cars and cameras are drawn.</summary>
        internal static void Tick()
        {
            if (_jobs.Count == 0) return;
            _ids.Clear();
            _ids.AddRange(_jobs.Keys);
            foreach (int id in _ids) if (_jobs.TryGetValue(id, out var j)) Step(j);
        }

        private static void Step(Job j)
        {
            bool more = false;
            try { more = j.V != null && j.Steps != null && j.Steps.MoveNext(); }
            catch (Exception e) { Core.Log.Error("[Fx] the effect of " + j.What + " broke off: " + e); }
            // Somebody got in and drives off: the car is needed.
            if (more && j.V.IsOccupied) { Core.Log.Msg("[Fx] somebody got into net " + j.Id + " - the effect ends."); more = false; }
            if (!more) End(j, "done");
        }

        /// <summary>Ends the car's effect now; the car shows its final state.</summary>
        internal static bool Finish(LandVehicle v)
        {
            if (v == null || !_jobs.TryGetValue(ShopNet.IdOf(v), out var j)) return false;
            End(j, "cut short");
            return true;
        }

        private static void End(Job j, string how)
        {
            _jobs.Remove(j.Id);
            j.Cut = how != "done";
            for (int i = j.Undo.Count - 1; i >= 0; i--)
            {
                try { j.Undo[i](); }
                catch (Exception e) { Core.Log.Error("[Fx] cleaning up after " + j.What + " failed: " + e); }
            }
            BodyMotion.Release(j.V);
            var v = j.V;
            if (v != null) Later.Frames(2, () => { if (v != null && !Running(v)) Paintwork.Note(v); });
            Core.Log.Msg("[Fx] install effect " + j.What + " " + how + " after " + j.T.ToString("F1") + " s.");
        }

        internal static void Reset()
        {
            foreach (var j in new List<Job>(_jobs.Values)) End(j, "ended with the world");
            BodyMotion.Clear();
            Paintwork.Forget();
        }

        // ---- building blocks --------------------------------------------------------------------------------------

        private static void Knock(Job j, float strength) { if (j.Mine) CameraFeel.Knock(strength); }

        /// <summary>A sound of this effect; it fades out when the effect is cut short.</summary>
        private static Voice Sound(Job j, string cue, Vector3 at, float volume = 1f, float pitch = 1f, float seconds = 0f, Func<Vector3> follow = null)
        {
            var voice = Cues.Play(cue, at, volume, pitch, seconds, follow);
            if (voice != null) j.Undo.Add(() => { if (j.Cut) Cues.Stop(voice); else if (float.IsPositiveInfinity(Longest(voice))) Cues.Stop(voice, 0.2f); });
            return voice;
        }

        private static float Longest(Voice voice)
        {
            float end = 0f;
            foreach (var p in voice.Parts) end = Mathf.Max(end, p.End);
            return end;
        }

        /// <summary>The engine revs for this effect; the caller drives it with <see cref="Cues.Rev(Voice[], float, float)"/>.</summary>
        private static Voice[] Revving(Job j, float top, int stage)
        {
            var voices = Cues.Rev(j.V, top, stage);
            j.Undo.Add(() => { foreach (var x in voices) Cues.Stop(x, 0.15f); });
            return voices;
        }

        /// <summary>The starter turns; the engine can rev <see cref="Cues.Catch"/> seconds later.</summary>
        private static void Starting(Job j)
        {
            var voice = Cues.Starter(j.V);
            if (voice == null) return;
            j.Undo.Add(() =>
            {
                if (!j.Cut) return;
                Cues.Stop(voice);
                Core.Log.Msg("[Fx] the starter goes quiet with the effect.");
            });
        }

        /// <summary>The number at the end of an entry's id, 0 without one.</summary>
        private static int Stage(string entry)
        {
            int n = entry.Length - 1;
            return n >= 0 && char.IsDigit(entry[n]) ? entry[n] - '0' : 0;
        }

        /// <summary>The side of the car the local camera looks at: -1 left, 1 right.</summary>
        private static float Seen(Job j)
        {
            var cam = Camera.main;
            return cam != null && j.V.transform.InverseTransformPoint(cam.transform.position).x > j.C.x ? 1f : -1f;
        }

        private static bool Once(ref bool done, bool when)
        {
            if (done || !when) return false;
            return done = true;
        }

        private static void Sparks(Job j, Vector3 at, Vector3 towards, float size = 1f) => Puffs.Play("WrenchSparks", at, towards, 1.6f, null, size);

        // ---- paint ------------------------------------------------------------------------------------------------

        private static IEnumerator Spray(Job j)
        {
            const float wave = 2.0f, flash = 0.55f;
            var v = j.V;
            var skin = Paintwork.Skin.On(v, true);
            j.Undo.Add(skin.Remove);
            float reach = j.H.z * v.transform.lossyScale.z + 0.45f;
            skin.Wave(v.transform.TransformPoint(j.C), v.transform.forward, reach + 0.4f);
            // The new paint arrives a few frames after the purchase, on the watchers' machines a little later.
            bool changed = false;
            for (float until = Time.time + 0.6f; Time.time < until && !(changed = skin.ReadNew()) && skin.HasOld;) yield return null;
            Color c = skin.Colour, mist = Color.Lerp(c, Color.white, 0.18f);
            if (!changed) Core.Log.Msg("[Fx] " + j.What + ": the body looks as before - spray and gloss without a wave.");

            float half = j.H.x * v.transform.lossyScale.x + 0.75f;
            var guns = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                guns[i] = Puffs.Play("SprayMist", j.At(0f, 0f, 1f), v.transform.right, 0f, mist);
                var g = guns[i];
                if (g != null) j.Undo.Add(() => Puffs.Stop(g, 1.6f));
            }
            float head = reach;
            var hiss = Sound(j, "spray", v.transform.TransformPoint(j.C), 1f, 1f, wave, () => v.transform.TransformPoint(j.C) + v.transform.forward * head);
            for (float t = 0f; t < wave; t += Time.deltaTime)
            {
                float k = t / wave, front = Mathf.Lerp(reach, -reach - 0.35f, k * k * (3f - 2f * k) * 0.35f + k * 0.65f);
                Vector3 mid = v.transform.TransformPoint(j.C);
                head = front;
                // The guns sweep up and down, and the hiss with them.
                if (hiss != null) hiss.Volume = 0.78f + 0.22f * Mathf.Abs(Mathf.Sin(t * 8.5f));
                skin.Wave(mid, v.transform.forward, changed ? front : reach * 9f);
                skin.Gloss(Color.Lerp(c, Color.white, 0.5f), changed ? 0.55f : 0f, 99f, 0f);
                for (int i = 0; i < 2; i++)
                {
                    if (guns[i] == null) continue;
                    float side = i == 0 ? -1f : 1f, high = Mathf.Sin(t * 8.5f + i * 1.3f);
                    // Ahead of the colour's edge by the way it covers while a puff opens, so the mist hides the edge.
                    float gun = front - 0.55f;
                    Vector3 at = mid + v.transform.forward * gun + v.transform.right * (side * half) + v.transform.up * (high * j.H.y * 0.75f + 0.1f);
                    guns[i].transform.SetPositionAndRotation(at, Quaternion.LookRotation(mid + v.transform.forward * gun - at));
                }
                j.Pose.Roll = Mathf.Sin(t * 8.5f) * 0.12f;
                yield return null;
            }
            j.Pose.Roll = 0f;
            Sound(j, "spray-end", v.transform.TransformPoint(j.C) - v.transform.forward * reach);
            foreach (var g in guns) if (g != null) foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop();
            skin.Wave(v.transform.TransformPoint(j.C), v.transform.forward, -99f);
            foreach (var x in Band(j, skin, Color.Lerp(c, Color.white, 0.35f), flash)) yield return x;
        }

        /// <summary>The bright band that runs over the whole car once.</summary>
        private static IEnumerable Band(Job j, Paintwork.Skin skin, Color tint, float seconds)
        {
            var v = j.V;
            float reach = j.H.z * v.transform.lossyScale.z + 1.1f;
            float at = reach;
            Sound(j, "gloss", v.transform.TransformPoint(j.C), 1f, 0.6f / seconds, 0f, () => v.transform.TransformPoint(j.C) + v.transform.forward * at);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                at = Mathf.Lerp(reach, -reach, k);
                skin.Wave(v.transform.TransformPoint(j.C), v.transform.forward, -99f);
                skin.Gloss(tint, 0f, Mathf.Lerp(reach, -reach, k), 1.25f, Mathf.Sin(k * Mathf.PI) * 0.10f);
                yield return null;
            }
            skin.Gloss(tint, 0f, 99f, 0f);
        }

        /// <summary>Window tint: a hiss and the light that runs over the car.</summary>
        private static IEnumerator Sheen(Job j, Color tint)
        {
            var skin = Paintwork.Skin.On(j.V, false);
            j.Undo.Add(skin.Remove);
            var g = Puffs.Play("SprayMist", j.At(Seen(j) * 1.35f, 0.75f, 0.35f), j.Way(-Seen(j), -0.15f, -0.25f), 0f, new Color(0.35f, 0.38f, 0.42f, 0.7f));
            if (g != null) j.Undo.Add(() => Puffs.Stop(g, 1.4f));
            Sound(j, "spray", j.At(0f, 0.5f, 0f), 0.6f, 1.3f, 1.2f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                if (g != null) g.transform.position = j.At(Seen(j) * 1.35f, 0.75f, Mathf.Lerp(0.55f, -0.6f, t / 1.2f));
                yield return null;
            }
            if (g != null) foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop();
            foreach (var x in Band(j, skin, tint, 0.6f)) yield return x;
        }

        // ---- under the bonnet -------------------------------------------------------------------------------------

        private static IEnumerator Engine(Job j, string category, bool stock, int stage)
        {
            float side = Seen(j);
            bool under = category == "transmission";
            Vector3 Spot(int i) => under ? j.At(side * 0.92f, -0.72f, 0.1f - i * 0.25f) : j.At((i - 1) * 0.35f, 0.12f, 0.92f);
            Vector3 way = under ? j.Way(side, 0.35f, 0.1f) : j.Way(side * 0.3f, 0.9f, 0.7f);
            var pitch = new Spring(210f, 11f);
            var roll = new Spring(170f, 9f);
            var up = new Spring(260f, 13f);
            Voice[] engine = null;
            float top = category == "turbo" ? 2.3f : 1.75f + 0.15f * stage;
            float[] pops = stage >= 3 ? new[] { 2.14f, 2.25f, 2.41f } : stage == 2 ? new[] { 2.16f, 2.32f } : new float[0];
            int popped = 0;
            float[] hits = stock ? new[] { 0.12f, 0.55f } : new[] { 0.12f, 0.50f, 0.88f };
            int next = 0;
            bool started = false, revved = false, puffed = false;
            // The starter turns right after the last blow of the wrench, and the engine revs once it has caught.
            bool starter = !stock && Cues.HasStarter(j.V);
            float turn = 0.95f, late = starter ? turn + Cues.Catch - 1.2f : 0f;
            float end = stock ? 1.3f : 2.75f + late;
            for (float t = 0f; t < end; t += Time.deltaTime)
            {
                if (next < hits.Length && t >= hits[next])
                {
                    Sparks(j, Spot(next), way, next == hits.Length - 1 ? 1.25f : 1f);
                    Sound(j, "hit", Spot(next), 0.9f, 0.94f + next * 0.05f);
                    pitch.Hit(next % 2 == 0 ? -16f : -11f);
                    roll.Hit(next % 2 == 0 ? 11f : -13f);
                    up.Hit(0.35f);
                    Knock(j, 0.35f + 0.1f * next);
                    next++;
                }
                float shake = 0f;
                if (starter && Once(ref started, t >= turn)) Starting(j);
                if (!stock && Once(ref revved, t >= 1.2f + late))
                {
                    engine = Revving(j, top, category == "engine" ? stage : 1);
                    if (category == "turbo") Sound(j, "spool", j.At(0f, 0f, 1f));
                }
                if (revved)
                {
                    float r = Cues.Revs((t - 1.2f - late) / 1.5f);
                    Cues.Rev(engine, r, top);
                    shake = r;
                    while (popped < pops.Length && t >= pops[popped] + late) { Sound(j, "pop", Flames.Exhausts(j.V)[0], 1f - popped * 0.2f); popped++; }
                    // An engine that revs twists the body against its mounts.
                    j.Pose.Roll = roll.Step(Time.deltaTime) + r * 1.1f + Mathf.Sin(t * 92f) * 0.22f * r;
                    if (j.Mine) CameraFeel.Tremble(r * 0.22f);
                    if (Once(ref puffed, t >= 2.12f + late))
                    {
                        foreach (var e in Flames.Exhausts(j.V)) Puffs.Play("AirHiss", e, -j.V.transform.forward, 1.5f, new Color(0.45f, 0.45f, 0.48f, 1.4f), 2.2f);
                        if (category == "turbo") Sound(j, "blowoff", j.At(0f, 0f, 1f));
                    }
                }
                else j.Pose.Roll = roll.Step(Time.deltaTime) + (started ? Mathf.Sin(t * 46f) * 0.12f : 0f);
                j.Pose.Pitch = pitch.Step(Time.deltaTime) + shake * 0.35f;
                j.Pose.Up = up.Step(Time.deltaTime);
                yield return null;
            }
        }

        // ---- on the jack ------------------------------------------------------------------------------------------

        private const float JackHeight = 0.42f;

        /// <summary>Up on the jack, the wheels turn, the wrench bites, and down it comes.</summary>
        private static IEnumerator Wheels(Job j, string category, bool stock, string height)
        {
            float side = Seen(j);
            var v = j.V;
            Sound(j, "jack-up", j.At(0f, -1f, 0f));
            var rolling = Sound(j, "tyre", j.At(side, -0.6f, 0.5f), 1f);
            if (rolling != null) rolling.Volume = 0f;
            bool giant = height.EndsWith("monster", StringComparison.Ordinal), big = giant || height.EndsWith("donk", StringComparison.Ordinal), slammed = height.EndsWith("slammed", StringComparison.Ordinal);
            bool stretched = false;
            float spin = 0f, speed = 0f, top = category == "brakes" ? 900f : 620f;
            bool a = false, b = false, brake = false;
            float hang = stock ? 1.0f : 1.55f;
            for (float t = 0f; t < hang; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / 0.42f);
                j.Pose.Up = JackHeight * (1f - Mathf.Pow(1f - k, 3f));
                j.Pose.Droop = 0.09f * Mathf.SmoothStep(0f, 1f, k);
                j.Pose.Roll = Mathf.Sin(t * 5f) * 0.35f * (1f - k * 0.5f);
                bool stop = category == "brakes" && t > 1.0f;
                speed = Mathf.MoveTowards(speed, t < 0.35f || stop || t > hang - 0.18f ? 0f : top, Time.deltaTime * (stop ? 6500f : 2600f));
                spin += speed * Time.deltaTime;
                j.Pose.Spin = spin;
                if (rolling != null) { float f = Mathf.Clamp01(speed / 620f); rolling.Volume = f * 0.9f; rolling.Pitch = 0.6f + 0.6f * f; }
                if (Once(ref a, t >= 0.45f)) Bite(j, side, true);
                if (big && Once(ref stretched, t >= 1.0f)) Sound(j, "stretch", j.At(0f, -0.5f, 0f), giant ? 1f : 0.7f, giant ? 0.75f : 1f);
                if (!stock && Once(ref b, t >= 0.88f)) Bite(j, side, false);
                if (stop && Once(ref brake, true)) { Sound(j, "brake", Hub(j, side, true)); Sparks(j, Hub(j, side, true), j.Way(side * 0.4f, -0.2f, 1f), 0.8f); j.Pose.Pitch = -0.4f; }
                yield return null;
            }
            Cues.Stop(rolling, 0.1f);
            foreach (var x in Drop(j, spin, 1f, giant ? 0.78f : big ? 0.88f : 1f, giant, slammed)) yield return x;
        }

        private static void Bite(Job j, float side, bool front)
        {
            Vector3 at = Hub(j, side, front);
            Sparks(j, at, j.Way(side, 0.25f, front ? 0.3f : -0.3f));
            Sound(j, "hit", at, 0.85f, front ? 1f : 1.07f);
            Knock(j, 0.3f);
        }

        /// <summary>The outer face of a wheel, as it is shown right now.</summary>
        private static Vector3 Hub(Job j, float side, bool front)
        {
            var v = j.V;
            Vector3 best = j.At(side, -0.5f, front ? 0.6f : -0.6f);
            float far = float.MinValue;
            if (v.AllWheels() != null)
                foreach (var w in v.AllWheels())
                {
                    if (w == null || w.wheelModel == null) continue;
                    var p = v.transform.InverseTransformPoint(w.wheelModel.position) - j.C;
                    if (p.x * side < 0f) continue;
                    float z = front ? p.z : -p.z;
                    if (z <= far) continue;
                    far = z;
                    best = w.wheelModel.position + v.transform.right * (side * 0.18f) + v.transform.up * j.Pose.Up;
                }
            return best;
        }

        /// <summary>Falls from where the pose holds it, lands on its springs and rocks to rest.</summary>
        private static IEnumerable Drop(Job j, float spin, float weight, float pitchOf = 1f, bool heavy = false, bool scrape = false)
        {
            if (j.Pose.Up > 0.12f) Sound(j, "jack-down", j.At(0f, -1f, 0f), 0.8f);
            float fall = 0f;
            while (j.Pose.Up > 0f)
            {
                fall += 11f * Time.deltaTime;
                j.Pose.Up = Mathf.Max(0f, j.Pose.Up - fall * Time.deltaTime);
                j.Pose.Spin = spin;
                yield return null;
            }
            j.Pose.Droop = 0f;
            Land(j, weight, pitchOf, heavy);
            if (scrape)
            {
                Vector3 under = j.At(Seen(j) * 0.8f, -0.95f, 0.7f);
                Sound(j, "scrape", under);
                Sparks(j, under, j.Way(0f, 0.3f, 1f), 1.1f);
            }
            var up = new Spring(150f, 9f);
            var pitch = new Spring(120f, 7f);
            up.Hit(-0.85f * weight);
            pitch.Hit(9f * weight);
            float rest = spin;
            for (float t = 0f; t < 0.75f; t += Time.deltaTime)
            {
                // The wheels stay on the floor while the body dips over them.
                float y = up.Step(Time.deltaTime);
                j.Pose.Up = y;
                j.Pose.Droop = y;
                j.Pose.Pitch = pitch.Step(Time.deltaTime);
                j.Pose.Roll = j.Pose.Pitch * 0.35f;
                j.Pose.Spin = rest;
                yield return null;
            }
        }

        private static void Land(Job j, float weight, float pitch, bool heavy)
        {
            Sound(j, "land", j.At(0f, -1f, 0f), Mathf.Clamp(weight, 0.4f, 1f), pitch + (1f - weight) * 0.2f);
            if (heavy) Sound(j, "land-heavy", j.At(0f, -1f, 0f));
            foreach (var w in Ground(j.V)) Puffs.Play("LandingDust", w, Vector3.forward, 2.6f, null, 0.7f + 0.3f * weight);
            Knock(j, 0.9f * weight);
        }

        /// <summary>Where the car's tyres touch the ground.</summary>
        internal static List<Vector3> Ground(LandVehicle v)
        {
            var list = new List<Vector3>();
            if (v.AllWheels() == null) return list;
            foreach (var w in v.AllWheels())
            {
                if (w == null || w.wheelModel == null) continue;
                float r = w.wheelCollider != null ? w.wheelCollider.radius * w.wheelCollider.transform.lossyScale.y : 0.35f;
                list.Add(w.wheelModel.position - v.transform.up * (r - 0.04f));
            }
            return list;
        }

        private static IEnumerator Rims(Job j)
        {
            float side = Seen(j), spin = 0f;
            Sound(j, "jack-up", j.At(0f, -1f, 0f), 0.7f, 1.1f);
            var rolling = Sound(j, "tyre", j.At(side, -0.6f, 0.5f));
            bool a = false, b = false;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                j.Pose.Up = JackHeight * 0.45f * (1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.35f), 3f));
                j.Pose.Droop = 0.05f * Mathf.Clamp01(t / 0.35f);
                float fast = Mathf.Sin(Mathf.Clamp01(t / 1.5f) * Mathf.PI);
                spin += 760f * fast * Time.deltaTime;
                if (rolling != null) { rolling.Volume = fast; rolling.Pitch = 0.6f + 0.7f * fast; }
                j.Pose.Spin = spin;
                if (Once(ref a, t >= 0.55f)) { Puffs.Play("Glint", Hub(j, side, true), Vector3.forward, 0.6f, Color.white, 0.8f); Sound(j, "gloss", j.At(side, 0f, 0f), 0.8f, 1.1f); }
                if (Once(ref b, t >= 0.85f)) Puffs.Play("Glint", Hub(j, side, false), Vector3.forward, 0.6f, Color.white, 0.8f);
                yield return null;
            }
            Cues.Stop(rolling, 0.1f);
            foreach (var x in Drop(j, spin, 0.55f)) yield return x;
        }

        /// <summary>A burnout on the spot in the new smoke.</summary>
        private static IEnumerator Smoke(Job j)
        {
            Color c = new Color(0.9f, 0.9f, 0.92f);
            string hex = ChassisApi.ShownTuning(j.V, "smoke");
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color own)) c = own;
            if (Cues.HasStarter(j.V))
            {
                Starting(j);
                for (float t = 0f; t < Cues.Catch; t += Time.deltaTime) { j.Pose.Roll = Mathf.Sin(t * 46f) * 0.12f; yield return null; }
            }
            var rear = Rear(j);
            var made = new List<GameObject>();
            foreach (var at in rear) { var g = Puffs.Play("SprayMist", at, j.Way(0f, 0.45f, -1f), 0f, c, 1.7f); if (g != null) { made.Add(g); j.Undo.Add(() => Puffs.Stop(g, 2.2f)); } }
            var engine = Revving(j, 1.8f, 1);
            var skid = Sound(j, "burnout", rear[0]);
            j.Pose.SpinOnly = i => j.V.transform.InverseTransformPoint(j.V.AllWheels()[i].transform.position).z < j.C.z;
            j.Undo.Add(() => j.Pose.SpinOnly = null);
            float spin = 0f;
            for (float t = 0f; t < 1.9f; t += Time.deltaTime)
            {
                float r = Cues.Revs(t / 1.7f);
                Cues.Rev(engine, r, 1.8f);
                if (skid != null) { skid.Volume = r; skid.Pitch = 0.85f + 0.2f * r; }
                spin += 2400f * r * Time.deltaTime;
                j.Pose.Spin = spin;
                j.Pose.Pitch = 0.9f * r;
                j.Pose.Roll = Mathf.Sin(t * 70f) * 0.18f * r;
                if (j.Mine) CameraFeel.Tremble(0.2f * r);
                yield return null;
            }
        }

        private static List<Vector3> Rear(Job j)
        {
            var all = Ground(j.V);
            all.RemoveAll(p => j.V.transform.InverseTransformPoint(p).z > j.C.z);
            if (all.Count == 0) all.Add(j.At(0f, -1f, -0.8f));
            return all;
        }

        // ---- lights -----------------------------------------------------------------------------------------------

        // On and off of a tube that catches: pairs of seconds.
        private static readonly float[] Flicker = { 0.00f, 0.05f, 0.14f, 0.18f, 0.30f, 0.34f, 0.40f, 0.52f, 0.58f, 99f };

        private static bool Lit(float t)
        {
            for (int i = 0; i < Flicker.Length; i += 2) if (t >= Flicker[i] && t < Flicker[i + 1]) return true;
            return false;
        }

        private static IEnumerator Lamps(Job j, bool stock)
        {
            var l = j.V.lights;
            if (l == null || l.headLightSources == null || l.headLightMeshes == null) { var other = Bolt(j, stock); while (other.MoveNext()) yield return null; yield break; }
            Color c = Color.white;
            string hex = ChassisApi.ShownTuning(j.V, "xenon");
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color own)) c = own;
            j.Undo.Add(() => { if (l != null) l.headLightsApplied = !l.HeadlightsOn; });
            Sound(j, "wrench", j.At(0f, 0f, 1f), 0.8f);
            var hum = Sound(j, "ballast", j.At(0f, 0f, 1f), 1f, 1f, 1.95f);
            bool was = false, first = true;
            for (float t = -0.35f; t < 1.5f; t += Time.deltaTime)
            {
                bool on = t >= 0f && Lit(t);
                if (on != was || first)
                {
                    first = false;
                    was = on;
                    if (hum != null) hum.Volume = on ? 1f : 0f;
                    foreach (var s in l.headLightSources) if (s != null) s.Enabled = on;
                    foreach (var m in l.headLightMeshes) if (m != null) m.sharedMaterial = on ? l.headlightMat_On : l.headLightMat_Off;
                    if (on)
                    {
                        Sound(j, "relay", j.At(0f, 0f, 1f), t > 0.5f ? 1f : 0.7f);
                        if (t > 0.5f) Sound(j, "strike", j.At(0f, 0f, 1f));
                        foreach (var m in l.headLightMeshes) if (m != null) Puffs.Play("Glint", m.bounds.center + j.V.transform.forward * 0.12f, Vector3.forward, 0.6f, c, t > 0.5f ? 1.5f : 0.8f);
                    }
                }
                yield return null;
            }
        }

        private static IEnumerator Neon(Job j, bool stock)
        {
            if (stock) { var off = Bolt(j, true); while (off.MoveNext()) yield return null; yield break; }
            GameObject Tubes()
            {
                for (int i = 0; i < j.V.transform.childCount; i++) { var c = j.V.transform.GetChild(i); if (c.name.EndsWith("_neon", StringComparison.Ordinal)) return c.gameObject; }
                return null;
            }
            j.Undo.Add(() => { var n = Tubes(); if (n != null) n.SetActive(true); });
            Sound(j, "wrench", j.At(Seen(j), -1f, 0f), 0.8f);
            var hum = Sound(j, "ballast", j.At(0f, -1f, 0f), 1f, 0.8f, 1.85f);
            if (hum != null) hum.Volume = 0f;
            bool was = true;
            for (float t = -0.45f; t < 1.4f; t += Time.deltaTime)
            {
                bool on = t >= 0f && Lit(t);
                if (on != was)
                {
                    was = on;
                    if (hum != null) hum.Volume = on ? 1f : 0f;
                    var n = Tubes();
                    if (n != null) n.SetActive(on);
                    if (on) Sound(j, "relay", j.At(0f, -1f, 0f), t > 0.5f ? 1f : 0.7f, 1.12f);
                    if (on && t > 0.5f) Sound(j, "strike", j.At(0f, -1f, 0f), 0.8f, 0.8f);
                }
                yield return null;
            }
        }

        // ---- the part shows itself --------------------------------------------------------------------------------

        private static IEnumerator Honk(Job j, string entry)
        {
            Sound(j, "hit", j.At(0f, 0f, 1f), 0.9f);
            Sparks(j, j.At(Seen(j) * 0.3f, -0.1f, 1f), j.Way(0f, 0.5f, 1f), 0.8f);
            var up = new Spring(240f, 10f);
            var pitch = new Spring(180f, 8f);
            pitch.Hit(-10f);
            bool honked = false;
            for (float t = 0f; t < 1.7f; t += Time.deltaTime)
            {
                if (Once(ref honked, t >= 0.7f))
                {
                    HornShop.Honk(j.V, entry);
                    up.Hit(0.9f);
                    pitch.Hit(14f);
                    Knock(j, 0.3f);
                }
                if (honked && t < 1.2f) up.Hit(Mathf.Sin(t * 60f) * 0.12f);
                j.Pose.Up = Mathf.Max(0f, up.Step(Time.deltaTime));
                j.Pose.Pitch = pitch.Step(Time.deltaTime);
                yield return null;
            }
        }

        private static IEnumerator Nitro(Job j)
        {
            float side = Seen(j);
            Sound(j, "hit", j.At(side, -0.3f, -1f), 0.9f);
            Sparks(j, j.At(side * 0.5f, -0.55f, -0.98f), j.Way(side * 0.4f, 0.4f, -1f));
            Knock(j, 0.35f);
            var pitch = new Spring(150f, 9f);
            pitch.Hit(-12f);
            float[] spits = { 0.85f, 1.10f, 1.32f, 1.48f, 1.60f, 1.70f, 1.80f };
            int next = 0;
            bool burst = false, over = false;
            Voice roar = null;
            var ends = Flames.Exhausts(j.V);
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                if (Once(ref burst, t >= 0.8f)) { Sound(j, "nitro-on", ends[0]); roar = Sound(j, "nitro-roar", ends[0]); }
                if (Once(ref over, t >= 1.88f)) { Cues.Stop(roar, 0.2f); Sound(j, "nitro-off", ends[0]); }
                if (next < spits.Length && t >= spits[next])
                {
                    foreach (var e in ends) Puffs.Play("FlameSpit", e, -j.V.transform.forward, 1.6f, null, next < 2 ? 0.8f : 1.25f);
                    Sound(j, "spit", ends[0], next < 2 ? 0.55f : 0.75f, 0.95f + next * 0.03f);
                    pitch.Hit(next < 2 ? 9f : 6f);
                    Knock(j, next < 2 ? 0.3f : 0.2f);
                    next++;
                }
                j.Pose.Pitch = pitch.Step(Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>The load falls onto the roof and the car goes down on its springs.</summary>
        private static IEnumerator Load(Job j)
        {
            Transform load = null;
            for (int i = 0; i < j.V.transform.childCount; i++) { var c = j.V.transform.GetChild(i); if (c.name.EndsWith("_" + Trunk.Slot, StringComparison.Ordinal)) load = c; }
            if (load == null)
            {
                Core.Log.Msg("[Fx] " + j.What + ": no roof load on the car - the wrench does it.");
                var other = Bolt(j, false);
                while (other.MoveNext()) yield return null;
                yield break;
            }
            Vector3 rest = load.localPosition;
            j.Undo.Add(() => { if (load != null) load.localPosition = rest; });
            float unit = Mathf.Max(0.01f, j.V.transform.lossyScale.y);
            float high = 1.5f, fall = 0f;
            bool shown = false, let = false;
            for (float t = 0f; high > 0f && load != null; t += Time.deltaTime)
            {
                // It hangs for a moment, sways, and lets go.
                if (t > 0.45f) { fall += 11f * Time.deltaTime; high = Mathf.Max(0f, high - fall * Time.deltaTime); }
                load.localPosition = rest + Vector3.up * (high / unit) + Vector3.right * (Mathf.Sin(t * 5f) * 0.05f * Mathf.Clamp01(high));
                if (Once(ref shown, true)) Sound(j, "strap", load.position, 0.7f, 0.9f);
                if (Once(ref let, t >= 0.43f)) Sound(j, "strap", load.position, 1f, 1.1f);
                yield return null;
            }
            if (load != null) load.localPosition = rest;
            Vector3 roof = j.At(0f, 0.9f, 0f);
            Puffs.Play("LoadPuff", roof, Vector3.forward, 1.6f);
            Sound(j, "load", roof);
            Knock(j, 0.7f);
            var up = new Spring(120f, 7f);
            var roll = new Spring(100f, 6f);
            up.Hit(-0.95f);
            roll.Hit(12f);
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                float y = up.Step(Time.deltaTime);
                j.Pose.Up = y;
                j.Pose.Droop = y;
                j.Pose.Roll = roll.Step(Time.deltaTime);
                yield return null;
            }
        }

        private static IEnumerator Steer(Job j)
        {
            float side = Seen(j);
            bool a = false;
            float[] turns = { 0.62f, 0.94f, 1.28f, 1.62f };
            int turn = 0;
            for (float t = 0f; t < 2.1f; t += Time.deltaTime)
            {
                if (Once(ref a, t >= 0.15f)) Bite(j, side, true);
                if (turn < turns.Length && t >= turns[turn]) { Sound(j, "lock", Hub(j, side, true), turn == 1 || turn == 2 ? 1f : 0.6f, 0.95f + 0.05f * turn); turn++; }
                // Lock to lock, quick as the new rack.
                float k = Mathf.Clamp01((t - 0.6f) / 1.35f);
                j.Pose.Steer = Mathf.Sin(k * Mathf.PI * 4f) * 30f * Mathf.Sin(k * Mathf.PI);
                j.Pose.Roll = j.Pose.Steer * -0.03f;
                yield return null;
            }
        }

        /// <summary>Panels come off with a hiss, and the lighter car springs up.</summary>
        private static IEnumerator Light(Job j)
        {
            float side = Seen(j);
            int next = 0;
            var up = new Spring(130f, 7f);
            var roll = new Spring(150f, 9f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                if (next < 3 && t >= 0.12f + next * 0.3f)
                {
                    Vector3 at = j.At(side, -0.1f, 0.55f - next * 0.55f);
                    Sparks(j, at, j.Way(side, 0.4f, 0f), 0.85f);
                    Sound(j, "hit", at, 0.6f, 1.05f + next * 0.05f);
                    Sound(j, "panel", at, 1f, 1f + next * 0.06f);
                    roll.Hit(-9f * side);
                    Knock(j, 0.25f);
                    next++;
                    if (next == 3) { up.Hit(1.35f); Sound(j, "jack-down", at, 0.8f, 0.95f); }
                }
                float y = up.Step(Time.deltaTime);
                j.Pose.Up = y;
                j.Pose.Droop = y;
                j.Pose.Roll = roll.Step(Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>The hydraulics try themselves out: front, rear, and a hop.</summary>
        private static IEnumerator Hop(Job j)
        {
            Bite(j, Seen(j), true);
            for (float t = 0f; t < 0.55f; t += Time.deltaTime) yield return null;
            for (int i = 0; i < 2; i++)
            {
                Sound(j, "pump", j.At(0f, -1f, i == 0 ? 0.6f : -0.6f), 1f, 1f + i * 0.05f);
                bool sank = false;
                for (float t = 0f; t < 0.42f; t += Time.deltaTime)
                {
                    float k = Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI);
                    j.Pose.Pitch = (i == 0 ? 4.2f : -3.4f) * k;
                    if (Once(ref sank, t >= 0.22f)) Sound(j, "valve", j.At(0f, -1f, i == 0 ? 0.6f : -0.6f), 0.7f, 1f + i * 0.06f);
                    j.Pose.Up = 0.10f * k;
                    j.Pose.Droop = 0.10f * k;
                    yield return null;
                }
            }
            j.Pose.Pitch = 0f;
            Sound(j, "hop", j.At(0f, -1f, 0f));
            float speed = 2.7f;
            do
            {
                speed -= 11f * Time.deltaTime;
                j.Pose.Up = Mathf.Max(0f, j.Pose.Up + speed * Time.deltaTime);
                j.Pose.Droop = Mathf.Min(0.08f, j.Pose.Up);
                yield return null;
            }
            while (j.Pose.Up > 0f);
            foreach (var x in Drop(j, 0f, 0.8f)) yield return x;
        }

        /// <summary>Whatever else goes in, parts of other mods included: wrench, sparks, a knock, and the light runs over it.</summary>
        private static IEnumerator Bolt(Job j, bool quick)
        {
            float side = Seen(j);
            var roll = new Spring(170f, 10f);
            float[] hits = quick ? new[] { 0.1f } : new[] { 0.1f, 0.48f };
            int next = 0;
            float end = quick ? 0.9f : 1.15f;
            for (float t = 0f; t < end; t += Time.deltaTime)
            {
                if (next < hits.Length && t >= hits[next])
                {
                    Vector3 at = j.At(side * 0.98f, -0.25f, next == 0 ? 0.25f : -0.3f);
                    Sparks(j, at, j.Way(side, 0.4f, 0.1f));
                    Sound(j, "hit", at, 0.9f, 1f + next * 0.05f);
                    roll.Hit(-11f * side);
                    Knock(j, 0.35f);
                    next++;
                }
                j.Pose.Roll = roll.Step(Time.deltaTime);
                yield return null;
            }
            if (quick) yield break;
            var skin = Paintwork.Skin.On(j.V, false);
            j.Undo.Add(skin.Remove);
            foreach (var x in Band(j, skin, Color.white, 0.6f)) yield return x;
        }
    }
}
