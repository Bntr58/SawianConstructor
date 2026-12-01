using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CustomCharacters
{
    [HarmonyPatch(typeof(PreRunScript), "Start")]
    internal static class PreRunStartPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(PreRunScript __instance)
        {
            try
            {
                Menu.AddSlots(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Не удалось добавить слоты в меню: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(PreRunScript), "HandleCharacterSelect")]
    internal static class HandleCharacterSelectPatch
    {
        private static bool Prefix(PreRunScript __instance)
        {
            var pr = __instance;
            float dt = Time.unscaledDeltaTime * 5f;
            int n = Math.Min(pr.charImages.Count, Math.Min(pr.charInnerImages.Count, pr.charPodiums.Count));
            for (int i = 0; i < n; i++)
            {
                bool unlocked;
                if (i == 0) unlocked = true;
                else if (i >= Plugin.FirstCustomIndex)
                {
                    var c = Plugin.ByIndex(i);
                    if (c != null) unlocked = Menu.IsUnlocked(c);
                    else
                    {
                        var b = pr.charImages[i] ? pr.charImages[i].GetComponent<UnityEngine.UI.Button>() : null;
                        unlocked = b == null || b.interactable;
                    }
                }
                else unlocked = PlayerPrefs.GetInt("wonchar" + (i - 1)) > 0;

                var img = pr.charImages[i];
                var inner = pr.charInnerImages[i];
                var pod = pr.charPodiums[i];
                var mine = i >= Plugin.FirstCustomIndex ? Plugin.ByIndex(i) : null;
                Color tint = mine != null && mine.HasWarnings ? new Color(1f, 0.82f, 0.3f) : Color.white;
                if (mine != null && mine.IsBroken)
                {
                    bool sel = i == PreRunScript.characterSelected;
                    float pulse = sel ? Mathf.PingPong(Time.unscaledTime, 0.4f) : 0f;
                    if (img) img.color = Color.Lerp(img.color, new Color(0.75f + pulse * 0.6f, 0.15f, 0.15f), dt);
                    if (inner) inner.color = Color.Lerp(inner.color, new Color(0.12f, 0.02f, 0.02f), dt);
                    if (pod) pod.color = Color.Lerp(pod.color, new Color(1f, 0.2f, 0.2f, sel ? 0.25f : 0f), dt);
                    continue;
                }
                if (!unlocked)
                {
                    if (img) img.color = Color.Lerp(img.color, new Color(0.3f, 0.3f, 0.3f) * tint, dt);
                    if (inner) inner.color = Color.black;
                }
                else if (i == PreRunScript.characterSelected)
                {
                    if (img) img.color = Color.Lerp(img.color, Color.white * tint, dt);
                    if (inner) inner.color = Color.Lerp(inner.color, Color.white, dt);
                    float a = Mathf.PingPong(Time.unscaledTime * 0.5f, 0.5f);
                    if (pod) pod.color = Color.Lerp(pod.color, new Color(tint.r, tint.g, tint.b, a), dt);
                }
                else
                {
                    if (img) img.color = Color.Lerp(img.color, new Color(0.5f, 0.5f, 0.5f) * tint, dt);
                    if (inner) inner.color = Color.Lerp(inner.color, new Color(0.3f, 0.3f, 0.3f), dt);
                    if (pod) pod.color = Color.Lerp(pod.color, new Color(1f, 1f, 1f, 0f), dt);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Locale), nameof(Locale.GetString))]
    internal static class GetStringPatch
    {
        private static string Orig(string key) =>
            Locale.currentLang?.other != null && Locale.currentLang.other.TryGetValue(key, out var v) ? v : key;

        private static bool Prefix(string str, int type, ref string __result)
        {
            if (type == 3 && Plugin.Active != null && str != null)
            {
                string key = str == "strength" ? "STR.name" : str == "strengthdsc" ? "STR.desc"
                           : str == "resilience" ? "RES.name" : str == "resiliencedsc" ? "RES.desc"
                           : str == "intelligence" ? "INT.name" : str == "intelligencedsc" ? "INT.desc" : null;
                if (key != null)
                {
                    string v = Plugin.Active.GetSkillText(key, Orig(str));
                    if (str == "resiliencedsc" && CustomSkills.Any && !SkillPanel.Working)
                    {
                        bool compact = CustomSkills.Active.Count > 3;
                        v += "\n";
                        foreach (var s in CustomSkills.Active)
                            v += compact
                                ? $"\n{CustomSkills.Name(s.Def)}: {s.Level} ({s.Exp:0}/{s.Max})"
                                : $"\n\n{CustomSkills.Name(s.Def)}: {s.Level} ({s.Exp:0}/{s.Max})\n{CustomSkills.Desc(s.Def)}";
                    }
                    __result = v;
                    return false;
                }
            }
            if (type != 3 || str == null || !str.StartsWith("char")) return true;
            foreach (var c in Plugin.Characters)
            {
                string p = "char" + c.Index;
                if (!str.StartsWith(p)) continue;
                string field = str.Substring(p.Length);
                if (field != "name" && field != "desc" && field != "quirks") continue;
                if (c.IsBroken)
                {
                    bool ru = CustomCharacter.IsRussian();
                    __result = field == "name"
                        ? $"<color=#ff5555>[{(ru ? "ОШИБКА" : "ERROR")}] \"{c.FolderName}\"</color>"
                        : field == "desc"
                            ? $"<color=#ff7777>{c.Error}</color>"
                            : (ru ? $"Пак заблокирован, играть им нельзя.\nПапка: {c.Folder}\nИсправь ошибку и перезапусти игру. Подробности — в BepInEx/LogOutput.log."
                                  : $"This pack is blocked and can't be played.\nFolder: {c.Folder}\nFix the error and restart the game. Details are in BepInEx/LogOutput.log.");
                    return false;
                }
                __result = c.GetMenuText(field) ?? Locale.GetOther("char" + c.BaseType + field);
                if (field == "quirks" && c.HasWarnings)
                    __result += $"\n\n<color=#ffd24d>[!] {c.Warning.Replace("\n", "\n[!] ")}</color>";
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Skills), nameof(Skills.BaseSkills))]
    internal static class BaseSkillsPatch
    {
        private static bool Prefix(int chr, ref int[] __result)
        {
            var c = Plugin.ByIndex(chr);
            if (c == null) return true;
            __result = c.IsBroken || c.Stats == null ? new int[3] : (int[])c.Stats.Clone();
            return false;
        }
    }

    [HarmonyPatch(typeof(Skills), nameof(Skills.BaseMultipliers))]
    internal static class BaseMultipliersPatch
    {
        private static bool Prefix(int chr, ref float[] __result)
        {
            var c = Plugin.ByIndex(chr);
            if (c == null) return true;
            __result = c.IsBroken || c.GainMults == null ? new float[3] : (float[])c.GainMults.Clone();
            return false;
        }
    }

    [HarmonyPatch(typeof(PreRunScript), nameof(PreRunScript.StartRun))]
    internal static class StartRunPatch
    {
        private static bool Prefix()
        {
            var c = PreRunScript.characterSelected >= Plugin.FirstCustomIndex ? Plugin.ByIndex(PreRunScript.characterSelected) : null;
            if (c == null || !c.IsBroken) return true;
            PlayerCamera.PlayUISound("click", 0.5f);
            Plugin.Log.LogWarning($"[{c.FolderName}] старт заблокирован: {c.ErrorRu}");
            return false;
        }
    }

    [HarmonyPatch(typeof(Skills), nameof(Skills.Setup))]
    internal static class SkillsSetupPatch
    {
        private static void Prefix(ref int chr)
        {
            if (Plugin.Spawning != null) chr = Plugin.Spawning.Index;
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.SpawnCharacter))]
    internal static class SpawnCharacterPatch
    {
        private static bool Prefix(int chr, ref GameObject __result)
        {
            CustomCharacter c = null;
            if (chr >= Plugin.FirstCustomIndex) c = Plugin.ByIndex(chr);
            if (c != null && c.IsBroken) c = null;
            else if (SaveSystem.loadedRun)
            {
                var saved = Plugin.ById(PlayerPrefs.GetString(SaveGamePatch.Key, ""));
                if (saved != null && saved.BaseType == chr) c = saved;
            }

            Plugin.Active = c;
            if (c == null)
            {
                if (chr >= Plugin.FirstCustomIndex)
                    Plugin.Log.LogInfo($"Персонаж #{chr} не из паков конструктора — оставляю его игре/другому моду");
                return true;
            }

            CustomSkills.Init(c);
            Plugin.Spawning = c;
            try
            {
                __result = Utils.Create("Special/Characters/" + c.BasePrefab, Vector2.zero, 0f);
            }
            finally
            {
                Plugin.Spawning = null;
            }
            try { c.ApplyToSpawned(__result); }
            catch (Exception e) { Plugin.Log.LogError($"[{c.Id}] ошибка при настройке персонажа: {e}"); }
            Plugin.Log.LogInfo($"[{c.Id}] заспавнен");
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "Awake")]
    internal static class PlayerCameraAwakePatch
    {
        private static void Postfix()
        {
            if (Plugin.Active != null) PlayerPrefs.SetInt("lastchar", Plugin.Active.BaseType);
            else if (PlayerPrefs.GetInt("lastchar") >= Plugin.FirstCustomIndex) PlayerPrefs.SetInt("lastchar", 0);
            PlayerPrefs.SetString(MenuArt.LastPackKey, Plugin.Active?.Id ?? "");
        }
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.SaveGame))]
    internal static class SaveGamePatch
    {
        public const string Key = "customchar_saved";

        private static void Postfix()
        {
            PlayerPrefs.SetString(Key, Plugin.Active?.Id ?? "");
            CustomSkills.Save();
        }
    }

    [HarmonyPatch(typeof(Locale), nameof(Locale.GetCharacter), new[] { typeof(string), typeof(int) })]
    internal static class GetCharacterPatch
    {
        private static bool Prefix(string str, int chr, ref List<string> __result)
        {
            var c = Plugin.Active;
            if (c == null || chr != c.BaseType || TraderGuard.Depth > 0) return true;
            var lines = c.GetLines(str);
            if (lines == null) return true;
            __result = lines;
            return false;
        }
    }

    [HarmonyPatch(typeof(Locale), nameof(Locale.GetCharacter), new[] { typeof(string), typeof(int), typeof(int) })]
    internal static class GetCharacterIndexPatch
    {
        private static bool Prefix(string str, int chr, int index, ref string __result)
        {
            var c = Plugin.Active;
            if (c == null || chr != c.BaseType || TraderGuard.Depth > 0 || index < 0) return true;
            var lines = c.GetLines(str);
            if (lines == null || index >= lines.Count) return true;
            __result = lines[index];
            return false;
        }
    }

    [HarmonyPatch]
    internal static class TraderGuard
    {
        [ThreadStatic] public static int Depth;

        private static IEnumerable<MethodBase> TargetMethods() =>
            typeof(TraderScript)
                .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsAbstract && !m.IsGenericMethodDefinition && m.GetMethodBody() != null)
                .Cast<MethodBase>();

        private static void Prefix() => Depth++;

        private static Exception Finalizer(Exception __exception)
        {
            Depth--;
            return __exception;
        }
    }
}
