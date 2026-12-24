using System;
using System.Collections.Generic;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Builtin;
using MarcosBodyshop.Shop;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// The way out after a purchase: the hall goes dark, a spot comes on over the car, headlights and engine wake up and
    /// the camera goes round it once, low. Only for the buyer, over in seven seconds or at the next key. In the yard the
    /// same ride goes round the car without touching the light of the day.
    /// </summary>
    internal static class ShowRide
    {
        private const float Length = 7.2f, Out = 0.55f;
        private const int Samples = 48;
        private const float SwellTo = 0.8f, RevTop = 1.9f;

        private static LandVehicle _v;
        private static bool _on, _dark, _marco;
        private static float _start, _end;
        private static bool _spotOn, _lampsOn, _started, _revved;
        private static int _stage;
        private static bool? _lampsWere;
        private static float _reflections;
        private static bool _reflectionsHeld;
        private static readonly List<(Light l, float intensity)> _lamps = new List<(Light, float)>();
        private static readonly List<(Light l, float intensity)> _suns = new List<(Light, float)>();
        private static GameObject _rig;
        private static Light _spot, _fill;
        private const string NoPrompts = "MarcosBodyshop show ride";
        private static Material _beam;
        private static Mesh _cone;
        private static Voice[] _engine;
        private static Voice _hum, _starter;
        private static bool _backOn;
        private static readonly float[] _radius = new float[Samples];
        private static float _from, _to, _height;

        internal static bool On => _on;

        internal static void Begin(LandVehicle v, bool indoors, bool marco)
        {
            End();
            _on = true;
            _v = v;
            _marco = marco;
            _dark = indoors;
            _start = Time.unscaledTime;
            _end = _start + Length;
            _spotOn = _lampsOn = _started = _revved = _backOn = false;
            _stage = Builtin.PerformanceShop.EngineStage(v);
            Plan(v);
            if (_dark) Darken(v);
            // Counts as an open window: the game offers no trunk or door to use meanwhile.
            PlayerSingleton<PlayerCamera>.Instance.AddActiveUIElement(NoPrompts);
            // The radio goes down with the light and comes up with the spot.
            Sounds.Swell(0.08f);
            if (_dark) Cues.Play("lights-out", v.transform.position + Vector3.up * 2.5f);
            if (marco) MarcoLines.Say(_dark ? "show" : "show-yard", 3.4f);
            Core.Log.Msg("[Show] " + v.VehicleName + ", " + (_dark ? "hall dark" : "yard, no darkening") + ", from " + _from.ToString("F0") + " to " + _to.ToString("F0") + " deg, " + Mathf.Min(_radius).ToString("F1") + " to " + Mathf.Max(_radius).ToString("F1") + " m away, " + _lamps.Count + " lamp(s) dimmed.");
        }

        private static void Quiet(float fade)
        {
            if (_engine != null) foreach (var x in _engine) Cues.Stop(x, fade);
            _engine = null;
        }

        /// <summary>The next key ends it.</summary>
        internal static void Skip()
        {
            if (_v == null) return;
            _end = Mathf.Min(_end, Time.unscaledTime + Out);
        }

        /// <summary>True while the ride goes on.</summary>
        internal static bool Tick()
        {
            if (_v == null) return false;
            float t = Time.unscaledTime - _start;
            if (Time.unscaledTime >= _end) return false;
            try
            {
                if (!_spotOn && t >= 0.75f)
                {
                    _spotOn = true;
                    Sounds.Swell(SwellTo);
                    if (_dark) Cues.Play("spot", _v.transform.position + Vector3.up * 2.5f);
                }
                if (!_lampsOn && t >= 1.35f)
                {
                    _lampsOn = true;
                    var l = _v.lights;
                    if (l != null && !l.HeadlightsOn) { _lampsWere = false; l.HeadlightsOn = true; }
                    Vector3 nose = _v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.6f));
                    Cues.Play("relay", nose);
                    _hum = Cues.Play("ballast", nose, 0.7f, 1f, 0.6f);
                }
                if (!_started && t >= 1.9f - Cues.Catch) { _started = true; _starter = Cues.Starter(_v); }
                if (!_revved && t >= 1.9f) { _revved = true; _engine = Cues.Rev(_v, RevTop, Mathf.Max(1, _stage)); }
                var pose = BodyMotion.Hold(_v);
                float r = _revved ? Cues.Revs((t - 1.9f) / 2.4f) : 0f;
                if (_engine != null) Cues.Rev(_engine, r, RevTop);
                if (_engine != null && t > 4.4f) Quiet(0.5f);
                if (_dark && !_backOn && _end - Time.unscaledTime <= Out * 0.75f) { _backOn = true; Cues.Play("lights-on", _v.transform.position + Vector3.up * 2.5f); }
                pose.Roll = r * 1.0f + Mathf.Sin(t * 88f) * 0.18f * r;
                pose.Pitch = r * 0.3f;
            }
            catch (Exception e) { Core.Log.Error("[Show] the ride broke off: " + e); return false; }
            return true;
        }

        /// <summary>After the game wrote this frame's light and camera.</summary>
        internal static void LateTick()
        {
            if (_v == null) return;
            float t = Time.unscaledTime - _start, left = _end - Time.unscaledTime;
            Fly(Mathf.Clamp01(t / Length));
            if (!_dark) return;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.55f, left / Out));
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(0.020f, 0.022f, 0.030f), w);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(0.016f, 0.017f, 0.022f), w);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, new Color(0.010f, 0.010f, 0.012f), w);
            RenderSettings.reflectionIntensity = _reflections * Mathf.Lerp(1f, 0.16f, w);
            Shader.SetGlobalColor("_FogColor", Color.Lerp(Shader.GetGlobalColor("_FogColor"), new Color(0.012f, 0.013f, 0.018f), w));
            foreach (var x in _lamps) if (x.l != null) x.l.intensity = x.intensity * (1f - w);
            foreach (var x in _suns) if (x.l != null) x.l.intensity = Mathf.Min(x.l.intensity, x.intensity) * (1f - 0.97f * w);
            float spot = _spotOn ? Mathf.Clamp01((t - 0.75f) * 9f) * w : 0f;
            if (_spot != null) _spot.intensity = 13f * spot;
            if (_beam != null) _beam.SetFloat("_Strength", 0.16f * spot);
            if (_fill == null) return;
            // A soft light over the camera's shoulder, so the side the player sees is not a silhouette.
            var eye = PlayerSingleton<PlayerCamera>.Instance.transform;
            _fill.transform.SetPositionAndRotation(eye.position + eye.right * 1.1f + Vector3.up * 0.9f, eye.rotation * Quaternion.Euler(9f, -9f, 0f));
            _fill.intensity = 2.6f * spot;
        }

        // ---- the light --------------------------------------------------------------------------------------------

        private static void Darken(LandVehicle v)
        {
            _reflections = RenderSettings.reflectionIntensity;
            _reflectionsHeld = true;
            Vector3 at = v.transform.position;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
            {
                if (l == null || !l.enabled || l.transform.IsChildOf(v.transform)) continue;
                if (l.type == LightType.Directional) _suns.Add((l, l.intensity));
                else if ((l.transform.position - at).sqrMagnitude < 18f * 18f) _lamps.Add((l, l.intensity));
            }

            var body = Session.BodyBox(v);
            var b = new Bounds(v.transform.TransformPoint(body.center), Vector3.Scale(body.size, v.transform.lossyScale));
            float roof = 6f;
            if (Physics.Raycast(b.center + Vector3.up * (b.extents.y + 0.1f), Vector3.up, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore)) roof = hit.distance + b.extents.y - 0.15f;
            Vector3 lamp = b.center + Vector3.up * Mathf.Max(b.extents.y + 0.8f, Mathf.Min(roof, 4.5f));
            _rig = new GameObject("bodyshop_show_light");
            _rig.transform.position = lamp;
            _rig.transform.rotation = Quaternion.LookRotation(Vector3.down, v.transform.forward);
            _spot = _rig.AddComponent<Light>();
            _spot.type = LightType.Spot;
            _spot.color = new Color(1f, 0.93f, 0.82f);
            _spot.range = 12f;
            _spot.spotAngle = 118f;
            _spot.innerSpotAngle = 62f;
            _spot.shadows = LightShadows.Soft;
            _spot.intensity = 0f;
            var fill = new GameObject("fill");
            fill.transform.SetParent(_rig.transform, false);
            _fill = fill.AddComponent<Light>();
            _fill.type = LightType.Spot;
            _fill.color = new Color(0.74f, 0.84f, 1f);
            _fill.range = 9f;
            _fill.spotAngle = 95f;
            _fill.innerSpotAngle = 30f;
            _fill.shadows = LightShadows.None;
            _fill.intensity = 0f;
            _beam = FxBundle.Material("Bodyshop/Beam");
            if (_beam == null) return;
            _beam.SetFloat("_Strength", 0f);
            var cone = new GameObject("beam");
            cone.transform.SetParent(_rig.transform, false);
            float high = lamp.y - b.min.y;
            cone.transform.localScale = new Vector3(high * 0.95f, high * 0.95f, high);
            cone.AddComponent<MeshFilter>().sharedMesh = Cone();
            var r = cone.AddComponent<MeshRenderer>();
            r.sharedMaterial = _beam;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>An open cone along +Z, radius 0.06 at the lamp and 1 at the far end, uv.y from 0 to 1.</summary>
        private static Mesh Cone()
        {
            if (_cone != null) return _cone;
            const int n = 40;
            var v = new Vector3[(n + 1) * 2];
            var nn = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            var tris = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v[i * 2] = d * 0.06f; v[i * 2 + 1] = d + Vector3.forward;
                nn[i * 2] = nn[i * 2 + 1] = d;
                uv[i * 2] = new Vector2((float)i / n, 0f); uv[i * 2 + 1] = new Vector2((float)i / n, 1f);
                if (i == n) break;
                int k = i * 2;
                tris[i * 6] = k; tris[i * 6 + 1] = k + 1; tris[i * 6 + 2] = k + 3;
                tris[i * 6 + 3] = k; tris[i * 6 + 4] = k + 3; tris[i * 6 + 5] = k + 2;
            }
            _cone = new Mesh { name = "bodyshop_beam" };
            _cone.vertices = v;
            _cone.normals = nn;
            _cone.uv = uv;
            _cone.triangles = tris;
            _cone.RecalculateBounds();
            _cone.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return _cone;
        }

        // ---- the way round ----------------------------------------------------------------------------------------

        /// <summary>
        /// Looks in every direction for how far the camera can stand from the car, and picks the longest stretch where it
        /// has room; angle 0 is straight ahead of the car, 90 its right side.
        /// </summary>
        private static void Plan(LandVehicle v)
        {
            var box = Session.BodyBox(v);
            Vector3 ext = Vector3.Scale(box.extents, v.transform.lossyScale);
            _height = -ext.y * 0.35f;
            var free = new float[Samples];
            Vector3 mid = v.transform.TransformPoint(box.center);
            for (int i = 0; i < Samples; i++)
            {
                Vector3 d = Way(v, i * 360f / Samples);
                float reach = Want(ext, i * 360f / Samples) + 0.35f;
                free[i] = reach;
                foreach (var hit in Physics.SphereCastAll(mid + Vector3.up * (_height + 0.15f), 0.22f, d, reach, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(v.transform)) continue;
                    if (Player.Local != null && hit.collider.transform.IsChildOf(Player.Local.transform)) continue;
                    if (hit.distance <= 0f) continue;
                    free[i] = Mathf.Min(free[i], hit.distance);
                }
                free[i] -= 0.3f;
            }
            // The whole car in the picture where there is room for a good way round, otherwise as much of it as the walls allow.
            var ok = new bool[Samples];
            int best = 0, at = Samples - 6;
            float share = 1f;
            foreach (float s in Shares)
            {
                share = s;
                best = 0;
                for (int i = 0; i < Samples; i++) ok[i] = free[i] >= Need(ext, i * 360f / Samples, share);
                for (int i = 0; i < Samples; i++)
                {
                    int n = 0;
                    while (n < Samples && ok[(i + n) % Samples]) n++;
                    if (n > best) { best = n; at = i; }
                }
                if ((best - 1) * 360f / Samples >= GoodArc) break;
            }
            for (int i = 0; i < Samples; i++) _radius[i] = Mathf.Max(Need(ext, i * 360f / Samples, share), Mathf.Min(Want(ext, i * 360f / Samples), free[i]));
            Smooth();
            for (int i = 0; i < Samples; i++) if (ok[i]) _radius[i] = Mathf.Clamp(_radius[i], Need(ext, i * 360f / Samples, share), free[i]);
            float step = 360f / Samples;
            if (best < 5)
            {
                Core.Log.Msg("[Show] hardly any room round the car - the camera stays at its front.");
                _from = -28f; _to = 28f;
                return;
            }
            float arc = Mathf.Min((best - 1) * step, 215f);
            float first = at * step;
            // Where there is more room than the ride needs, it runs past the nose of the car.
            if ((best - 1) * step > arc)
            {
                float lead = Mathf.Repeat(-60f - first, 360f);
                if (lead + arc <= (best - 1) * step) first += lead;
            }
            _from = first;
            _to = first + arc;
            // It ends at the front of the car rather than behind it.
            if (Mathf.Cos(_from * Mathf.Deg2Rad) > Mathf.Cos(_to * Mathf.Deg2Rad)) (_from, _to) = (_to, _from);
        }

        /// <summary>How much of the car's outline has to fit into the picture, tried in this order.</summary>
        private static readonly float[] Shares = { 1f, 0.75f, 0f };
        private const float GoodArc = 130f;
        /// <summary>Field of view of the ride, up and down.</summary>
        internal const float Fov = 62f;

        /// <summary>The nearest the camera may stand in a direction: clear of the body, and far enough for a share of the outline.</summary>
        private static float Need(Vector3 ext, float angle, float share)
        {
            float clear = Edge(ext, angle) + 0.95f;
            if (share <= 0f) return clear;
            float s = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad)), c = Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));
            float up = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), wide = up * Screen.width / Mathf.Max(1, Screen.height);
            // Seen from there: the outline's half width, and how far its near side stands out towards the camera.
            float half = c * ext.x + s * ext.z, near = Edge(ext, angle);
            // The camera sits below the middle, so more of the height is above it.
            return Mathf.Max(clear, near + share * Mathf.Max(half * 1.05f / wide, ext.y * 1.25f / up));
        }

        /// <summary>Where the camera likes to stand with nothing in the way.</summary>
        private static float Want(Vector3 ext, float angle) => Mathf.Max(Mathf.Max(ext.x, ext.z) + 2.3f, Need(ext, angle, 1f) + 0.3f);

        private static float Edge(Vector3 ext, float angle)
        {
            float s = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad)), c = Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));
            return Mathf.Min(s > 0.001f ? ext.x / s : 99f, c > 0.001f ? ext.z / c : 99f);
        }

        private static void Smooth()
        {
            var next = new float[Samples];
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < Samples; i++) next[i] = (_radius[(i + Samples - 1) % Samples] + _radius[i] * 2f + _radius[(i + 1) % Samples]) * 0.25f;
                Array.Copy(next, _radius, Samples);
            }
        }

        private static Vector3 Way(LandVehicle v, float angle)
        {
            Vector3 f = v.transform.forward;
            f.y = 0f;
            return Quaternion.AngleAxis(angle, Vector3.up) * f.normalized;
        }

        private static void Fly(float k)
        {
            var pc = PlayerSingleton<PlayerCamera>.Instance;
            if (pc == null) return;
            float e = Mathf.Lerp(k, k * k * (3f - 2f * k), 0.6f), angle = Mathf.Lerp(_from, _to, e);
            float at = Mathf.Repeat(angle, 360f) / 360f * Samples;
            int i = (int)at % Samples;
            float radius = Mathf.Lerp(_radius[i], _radius[(i + 1) % Samples], at - (int)at);
            var b = Session.BodyBox(_v);
            Vector3 mid = _v.transform.TransformPoint(b.center);
            Vector3 eye = mid + Way(_v, angle) * radius + Vector3.up * (_height + Mathf.Sin(k * Mathf.PI) * 0.25f);
            pc.transform.position = eye;
            pc.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * (_height * 0.35f) - eye);
        }

        internal static void End()
        {
            if (!On) return;
            var v = _v;
            _v = null;
            _on = false;
            if (v != null)
            {
                BodyMotion.Release(v);
                if (_lampsWere == false && v.lights != null)
                {
                    try { v.lights.HeadlightsOn = false; }
                    catch (Exception e) { Core.Log.Warning("[Show] switching the headlights back off failed: " + e.Message); }
                }
            }
            _lampsWere = null;
            Quiet(0.15f);
            Cues.Stop(_hum);
            Cues.Stop(_starter);
            _starter = null;
            _hum = null;
            foreach (var x in _lamps) if (x.l != null) x.l.intensity = x.intensity;
            foreach (var x in _suns) if (x.l != null) x.l.intensity = x.intensity;
            _lamps.Clear();
            _suns.Clear();
            if (_reflectionsHeld) RenderSettings.reflectionIntensity = _reflections;
            _reflectionsHeld = false;
            if (_rig != null) UnityEngine.Object.Destroy(_rig);
            if (_beam != null) UnityEngine.Object.Destroy(_beam);
            _rig = null;
            _spot = _fill = null;
            _beam = null;
            var pc = PlayerSingleton<PlayerCamera>.InstanceExists ? PlayerSingleton<PlayerCamera>.Instance : null;
            if (pc != null) pc.RemoveActiveUIElement(NoPrompts);
            Sounds.Swell(-1f);
            if (_marco) MarcoLines.Say("bye", 5f, true);
            _marco = false;
            Core.Log.Msg("[Show] over.");
        }
    }
}
