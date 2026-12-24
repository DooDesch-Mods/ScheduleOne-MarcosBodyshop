using System;
using System.Collections.Generic;
using DooDesch.Compat;
using DooDesch.Localization;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Vehicles;
using Il2CppScheduleOne.VoiceOver;
using MarcosBodyshop.Net;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// People near a dancing car stop, turn to it and say something. The host holds their feet, since it walks the NPCs;
    /// every machine shows the lines by itself. Nobody stays longer than <see cref="Longest"/>, and then has seen enough
    /// for a while.
    /// </summary>
    internal static class Crowd
    {
        private const string Hold = "bodyshop_watch";
        private const float Near = 13f, Longest = 12f, After = 2.5f, Enough = 50f, BetweenLines = 2.2f;
        private const int Most = 5;

        private static readonly string[] Lines =
        {
            "Yo, do that again!",
            "Is that thing alive?",
            "My back hurts just watching.",
            "Somebody call a priest.",
            "That's not in the manual.",
            "I need one of those. And a license.",
            "Careful, there's paint on that!",
            "Okay, that's kind of beautiful.",
            "And I walk to work like an idiot.",
            "The suspension's got more moves than me.",
        };

        private sealed class Watcher { internal NPC Who; internal LandVehicle Car; internal float Since, Until, SpeakAt, NextLook; internal bool Held; }

        private static readonly List<Watcher> _watching = new List<Watcher>();
        private static readonly Dictionary<int, float> _bored = new Dictionary<int, float>();
        private static float _nextLine;
        private static int _lastLine = -1;

        /// <summary>The car just did something worth looking at.</summary>
        internal static void Look(LandVehicle car)
        {
            try
            {
                int here = 0;
                foreach (var w in _watching)
                    if (w.Car == car) { here++; w.Until = Mathf.Min(Time.time + After, w.Since + Longest); }
                if (here >= Most) return;
                Vector3 at = car.transform.position;
                foreach (var n in NPCManager.NPCRegistry)
                {
                    if (here >= Most) break;
                    if (n == null || !Free(n) || (n.transform.position - at).sqrMagnitude > Near * Near) continue;
                    int id = n.GetInstanceID();
                    if (_watching.Exists(w => w.Who == n) || (_bored.TryGetValue(id, out float until) && Time.time < until)) continue;
                    _watching.Add(new Watcher { Who = n, Car = car, Since = Time.time, Until = Time.time + After, SpeakAt = Time.time + UnityEngine.Random.Range(0.4f, 2.4f) });
                    here++;
                    Core.Log.Msg("[Crowd] " + n.FirstName + " stops and looks at " + car.VehicleName + ".");
                }
            }
            catch (Exception e) { Core.Log.Warning("[Crowd] looking for people near the car failed: " + e.Message); }
        }

        private static bool Free(NPC n)
        {
            if (!n.isVisible || n.IsInVehicle || n.isInBuilding || n.IsPanicked || n.Health == null || n.Health.IsDead || n.Health.IsKnockedOut) return false;
            return n.TryCast<PoliceOfficer>() == null && n.Movement != null;
        }

        internal static void Tick()
        {
            for (int i = _watching.Count - 1; i >= 0; i--)
            {
                var w = _watching[i];
                if (w.Who == null) { _watching.RemoveAt(i); continue; }
                try
                {
                    if (w.Car == null || Time.time > w.Until || !Free(w.Who)) { Leave(w); _watching.RemoveAt(i); continue; }
                    if (ShopNet.IsHost)
                    {
                        if (!w.Held) { w.Held = true; w.Who.Movement.SpeedController.AddSpeedControl(Hold, 0f, 200); }
                        if (Time.time >= w.NextLook) { w.NextLook = Time.time + 1f; w.Who.Movement.FacePoint(w.Car.transform.position, 0.4f); }
                    }
                    if (w.SpeakAt > 0f && Time.time >= w.SpeakAt && Time.time >= _nextLine)
                    {
                        w.SpeakAt = 0f;
                        _nextLine = Time.time + BetweenLines;
                        int line;
                        do { line = UnityEngine.Random.Range(0, Lines.Length); } while (line == _lastLine);
                        _lastLine = line;
                        Speech.Say(w.Who, L10n.T(Lines[line]), 3.5f);
                        w.Who.PlayVO(line % 2 == 0 ? EVOLineType.Surprised : EVOLineType.Acknowledge, false);
                    }
                }
                catch (Exception e)
                {
                    Core.Log.Warning("[Crowd] " + w.Who.FirstName + " could not watch: " + e.Message);
                    Leave(w);
                    _watching.RemoveAt(i);
                }
            }
        }

        private static void Leave(Watcher w)
        {
            if (w.Who == null) return;
            _bored[w.Who.GetInstanceID()] = Time.time + Enough;
            if (!w.Held) return;
            w.Held = false;
            try { w.Who.Movement.SpeedController.RemoveSpeedControl(Hold); }
            catch (Exception e) { Core.Log.Error("[Crowd] " + w.Who.FirstName + " could not be sent on: " + e.Message); }
        }

        internal static string Describe()
        {
            string s = _watching.Count + " watching";
            foreach (var w in _watching) if (w.Who != null) s += ", " + w.Who.FirstName + (w.Held ? " (stopped)" : "");
            return s;
        }

        internal static void Reset()
        {
            foreach (var w in _watching) Leave(w);
            _watching.Clear();
            _bored.Clear();
        }
    }

    /// <summary>Floating text over a person. 0.4.7 shows plain text through ShowWorldspaceDialogue(text, duration); on 0.4.8
    /// that method takes a dialogue-line key, and ShowRawWorldspaceText shows plain text.</summary>
    internal static class Speech
    {
        internal static void Say(NPC who, string text, float seconds)
        {
            var handler = who != null ? who.DialogueHandler : null;
            if (handler == null) { Core.Log.Warning("[Speech] nobody there to say: " + text); return; }
            if (GameCompat.Is048) GameCompat.Call(handler, new[] { "ShowRawWorldspaceText" }, text, seconds);
            else handler.ShowWorldspaceDialogue(text, seconds);
        }
    }

    /// <summary>What Marco says: a few dry lines per kind of work, never the same one twice in a row.</summary>
    internal static class MarcoLines
    {
        private static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
        {
            ["paint"] = new[]
            {
                "Don't touch it. Seriously. Not for a week.",
                "New color. The cops only know the old one.",
                "Three coats. You paid for two, I got carried away.",
                "Looks fast. It isn't, but it looks it.",
                "Somebody's mom is gonna hate this. Perfect.",
            },
            ["engine"] = new[]
            {
                "Hear that? That's your fuel bill.",
                "It had some bolts left over. Probably fine.",
                "More power. Same brakes. Think about it.",
                "If a light comes on, that's just it saying hi.",
                "Warranty ends when you leave the hall.",
            },
            ["wheels"] = new[]
            {
                "All four on. I counted twice.",
                "Rubber side down, that's the whole trick.",
                "Torqued to spec. My spec.",
                "Kerbs are still hard. Just so you know.",
            },
            ["low"] = new[]
            {
                "Speed bumps are your enemy now.",
                "Drop a dollar, you'll feel it.",
                "Low enough to read the road markings.",
            },
            ["high"] = new[]
            {
                "Bring a ladder.",
                "Parking garages? Not anymore.",
                "Take corners slow. I mean it. Slow.",
                "You can see your problems coming from up there.",
            },
            ["hydraulics"] = new[]
            {
                "Tap to hop. Don't do it over my foot.",
                "It dances better than you do.",
                "Coffee goes in the holder at your own risk.",
                "Hold the key and make it bow. Classy.",
            },
            ["looks"] = new[]
            {
                "Now they see you coming. Good or bad, you decide.",
                "Adds five horsepower. In your head.",
                "Bright. Subtle was never the plan, right?",
                "Real tasteful. For a casino.",
            },
            ["horn"] = new[]
            {
                "Use it wisely. So, constantly.",
                "The neighbors asked me to stop testing. I said no.",
                "Loud enough to skip the brakes. Don't.",
            },
            ["nitro"] = new[]
            {
                "Blue bottle, blue flames, no refunds.",
                "Only on straights. You'll forget that. Everyone does.",
                "Hold on to something. Not the mirror.",
            },
            ["trunk"] = new[]
            {
                "It's strapped down. Mostly.",
                "What you put in there, I don't wanna know.",
                "Aerodynamics just left the building.",
            },
            ["stock"] = new[]
            {
                "Back to boring. Your call.",
                "I'll keep the parts. Storage fee.",
                "Factory fresh. Like nothing ever happened.",
            },
            ["other"] = new[]
            {
                "Done. Don't ask what the noise was.",
                "Fits like it was meant to. It wasn't.",
                "Good choice. I'd say that about anything.",
                "Thanks buddy",
            },
            ["show"] = new[]
            {
                "Lights off. Look at that.",
                "Hold on. She deserves a minute.",
                "Now that's a car. It was a rumor before.",
                "Take a good look. I did that.",
            },
            ["show-yard"] = new[]
            {
                "Hold on. She deserves a minute.",
                "Now that's a car. It was a rumor before.",
                "Take a good look. I did that.",
            },
            ["bye"] = new[]
            {
                "Bring it back in one piece. Or in several, I charge by the hour.",
                "Drive safe. Or at least away from here.",
                "First scratch costs double.",
                "Tell people who did it. Not the cops.",
            },
        };

        private static readonly Dictionary<string, int> _last = new Dictionary<string, int>();

        internal static string KindOf(string category, string entry)
        {
            category = category ?? "";
            entry = entry ?? "";
            if (entry == "stock" || entry.EndsWith("_stock", StringComparison.Ordinal)) return category.StartsWith("paint", StringComparison.Ordinal) ? "paint" : "stock";
            if (category.IndexOf("paint", StringComparison.OrdinalIgnoreCase) >= 0) return "paint";
            switch (category)
            {
                case "engine": case "turbo": case "transmission": return "engine";
                case "tyres": case "brakes": case "suspension": case "steering": return "wheels";
                case RideHeight.Slot: return entry.EndsWith("low", StringComparison.Ordinal) || entry.EndsWith("slammed", StringComparison.Ordinal) ? "low" : "high";
                case Hydraulics.Slot: return "hydraulics";
                case "looks": return "looks";
                case "horn": return "horn";
                case "booster": return "nitro";
                case "trunk": return "trunk";
                default: return "other";
            }
        }

        internal static void Say(string kind, float seconds = 5f, bool overHim = false)
        {
            try
            {
                if (!Lines.TryGetValue(kind, out var all)) all = Lines["other"];
                _last.TryGetValue(kind, out int last);
                int i = UnityEngine.Random.Range(0, all.Length);
                if (i + 1 == last) i = (i + 1) % all.Length;
                _last[kind] = i + 1;
                string text = L10n.T(all[i]);
                if (overHim || !Shop.Session.Caption(text)) Speech.Say(MarcoGarage.Marco(), text, seconds);
                Core.Log.Msg("[Marco] " + kind + ": " + all[i]);
            }
            catch (Exception e) { Core.Log.Warning("[Marco] his line failed: " + e.Message); }
        }
    }
}
