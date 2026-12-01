using HarmonyLib;
using UnityEngine;

namespace CustomCharacters
{
    [HarmonyPatch(typeof(Skills), nameof(Skills.AddExp))]
    internal static class HiddenStatAlerts
    {
        internal static bool Silent;

        private static void Prefix(Skills __instance, int stat)
        {
            var c = Plugin.Active;
            var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            Silent = c != null && body != null && body.skills == __instance && c.HiddenStats.Contains(stat > 2 ? 2 : stat);
        }

        private static void Postfix() => Silent = false;
    }

    [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.DoAlert))]
    internal static class HiddenStatAlertText
    {
        private static bool Prefix() => !HiddenStatAlerts.Silent;
    }

    [HarmonyPatch(typeof(Sound), nameof(Sound.Play), typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool))]
    internal static class HiddenStatAlertSound
    {
        private static bool Prefix(string clip) => !(HiddenStatAlerts.Silent && clip == "music/levelup");
    }
}
