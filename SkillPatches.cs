using HarmonyLib;

namespace CustomCharacters
{
    /// <summary>Панель навыков: выгрузка шаблона, своя панель со строками своих навыков.</summary>
    [HarmonyPatch(typeof(WoundView), "UpdateSkillUI")]
    internal static class SkillUIPatch
    {
        private static void Postfix(WoundView __instance)
        {
            PanelDump.TryDump(__instance);
            if (Plugin.Active == null || __instance.skillTexts == null || __instance.skillTexts.Length < 12) return;
            SkillPanel.TryBuild(__instance);
            SkillPanel.Update(__instance);
        }
    }

    /// <summary>Меню выбора: строка статов (STR/RES/INT + свои навыки, или шаблон menuStats).</summary>
    [HarmonyPatch(typeof(PreRunScript), "UpdateCharacterText")]
    internal static class MenuStatsPatch
    {
        private static void Postfix(PreRunScript __instance)
        {
            var c = PreRunScript.characterSelected >= Plugin.FirstCustomIndex ? Plugin.ByIndex(PreRunScript.characterSelected) : null;
            if (c == null) return;
            if (c.IsBroken) { __instance.charSelectStats.text = "<color=#ff5555>[STR] —\n[RES] —\n[INT] —</color>"; return; }
            if (c.Skills.Count == 0 && c.GetSkillText("menuStats", null) == null) return;
            __instance.charSelectStats.enableWordWrapping = true; // длинная строка навыков переносится
            __instance.charSelectStats.text = CustomSkills.MenuStats(c);
        }
    }

    /// <summary>Загрузка забега: восстанавливаем уровни своих навыков.</summary>
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.TryLoadGame))]
    internal static class LoadSkillsPatch
    {
        private static void Postfix()
        {
            if (SaveSystem.loadedRun) CustomSkills.Load();
        }
    }
}
