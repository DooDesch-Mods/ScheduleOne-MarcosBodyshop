using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Vehicles;
using MarcosBodyshop.Fx;
using MarcosBodyshop.Net;
using UnityEngine;

namespace MarcosBodyshop.Builtin
{
    /// <summary>
    /// The nitro's sound, on every machine and on the same host on/off as the flames (<see cref="Flames.OnNitro"/>):
    /// on ignites and lets the flame roar at the car's exhaust, off closes the valve and lets the exhaust pop.
    /// </summary>
    internal static class NitroSound
    {
        private sealed class Car { internal LandVehicle V; internal Voice Roar; }

        private static readonly Dictionary<int, Car> _cars = new Dictionary<int, Car>();
        private static readonly List<int> _gone = new List<int>();

        /// <summary>Everyone: the car's nitro went on or off.</summary>
        internal static void Set(int vehicle, bool on)
        {
            if (on == _cars.ContainsKey(vehicle)) return;
            try
            {
                if (on)
                {
                    var v = ShopNet.VehicleById(vehicle);
                    if (v == null) { Core.Log.Warning("[NitroSound] net " + vehicle + " is not here - no nitro sound."); return; }
                    Func<Vector3> at = Exhaust(vehicle, v);
                    Cues.Play("nitro-on", at(), 1f, 1f, 0f, at);
                    _cars[vehicle] = new Car { V = v, Roar = Cues.Play("nitro-roar", at(), 1f, 1f, 0f, at) };
                }
                else
                {
                    var c = _cars[vehicle];
                    _cars.Remove(vehicle);
                    Cues.Stop(c.Roar, 0.2f);
                    if (c.V != null) { var at = Exhaust(vehicle, c.V); Cues.Play("nitro-off", at(), 1f, 1f, 0f, at); }
                }
                Core.Log.Msg("[NitroSound] sound " + (on ? "on" : "off") + " for net " + vehicle + ".");
            }
            catch (Exception e) { Core.Log.Error("[NitroSound] the nitro sound of net " + vehicle + " failed: " + e); }
        }

        private static Func<Vector3> Exhaust(int vehicle, LandVehicle v)
        {
            Vector3 local = Flames.TryExhaust(vehicle, out var found) ? found : Vector3.zero, last = v.transform.TransformPoint(local);
            return () => v != null ? last = v.transform.TransformPoint(local) : last;
        }

        /// <summary>A car that is gone takes its roar with it.</summary>
        internal static void Tick()
        {
            if (_cars.Count == 0) return;
            _gone.Clear();
            foreach (var kv in _cars) if (kv.Value.V == null) _gone.Add(kv.Key);
            foreach (int id in _gone)
            {
                Cues.Stop(_cars[id].Roar);
                _cars.Remove(id);
                Core.Log.Msg("[NitroSound] net " + id + " is gone - its nitro sound went with it.");
            }
        }

        internal static string Describe() => "nitro sound on " + _cars.Count + " car(s)";

        /// <summary>Leaving the world: every car's sound ends.</summary>
        internal static void Reset()
        {
            foreach (var c in _cars.Values) Cues.Stop(c.Roar);
            _cars.Clear();
        }
    }
}
