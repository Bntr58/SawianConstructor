using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class SkillDef
    {
        public string Id;
        public int Level = 10;
        public float GainMultiplier = 1f;
        public string Color = "#ffffff";
        public bool AutoDescription = true;
        public HashSet<int> Effects = new HashSet<int>();
        public Dictionary<int, float> XpFrom = new Dictionary<int, float>();
        public Dictionary<int, float> XpAlso = new Dictionary<int, float>();
        public List<int> Replaces = new List<int>();
        public bool Hidden;

        public static SkillDef Parse(JObject j, CustomCharacter owner)
        {
            var d = new SkillDef
            {
                Id = ((string)j["id"] ?? "").Trim(),
                Level = (int?)j["level"] ?? 10,
                GainMultiplier = (float?)j["gain"] ?? (float?)j["gainMultiplier"] ?? 1f,
                Hidden = (bool?)j["hidden"] ?? false,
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

            var rep = j["replaces"];
            var repList = rep is JArray ra ? ra.Select(t => (string)t).ToList() : rep != null ? new List<string> { (string)rep } : new List<string>();
            foreach (var r in repList)
            {
                int idx = CustomCharacter.VanillaIndex(r);
                if (idx < 0)
                    owner.AddError($"Стат {d.Id}: \"replaces\" может быть STR, RES или INT, а не «{r}».",
                                   $"Stat {d.Id}: \"replaces\" must be STR, RES or INT, not \"{r}\".");
                else if (!d.Replaces.Contains(idx)) d.Replaces.Add(idx);
            }
            return d;
        }
    }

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

    public static class CustomSkills
    {
        private const string SaveKey = "sawian_skills";
        private const string LegacyMresKey = "customchar_mres";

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
                foreach (int h in d.Effects) effectOwner[h] = s;
            }
        }

        public static SkillState EffectOwner(int hook) => effectOwner.TryGetValue(hook, out var s) ? s : null;

        public static SkillState ById(string id) => Active.FirstOrDefault(s => s.Def.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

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

        public static string Name(SkillDef d) =>
            Plugin.Active?.GetSkillText(d.Id + ".name", null) ?? $"<color={d.Color}>{d.Id}</color>";

        public static string Desc(SkillDef d)
        {
            string text = Plugin.Active?.GetSkillText(d.Id + ".desc", "") ?? "";
            if (!d.AutoDescription) return text;
            bool ru = CustomCharacter.IsRussian();
            var eff = d.Effects.Select(i => ru ? SkillHooks.All[i].DescRu : SkillHooks.All[i].DescEn).ToList();
            var xp = d.XpFrom.Keys.Concat(d.XpAlso.Keys).Distinct().Select(i => ru ? SkillHooks.All[i].DescRu : SkillHooks.All[i].DescEn).ToList();
            if (eff.Count > 0) text += (text.Length > 0 ? "\n\n" : "") + (ru ? "Влияет на: " : "Affects: ") + string.Join(", ", eff) + ".";
            if (xp.Count > 0) text += "\n" + (ru ? "Опыт за: " : "XP from: ") + string.Join(", ", xp) + ".";
            return text;
        }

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

        public static string MenuStats(CustomCharacter c)
        {
            string tpl = c.GetSkillText("menuStats", null);
            if (tpl == null)
            {
                var parts = (c.SkillPanelRows ?? CustomCharacter.VanillaIds).Select(id =>
                {
                    var d = c.Skills.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    return d == null ? $"[{id}] {{{id}}}" : $"<color={d.Color}>[{d.Id}] {{{d.Id}}}</color>";
                }).ToList();
                if (parts.Count <= 4) tpl = string.Join("\n", parts);
                else
                {
                    var lines = new List<string>();
                    for (int i = 0; i < parts.Count; i += 3) lines.Add(string.Join("   ", parts.Skip(i).Take(3)));
                    tpl = "<size=85%>" + string.Join("\n", lines) + "</size>";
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
