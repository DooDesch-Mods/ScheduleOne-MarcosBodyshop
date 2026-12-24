using System;
using System.Reflection;
using DooDesch.Localization;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Api;
using MarcosBodyshop.Shop;
using UnityEngine;
using UnityEngine.Events;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// Marco's garage at the gas station. The hall bay is vanilla's: the vehicle the shop's detector sees, parked on
    /// the repaint spot, seen from the repaint camera. The yard bay in front of the hall is for vehicles too big for
    /// the hall (the hall's entrance is 3.6 x 4.0 m): the lot in front of it, without markings, seen from the vehicle's default shot.
    ///
    /// Marco's "I'd like to repaint my vehicle" becomes "Pimp my ride" and opens the bodyshop instead of the
    /// vanilla paint menu. Its check (vehicle parked, nobody inside) now looks at both bays.
    /// </summary>
    internal static class MarcoGarage
    {
        private static string ChoiceText => L10n.T("Pimp my ride");

        // The lot in front of the hall, measured in game: from the hall's wall over the parking stalls to the
        // pavement, and from the hall's corner to the pumps. A vehicle whose centre stands on it is in the bay.
        internal static readonly Vector3 YardCenter = new Vector3(10.05f, 1.6f, -18.7f);
        internal const float YardYaw = 75f;
        internal static readonly Vector3 YardSize = new Vector3(9.5f, 5f, 16f);

        // Where a vehicle in the yard stands while the menu is open, measured in game with the RV (12 m): the middle of
        // its body on this spot, parallel to the hall's front, nose towards the car wash. That way it stands clear of
        // the car wash, the pump roof and the pavement, and the default shot (front left) looks in from the street
        // instead of from under the pump roof.
        internal static Vector2 YardParkSpot = new Vector2(11.72f, -18.0f);
        internal static float YardParkYaw = 240f;
        private static Transform _yardPark;

        private static Marco _marco;
        private static bool _choiceReplaced;
        private static float _nextTry;

        internal static void Register()
        {
            var g = new BodyshopGarage { Id = BodyshopApi.MarcoGarage, Name = "Marco's Bodyshop" };
            g.Bays.Add(new BodyshopBay
            {
                Id = "hall",
                FindVehicle = () => Marco()?.VehicleDetector?.closestVehicle,
                ParkAt = v => Fits(v) ? ModMenu()?.VehiclePosition : YardParkAt(v),
                Camera = HallShot,
            });
            g.Bays.Add(new BodyshopBay
            {
                Id = "yard",
                Center = YardCenter, Size = YardSize, Yaw = YardYaw,
                ParkAt = YardParkAt,
            });
            BodyshopApi.RegisterGarage(g);
            BodyshopApi.Purchased += (v, cat, entry) =>
            {
                if (Session.Garage != BodyshopApi.MarcoGarage) return;
                _comment = MarcoLines.KindOf(cat, entry);
                _commentAt = Time.unscaledTime + 1.7f;
            };
        }

        /// <summary>What Marco still has to say about the last purchase, once the work is nearly done.</summary>
        private static string _comment;
        private static float _commentAt;

        // The hall's entrance is 3.6 x 4.0 m; a car needs some air around it.
        internal const float DoorHeight = 3.45f;
        private const float HallWidth = 3.3f;
        internal static float HallHeight = DoorHeight;

        /// <summary>Whether the car, on the wheels it has now, fits through the hall's entrance.</summary>
        internal static bool Fits(LandVehicle v)
        {
            try
            {
                var b = Session.BodyBox(v);
                float wide = b.size.x, low = b.min.y;
                if (v.AllWheels() != null)
                    foreach (var w in v.AllWheels())
                    {
                        if (w == null || w.wheelModel == null) continue;
                        foreach (var r in w.wheelModel.GetComponentsInChildren<MeshRenderer>())
                        {
                            if (r == null || !r.enabled) continue;
                            // A wheel turns around the car's right axis, so its world box is right for height and width.
                            var c = v.transform.InverseTransformPoint(r.bounds.center);
                            var mb = r.localBounds;
                            float unit = v.transform.lossyScale.x;
                            float half = Mathf.Max(0.01f, Vector3.Scale(mb.extents, r.transform.lossyScale).magnitude / unit);
                            float along = Mathf.Abs(v.transform.InverseTransformVector(r.transform.TransformVector(new Vector3(mb.extents.x, 0f, 0f))).x);
                            wide = Mathf.Max(wide, (Mathf.Abs(c.x) + along) * 2f);
                            low = Mathf.Min(low, c.y - half * 0.75f);
                        }
                    }
                float s = v.transform.lossyScale.x, w2 = wide * s, h = (b.max.y - low) * s;
                bool fits = w2 <= HallWidth && h <= HallHeight;
                Core.Log.Msg("[Marco] " + v.VehicleName + " is " + w2.ToString("F2") + " m wide and " + h.ToString("F2") + " m high - " + (fits ? "fits the hall." : "too big for the hall, it goes to the yard."));
                return fits;
            }
            catch (Exception e) { Core.Log.Warning("[Marco] measuring " + v.VehicleName + " failed - it goes into the hall: " + e.Message); return true; }
        }

        /// <summary>The car stands in the hall and has outgrown it.</summary>
        internal static bool TooBigInside(LandVehicle v)
        {
            var at = ModMenu()?.VehiclePosition;
            return at != null && (at.position - v.transform.position).sqrMagnitude < 25f && !Fits(v);
        }

        private static CameraShot HallShot(LandVehicle v)
        {
            var cam = ModMenu()?.CameraPosition;
            var spot = ModMenu()?.VehiclePosition;
            // A car too big for the hall stands in the yard, out of this camera's sight.
            if (cam == null || spot == null || (spot.position - v.transform.position).sqrMagnitude > 36f) return Session.FreeView(v, Session.DefaultShot(v));
            return new CameraShot(cam.position, Session.Bounds(v).center, 60f);
        }

        /// <summary>
        /// The kerb point the game's AlignTo needs to put the vehicle's middle on <see cref="YardParkSpot"/>. AlignTo
        /// places the vehicle's root half its box ahead of the point; on a long body (the RV) the root sits off the
        /// middle, so both offsets are measured on the vehicle and taken back out.
        /// </summary>
        internal static Transform YardParkAt(LandVehicle v)
        {
            if (_yardPark == null) _yardPark = new GameObject("MarcosBodyshop_YardPark").transform;
            var rot = Quaternion.Euler(0f, YardParkYaw, 0f);
            Vector3 mid = Session.LocalBox(v).center;
            mid.y = 0f;
            Vector3 spot = new Vector3(YardParkSpot.x, 0f, YardParkSpot.y) - rot * mid;
            spot.y = GroundY(spot, v);
            _yardPark.SetPositionAndRotation(spot, rot);
            var pose = v.GetAlignmentTransform(_yardPark, EParkingAlignment.RearToKerb);
            Vector3 ahead = pose.Item1 - spot;
            ahead.y = 0f;
            _yardPark.position = spot - ahead;
            Core.Log.Msg("[Marco] " + v.VehicleName + " parked in the yard: middle at (" + YardParkSpot.x.ToString("F2") + ", " + YardParkSpot.y.ToString("F2")
                + "), yaw " + YardParkYaw.ToString("F0") + ", ground " + spot.y.ToString("F2") + ".");
            return _yardPark;
        }

        /// <summary>The first solid surface under the point that is not the vehicle itself.</summary>
        private static float GroundY(Vector3 at, LandVehicle v)
        {
            var hits = Physics.RaycastAll(at + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.transform.IsChildOf(v.transform)) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (!float.IsNegativeInfinity(best)) return best;
            Core.Log.Warning("[Marco] no ground under the yard spot - the vehicle keeps its height.");
            return v.transform.position.y;
        }

        private static VehicleModMenu ModMenu() => Singleton<VehicleModMenu>.InstanceExists ? Singleton<VehicleModMenu>.Instance : null;

        internal static Marco Marco()
        {
            if (_marco != null) return _marco;
            var all = UnityEngine.Object.FindObjectsOfType<Marco>();
            _marco = all != null && all.Length > 0 ? all[0] : null;
            return _marco;
        }

        internal static void WorldLeft()
        {
            _marco = null;
            _comment = null;
            _choiceReplaced = false;
            _nextTry = 0f;
        }

        /// <summary>Every two seconds until done: Marco spawns late, his dialogue choices exist from Awake.</summary>
        internal static void Tick()
        {
            if (_comment != null && Time.unscaledTime >= _commentAt)
            {
                string kind = _comment;
                _comment = null;
                if (!Fx.ShowRide.On) MarcoLines.Say(kind);
            }
            if (_choiceReplaced || Time.unscaledTime < _nextTry) return;
            _nextTry = Time.unscaledTime + 2f;
            var m = Marco();
            if (m == null) return;
            try
            {
                var dc = ((NPC)m).DialogueHandler?.GetComponent<DialogueController>();
                if (dc == null) { Core.Log.Warning("[Marco] Marco has no dialogue controller yet."); return; }
                _choiceReplaced = true;
                var c = RepaintChoice(dc);
                if (c == null)
                {
                    Core.Log.Error("[Marco] Marco has no repaint choice - the bodyshop cannot be opened from his dialogue. His choices: " + Choices(dc));
                    return;
                }
                string was = c.ChoiceText;
                c.ChoiceText = ChoiceText;
                c.onChoosen = new UnityEvent();
                c.onChoosen.AddListener((Action)OnChosen);
                Core.Log.Msg("[Marco] repaint choice '" + was + "' replaced by '" + ChoiceText + "'.");
            }
            catch (Exception e) { Core.Log.Error("[Marco] replacing the repaint choice failed: " + e); }
        }

        /// <summary>
        /// Marco's repaint choice, found by its shape: the text depends on the game's language. Marco adds two choices
        /// of his own in Awake, before any other mod can. Both have a check whether they are allowed; only the one for
        /// a stuck vehicle also has a check whether it shows, and a conversation that follows.
        /// </summary>
        private static DialogueController.DialogueChoice RepaintChoice(DialogueController dc)
        {
            var choices = dc.Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                if (c != null && c.isValidCheck != null && c.shouldShowCheck == null && c.Conversation == null) return c;
            }
            return null;
        }

        private static string Choices(DialogueController dc)
        {
            var all = new System.Collections.Generic.List<string>();
            for (int i = 0; i < dc.Choices.Count; i++) all.Add(dc.Choices[i] == null ? "none" : "'" + dc.Choices[i].ChoiceText + "'");
            return all.Count == 0 ? "none" : string.Join(", ", all);
        }

        private static void OnChosen()
        {
            if (!BodyshopApi.Open(BodyshopApi.MarcoGarage, out string reason))
            {
                Core.Log.Msg("[Marco] the bodyshop did not open: " + reason);
                try { Speech.Say(Marco(), reason, 5f); }
                catch (Exception e) { Core.Log.Warning("[Marco] his answer line failed: " + e.Message); }
            }
        }

        /// <summary>
        /// Marco's own check of the choice. Vanilla wants a vehicle in the hall; the bodyshop also takes the yard.
        /// The method is called through a delegate, so IL2CPP cannot inline it into the dialogue.
        /// </summary>
        [HarmonyPatch(typeof(Marco), "RepaintVehicleValid")]
        internal static class ValidPatch
        {
            private static bool Prefix(ref string __0, ref bool __result)
            {
                try
                {
                    var v = Registry.VehicleIn(BodyshopApi.MarcoGarage, out string reason, out _);
                    __result = v != null;
                    __0 = reason ?? string.Empty;
                    return false;
                }
                catch (Exception e)
                {
                    Core.Log.Error("[Marco] the repaint check failed - vanilla decides: " + e.Message);
                    return true;
                }
            }
        }
    }
}
