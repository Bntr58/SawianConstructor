using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace CustomCharacters
{
    internal static class StatsParser
    {
        private static readonly HashSet<string> VanillaKeys = new HashSet<string> { "level", "gain", "gainMultiplier", "hidden" };
        private static readonly HashSet<string> CustomKeys = new HashSet<string>
            { "level", "gain", "gainMultiplier", "hidden", "color", "effects", "xpFrom", "xpAlso", "replaces", "autoDescription" };

        public static void Parse(CustomCharacter c, JObject j, JObject st, int[] vanilla, int baseType)
        {
            float[] baseGain = global::Skills.BaseMultipliers(baseType);
            c.Stats = (int[])vanilla.Clone();
            c.GainMults = (float[])baseGain.Clone();

            foreach (var old in new[] { "skills", "gainMultipliers", "skillPanelRows" })
                if (j[old] != null)
                    c.AddError($"\"{old}\" не нужен: всё про статы описывается в \"stats\" (см. гайд, раздел 9).",
                               $"\"{old}\" isn't needed: everything about stats goes into \"stats\" (see the guide, section 9).");

            var rows = new List<string>();
            var mentioned = new HashSet<int>();
            foreach (var p in st.Properties())
            {
                string id = p.Name.Trim();
                int v = CustomCharacter.VanillaIndex(id);
                if (v >= 0)
                {
                    if (!mentioned.Add(v))
                    {
                        c.AddError($"Стат {CustomCharacter.VanillaIds[v]} указан в \"stats\" дважды.", $"Stat {CustomCharacter.VanillaIds[v]} is listed in \"stats\" twice.");
                        continue;
                    }
                    if (p.Value.Type == JTokenType.Integer) c.Stats[v] = (int)p.Value;
                    else if (p.Value is JObject vo)
                    {
                        CheckKeys(c, id, vo, VanillaKeys);
                        c.Stats[v] = (int?)vo["level"] ?? vanilla[v];
                        c.GainMults[v] = (float?)vo["gain"] ?? (float?)vo["gainMultiplier"] ?? baseGain[v];
                        if ((bool?)vo["hidden"] ?? false) c.HiddenStats.Add(v);
                    }
                    else
                    {
                        c.AddError($"Стат {id}: нужно число или {{ ... }}.", $"Stat {id}: expected a number or {{ ... }}.");
                        continue;
                    }
                    if (!c.HiddenStats.Contains(v)) rows.Add(CustomCharacter.VanillaIds[v]);
                    continue;
                }

                if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z][A-Za-z0-9_]*$"))
                {
                    c.AddError($"Имя стата «{id}»: только латиница, цифры и _, начинается с буквы.",
                               $"Stat name \"{id}\": Latin letters, digits and _ only, starting with a letter.");
                    continue;
                }
                JObject so;
                if (p.Value.Type == JTokenType.Integer) so = new JObject { ["level"] = (int)p.Value };
                else if (p.Value is JObject o) { CheckKeys(c, id, o, CustomKeys); so = (JObject)o.DeepClone(); }
                else
                {
                    c.AddError($"Стат {id}: нужно число или {{ ... }}.", $"Stat {id}: expected a number or {{ ... }}.");
                    continue;
                }
                so["id"] = id;
                var d = SkillDef.Parse(so, c);
                if (d == null) continue;
                if (c.Skills.Any(x => x.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    c.AddError($"Стат «{d.Id}» указан дважды.", $"Stat \"{d.Id}\" is listed twice.");
                    continue;
                }
                c.Skills.Add(d);
                if (!d.Hidden) rows.Add(d.Id.ToUpperInvariant());
            }

            for (int v = 0; v < 3; v++)
                if (!mentioned.Contains(v)) c.HiddenStats.Add(v);
            if (!mentioned.Contains(2))
                c.AddWarning($"Стат INT обязателен: он добавлен скрытым, уровень и рост как у {c.BasePrefab}.",
                             $"The INT stat is required: it was added hidden, with {c.BasePrefab}'s level and growth.");
            c.SkillPanelRows = rows.ToArray();
        }

        private static void CheckKeys(CustomCharacter c, string id, JObject o, HashSet<string> allowed)
        {
            foreach (var p in o.Properties())
                if (!allowed.Contains(p.Name))
                    c.AddError($"Стат {id}: неизвестное поле «{p.Name}». Можно: {string.Join(", ", allowed.Where(k => k != "gainMultiplier"))}.",
                               $"Stat {id}: unknown field \"{p.Name}\". Allowed: {string.Join(", ", allowed.Where(k => k != "gainMultiplier"))}.");
        }

        public static void Resolve(CustomCharacter c)
        {
            var explicitEffect = new Dictionary<int, SkillDef>();
            foreach (var d in c.Skills)
                foreach (int h in d.Effects)
                {
                    if (explicitEffect.TryGetValue(h, out var other))
                        c.AddError($"Эффект «{SkillHooks.All[h].Id}» забирают сразу {other.Id} и {d.Id}. У эффекта может быть только один стат.",
                                   $"Effect \"{SkillHooks.All[h].Id}\" is taken by both {other.Id} and {d.Id}. An effect can belong to one stat only.");
                    else explicitEffect[h] = d;
                }

            var explicitXp = new Dictionary<int, SkillDef>();
            foreach (var d in c.Skills)
                foreach (int h in d.XpFrom.Keys)
                {
                    if (explicitXp.TryGetValue(h, out var other))
                        c.AddError($"Опыт «{SkillHooks.All[h].Id}» забирают через xpFrom сразу {other.Id} и {d.Id}. Чтобы делить опыт, второму пропиши его в xpAlso.",
                                   $"XP source \"{SkillHooks.All[h].Id}\" is taken via xpFrom by both {other.Id} and {d.Id}. To share it, put it into xpAlso for the second one.");
                    else explicitXp[h] = d;
                }

            var replacer = new Dictionary<int, SkillDef>();
            foreach (var d in c.Skills)
                foreach (int v in d.Replaces)
                {
                    if (replacer.TryGetValue(v, out var other))
                    {
                        c.AddError($"{CustomCharacter.VanillaIds[v]} заменяют сразу {other.Id} и {d.Id}. Чтобы поделить стат, одному оставь replaces, а второму пропиши нужные effects и xpFrom.",
                                   $"{CustomCharacter.VanillaIds[v]} is replaced by both {other.Id} and {d.Id}. To split a stat, keep replaces on one and list effects and xpFrom on the other.");
                        continue;
                    }
                    replacer[v] = d;
                    foreach (var h in SkillHooks.All.Where(x => x.Stat == v))
                    {
                        if (h.Kind == SkillHooks.Kind.Xp)
                        {
                            if (!explicitXp.ContainsKey(h.Index)) d.XpFrom[h.Index] = 1f;
                        }
                        else if (!explicitEffect.ContainsKey(h.Index)) d.Effects.Add(h.Index);
                    }
                }

            foreach (int v in c.HiddenStats)
            {
                var free = SkillHooks.All.Where(h => h.Stat == v && h.Kind != SkillHooks.Kind.Xp && !c.Skills.Any(d => d.Effects.Contains(h.Index)))
                    .Select(h => h.Id).ToList();
                if (v == 2)
                {
                    Plugin.Log.LogInfo($"[{c.Id}] INT спрятан. Он по-прежнему отвечает за крафт и протезы" + (free.Count > 0 ? $", а также за: {string.Join(", ", free)}." : "."));
                    continue;
                }
                if (free.Count > 0)
                    c.AddWarning($"{CustomCharacter.VanillaIds[v]} спрятан, но всё ещё влияет на: {string.Join(", ", free)}. Отдай их своему стату (replaces или effects).",
                                 $"{CustomCharacter.VanillaIds[v]} is hidden but still affects: {string.Join(", ", free)}. Give them to your own stat (replaces or effects).");
            }
        }

        private static readonly Regex Placeholder = new Regex(@"\{([A-Za-z][A-Za-z0-9_]*)\}");

        public static void CheckLang(CustomCharacter c, string file, CharacterLang lang)
        {
            if (lang?.skills == null) return;
            if (lang.skills.TryGetValue("menuStats", out var tpl) && tpl != null)
                foreach (Match m in Placeholder.Matches(tpl))
                {
                    string id = m.Groups[1].Value;
                    if (CustomCharacter.VanillaIndex(id) >= 0) continue;
                    if (c.Skills.Any(d => d.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) continue;
                    c.AddError($"{file}: в menuStats есть {{{id}}}, но такого стата нет.", $"{file}: menuStats has {{{id}}}, but there is no such stat.");
                }
            foreach (var d in c.Skills)
                if (!d.Hidden && !lang.skills.ContainsKey(d.Id + ".name"))
                    c.AddWarning($"{file}: нет названия стата {d.Id} (\"{d.Id}.name\" в \"skills\").",
                                 $"{file}: stat {d.Id} has no name (\"{d.Id}.name\" in \"skills\").");
        }
    }
}
