using System;
using HarmonyLib;
using Il2CppScheduleOne.Vehicles;
using WheelList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Vehicles.Wheel>;

namespace MarcosBodyshop
{
    /// <summary>What game versions name differently on a car.</summary>
    internal static class Cars
    {
        private static Func<LandVehicle, WheelList> _wheels;

        private static WheelList _none;

        /// <summary>
        /// The car's wheels. 0.4.7 has them as a field "wheels", 0.4.8 as a property "Wheels"; one DLL runs on both. Under
        /// a third name the list is empty: ride heights and hydraulics are off then, and the log says so once.
        /// </summary>
        internal static WheelList AllWheels(this LandVehicle v)
        {
            if (_wheels != null) return _wheels(v);
            if (_none != null) return _none;
            var p = AccessTools.Property(typeof(LandVehicle), "Wheels") ?? AccessTools.Property(typeof(LandVehicle), "wheels");
            if (p != null && p.PropertyType == typeof(WheelList))
            {
                _wheels = (Func<LandVehicle, WheelList>)Delegate.CreateDelegate(typeof(Func<LandVehicle, WheelList>), p.GetMethod);
                return _wheels(v);
            }
            Core.Log.Warning("[Cars] this game version names a car's wheels differently - ride heights, hydraulics and the wheel effects are off.");
            return _none = new WheelList();
        }
    }
}