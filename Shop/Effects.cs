using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.UI;

namespace MarcosBodyshop.Shop
{
    /// <summary>The fade around opening, and the cash sound.</summary>
    internal static class Effects
    {
        internal static void FadeOut(float seconds)
        {
            try { Singleton<BlackOverlay>.Instance?.Open(seconds, null); }
            catch (Exception e) { Core.Log.Warning("[Fx] the fade to black failed - no fade: " + e.Message); }
        }

        internal static void FadeIn(float seconds)
        {
            try { Singleton<BlackOverlay>.Instance?.Close(seconds, null); }
            catch (Exception e) { Core.Log.Warning("[Fx] the fade back failed: " + e.Message); }
        }

        internal static void Cash()
        {
            try { NetworkSingleton<MoneyManager>.Instance?.PlayCashSound(); }
            catch (Exception e) { Core.Log.Warning("[Fx] the cash sound failed: " + e.Message); }
        }
    }

    /// <summary>A line in the game's notification list, for answers that come without a dialogue.</summary>
    internal static class Hud
    {
        internal static void Notify(string text)
        {
            try
            {
                var nm = Singleton<NotificationsManager>.Instance;
                if (nm == null) { Core.Log.Warning("[Hud] no notification list - '" + text + "' not shown."); return; }
                nm.SendNotification("Marco's Bodyshop", text, null, 5f, true);
                Core.Log.Msg("[Hud] notified: " + text);
            }
            catch (Exception e) { Core.Log.Warning("[Hud] the notification '" + text + "' failed: " + e.Message); }
        }
    }
}
