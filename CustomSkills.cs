using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    /// <summary>
    /// Описание своего навыка из character.json:
    /// {
    ///   "id": "MRES", "level": 16, "gainMultiplier": 1.5, "color": "#77bdf7",
    ///   "effects": [ "painTolerance", "handShake" ],      // здесь вместо STR/RES берётся этот навык
    ///   "xpFrom":  { "pain": 1.0, "traderDeath": 1.0 },    // опыт отсюда идёт этому навыку (вместо STR/RES)
    ///   "xpAlso":  { "jump": 0.5 }                          // опыт отсюда идёт и сюда, и как обычно
    /// }
    /// Название и описание — в ru.json/en.json: "skills": { "MRES.name": "...", "MRES.desc": "..." }.
    /// </summary>
    public class SkillDef
    {
        public string Id;
        public int Level = 10;
        public float GainMultiplier = 1f;
        public string Color = "#ffffff";
        /// <summary>Дописывать в подсказку «Влияет на: … / Опыт за: …» автоматически.</summary>
        public bool AutoDescription = true;
        public HashSet<int> Effects = new HashSet<int>();
        public Dictionary<int, float> XpFrom = new Dictionary<int, float>();
        public Dictionary<int, float> XpAlso = new Dictionary<int, float>();

        public static SkillDef Parse(JObject j, CustomCharacter owner)
        {
            var d = new SkillDef
            {
                Id = ((string)j["id"] ?? "").Trim(),
                Level = (int?)j["level"] ?? 10,
                GainMultiplier = (float?)j["gainMultiplier"] ?? 1f,
                Color = (string)j["color"] ?? "#ffffff",
                AutoDescription = (bool?)j["autoDescription"] ?? true,
            };
            if (string.IsNullOrEmpty(d.Id))
            {
                owner.AddError("У навыка в \"skills\" нет \"id\".", "A skill in \"skills\" has no \"id\".");
                return null;
            }
            if (d.Id is "STR" or "RES" or "INT" or "PRES")
            {
                owner.AddError($"Навык не может называться «{d.Id}» — это имя игрового навыка.", $"A skill can't be named \"{d.Id}\" — that's a built-in skill.");
                return null;
            }

            int HookIndex(string name, SkillHooks.Kind kind)
            {
                var h = SkillHooks.ById(name);
                bool ok(SkillHooks.Hook x) => x.Kind == kind || (kind == SkillHooks.Kind.Effect && x.Kind == SkillHooks.Kind.Level);
                if (h == null || !ok(h))
                {
                    string list = string.Join(", ", SkillHooks.All.Where(ok).Select(x => x.Id));
                    owner.AddError($"Навык {d.Id}: неизвестный {(kind == SkillHooks.Kind.Effect ? "эффект" : "источник опыта")} «{name}». Доступны: {list}",
                                   $"Skill {d.Id}: unknown {(kind == SkillHooks.Kind.Effect ? "effect" : "xp source")} \"{name}\". Available: {list}");
                    return -1;
                }
                return h.Index;
            }

            // effects: массив имён или { "имя": true }
            if (j["effects"] is JArray ea)
                foreach (var t in ea) { int i = HookIndex((string)t, SkillHooks.Kind.Effect); if (i >= 0) d.Effects.Add(i); }
            else if (j["effects"] is JObject eo)
                foreach (var p in eo.Properties()) { int i = HookIndex(p.Name, SkillHooks.Kind.Effect); if (i >= 0) d.Effects.Add(i); }

            void Xp(string key, Dictionary<int, float> into)
            {
                if (j[key] is JObject o)
                    foreach (var p in o.Properties()) { int i = HookIndex(p.Name, SkillHooks.Kind.Xp); if (i >= 0) into[i] = (float?)p.Value ?? 1f; }
                else if (j[key] is JArray a)
                    foreach (var t in a) { int i = HookIndex((string)t, SkillHooks.Kind.Xp); if (i >= 0) into[i] = 1f; }
            }
            Xp("xpFrom", d.XpFrom);
            Xp("xpAlso", d.XpAlso);
            return d;
        }
    }

    /// <summary>Уровень и опыт своего навыка в текущем забеге.</summary>
    public class SkillState
    {
        public SkillDef Def;
        public int Level;
        public float Exp;
        public int Min, Max;

        public void UpdateBounds()
        {
            Min = Skills.GetExperienceForLevel(Level);
            Max = Skills.GetExperienceForLevel(Level + 1);
        }
    }

    /// <summary>Свои навыки активного персонажа: уровни, опыт, сохранение, тексты.</summary>
    public static class CustomSkills
    {
        private const string SaveKey = "sawian_skills";
        private const string LegacyMresKey = "customchar_mres"; // старое сохранение Манчкина

        public static readonly List<SkillState> Active = new List<SkillState>();
        private static readonly Dictionary<int, SkillState> effectOwner = new Dictionary<int, SkillState>();

        public static bool Any => Active.Count > 0;

        public static void Init(CustomCharacter c)
        {
            Active.Clear();
            effectOwner.Clear();
            if (c?.Skills == null) return;
            foreach (var d in c.Skills)
            {
                var s = new SkillState { Def = d, Level = d.Level };
                s.UpdateBounds();
                s.Exp = s.Min;
                Active.Add(s);
                foreach (int h in d.Effects) effectOwner[h] = s; // если два навыка взяли один хук — побеждает последний
            }
        }

        public static SkillState EffectOwner(int hook) => effectOwner.TryGetValue(hook, out var s) ? s : null;

        public static SkillState ById(string id) => Active.FirstOrDefault(s => s.Def.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

        /// <summary>Опыт из хука: раздаём своим навыкам. true — опыт забран целиком, игровому навыку не идёт.</summary>
        public static bool RouteXp(int hook, float xp)
        {
            bool taken = false;
            foreach (var s in Active)
            {
                if (s.Def.XpFrom.TryGetValue(hook, out float m)) { Add(s, xp * m); taken = true; }
                else if (s.Def.XpAlso.TryGetValue(hook, out float m2)) Add(s, xp * m2);
            }
            return taken;
        }

        private static void Add(SkillState s, float xp)
        {
            s.Exp += xp * Skills.xpGainMult * s.Def.GainMultiplier;
            int old = s.Level;
            while (s.Exp >= s.Max) { s.Level++; s.UpdateBounds(); }
            if (s.Level == old || PlayerCamera.main == null) return;
            PlayerCamera.main.DoAlert(Locale.GetOther("skillup").Replace("<>", Name(s.Def).ToLower())
                .Replace("<1>", old.ToString()).Replace("<2>", s.Level.ToString()));
            Sound.Play("music/levelup", Vector2.zero, twoDimensional: true, pitchShift: false, null, 1f, 1f, noReverb: true, ignoreMixer: true);
        }

        // ---------- тексты ----------

        public static string Name(SkillDef d) =>
            Plugin.Active?.GetSkillText(d.Id + ".name", null) ?? $"<color={d.Color}>{d.Id}</color>";

        public static string Desc(SkillDef d)
        {
            string text = Plugin.Active?.GetSkillText(d.Id + ".desc", "") ?? "";
            if (!d.AutoDescription) return text;
            // авто-подсказка: на что влияет и откуда опыт
            bool ru = CustomCharacter.IsRussian();
            var eff = d.Effects.Select(i => ru ? SkillHooks.All[i].DescRu : SkillHooks.All[i].DescEn).ToList();
            var xp = d.XpFrom.Keys.Concat(d.XpAlso.Keys).Distinct().Select(i => ru ? SkillHooks.All[i].DescRu : SkillHooks.All[i].DescEn).ToList();
            if (eff.Count > 0) text += (text.Length > 0 ? "\n\n" : "") + (ru ? "Влияет на: " : "Affects: ") + string.Join(", ", eff) + ".";
            if (xp.Count > 0) text += "\n" + (ru ? "Опыт за: " : "XP from: ") + string.Join(", ", xp) + ".";
            return text;
        }

        // ---------- сохранение ----------

        public static void Save()
        {
            if (Plugin.Active == null || !Any) return;
            var o = new JObject { ["char"] = Plugin.Active.Id };
            var sk = new JObject();
            foreach (var s in Active) sk[s.Def.Id] = new JArray(s.Level, s.Exp);
            o["skills"] = sk;
            PlayerPrefs.SetString(SaveKey, o.ToString(Newtonsoft.Json.Formatting.None));
        }

        public static void Load()
        {
            if (Plugin.Active == null || !Any) return;
            try
            {
                string raw = PlayerPrefs.GetString(SaveKey, "");
                if (!string.IsNullOrEmpty(raw))
                {
                    var o = JObject.Parse(raw);
                    if ((string)o["char"] != Plugin.Active.Id) return;
                    foreach (var p in ((JObject)o["skills"]).Properties())
                    {
                        var s = ById(p.Name);
                        if (s == null || !(p.Value is JArray a) || a.Count < 2) continue;
                        s.Level = (int)a[0];
                        s.UpdateBounds();
                        s.Exp = (float)a[1];
                    }
                    Plugin.Log.LogInfo($"[{Plugin.Active.Id}] свои навыки из сохранения: {string.Join(", ", Active.Select(s => s.Def.Id + " " + s.Level))}");
                    return;
                }
                // старое сохранение: "munchkin;уровень;опыт" для MRES
                string[] p2 = PlayerPrefs.GetString(LegacyMresKey, "").Split(';');
                var m = ById("MRES");
                if (m != null && p2.Length == 3 && p2[0] == Plugin.Active.Id &&
                    int.TryParse(p2[1], out int lvl) && float.TryParse(p2[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float xp))
                {
                    m.Level = lvl; m.UpdateBounds(); m.Exp = xp;
                    Plugin.Log.LogInfo($"[{Plugin.Active.Id}] MRES из старого сохранения: {lvl}");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Не удалось загрузить свои навыки: " + e.Message);
            }
        }

        /// <summary>Строка статов в меню выбора. Шаблон menuStats из языкового файла: {STR} {RES} {INT} {&lt;id&gt;}.</summary>
        public static string MenuStats(CustomCharacter c)
        {
            string tpl = c.GetSkillText("menuStats", null);
            if (tpl == null)
            {
                if (c.Skills.Count <= 2)
                {
                    tpl = "[STR] {STR}\n[RES] {RES}\n[INT] {INT}";
                    foreach (var d in c.Skills) tpl += $"\n<color={d.Color}>[{d.Id}] {{{d.Id}}}</color>";
                }
                else
                {
                    // много навыков: игровые в одну строку, свои — сплошным текстом с переносом
                    tpl = "[STR] {STR}   [RES] {RES}   [INT] {INT}\n<size=85%>" +
                          string.Join("   ", c.Skills.Select(d => $"<color={d.Color}>[{d.Id}] {{{d.Id}}}</color>")) + "</size>";
                }
            }
            tpl = tpl.Replace("{STR}", c.Stats[0].ToString())
                     .Replace("{RES}", c.Stats[1].ToString())
                     .Replace("{PRES}", c.Stats[1].ToString())
                     .Replace("{INT}", c.Stats[2].ToString())
                     .Replace("\\n", "\n");
            foreach (var d in c.Skills) tpl = tpl.Replace("{" + d.Id + "}", d.Level.ToString());
            return tpl;
        }
    }
}
