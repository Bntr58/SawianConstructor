using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    /// <summary>
    /// Шаблоны в папке персонажа/_dump: оригинальные спрайты, реплики и параметры базового персонажа.
    /// Отсюда удобно копировать в sprites/, ru.json, en.json и character.json.
    /// </summary>
    internal static class Templates
    {
        private static string DumpDir(CustomCharacter c) => Path.Combine(c.Folder, "_dump");

        /// <summary>Реплики базы на текущем языке игры, в формате нашего ru.json/en.json.</summary>
        public static void DumpLines(CustomCharacter c)
        {
            try
            {
                var lang = Locale.currentLang;
                if (lang?.character == null || lang.character.Length <= c.BaseType) return;
                string file = Path.Combine(DumpDir(c), $"lines_{c.BasePrefab}_{Locale.currentLangName}.json");
                if (File.Exists(file)) return;
                Directory.CreateDirectory(DumpDir(c));
                var t = new CharacterLang
                {
                    name = Locale.GetOther($"char{c.BaseType}name"),
                    desc = Locale.GetOther($"char{c.BaseType}desc"),
                    quirks = Locale.GetOther($"char{c.BaseType}quirks"),
                    lines = lang.character[c.BaseType],
                };
                File.WriteAllText(file, JsonConvert.SerializeObject(t, Formatting.Indented));
                Plugin.Log.LogInfo($"[{c.Id}] шаблон реплик: {file}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[{c.Id}] не удалось сохранить шаблон реплик: {e.Message}");
            }
        }

        /// <summary>Спрайты и числовые параметры базового персонажа (один раз).</summary>
        /// <summary>
        /// Скелет персонажа в момент спавна: для каждого SpriteRenderer — позиция и поворот относительно корня,
        /// масштаб, отражение, слой, pivot и размер спрайта. Нужен, чтобы собрать картинку «где какая деталь».
        /// </summary>
        public static void DumpRig(CustomCharacter c, GameObject root)
        {
            string file = Path.Combine(DumpDir(c), $"rig_{c.BasePrefab}.json");
            if (File.Exists(file)) return;
            try
            {
                Directory.CreateDirectory(DumpDir(c));
                var arr = new JArray();
                var rt = root.transform;
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    var t = sr.transform;
                    Vector3 p = rt.InverseTransformPoint(t.position);
                    float rot = Mathf.DeltaAngle(0f, t.eulerAngles.z - rt.eulerAngles.z);
                    Vector3 sc = t.lossyScale;
                    var s = sr.sprite;
                    var o = new JObject
                    {
                        ["path"] = PathFrom(rt, t),
                        ["sprite"] = s != null ? s.name : null,
                        ["x"] = p.x, ["y"] = p.y, ["rot"] = rot,
                        ["sx"] = sc.x, ["sy"] = sc.y,
                        ["flipX"] = sr.flipX, ["flipY"] = sr.flipY,
                        ["order"] = sr.sortingOrder,
                        ["layer"] = sr.sortingLayerName,
                        ["active"] = sr.gameObject.activeInHierarchy && sr.enabled,
                    };
                    if (s != null)
                    {
                        o["w"] = s.rect.width; o["h"] = s.rect.height;
                        o["px"] = s.pivot.x; o["py"] = s.pivot.y;
                        o["ppu"] = s.pixelsPerUnit;
                    }
                    arr.Add(o);
                }
                File.WriteAllText(file, arr.ToString(Formatting.Indented));
                Plugin.Log.LogInfo($"[{c.Id}] скелет персонажа: {file} ({arr.Count} деталей)");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[{c.Id}] не удалось выгрузить скелет: {e.Message}");
            }
        }

        private static string PathFrom(Transform root, Transform t)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        public static void DumpSpawned(CustomCharacter c, GameObject root)
        {
            DumpRig(c, root);
            string dir = Path.Combine(DumpDir(c), "sprites_" + c.BasePrefab);
            if (!Directory.Exists(dir))
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    int n = 0;
                    foreach (var s in SpriteSwap.AllSprites(root))
                    {
                        string f = Path.Combine(dir, string.Concat(s.name.Split(Path.GetInvalidFileNameChars())) + ".png");
                        if (File.Exists(f)) continue;
                        File.WriteAllBytes(f, SpriteSwap.SpriteToPng(s));
                        n++;
                    }
                    Plugin.Log.LogInfo($"[{c.Id}] шаблон спрайтов ({n} шт.): {dir}");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"[{c.Id}] не удалось сохранить спрайты: {e.Message}");
                }
            }

            string paramsFile = Path.Combine(DumpDir(c), $"overrides_{c.BasePrefab}_defaults.json");
            if (!File.Exists(paramsFile))
            {
                try
                {
                    var o = new JObject();
                    foreach (var typeName in new[] { "Body", "Talker" })
                    {
                        var comp = root.GetComponentsInChildren<Component>(true).FirstOrDefault(x => x != null && x.GetType().Name == typeName);
                        if (comp == null) continue;
                        var fields = new JObject();
                        foreach (var fi in comp.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            if (fi.Name.Contains("k__BackingField")) continue;
                            if (fi.FieldType == typeof(float) || fi.FieldType == typeof(int) || fi.FieldType == typeof(bool))
                                fields[fi.Name] = JToken.FromObject(fi.GetValue(comp));
                        }
                        o[typeName] = fields;
                    }
                    File.WriteAllText(paramsFile, o.ToString(Formatting.Indented));
                    Plugin.Log.LogInfo($"[{c.Id}] параметры базы: {paramsFile}");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"[{c.Id}] не удалось сохранить параметры: {e.Message}");
                }
            }
        }

        private static readonly string[] VanillaNames = { "Experiment", "Milky", "Dune" };

        /// <summary>
        /// Оригиналы всех трёх персонажей: картинки слота в меню и спрайты тела.
        /// Пишется в _dump/original один раз; если удалить папку — выгрузится заново.
        /// </summary>
        public static void DumpVanilla(CustomCharacter c, PreRunScript pr)
        {
            string root = Path.Combine(DumpDir(c), "original");
            if (Directory.Exists(root)) return;
            try
            {
                Directory.CreateDirectory(root);
                for (int i = 0; i < 3 && i < pr.charImages.Count; i++)
                {
                    string dir = Path.Combine(root, VanillaNames[i]);
                    Directory.CreateDirectory(dir);
                    var outer = pr.charImages[i];
                    var inner = pr.charInnerImages.Count > i ? pr.charInnerImages[i] : null;
                    if (outer?.sprite != null)
                        File.WriteAllBytes(Path.Combine(dir, "menu_portrait_outer (" + outer.sprite.name + ").png"), SpriteSwap.SpriteToPng(outer.sprite));
                    if (inner?.sprite != null)
                        File.WriteAllBytes(Path.Combine(dir, "menu_portrait (" + inner.sprite.name + ").png"), SpriteSwap.SpriteToPng(inner.sprite));

                    // спрайты тела прямо из префаба, без спавна
                    var prefab = Resources.Load<GameObject>("Special/Characters/" + VanillaNames[i]);
                    if (prefab == null) continue;
                    string sdir = Path.Combine(dir, "sprites");
                    Directory.CreateDirectory(sdir);
                    foreach (var s in SpriteSwap.AllSprites(prefab))
                    {
                        string f = Path.Combine(sdir, string.Concat(s.name.Split(Path.GetInvalidFileNameChars())) + ".png");
                        if (!File.Exists(f)) File.WriteAllBytes(f, SpriteSwap.SpriteToPng(s));
                    }
                }
                Plugin.Log.LogInfo($"[{c.Id}] оригиналы Экспи, Милки и Дюны: {root}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[{c.Id}] не удалось выгрузить оригиналы: {e}");
            }
        }

        /// <summary>Картинки слота в меню выбора (чтобы нарисовать свой портрет в том же размере).</summary>
        public static void DumpMenu(CustomCharacter c, UnityEngine.UI.Image outer, UnityEngine.UI.Image inner)
        {
            string dir = Path.Combine(DumpDir(c), "menu");
            if (Directory.Exists(dir)) return;
            try
            {
                Directory.CreateDirectory(dir);
                if (outer?.sprite != null) File.WriteAllBytes(Path.Combine(dir, "portrait_outer.png"), SpriteSwap.SpriteToPng(outer.sprite));
                if (inner?.sprite != null) File.WriteAllBytes(Path.Combine(dir, "portrait.png"), SpriteSwap.SpriteToPng(inner.sprite));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[{c.Id}] не удалось сохранить картинки меню: {e.Message}");
            }
        }
    }
}
