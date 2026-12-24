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

        /// <summary>The car's wheels. 0.4.7 has them as a field "wheels", 0.4.8 as a property "Wheels"; one DLL runs on both.</summary>
        internal static WheelList AllWheels(this LandVehicle v)
        {
            if (_wheels == null)
            {
                var p = AccessTools.Property(typeof(LandVehicle), "Wheels") ?? AccessTools.Property(typeof(LandVehicle), "wheels")
                    ?? throw new MissingMemberException("LandVehicle has no wheels in this game version");
                _wheels = (Func<LandVehicle, WheelList>)Delegate.CreateDelegate(typeof(Func<LandVehicle, WheelList>), p.GetMethod);
            }
            return _wheels(v);
        }
    }
}