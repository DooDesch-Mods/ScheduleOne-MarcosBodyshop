using System;
using System.Collections.Generic;
using Chassis.Api;
using DooDesch.Localization;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Fx;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// The Ride Height category: from slammed to the monster truck, as Chassis parts in a slot of their own, so they add
    /// up with the suspension stages, the tyres and the rim colour. The three high ones bring their own wheels
    /// (<c>unity/Assets/Editor/WheelModels.cs</c>).
    /// </summary>
    internal static class RideHeight
    {
        internal const string Slot = "stance";

        private sealed class WheelKit
        {
            internal string Prefab;
            /// <summary>The rim's share of the wheel's radius in the model.</summary>
            internal float Rim;
            internal Color Colour;
            internal float Metallic, Smoothness;
            internal Material Paint;
        }

        private static readonly Dictionary<string, WheelKit> Kits = new Dictionary<string, WheelKit>
        {
            ["offroad"] = new WheelKit { Prefab = "WheelOffroad", Rim = 0.60f, Colour = new Color(0.10f, 0.105f, 0.115f), Metallic = 0.6f, Smoothness = 0.45f },
            ["donk"] = new WheelKit { Prefab = "WheelDonk", Rim = 0.845f, Colour = new Color(0.86f, 0.87f, 0.90f), Metallic = 1f, Smoothness = 0.93f },
            ["monster"] = new WheelKit { Prefab = "WheelMonster", Rim = 0.50f, Colour = new Color(0.78f, 0.79f, 0.82f), Metallic = 0.95f, Smoothness = 0.78f },
        };

        private static Material _rubber, _dark;

        /// <summary>True for a car on monster truck wheels.</summary>
        internal static bool Giant(LandVehicle v) => ChassisApi.InstalledPart(v, Slot) == "bodyshop_" + Slot + "_monster";

        internal static void Register()
        {
            // Low cars hold the road better and touch down sooner; high ones climb kerbs and lean.
            Part("low", "Low", 450, new TuningStats { RideHeight = -0.06f, Spring = 1.15f, Damper = 1.15f, Grip = 1.03f });
            Part("slammed", "Slammed", 900, new TuningStats { RideHeight = -0.12f, Spring = 1.35f, Damper = 1.3f, Grip = 1.06f, Track = 0.015f });
            Part("offroad", "Off-Road", 1800, new TuningStats { RideHeight = 0.13f, WheelScale = 1.22f, WheelWidth = 1.3f, Track = 0.05f, Damper = 1.1f });
            Part("donk", "Donk", 3800, new TuningStats { RideHeight = 0.18f, WheelScale = 1.6f, WheelWidth = 1.05f, Track = 0.07f, Damper = 1.15f, Grip = 0.95f });
            Part("monster", "Monster Truck", 7500, new TuningStats { RideHeight = 0.52f, WheelScale = 2.15f, WheelWidth = 2.1f, Track = 0.30f, Spring = 1.1f, Damper = 1.35f, Grip = 0.95f });
        }

        private static void Part(string key, string label, int price, TuningStats stats) => ChassisApi.RegisterTuningPart(new TuningPart
        {
            Id = "bodyshop_" + Slot + "_" + key, Slot = Slot, Label = L10n.T(label), Price = price, Stats = stats,
            Wheel = Kits.ContainsKey(key) ? (v, shape) => Wheel(v, key, shape) : null,
        });

        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["low"] = "Sits lower, corners flatter.",
            ["slammed"] = "As low as it goes. Best in corners, worst on kerbs.",
            ["offroad"] = "Chunky tyres and room for kerbs.",
            ["donk"] = "Giant rims. Leans in corners.",
            ["monster"] = "Oversized tyres, drives over kerbs. Tips over in fast corners.",
        };

        internal static string TextOf(string id)
        {
            int cut = id.LastIndexOf('_');
            return cut >= 0 && Texts.TryGetValue(id.Substring(cut + 1), out string t) ? L10n.T(t) : null;
        }

        /// <summary>Cars with four wheels on springs; a wheelchair and the like stay as they are.</summary>
        internal static bool Suits(LandVehicle v)
        {
            if (v == null || v.AllWheels() == null || v.AllWheels().Count < 4) return false;
            if (string.Equals(ChassisApi.CodeOf(v), Nitro.Wheelchair, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var w in v.AllWheels()) if (w == null || w.wheelCollider == null || w.wheelModel == null) return false;
            return true;
        }

        private static GameObject Wheel(LandVehicle v, string key, WheelShape shape)
        {
            var kit = Kits[key];
            var prefab = FxBundle.Prefab(kit.Prefab);
            if (prefab == null || !Materials(kit)) return null;
            shape.RimRadius = shape.Radius * kit.Rim;
            var root = new GameObject("bodyshop_" + kit.Prefab);
            var model = UnityEngine.Object.Instantiate(prefab, root.transform, false);
            model.transform.localScale = new Vector3(shape.Width, shape.Radius, shape.Radius);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterial = r.name == "Tyre" ? _rubber : r.name == "Rim" ? kit.Paint : _dark;
            if (key == "monster") LiftKit.Add(v, root);
            return root;
        }

        private static bool Materials(WheelKit kit)
        {
            if (_rubber != null && _dark != null && kit.Paint != null) return true;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Core.Log.Error("[Ride] the game's Lit shader is missing - the car keeps its own wheels, scaled."); return false; }
            if (_rubber == null) _rubber = Mat(lit, "bodyshop_rubber", new Color(0.035f, 0.036f, 0.038f), 0f, 0.22f);
            if (_dark == null) _dark = Mat(lit, "bodyshop_brake", new Color(0.05f, 0.05f, 0.055f), 0.5f, 0.35f);
            // Chassis gives materials named "rim..." the colour of the car's rims.
            if (kit.Paint == null) kit.Paint = Mat(lit, "rim_" + kit.Prefab, kit.Colour, kit.Metallic, kit.Smoothness);
            return true;
        }

        internal static Material Mat(Shader lit, string name, Color colour, float metallic, float smoothness)
        {
            var m = new Material(lit) { name = name };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return m;
        }
    }
}
