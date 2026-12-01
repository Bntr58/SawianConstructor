using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class CharacterLang
    {
        public string name;
        public string desc;
        public string quirks;
        public Dictionary<string, List<string>> lines = new Dictionary<string, List<string>>();

        public Dictionary<string, string> skills = new Dictionary<string, string>();
    }

    public class CustomCharacter
    {
        internal static readonly string[] BaseNames = { "Experiment", "Milky", "Dune" };

        public string Id;
        public int Index;
        public string Folder;

        public string ErrorRu, ErrorEn;
        public bool IsBroken => ErrorRu != null || ErrorEn != null;
        public string FolderName => Path.GetFileName(Folder);

        public string CharacterSpritesDir
        {
            get
            {
                string d = Path.Combine(Folder, "sprites", "character");
                return Directory.Exists(d) ? d : Path.Combine(Folder, "sprites");
            }
        }

        public string UiFile(string name)
        {
            string p = Path.Combine(Folder, "sprites", "ui", name);
            return File.Exists(p) ? p : Path.Combine(Folder, name);
        }

        public string Error => IsRussian() ? (ErrorRu ?? ErrorEn) : (ErrorEn ?? ErrorRu);

        public string WarnRu, WarnEn;
        public bool HasWarnings => WarnRu != null || WarnEn != null;
        public string Warning => IsRussian() ? (WarnRu ?? WarnEn) : (WarnEn ?? WarnRu);

        public void AddWarning(string ru, string en)
        {
            WarnRu = WarnRu == null ? ru : WarnRu + "\n" + ru;
            WarnEn = WarnEn == null ? en : WarnEn + "\n" + en;
            Plugin.Log.LogWarning($"[{Id}] {ru}");
        }

        public void AddError(string ru, string en)
        {
            ErrorRu = ErrorRu == null ? ru : ErrorRu + "\n" + ru;
            ErrorEn = ErrorEn == null ? en : ErrorEn + "\n" + en;
        }

        public static CustomCharacter Broken(string folder, int index, string ru, string en)
        {
            var c = new CustomCharacter { Folder = folder, Index = index, Id = Path.GetFileName(folder).ToLowerInvariant() };
            c.AddError(ru, en);
            return c;
        }

        public static bool IsRussian()
        {
            string n = Locale.currentLang?.name ?? "";
            string code = Locale.currentLangName ?? "";
            return code.StartsWith("ru", StringComparison.OrdinalIgnoreCase) || n.Any(ch => ch >= 'А' && ch <= 'я');
        }

        public void Validate()
        {
            var files = langLinks.Keys.ToList();
            if (defaultLangFile != null) files.Add(defaultLangFile);
            foreach (var f in files.Distinct())
            {
                string p = Path.Combine(Folder, f);
                if (!File.Exists(p))
                {
                    AddError($"В LocalizationLinks.json указан файл «{f}», но его нет в папке.",
                             $"LocalizationLinks.json points to \"{f}\", but the file is missing.");
                    continue;
                }
                try { StatsParser.CheckLang(this, f, LangReader.Parse(File.ReadAllText(p))); }
                catch (Exception e)
                {
                    AddError($"Ошибка в {f}: {e.Message}", $"Error in {f}: {e.Message}");
                }
            }
            if (files.Count == 0 && !Directory.GetFiles(Folder, "*.json").Any(x => !x.EndsWith("character.json") && !x.EndsWith("LocalizationLinks.json")))
                AddWarning("Нет языковых файлов (ru.json / en.json): имя и реплики будут как у базы.", "No language files (ru.json / en.json): name and lines will be the base character's.");
        }

        public int BaseType;
        public string BasePrefab;
        public bool AlwaysUnlocked = true;
        public UnlockRule Unlock;

        public int[] Stats;
        public float[] GainMults;

        public List<SkillDef> Skills = new List<SkillDef>();

        public HashSet<int> HiddenStats = new HashSet<int>();

        public static readonly string[] VanillaIds = { "STR", "RES", "INT" };

        public static int VanillaIndex(string id)
        {
            string u = (id ?? "").Trim().ToUpperInvariant();
            if (u == "PRES") u = "RES";
            return Array.IndexOf(VanillaIds, u);
        }

        public bool IsVisible(string id)
        {
            int v = VanillaIndex(id);
            if (v >= 0) return !HiddenStats.Contains(v);
            var d = Skills.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            return d != null && !d.Hidden;
        }

        public string[] SkillPanelRows;

        public JObject Overrides;

        public float Scale = 1f;

        public float Blood = 1f;

        public TraitSet Traits = new TraitSet();

        public List<ItemEffect> ItemEffects = new List<ItemEffect>();

        public List<StartItem> StartItems = new List<StartItem>();

        private Dictionary<string, List<string>> langLinks = new Dictionary<string, List<string>>();
        private string defaultLangFile;
        private string cachedLangKey;
        private CharacterLang cachedLang;

        public static CustomCharacter Load(string folder, int index)
        {
            JObject j;
            try { j = JObject.Parse(LangReader.BraceListsToArrays(File.ReadAllText(Path.Combine(folder, "character.json")))); }
            catch (Exception e)
            {
                return Broken(folder, index, "Ошибка в character.json: " + e.Message, "Error in character.json: " + e.Message);
            }
            var c = new CustomCharacter
            {
                Folder = folder,
                Index = index,
                Id = (string)j["id"] ?? Path.GetFileName(folder),
            };

            string b = (string)j["base"] ?? "Experiment";
            int bt = Array.FindIndex(BaseNames, n => n.Equals(b, StringComparison.OrdinalIgnoreCase));
            if (bt < 0)
                return Broken(folder, index,
                    $"В character.json \"base\" должен быть Experiment, Milky или Dune, а не «{b}».",
                    $"In character.json \"base\" must be Experiment, Milky or Dune, not \"{b}\".");
            c.BaseType = bt;
            c.BasePrefab = BaseNames[bt];

            c.AlwaysUnlocked = (bool?)j["alwaysUnlocked"] ?? true;
            if (j["unlock"] != null)
            {
                c.Unlock = UnlockRule.Parse(j["unlock"], c);
                if (j["alwaysUnlocked"] != null && (bool)j["alwaysUnlocked"])
                    c.AddWarning("Есть \"unlock\", но \"alwaysUnlocked\": true. Условия не действуют.", "There is \"unlock\" but \"alwaysUnlocked\": true. The conditions do nothing.");
                else c.AlwaysUnlocked = false;
            }

            var st = j["stats"] as JObject;
            var gm = j["gainMultipliers"] as JObject;
            int[] vanilla = global::Skills.BaseSkills(bt);
            bool newFormat = st != null && st.Properties().Any(p => p.Value.Type == JTokenType.Object || (VanillaIndex(p.Name) < 0 && p.Name != "MRES"));
            if (newFormat) StatsParser.Parse(c, j, st, vanilla, bt);
            else
            {
            c.Stats = new[]
            {
                (int?)st?["STR"] ?? vanilla[0],
                (int?)st?["RES"] ?? (int?)st?["PRES"] ?? vanilla[1],
                (int?)st?["INT"] ?? vanilla[2],
            };
            c.GainMults = new[]
            {
                (float?)gm?["STR"] ?? 1f,
                (float?)gm?["RES"] ?? (float?)gm?["PRES"] ?? 1f,
                (float?)gm?["INT"] ?? 1f,
            };
            if (st?["MRES"] != null && j["skills"] == null)
                c.AddError("\"MRES\" в stats больше не поддерживается — опиши навык в \"skills\" (пример — пак Munchkin).",
                           "\"MRES\" in stats is no longer supported — describe the skill in \"skills\" (see the Munchkin pack).");

            if (j["skills"] is JArray sa)
            {
                foreach (var t in sa.OfType<JObject>())
                {
                    var d = SkillDef.Parse(t, c);
                    if (d == null) continue;
                    if (c.Skills.Any(x => x.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase)))
                        c.AddError($"Два навыка с одинаковым id «{d.Id}».", $"Two skills with the same id \"{d.Id}\".");
                    else c.Skills.Add(d);
                }
            }

            }

            c.Overrides = j["overrides"] as JObject;
            c.StartItems = CustomCharacters.StartItems.Parse(j["startItems"], c);
            try { CustomCharacters.StartItems.Validate(c, c.StartItems); }
            catch (Exception e) { Plugin.Log.LogWarning($"[{c.Id}] startItems: проверка id не удалась: {e.Message}"); }
            if (j["itemEffects"] is JArray ie)
                foreach (var t in ie.OfType<JObject>()) c.ItemEffects.Add(ItemEffect.Parse(t, c));
            if (j["traits"] is JObject traits)
            {
                c.Scale = (float?)traits["scale"] ?? 1f;
                c.Blood = (float?)traits["blood"] ?? 1f;
                c.Traits = TraitSet.Parse(traits, c);
                if (c.Blood < 0.25f || c.Blood > 4f)
                    c.AddError($"traits.blood = {c.Blood}: допустимо от 0.25 до 4.", $"traits.blood = {c.Blood}: allowed range is 0.25 to 4.");
                if (c.Scale < 0.5f || c.Scale > 1.5f)
                    c.AddError($"traits.scale = {c.Scale}: допустимо от 0.5 до 1.5.", $"traits.scale = {c.Scale}: allowed range is 0.5 to 1.5.");
            }
            if (!newFormat)
            {
                if (j["skillPanelRows"] is JArray spr)
                {
                    c.SkillPanelRows = spr.Select(t => ((string)t ?? "").Trim().ToUpperInvariant()).Select(s => s == "PRES" ? "RES" : s).ToArray();
                    for (int v = 0; v < 3; v++)
                        if (!c.SkillPanelRows.Contains(VanillaIds[v])) c.HiddenStats.Add(v);
                }
                else
                    c.SkillPanelRows = new[] { "STR", "RES" }.Concat(c.Skills.Select(s => s.Id.ToUpperInvariant())).Concat(new[] { "INT" }).ToArray();
                foreach (var r in c.SkillPanelRows)
                    if (r != "STR" && r != "RES" && r != "INT" && !c.Skills.Any(s => s.Id.Equals(r, StringComparison.OrdinalIgnoreCase)))
                        c.AddError($"В skillPanelRows строка «{r}», но такого навыка нет.", $"skillPanelRows has \"{r}\", but there is no such skill.");
            }
            StatsParser.Resolve(c);

            try { c.LoadLinks(); }
            catch (Exception e)
            {
                c.AddError("Ошибка в LocalizationLinks.json: " + e.Message, "Error in LocalizationLinks.json: " + e.Message);
            }
            if (!c.IsBroken) c.Validate();
            return c;
        }

        private void LoadLinks()
        {
            string path = Path.Combine(Folder, "LocalizationLinks.json");
            if (!File.Exists(path)) return;
            JObject j = JObject.Parse(LangReader.BraceListsToArrays(File.ReadAllText(path)));
            foreach (var p in j.Properties())
            {
                if (p.Name == "default") { defaultLangFile = (string)p.Value; continue; }
                langLinks[p.Name] = p.Value.Type == JTokenType.Array
                    ? p.Value.Select(t => (string)t).ToList()
                    : new List<string> { (string)p.Value };
            }
        }

        public CharacterLang Lang
        {
            get
            {
                string code = Locale.currentLangName ?? "";
                string display = Locale.currentLang?.name ?? "";
                string key = code + "|" + display;
                if (key == cachedLangKey) return cachedLang;
                cachedLangKey = key;

                string file = null;
                foreach (var kv in langLinks)
                {
                    if (kv.Value.Any(a => a.Equals(code, StringComparison.OrdinalIgnoreCase)
                                          || a.Equals(display, StringComparison.OrdinalIgnoreCase)))
                    {
                        file = kv.Key;
                        break;
                    }
                }
                if (file == null && File.Exists(Path.Combine(Folder, code + ".json"))) file = code + ".json";
                file = file ?? defaultLangFile;

                cachedLang = null;
                if (file != null)
                {
                    try
                    {
                        cachedLang = LangReader.Parse(File.ReadAllText(Path.Combine(Folder, file)));
                        Plugin.Log.LogInfo($"[{Id}] язык игры \"{code}\" ({display}) -> {file}, своих реплик: {cachedLang.lines.Count}");
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogError($"[{Id}] ошибка в {file}: {e.Message}");
                    }
                }
                else
                {
                    Plugin.Log.LogWarning($"[{Id}] нет файла реплик для языка \"{code}\" ({display}) — используются реплики базы");
                }
                return cachedLang;
            }
        }

        public string GetMenuText(string field)
        {
            var l = Lang;
            string v = field == "name" ? l?.name : field == "desc" ? l?.desc : l?.quirks;
            return v;
        }

        public string GetSkillText(string key, string fallback)
        {
            var l = Lang;
            if (l?.skills != null && l.skills.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v)) return v;
            return fallback;
        }

        public List<string> GetLines(string key)
        {
            var l = Lang;
            if (l?.lines != null && l.lines.TryGetValue(key, out var list) && list != null && list.Count > 0)
                return list;
            return null;
        }

        public void ApplyToSpawned(GameObject root)
        {

            TraitApplier.ApplyToBody(this, root.GetComponentInChildren<Body>());

            if (Math.Abs(Blood - 1f) > 0.001f)
            {
                var bb = root.GetComponentInChildren<Body>();
                if (bb != null)
                {
                    BloodVolume.Attach(bb, Blood);
                    Plugin.Log.LogInfo($"[{Id}] объём крови ×{Blood}");
                }
            }

            if (Math.Abs(Scale - 1f) > 0.001f)
            {
                var body = root.GetComponentInChildren<Body>();
                if (body == null) Plugin.Log.LogWarning($"[{Id}] рост: не найдено тело");
                else
                {
                    body.heightMultiplier *= Scale;
                    if (body.col != null)
                    {
                        body.col.size = new Vector2(body.col.size.x, body.col.size.y * Scale);
                        body.col.offset = new Vector2(body.col.offset.x, body.col.offset.y * Scale);
                    }
                    var orig = HarmonyLib.AccessTools.Field(typeof(Body), "origColSize");
                    if (orig != null && orig.GetValue(body) is Vector2 oc) orig.SetValue(body, new Vector2(oc.x, oc.y * Scale));
                    int joints = 0;
                    if (body.limbs != null)
                        foreach (var limb in body.limbs)
                        {
                            var j = limb != null ? limb.joint : null;
                            if (j == null) continue;
                            j.autoConfigureConnectedAnchor = false;
                            j.anchor *= Scale;
                            j.connectedAnchor *= Scale;
                            joints++;
                        }
                    Plugin.Log.LogInfo($"[{Id}] рост ×{Scale}: heightMultiplier {body.heightMultiplier:0.##}, тело {body.col?.size.y:0.##}, суставов {joints}");
                }
            }

            SpriteSwap.Apply(this, root);

            if (Overrides == null) return;
            foreach (var comp in Overrides.Properties())
            {
                var target = root.GetComponentsInChildren<Component>(true)
                    .FirstOrDefault(c => c != null && c.GetType().Name == comp.Name);
                if (target == null)
                {
                    Plugin.Log.LogWarning($"[{Id}] overrides: компонент {comp.Name} не найден");
                    continue;
                }
                if (!(comp.Value is JObject fields)) continue;
                foreach (var f in fields.Properties())
                {
                    var fi = target.GetType().GetField(f.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (fi == null)
                    {
                        Plugin.Log.LogWarning($"[{Id}] overrides: у {comp.Name} нет поля {f.Name}");
                        continue;
                    }
                    try
                    {
                        fi.SetValue(target, f.Value.ToObject(fi.FieldType));
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning($"[{Id}] overrides: {comp.Name}.{f.Name} = {f.Value} — {e.Message}");
                    }
                }
            }
        }
    }
}
