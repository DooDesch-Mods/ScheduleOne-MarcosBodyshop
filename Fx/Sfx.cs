using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.Vehicles;
using Il2CppScheduleOne.Vehicles.Sound;
using MarcosBodyshop.Shop;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// The sounds of the effects, made by <c>Assets/sounds/workshop.py</c>, and the car's own engine revving. All of them
    /// follow the player's effects volume (the menu's clicks its interface volume), read when they start and, for running
    /// ones, every frame.
    /// </summary>
    internal static class Sfx
    {
        private sealed class Running { internal AudioSource Src; internal float Volume, Until; internal Func<float, (float volume, float pitch)> Curve; internal float Start; internal EAudioType Kind; }

        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly List<Running> _running = new List<Running>();
        private static AudioSource _ui;

        private static AudioClip Clip(string file)
        {
            if (_clips.TryGetValue(file, out var c)) return c;
            try
            {
                c = Builtin.HornShop.Pcm("bodyshop_" + file, file);
                if (c != null) c.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            }
            catch (Exception e) { Core.Log.Error("[Sound] making '" + file + "' failed - it stays silent: " + e); }
            _clips[file] = c;
            return c;
        }

        /// <summary>One sound at a place. The object that plays it goes when it is over.</summary>
        internal static AudioSource Play(string file, Vector3 at, float volume = 0.8f, float pitch = 1f)
        {
            var clip = Clip(file);
            return clip == null ? null : Start(clip, at, volume, pitch, clip.length / Mathf.Max(0.1f, pitch), null, EAudioType.FX);
        }

        /// <summary>A clip that is not one of the workshop's own files.</summary>
        internal static AudioSource Play(AudioClip clip, Vector3 at, float volume) => Start(clip, at, volume, 1f, clip.length, null, EAudioType.FX);

        private static AudioSource Start(AudioClip clip, Vector3 at, float volume, float pitch, float seconds, Func<float, (float, float)> curve, EAudioType kind)
        {
            try
            {
                var go = new GameObject("bodyshop_sfx");
                go.transform.position = at;
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.clip = clip;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 5f;
                src.maxDistance = 45f;
                src.dopplerLevel = 0f;
                src.pitch = pitch;
                src.loop = curve != null;
                Sounds.Mixer(src, false);
                var r = new Running { Src = src, Volume = volume, Start = Time.unscaledTime, Until = Time.unscaledTime + seconds, Curve = curve, Kind = kind };
                Shape(r);
                src.Play();
                _running.Add(r);
                return src;
            }
            catch (Exception e) { Core.Log.Warning("[Sound] playing '" + clip.name + "' failed: " + e.Message); return null; }
        }

        private static void Shape(Running r)
        {
            float v = r.Volume;
            if (r.Curve != null)
            {
                var (volume, pitch) = r.Curve(Time.unscaledTime - r.Start);
                v *= volume;
                r.Src.pitch = pitch;
            }
            r.Src.volume = v * Sounds.Setting(r.Kind);
        }

        /// <summary>The car's own engine, revved up and let go once. Silent for a car without an engine sound.</summary>
        internal static AudioSource Rev(LandVehicle v, float seconds, float top, float volume = 0.9f)
        {
            try
            {
                var vs = v.GetComponentInChildren<VehicleSound>(true);
                var clip = vs != null && vs.EngineLoopSource != null ? vs.EngineLoopSource.Clip : null;
                if (clip == null) { Core.Log.Msg("[Sound] " + v.VehicleName + " has no engine loop - it does not rev."); return null; }
                float own = Mathf.Max(0.2f, vs.EnginePitchMultiplier);
                return Start(clip, v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.2f)), volume, own, seconds,
                             t => { float r = Revs(t / seconds); return (Mathf.Clamp01(t * 12f) * Mathf.Clamp01((seconds - t) * 5f) * (0.35f + 0.65f * r), own * Mathf.Lerp(0.75f, top, r)); }, EAudioType.FX);
            }
            catch (Exception e) { Core.Log.Warning("[Sound] revving " + v.VehicleName + " failed: " + e.Message); return null; }
        }

        /// <summary>Two stabs on the pedal over 0..1: a short one, then a long one that falls back slowly.</summary>
        internal static float Revs(float t)
        {
            float a = Stab(t, 0.02f, 0.12f, 0.16f) * 0.65f, b = Stab(t, 0.32f, 0.26f, 0.30f);
            return Mathf.Clamp01(Mathf.Max(a, b));
        }

        private static float Stab(float t, float at, float rise, float fall)
        {
            float x = t - at;
            if (x <= 0f) return 0f;
            return x < rise ? Mathf.SmoothStep(0f, 1f, x / rise) : Mathf.Exp(-(x - rise) / fall * 1.8f);
        }

        /// <summary>A click of the menu, in the player's ear.</summary>
        internal static void Ui(string file, float volume, float pitch = 1f)
        {
            var clip = Clip(file);
            if (clip == null) return;
            try
            {
                if (_ui == null)
                {
                    var go = new GameObject("bodyshop_ui_sound");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _ui = go.AddComponent<AudioSource>();
                    _ui.playOnAwake = false;
                    _ui.spatialBlend = 0f;
                }
                _ui.pitch = pitch;
                _ui.PlayOneShot(clip, volume * Sounds.Setting(EAudioType.UI));
            }
            catch (Exception e) { Core.Log.Warning("[Sound] the menu click '" + file + "' failed: " + e.Message); }
        }

        internal static void Cut(AudioSource src)
        {
            if (src == null) return;
            for (int i = 0; i < _running.Count; i++)
                if (_running[i].Src == src) _running[i].Until = Mathf.Min(_running[i].Until, Time.unscaledTime);
        }

        internal static void Tick()
        {
            for (int i = _running.Count - 1; i >= 0; i--)
            {
                var r = _running[i];
                if (r.Src != null && Time.unscaledTime < r.Until) { Shape(r); continue; }
                if (r.Src != null) UnityEngine.Object.Destroy(r.Src.gameObject);
                _running.RemoveAt(i);
            }
        }

        internal static void Reset()
        {
            foreach (var r in _running) if (r.Src != null) UnityEngine.Object.Destroy(r.Src.gameObject);
            _running.Clear();
            if (_ui != null) UnityEngine.Object.Destroy(_ui.gameObject);
            _ui = null;
        }
    }
}
