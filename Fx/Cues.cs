using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.Vehicles;
using Il2CppScheduleOne.Vehicles.Sound;
using MarcosBodyshop.Shop;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>A sound that is playing: its volume, pitch and place can follow the picture frame by frame.</summary>
    internal sealed class Voice
    {
        internal float Volume = 1f, Pitch = 1f;
        /// <summary>The pitch the sound has at rest.</summary>
        internal float Base = 1f;
        internal Func<Vector3> Follow;
        internal readonly List<Cues.Part> Parts = new List<Cues.Part>();
    }

    /// <summary>
    /// The workshop's sounds. <c>Assets/sounds/cues.txt</c> says which layers a moment has; most are pieces of the game's
    /// own recordings, found by name in what it has loaded. A cue never plays the same variant twice in a row, varies a
    /// little in pitch and volume, echoes under a roof and follows the player's volume settings.
    /// </summary>
    internal static class Cues
    {
        private const float Near = 8f, Far = 50f, PitchSpread = 0.035f, VolumeSpread = 0.08f, CutFade = 0.09f;

        private sealed class Take { internal string Clip; internal float From, To; }

        private sealed class Layer
        {
            internal float Volume, At, Pitch = 1f, Length, In, Out = 0.01f, Low, High, Near = Cues.Near;
            internal bool Loop;
            internal readonly List<Take> Takes = new List<Take>();
            internal int Last = -1;
        }

        private sealed class Cue { internal float Gain = 1f, Duck = 1f, Near = Cues.Near; internal readonly List<Layer> Layers = new List<Layer>(); }

        internal sealed class Part
        {
            internal AudioSource Src;
            internal Voice Voice;
            internal float Volume, Pitch, Start, End, In, Out;
            internal EAudioType Kind;
        }

        private static readonly Dictionary<string, Cue> _cues = new Dictionary<string, Cue>(StringComparer.Ordinal);
        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly Dictionary<string, AudioClip> _own = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly List<Part> _parts = new List<Part>();
        private static bool _read;

        internal static IEnumerable<string> Names { get { Read(); return _cues.Keys; } }

        // ---- the table --------------------------------------------------------------------------------------------

        private static void Read()
        {
            if (_read) return;
            _read = true;
            try
            {
                using (Stream s = typeof(Cues).Assembly.GetManifestResourceStream("MarcosBodyshop.Assets.sounds.cues.txt"))
                {
                    if (s == null) { Core.Log.Error("[Sound] the table of sounds is missing - the workshop stays silent."); return; }
                    using (var r = new StreamReader(s)) Parse(r.ReadToEnd());
                }
            }
            catch (Exception e) { Core.Log.Error("[Sound] reading the table of sounds failed - part of the workshop stays silent: " + e); }
        }

        private static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static void Parse(string text)
        {
            var alias = new Dictionary<string, string>(StringComparer.Ordinal);
            Cue cue = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line.StartsWith("alias ", StringComparison.Ordinal))
                {
                    int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                    alias[line.Substring(6, eq - 6)] = line.Substring(eq + 3);
                    continue;
                }
                if (line.StartsWith("cue ", StringComparison.Ordinal))
                {
                    var head = line.Split(' ');
                    cue = _cues[head[1]] = new Cue();
                    for (int i = 2; i + 1 < head.Length; i += 2)
                    {
                        if (head[i] == "gain") cue.Gain = Number(head[i + 1]);
                        else if (head[i] == "duck") cue.Duck = Number(head[i + 1]);
                        else if (head[i] == "near") cue.Near = Number(head[i + 1]);
                        else throw new FormatException("'" + line + "'");
                    }
                    continue;
                }
                int colon = line.IndexOf(" : ", StringComparison.Ordinal);
                if (cue == null || colon < 0) throw new FormatException("'" + line + "'");
                var words = line.Substring(0, colon).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var l = new Layer { Volume = Number(words[0]), Near = cue.Near };
                for (int i = 1; i < words.Length; i++)
                {
                    if (words[i] == "loop") { l.Loop = true; continue; }
                    float v = Number(words[i + 1]);
                    switch (words[i++])
                    {
                        case "at": l.At = v; break;
                        case "pitch": l.Pitch = v; break;
                        case "len": l.Length = v; break;
                        case "in": l.In = v; break;
                        case "out": l.Out = v; break;
                        case "lp": l.Low = v; break;
                        case "hp": l.High = v; break;
                        default: throw new FormatException("'" + line + "'");
                    }
                }
                foreach (string take in line.Substring(colon + 3).Split(new[] { " | " }, StringSplitOptions.None))
                {
                    int at = take.LastIndexOf('@');
                    string name = take.Substring(0, at), span = take.Substring(at + 1);
                    int dash = span.IndexOf('-');
                    l.Takes.Add(new Take
                    {
                        Clip = alias.TryGetValue(name, out string full) ? full : name,
                        From = Number(dash < 0 ? span : span.Substring(0, dash)),
                        To = dash < 0 ? -1f : Number(span.Substring(dash + 1)),
                    });
                }
                cue.Layers.Add(l);
            }
        }

        // ---- the clips --------------------------------------------------------------------------------------------

        /// <summary>The world is in: finds every clip of the table and has the game read it, so the first hit is in time.</summary>
        internal static void WorldLoaded()
        {
            Read();
            _clips.Clear();
            var wanted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in _cues.Values) foreach (var l in c.Layers) foreach (var t in l.Takes) wanted.Add(t.Clip);
            int read = 0;
            try
            {
                foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                {
                    if (clip == null || !wanted.Contains(clip.name) || _clips.ContainsKey(clip.name)) continue;
                    _clips[clip.name] = clip;
                    if (clip.loadState == AudioDataLoadState.Unloaded && clip.LoadAudioData()) read++;
                }
            }
            catch (Exception e) { Core.Log.Error("[Sound] looking up the game's recordings failed - the workshop's effects stay silent: " + e); }
            foreach (string name in wanted)
                if (name.StartsWith("own:", StringComparison.Ordinal)) { var own = Own(name.Substring(4)); if (own != null) _clips[name] = own; }
            var missing = new List<string>();
            foreach (string name in wanted) if (!_clips.ContainsKey(name)) missing.Add(name);
            if (missing.Count > 0) Core.Log.Warning("[Sound] " + missing.Count + " recording(s) are not in the game: " + string.Join(", ", missing) + ".");
            Core.Log.Msg("[Sound] " + _cues.Count + " sounds from " + (wanted.Count - missing.Count) + " recordings ready, " + read + " read now.");
        }

        private static AudioClip Own(string file)
        {
            if (_own.TryGetValue(file, out var c) && c != null) return c;
            try
            {
                c = Builtin.HornShop.Pcm("bodyshop_" + file, file);
                if (c != null) c.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            }
            catch (Exception e) { Core.Log.Error("[Sound] making '" + file + "' failed - it stays silent: " + e); c = null; }
            return _own[file] = c;
        }

        // ---- playing ----------------------------------------------------------------------------------------------

        /// <summary>Plays a cue at a place. Its loops end after <paramref name="seconds"/>, or with <see cref="Stop"/>.</summary>
        internal static Voice Play(string name, Vector3 at, float volume = 1f, float pitch = 1f, float seconds = 0f, Func<Vector3> follow = null)
        {
            Read();
            if (!_cues.TryGetValue(name, out var cue)) { Core.Log.Warning("[Sound] there is no sound '" + name + "'."); return null; }
            var voice = new Voice { Follow = follow };
            bool ui = name.StartsWith("ui-", StringComparison.Ordinal);
            bool roof = !ui && Roofed(at);
            float louder = volume * cue.Gain * UnityEngine.Random.Range(1f - VolumeSpread, 1f), bend = pitch * UnityEngine.Random.Range(1f - PitchSpread, 1f + PitchSpread);
            foreach (var l in cue.Layers)
            {
                var take = Pick(l);
                if (take == null) continue;
                var clip = _clips[take.Clip];
                float p = l.Pitch * bend;
                float end = l.Loop ? (seconds > 0f ? seconds : float.PositiveInfinity) : l.Length > 0f ? l.Length : ((take.To > 0f ? take.To : clip.length) - take.From) / p;
                Start(voice, clip, at, l, take.From, louder * l.Volume, p, end, ui, roof);
            }
            if (cue.Duck < 1f) Sounds.Duck(cue.Duck);
#if DEBUG
            if (!ui) Core.Log.Msg("[Cue] " + name + " x" + volume.ToString("F2", CultureInfo.InvariantCulture) + (roof ? " in the hall" : " outside") + " t " + Time.unscaledTime.ToString("F3", CultureInfo.InvariantCulture));
#endif
            return voice;
        }

        internal static void Ui(string name, float pitch = 1f) => Play(name, Vector3.zero, 1f, pitch);

        /// <summary>One of the layer's variants that is loaded, another one than last time where there is a choice.</summary>
        private static Take Pick(Layer l)
        {
            int n = l.Takes.Count, first = UnityEngine.Random.Range(0, n), spare = -1;
            for (int i = 0; i < n; i++)
            {
                int k = (first + i) % n;
                if (!_clips.TryGetValue(l.Takes[k].Clip, out var c) || c == null) continue;
                if (k == l.Last) { spare = k; continue; }
                l.Last = k;
                return l.Takes[k];
            }
            return spare >= 0 ? l.Takes[spare] : null;
        }

        private static void Start(Voice voice, AudioClip clip, Vector3 at, Layer l, float from, float volume, float pitch, float seconds, bool ui, bool roof, bool tap = false)
        {
            GameObject go = null;
            try
            {
                go = new GameObject("bodyshop_sfx");
                go.transform.position = at;
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.clip = clip;
                src.loop = l.Loop;
                src.spatialBlend = ui ? 0f : 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = l.Near;
                src.maxDistance = Far;
                src.spread = 35f;
                src.dopplerLevel = 0f;
                if (!ui) Sounds.Mixer(src, false);
                if (l.Low > 0f) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = l.Low;
                if (l.High > 0f) go.AddComponent<AudioHighPassFilter>().cutoffFrequency = l.High;
                src.priority = tap ? 200 : 90;
                float now = Time.unscaledTime + l.At;
                var part = new Part { Src = src, Voice = voice, Volume = volume, Pitch = pitch, Start = now, End = now + seconds, In = l.In, Out = Mathf.Max(0.005f, l.Out), Kind = ui ? EAudioType.UI : EAudioType.FX };
                Shape(part);
                src.time = Mathf.Clamp(from, 0f, Mathf.Max(0f, clip.length - 0.02f));
                if (l.At > 0f) src.PlayDelayed(l.At); else src.Play();
                voice.Parts.Add(part);
                _parts.Add(part);
                if (!roof || tap || l.Loop || l.Volume < 0.7f) return;
                // The game has Unity's reverb stripped, so the hall answers with two duller, later copies.
                foreach (var (delay, share, dull) in Walls)
                    Start(voice, clip, at, new Layer { At = l.At + delay, In = l.In, Out = l.Out, Low = l.Low > 0f ? Mathf.Min(l.Low, dull) : dull, Volume = l.Volume, Near = l.Near }, from, volume * share, pitch, seconds, false, true, true);
            }
            catch (Exception e)
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                Core.Log.Warning("[Sound] playing '" + clip.name + "' failed: " + e.Message);
            }
        }

        /// <summary>Seconds after the sound, how loud, and what is left of the treble.</summary>
        private static readonly (float delay, float share, float dull)[] Walls = { (0.047f, 0.26f, 2800f), (0.118f, 0.14f, 1500f) };

        private static bool Roofed(Vector3 at) => Physics.Raycast(at + Vector3.up * 2.2f, Vector3.up, 9f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>The car's own engine as a sound to steer, or null for a car without one.</summary>
        internal static Voice Engine(LandVehicle v)
        {
            try
            {
                var vs = v.GetComponentInChildren<VehicleSound>(true);
                var clip = vs != null && vs.EngineLoopSource != null ? vs.EngineLoopSource.Clip : null;
                if (clip == null) { Core.Log.Msg("[Sound] " + v.VehicleName + " has no engine loop - it does not rev."); return null; }
                float own = Mathf.Max(0.2f, vs.EnginePitchMultiplier);
                Vector3 at = v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.2f));
                var voice = new Voice { Volume = 0f, Pitch = own, Base = own };
                Start(voice, clip, at, new Layer { Loop = true, In = 0.06f, Out = 0.2f }, 0f, 1f, 1f, float.PositiveInfinity, false, Roofed(at));
                return voice;
            }
            catch (Exception e) { Core.Log.Warning("[Sound] revving " + v.VehicleName + " failed: " + e.Message); return null; }
        }

        /// <summary>Seconds from the first turn of the starter until the engine has caught and can rev.</summary>
        internal const float Catch = 0.8f;

        /// <summary>The recording the game plays when somebody starts this car, or null for a car without one.</summary>
        private static AudioClip StartClip(LandVehicle v)
        {
            try
            {
                var vs = v.GetComponentInChildren<VehicleSound>(true);
                return vs != null && vs.EngineStartSource != null ? vs.EngineStartSource.Clip : null;
            }
            catch (Exception e) { Core.Log.Warning("[Sound] looking up the starter of " + v.VehicleName + " failed: " + e.Message); return null; }
        }

        internal static bool HasStarter(LandVehicle v) => StartClip(v) != null;

        /// <summary>Turns the car's starter; null for a car without the sound, which then revs straight away.</summary>
        internal static Voice Starter(LandVehicle v)
        {
            var clip = StartClip(v);
            if (clip == null) { Core.Log.Msg("[Sound] " + v.VehicleName + " has no start sound - it revs without one."); return null; }
            Vector3 at = v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.2f));
            var voice = new Voice();
            bool roof = Roofed(at);
            Start(voice, clip, at, new Layer { Volume = 1f, Out = 0.2f, Near = Near }, 0f, 1f, 1f, clip.length, false, roof);
            Sounds.Duck(0.35f);
#if DEBUG
            Core.Log.Msg("[Cue] starter x1.00" + (roof ? " in the hall" : " outside") + " t " + Time.unscaledTime.ToString("F3", CultureInfo.InvariantCulture));
#endif
            return voice;
        }

        /// <summary>Fades a sound out quickly; safe for one that is over.</summary>
        internal static void Stop(Voice voice, float fade = CutFade)
        {
            if (voice == null) return;
            foreach (var p in voice.Parts)
            {
                float end = Time.unscaledTime + fade;
                if (p.End <= end) continue;
                p.End = p.Start > Time.unscaledTime ? Time.unscaledTime : end;
                p.Out = fade;
            }
        }

        private static void Shape(Part p)
        {
            float now = Time.unscaledTime, v = p.Volume * p.Voice.Volume;
            if (p.In > 0f) v *= Mathf.Clamp01((now - p.Start) / p.In);
            v *= Mathf.Clamp01((p.End - now) / p.Out);
            p.Src.volume = Mathf.Clamp01(v) * Sounds.Setting(p.Kind);
            p.Src.pitch = Mathf.Max(0.05f, p.Pitch * p.Voice.Pitch);
            if (p.Voice.Follow != null) p.Src.transform.position = p.Voice.Follow();
        }

        internal static void Tick()
        {
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var p = _parts[i];
                bool gone = p.Src == null;
                if (!gone && Time.unscaledTime < p.End)
                {
                    try { Shape(p); continue; }
                    catch (Exception e) { Core.Log.Warning("[Sound] a sound lost its place and ends: " + e.Message); }
                }
                if (!gone) UnityEngine.Object.Destroy(p.Src.gameObject);
                _parts.RemoveAt(i);
            }
        }

        internal static void Reset()
        {
            foreach (var p in _parts) if (p.Src != null) UnityEngine.Object.Destroy(p.Src.gameObject);
            _parts.Clear();
            _clips.Clear();
        }

        // ---- the engine's two stabs -------------------------------------------------------------------------------

        /// <summary>The engine revved up and let go once; the higher the stage, the harder it sounds.</summary>
        internal static Voice[] Rev(LandVehicle v, float top, int stage)
        {
            var engine = Engine(v);
            Vector3 at = v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.2f));
            var growl = stage >= 1 ? Play("growl", at) : null;
            var scream = stage >= 3 ? Play("scream", at) : null;
            var all = new[] { engine, growl, scream };
            Rev(all, 0f, top);
            return all;
        }

        /// <summary>Per frame: how far the revs are up, 0..1.</summary>
        internal static void Rev(Voice[] voices, float r, float top)
        {
            if (voices == null) return;
            for (int i = 0; i < voices.Length; i++)
            {
                var x = voices[i];
                if (x == null) continue;
                if (i == 0)
                {
                    x.Volume = 0.35f + 0.6f * r;
                    x.Pitch = x.Base * Mathf.Lerp(0.75f, top, r);
                }
                else
                {
                    x.Volume = i == 1 ? 0.15f + 0.85f * r : r * r;
                    x.Pitch = i == 1 ? Mathf.Lerp(0.6f, 1.35f, r) : Mathf.Lerp(0.55f, 1.3f, r);
                }
            }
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
    }
}
