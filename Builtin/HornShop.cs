using System;
using System.Collections.Generic;
using System.IO;
using Chassis.Api;
using DooDesch.Localization;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Api;
using MarcosBodyshop.Config;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// The Horn category: ten horns for the Chassis "horn" key, which the driver sounds with G. Four plain ones are
    /// synthesised by <c>Assets/sounds/horns.py</c>, six fun ones are CC0 recordings (THIRD-PARTY-NOTICES.md) cut to one
    /// honk; all are embedded as 16-bit mono PCM at 22050 Hz. Picking a horn in the menu plays it once, Stock included.
    /// </summary>
    internal static class HornShop
    {
        private const int Rate = 22050;

        private static readonly (string Name, string Label, string File)[] All =
        {
            ("bodyshop_twotone", "Two-Tone Horn", "twotone"),
            ("bodyshop_airhorn", "Air Horn", "airhorn"),
            ("bodyshop_beep", "Short Beep", "beep"),
            ("bodyshop_eurofanfare", "Euro Fanfare", "eurofanfare"),
            ("bodyshop_clown", "Clown Horn", "clown"),
            ("bodyshop_duck", "Rubber Duck", "duck"),
            ("bodyshop_train", "Freight Train", "train"),
            ("bodyshop_fanfare", "Fanfare", "fanfare"),
            ("bodyshop_cucaracha", "La Cucaracha", "cucaracha"),
            ("bodyshop_bicycle", "Bicycle Horn", "bicycle"),
        };

        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        internal static void Register()
        {
            foreach (var h in All)
            {
                try
                {
                    var clip = Pcm(h.Name, h.File);
                    if (clip == null) continue;
                    clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    _clips[h.Name] = clip;
                    ChassisApi.RegisterSound(h.Name, clip);
                }
                catch (Exception e) { Core.Log.Error("[Horn] making '" + h.Name + "' failed - that horn is missing from the menu: " + e); }
            }
            Core.Log.Msg("[Horn] " + _clips.Count + " of " + All.Length + " horns registered with Chassis.");

            BodyshopApi.RegisterCategory(new BodyshopCategory
            {
                Id = "horn", Label = L10n.T("Horn"), Icon = "horn", Order = 250,
                Camera = Shots.Front,
                Note = v => { string h = ChassisApi.GetTuning(v, "horn"); if (h == null) return L10n.T("Stock"); foreach (var x in All) if (x.Name == h) return L10n.T(x.Label); return L10n.T("Custom"); },
                Entries = Entries,
            });
        }

        private static IEnumerable<BodyshopEntry> Entries(LandVehicle v)
        {
            yield return new BodyshopEntry
            {
                Id = "stock",
                Label = L10n.T("Stock"),
                Text = L10n.T("Back to stock. Free, no refund."),
                Price = 0,
                Installed = x => ChassisApi.GetTuning(x, "horn") == null,
                Preview = x => { ChassisApi.PreviewTuning(x, "horn", ""); PlayStock(x); },
                EndPreview = x => ChassisApi.EndPreview(x, "horn"),
                Apply = x => ChassisApi.SetTuning(x, "horn", "") ? null : "The garage could not do it.",
            };
            foreach (var h in All)
            {
                if (!_clips.ContainsKey(h.Name)) continue;
                string name = h.Name;
                yield return new BodyshopEntry
                {
                    Id = name,
                    Label = L10n.T(h.Label),
                    Text = L10n.T("Hold G to honk."),
                    Price = Prefs.Price("horn", 150),
                    Installed = x => string.Equals(ChassisApi.GetTuning(x, "horn"), name, StringComparison.OrdinalIgnoreCase),
                    Preview = x => { ChassisApi.PreviewTuning(x, "horn", name); Play(x, name); },
                    EndPreview = x => ChassisApi.EndPreview(x, "horn"),
                    Apply = x => ChassisApi.SetTuning(x, "horn", name) ? null : "The garage could not fit it.",
                };
            }
        }

        /// <summary>The horn a purchase put in, or the stock one.</summary>
        internal static void Honk(LandVehicle v, string entry)
        {
            if (entry == "stock") PlayStock(v);
            else Play(v, entry);
        }

        /// <summary>The horn once at the front of the car, on this machine only; a horn still sounding stops.</summary>
        private static void Play(LandVehicle v, string name)
        {
            if (!_clips.TryGetValue(name, out var clip) || clip == null) { Core.Log.Warning("[Horn] no clip '" + name + "' to play in the preview."); return; }
            try
            {
                Shop.Sounds.Horn(clip, v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.8f)));
                Core.Log.Msg("[Horn] preview of '" + name + "' played.");
            }
            catch (Exception e) { Core.Log.Warning("[Horn] the preview of '" + name + "' could not play: " + e.Message); }
        }

        /// <summary>The car's own horn once, the one it has without parts; Chassis owns that clip.</summary>
        private static void PlayStock(LandVehicle v)
        {
            try
            {
                var clip = ChassisApi.HornClip(v, true);
                if (clip == null) { Core.Log.Warning("[Horn] Chassis has no stock horn clip to play in the preview."); return; }
                Shop.Sounds.Horn(clip, v.transform.TransformPoint(new Vector3(0f, 0.6f, 1.8f)));
                Core.Log.Msg("[Horn] preview of the stock horn played.");
            }
            catch (Exception e) { Core.Log.Warning("[Horn] the preview of the stock horn could not play: " + e.Message); }
        }

        // ---- clips -------------------------------------------------------------------------------------------------

        /// <summary>16-bit mono PCM embedded as <c>MarcosBodyshop.Assets.sounds.&lt;file&gt;.pcm</c>.</summary>
        internal static AudioClip Pcm(string name, string file)
        {
            string resource = "MarcosBodyshop.Assets.sounds." + file + ".pcm";
            byte[] bytes;
            using (Stream s = typeof(HornShop).Assembly.GetManifestResourceStream(resource))
            {
                if (s == null) { Core.Log.Error("[Sound] embedded sound '" + resource + "' is missing - '" + name + "' stays silent."); return null; }
                using (var ms = new MemoryStream()) { s.CopyTo(ms); bytes = ms.ToArray(); }
            }
            int n = bytes.Length / 2;
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
