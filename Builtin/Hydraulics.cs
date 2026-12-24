using System;
using System.Collections.Generic;
using System.Globalization;
using Chassis.Api;
using DooDesch.Localization;
using Il2CppScheduleOne;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Config;
using MarcosBodyshop.Fx;
using MarcosBodyshop.Net;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// The hydraulics (slot "hydraulics", three stages): a tap on the key and the car hops; while the key is held the
    /// drive keys raise the front, the left, the rear and the right, and the handbrake key hops. The car moves by its own
    /// suspension on the machine that drives it, and its body reaches the others with the game's own sync; pump, wheels
    /// and dust run everywhere, from the host's <c>hydro vehicle move</c>.
    /// </summary>
    internal static class Hydraulics
    {
        internal const string Slot = "hydraulics";
        private const string Prefix = "bodyshop_hydraulics_";
        /// <summary>Faster than this the pumps stay off, in km/h.</summary>
        private const float TopSpeed = 14f;
        private const float RaiseSpeed = 1.9f, SinkSpeed = 1.1f, HopStretch = 0.10f, HopPause = 0.2f;

        // Corners, as bits: front left, front right, rear left, rear right.
        private const int FL = 1, FR = 2, RL = 4, RR = 8, All = 15;

        private struct Stage { internal float Hop, Raise; }
        private static readonly Stage[] Stages =
        {
            new Stage { Hop = 2.5f, Raise = 0.16f },
            new Stage { Hop = 3.6f, Raise = 0.24f },
            new Stage { Hop = 4.9f, Raise = 0.32f },
        };

        /// <summary>A car whose pumps run or whose body still moves, on every machine.</summary>
        private sealed class Car
        {
            internal LandVehicle V;
            internal int Raised, Bits;
            internal int[] Corner;
            internal float[] Drop;
            internal float StretchUntil, FallSpeed, LastY, WatchUntil, LastMove;
            internal bool Falling;
        }

        private static readonly Dictionary<int, Car> _cars = new Dictionary<int, Car>();
        private static readonly List<int> _gone = new List<int>();

        // The local driver.
        private static int _car = -1;
        private static LandVehicle _held;
        private static int _sent;
        private static float _nextHop;
        private static int _forcedMask;
        private static float _forcedUntil = -1f;
        /// <summary>A parked car the console works from outside, so a camera beside it sees the moves.</summary>
        private static LandVehicle _puppet;

        internal static void Register()
        {
            for (int i = 1; i <= Stages.Length; i++)
                ChassisApi.RegisterTuningPart(new TuningPart
                {
                    Id = Prefix + i, Slot = Slot, Price = i == 1 ? 2500 : i == 2 ? 4500 : 8000,
                    Label = L10n.T(i == 1 ? "Street Hydraulics" : i == 2 ? "Show Hydraulics" : "Competition Hydraulics"),
                });
            ChassisApi.AddKeyHint("bodyshop.hydraulics", L10n.T("Hydraulics"), c => c.Driver && StageOf(c.Vehicle) > 0, () => Prefs.HydraulicsKey);
        }

        internal static int StageOf(LandVehicle v)
        {
            string id = v != null ? ChassisApi.InstalledPart(v, Slot) : null;
            if (id == null || !id.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return 0;
            return int.TryParse(id.Substring(Prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Mathf.Clamp(n, 0, Stages.Length) : 0;
        }

        // ---- the driver -------------------------------------------------------------------------------------------

        internal static void Tick()
        {
            Drive();
            Animate();
        }

        private static LandVehicle Worked()
        {
            var driven = Nitro.Driven();
            return driven != null ? driven : _puppet;
        }

        private static void Drive()
        {
            var lv = Worked();
            int stage = StageOf(lv);
            int id = stage > 0 ? ShopNet.IdOf(lv) : -1;
            if (id != _car)
            {
                LetGo();
                if (_car >= 0 && _sent != 0) Send(_car, "d0");
                _sent = 0;
                _car = id;
                if (id >= 0) Core.Log.Msg("[Hydro] driving net " + id + " with hydraulics stage " + stage + ", key " + Prefs.HydraulicsKey + ".");
            }
            if (id < 0) return;

            bool input = !GameInput.IsTyping && !Shop.Session.IsOpen;
            bool forced = Time.time < _forcedUntil;
            bool slow = Mathf.Abs(lv.Speed_Kmh) < TopSpeed;
            bool held = (input && Input.GetKey(Prefs.HydraulicsKey) && slow) || forced;
            int mask = 0;
            if (held)
            {
                Hold(lv);
                if (forced) mask = _forcedMask;
                else
                {
                    float x = GameInput.MotionAxis.x, y = GameInput.VehicleDriveAxis;
                    if (y > 0.3f) mask |= FL | FR;
                    if (y < -0.3f) mask |= RL | RR;
                    if (x < -0.3f) mask |= FL | RL;
                    if (x > 0.3f) mask |= FR | RR;
                }
            }
            else LetGo();
            if (mask != _sent)
            {
                _sent = mask;
                Move(id, "d" + mask);
            }
            if (!held || forced) return;
            // A tap hops at once; held, the handbrake key hops again and again, on the raised side alone.
            if ((Input.GetKeyDown(Prefs.HydraulicsKey) && mask == 0) || GameInput.GetButtonDown(GameInput.ButtonCode.VehicleHandbrake)) Hop(lv, id, stage, mask);
        }

        /// <summary>The drive keys belong to the hydraulics: the car neither drives nor brakes on them.</summary>
        private static void Hold(LandVehicle lv)
        {
            if (_held == null)
            {
                if (lv.overrideControls) return; // somebody else steers this car
                _held = lv;
                Core.Log.Msg("[Hydro] the drive keys work the hydraulics.");
            }
            lv.overrideControls = true;
            lv.throttleOverride = 0f;
            lv.steerOverride = 0f;
            lv.handbrakeOverride = false;
        }

        private static void LetGo()
        {
            if (ReferenceEquals(_held, null)) return;
            if (_held != null)
            {
                _held.overrideControls = false;
                _held.throttleOverride = 0f;
                _held.steerOverride = 0f;
            }
            _held = null;
            Core.Log.Msg("[Hydro] the drive keys drive again.");
        }

        private static void Hop(LandVehicle lv, int id, int stage, int mask)
        {
            if (Time.time < _nextHop) return;
            var c = Of(id, lv);
            int grounded = 0;
            for (int i = 0; i < lv.AllWheels().Count; i++) if (lv.AllWheels()[i] != null && lv.AllWheels()[i].wheelCollider.isGrounded) grounded++;
            if (grounded < 2 || lv.Rb == null) return;
            _nextHop = Time.time + HopPause;
            int from = mask == 0 ? All : mask;
            float speed = Stages[stage - 1].Hop;
            // All four together throw the car straight up; fewer lift their end around the wheels that stay down.
            if (from == All) lv.Rb.AddForce(Vector3.up * speed, ForceMode.VelocityChange);
            else
                for (int i = 0; i < lv.AllWheels().Count; i++)
                    if ((c.Corner[i] & from) != 0)
                        lv.Rb.AddForceAtPosition(lv.transform.up * (lv.Rb.mass * 0.25f * speed * 0.95f), lv.AllWheels()[i].transform.position, ForceMode.Impulse);
            Move(id, "h" + from);
        }

        /// <summary>Here at once, everywhere else through the host.</summary>
        private static void Move(int id, string move)
        {
            Show(id, move);
            Send(id, move);
        }

        private static void Send(int id, string move) => ShopNet.ToHost("req.hydro", id.ToString(CultureInfo.InvariantCulture), move, ShopNet.MyCode());

        /// <summary>Host: a driver works the hydraulics.</summary>
        internal static void HostMove(int vehicle, string move, string player)
        {
            var lv = ShopNet.VehicleById(vehicle);
            if (lv == null) { Core.Log.Warning("[Hydro] a move for net " + vehicle + ", which is not here - dropped."); return; }
            if (StageOf(lv) == 0 && move != "d0") { Core.Log.Warning("[Hydro] a move for net " + vehicle + ", which has no hydraulics - dropped."); return; }
            ShopNet.ToAll("hydro", vehicle.ToString(CultureInfo.InvariantCulture), move, player);
        }

        internal static void OnMove(int vehicle, string move, string player)
        {
            if (player == ShopNet.MyCode()) return; // shown when the key went down
            Show(vehicle, move);
        }

        // ---- every machine ----------------------------------------------------------------------------------------

        private static Car Of(int id, LandVehicle v)
        {
            if (_cars.TryGetValue(id, out var c) && c.V != null) return c;
            c = new Car { V = v, Corner = new int[v.AllWheels().Count], Drop = new float[v.AllWheels().Count], LastY = v.transform.position.y };
            for (int i = 0; i < v.AllWheels().Count; i++)
            {
                if (v.AllWheels()[i] == null) continue;
                var p = v.transform.InverseTransformPoint(v.AllWheels()[i].transform.position);
                c.Corner[i] = p.z > 0f ? (p.x < 0f ? FL : FR) : (p.x < 0f ? RL : RR);
            }
            _cars[id] = c;
            return c;
        }

        private static void Show(int id, string move)
        {
            var v = ShopNet.VehicleById(id);
            if (v == null || v.AllWheels() == null || move.Length < 2 || !int.TryParse(move.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mask))
            {
                Core.Log.Warning("[Hydro] move '" + move + "' for net " + id + " cannot be shown.");
                return;
            }
            var c = Of(id, v);
            Vector3 at = v.transform.position;
            bool louder = false;
            if (move[0] == 'h')
            {
                c.StretchUntil = Time.time + 0.16f;
                c.Bits = mask;
                Cues.Play("hop", at, 1f, Heft(v));
                louder = true;
                Core.Log.Msg("[Hydro] net " + id + " hops (" + mask + ").");
            }
            else
            {
                if ((mask & ~c.Raised) != 0) { Cues.Play("pump", Side(v, mask & ~c.Raised), 1f, Heft(v)); louder = true; }
                else if (c.Raised != 0) Cues.Play("valve", Side(v, c.Raised & ~mask), 0.85f, Heft(v));
                c.Raised = mask;
            }
            c.LastMove = Time.time;
            c.WatchUntil = Time.time + 3f;
            if (louder) Crowd.Look(v);
        }

        private static void Animate()
        {
            if (_cars.Count == 0) return;
            float dt = Time.deltaTime;
            _gone.Clear();
            foreach (var kv in _cars)
            {
                var c = kv.Value;
                if (c.V == null) { _gone.Add(kv.Key); continue; }
                if (c.Raised != 0 && !c.V.IsOccupied && c.V != _puppet) c.Raised = 0;
                float raise = Stages[Mathf.Max(1, StageOf(c.V)) - 1].Raise;
                bool still = c.Raised == 0;
                for (int i = 0; i < c.Drop.Length; i++)
                {
                    float want = (c.Raised & c.Corner[i]) != 0 ? raise : 0f;
                    if (Time.time < c.StretchUntil && (c.Bits & c.Corner[i]) != 0) want += HopStretch;
                    if (c.Drop[i] == want) continue;
                    still = false;
                    c.Drop[i] = Mathf.MoveTowards(c.Drop[i], want, dt * (want > c.Drop[i] ? RaiseSpeed : SinkSpeed));
                    ChassisApi.SetWheelDrop(c.V, i, c.Drop[i]);
                }
                Landing(c, dt);
                if (still && Time.time > c.WatchUntil) _gone.Add(kv.Key);
            }
            foreach (int id in _gone) _cars.Remove(id);
        }

        /// <summary>The heavier the car, the deeper its sounds.</summary>
        private static float Heft(LandVehicle v)
        {
            float mass = v.Rb != null ? v.Rb.mass : 1500f;
            return Mathf.Clamp(1.12f - (mass - 1000f) * 0.0001f, 0.82f, 1.12f) * (RideHeight.Giant(v) ? 0.86f : 1f);
        }

        /// <summary>The corners a move works on, so front and rear, left and right come from where they are.</summary>
        private static Vector3 Side(LandVehicle v, int mask)
        {
            Vector3 p = Vector3.zero;
            if ((mask & FL) != 0) p += new Vector3(-0.8f, 0f, 1.4f);
            if ((mask & FR) != 0) p += new Vector3(0.8f, 0f, 1.4f);
            if ((mask & RL) != 0) p += new Vector3(-0.8f, 0f, -1.4f);
            if ((mask & RR) != 0) p += new Vector3(0.8f, 0f, -1.4f);
            return v.transform.TransformPoint(p * 0.5f);
        }

        /// <summary>A car that was falling and stops: dust and the thud of the tyres.</summary>
        private static void Landing(Car c, float dt)
        {
            float y = c.V.transform.position.y;
            if (dt < 0.0001f) return;
            float speed = Mathf.Lerp(c.FallSpeed, (y - c.LastY) / dt, 0.5f);
            c.LastY = y;
            if (speed < -1.1f) c.Falling = true;
            else if (c.Falling && speed > -0.35f)
            {
                c.Falling = false;
                float hard = Mathf.Clamp01(-c.FallSpeed / 3.5f + 0.35f);
                foreach (var g in Install.Ground(c.V)) Puffs.Play("LandingDust", g, Vector3.forward, 2.6f, null, 0.6f + 0.4f * hard);
                Cues.Play("land", c.V.transform.position, 0.45f + 0.55f * hard, Heft(c.V));
                if (hard > 0.6f && RideHeight.Giant(c.V)) Cues.Play("land-heavy", c.V.transform.position, hard);
            }
            c.FallSpeed = speed;
        }

        internal static void Reset()
        {
            LetGo();
            foreach (var c in _cars.Values)
                if (c.V != null) for (int i = 0; i < c.Drop.Length; i++) if (c.Drop[i] != 0f) ChassisApi.SetWheelDrop(c.V, i, 0f);
            _cars.Clear();
            _car = -1;
            _sent = 0;
            _forcedUntil = -1f;
        }

        // ---- console ----------------------------------------------------------------------------------------------

        /// <summary>Takes a parked car for the console's moves; null gives it back.</summary>
        internal static string Puppet(LandVehicle v)
        {
            _puppet = v;
            return v == null ? "no puppet" : v.VehicleName + " moves without a driver, hydraulics stage " + StageOf(v);
        }

        /// <summary>Holds a side up for a while, or hops, without keys: "front", "rear", "left", "right", "hop".</summary>
        internal static string Force(string what, float seconds)
        {
            var lv = Worked();
            int stage = StageOf(lv);
            if (stage == 0) return "not driving a car with hydraulics";
            if (what == "hop") { Hop(lv, ShopNet.IdOf(lv), stage, _sent); return "hop"; }
            _forcedMask = what == "front" ? FL | FR : what == "rear" ? RL | RR : what == "left" ? FL | RL : what == "right" ? FR | RR : 0;
            _forcedUntil = Time.time + seconds;
            return what + " for " + seconds.ToString("F1") + " s";
        }

        internal static string Describe()
        {
            var lv = Worked();
            string s = "hydraulics: " + (lv == null ? "not driving" : "stage " + StageOf(lv) + ", raised " + _sent + ", keys " + (_held != null ? "held" : "free")) + "; key " + Prefs.HydraulicsKey + "; " + _cars.Count + " car(s) moving";
            if (lv != null && lv.Rb != null)
            {
                int g = 0;
                foreach (var w in lv.AllWheels()) if (w != null && w.wheelCollider.isGrounded) g++;
                s += "; y " + lv.transform.position.y.ToString("F3") + ", grounded " + g + ", pitch " + Mathf.DeltaAngle(0f, lv.transform.eulerAngles.x).ToString("F1") + ", roll " + Mathf.DeltaAngle(0f, lv.transform.eulerAngles.z).ToString("F1");
            }
            return s;
        }
    }
}
