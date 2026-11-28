using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace CustomCharacters
{
    /// <summary>
    /// Замена спрайтов по имени: sprites/experimentUpTorso.png заменит любой спрайт с именем
    /// "experimentUpTorso" у персонажа — и в SpriteRenderer, и в полях скриптов (глаза, голова и т.д.).
    /// </summary>
    internal static class SpriteSwap
    {
        private static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();
        private static readonly Assembly GameAsm = typeof(Body).Assembly;

        // character id -> (имя файла -> текстура)
        private static readonly Dictionary<string, Dictionary<string, Texture2D>> textures =
            new Dictionary<string, Dictionary<string, Texture2D>>();
        // character id -> (имя оригинального спрайта -> новый спрайт)
        private static readonly Dictionary<string, Dictionary<string, Sprite>> made =
            new Dictionary<string, Dictionary<string, Sprite>>();

        internal static Dictionary<string, Texture2D> Textures(CustomCharacter c)
        {
            if (textures.TryGetValue(c.Id, out var d)) return d;
            d = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            string dir = c.CharacterSpritesDir;
            string ui = Path.Combine(c.Folder, "sprites", "ui") + Path.DirectorySeparatorChar;
            if (Directory.Exists(dir))
            {
                foreach (string f in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
                {
                    if (f.StartsWith(ui, StringComparison.OrdinalIgnoreCase)) continue; // картинки интерфейса — не тело
                    var t = LoadTexture(f);
                    if (t != null) d[Path.GetFileNameWithoutExtension(f)] = t;
                }
            }
            textures[c.Id] = d;
            made[c.Id] = new Dictionary<string, Sprite>();
            Plugin.Log.LogInfo($"[{c.Id}] спрайтов загружено: {d.Count}");
            return d;
        }

        internal static Texture2D LoadTexture(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(File.ReadAllBytes(path)))
            {
                Plugin.Log.LogWarning($"Не удалось прочитать {path}");
                return null;
            }
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.name = Path.GetFileNameWithoutExtension(path);
            return t;
        }

        /// <summary>Новый спрайт из текстуры с теми же pivot и pixelsPerUnit, что у оригинала.</summary>
        internal static Sprite MakeLike(Sprite orig, Texture2D tex, bool warnSize = true)
        {
            Vector2 pivot = new Vector2(orig.pivot.x / orig.rect.width, orig.pivot.y / orig.rect.height);
            if (warnSize && (Mathf.Abs(tex.width - orig.rect.width) > 0.5f || Mathf.Abs(tex.height - orig.rect.height) > 0.5f))
                Plugin.Log.LogInfo($"Спрайт {orig.name}: оригинал {orig.rect.width}x{orig.rect.height}, твой {tex.width}x{tex.height} (другой размер, центр тот же)");
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, orig.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = orig.name;
            return s;
        }

        private static Sprite Replace(CustomCharacter c, Sprite orig)
        {
            if (orig == null) return null;
            var tex = Textures(c);
            var cache = made[c.Id];
            if (cache.TryGetValue(orig.name, out var s)) return s;
            if (!tex.TryGetValue(orig.name, out var t)) return null;
            s = MakeLike(orig, t);
            cache[orig.name] = s;
            return s;
        }

        public static void Apply(CustomCharacter c, GameObject root)
        {
            if (Textures(c).Count == 0) return;
            int n = 0;
            foreach (var comp in root.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                if (comp is SpriteRenderer sr)
                {
                    var r = Replace(c, sr.sprite);
                    if (r != null) { sr.sprite = r; n++; }
                    continue;
                }
                if (comp is Image img)
                {
                    var r = Replace(c, img.sprite);
                    if (r != null) { img.sprite = r; n++; }
                    continue;
                }
                if (comp.GetType().Assembly != GameAsm) continue;
                foreach (var fi in SpriteFields(comp.GetType()))
                {
                    object v = fi.GetValue(comp);
                    if (v is Sprite one)
                    {
                        var r = Replace(c, one);
                        if (r != null) { fi.SetValue(comp, r); n++; }
                    }
                    else if (v is Sprite[] arr)
                    {
                        for (int i = 0; i < arr.Length; i++)
                        {
                            var r = Replace(c, arr[i]);
                            if (r != null) { arr[i] = r; n++; }
                        }
                    }
                    else if (v is List<Sprite> list)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var r = Replace(c, list[i]);
                            if (r != null) { list[i] = r; n++; }
                        }
                    }
                }
                // спрайты внутри списков игровых структур/классов (например FacialExpression.eyeList — глаза)
                foreach (var (fi, inner) in NestedFields(comp.GetType()))
                {
                    if (!(fi.GetValue(comp) is System.Collections.IList items)) continue;
                    for (int i = 0; i < items.Count; i++)
                    {
                        object el = items[i];
                        if (el == null) continue;
                        bool changed = false;
                        foreach (var sf in inner)
                        {
                            var r = Replace(c, sf.GetValue(el) as Sprite);
                            if (r != null) { sf.SetValue(el, r); changed = true; n++; }
                        }
                        if (changed) items[i] = el; // структура — кладём изменённую копию обратно
                    }
                }
            }
            Plugin.Log.LogInfo($"[{c.Id}] заменено спрайтов: {n}");
        }

        /// <summary>Все спрайты персонажа (для дампа шаблона).</summary>
        public static IEnumerable<Sprite> AllSprites(GameObject root)
        {
            var seen = new HashSet<Sprite>();
            foreach (var comp in root.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                if (comp is SpriteRenderer sr) { if (sr.sprite != null && seen.Add(sr.sprite)) yield return sr.sprite; continue; }
                if (comp is Image img) { if (img.sprite != null && seen.Add(img.sprite)) yield return img.sprite; continue; }
                if (comp.GetType().Assembly != GameAsm) continue;
                foreach (var fi in SpriteFields(comp.GetType()))
                {
                    object v = fi.GetValue(comp);
                    if (v is Sprite one) { if (one != null && seen.Add(one)) yield return one; }
                    else if (v is IEnumerable<Sprite> many)
                        foreach (var s in many)
                            if (s != null && seen.Add(s)) yield return s;
                }
                foreach (var (fi, inner) in NestedFields(comp.GetType()))
                {
                    if (!(fi.GetValue(comp) is System.Collections.IList items)) continue;
                    foreach (var el in items)
                    {
                        if (el == null) continue;
                        foreach (var sf in inner)
                            if (sf.GetValue(el) is Sprite s && s != null && seen.Add(s)) yield return s;
                    }
                }
            }
        }

        private static readonly Dictionary<Type, (FieldInfo, FieldInfo[])[]> nestedCache = new Dictionary<Type, (FieldInfo, FieldInfo[])[]>();

        /// <summary>Поля-списки/массивы игровых типов, у элементов которых есть поля-спрайты (List&lt;Eye&gt; и т.п.).</summary>
        private static (FieldInfo, FieldInfo[])[] NestedFields(Type t)
        {
            if (nestedCache.TryGetValue(t, out var r)) return r;
            var res = new List<(FieldInfo, FieldInfo[])>();
            for (Type x = t; x != null && x.Assembly == GameAsm; x = x.BaseType)
            {
                foreach (var fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    Type el = fi.FieldType.IsArray ? fi.FieldType.GetElementType()
                            : fi.FieldType.IsGenericType && fi.FieldType.GetGenericTypeDefinition() == typeof(List<>) ? fi.FieldType.GetGenericArguments()[0] : null;
                    if (el == null || el.Assembly != GameAsm || typeof(UnityEngine.Object).IsAssignableFrom(el)) continue;
                    var sprites = el.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(f => f.FieldType == typeof(Sprite)).ToArray();
                    if (sprites.Length > 0) res.Add((fi, sprites));
                }
            }
            r = res.ToArray();
            nestedCache[t] = r;
            return r;
        }

        private static FieldInfo[] SpriteFields(Type t)
        {
            if (fieldCache.TryGetValue(t, out var f)) return f;
            var list = new List<FieldInfo>();
            for (Type x = t; x != null && x.Assembly == GameAsm; x = x.BaseType)
            {
                list.AddRange(x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(fi => fi.FieldType == typeof(Sprite) || fi.FieldType == typeof(Sprite[]) || fi.FieldType == typeof(List<Sprite>)));
            }
            f = list.ToArray();
            fieldCache[t] = f;
            return f;
        }

        /// <summary>
        /// Обрезка спрайта в атласе: насколько textureRect меньше rect (пустые края, которые Unity выкинул).
        /// left/bottom — из textureRectOffset, right/top — остаток.
        /// </summary>
        public static (int left, int bottom, int right, int top) Trim(Sprite s)
        {
            try
            {
                Rect r = s.rect, t = s.textureRect;
                Vector2 off = s.textureRectOffset;
                int left = Mathf.RoundToInt(off.x), bottom = Mathf.RoundToInt(off.y);
                int right = Mathf.RoundToInt(r.width - t.width) - left;
                int top = Mathf.RoundToInt(r.height - t.height) - bottom;
                return (left, bottom, Mathf.Max(0, right), Mathf.Max(0, top));
            }
            catch
            {
                return (0, 0, 0, 0); // tight-упаковка: textureRect недоступен
            }
        }

        /// <summary>
        /// Копия спрайта в PNG (текстуры игры нечитаемы, поэтому через RenderTexture).
        /// Всегда в полный размер sprite.rect: если атлас обрезал пустые края, они возвращаются прозрачными —
        /// иначе твой PNG по шаблону окажется не того размера и съедет.
        /// </summary>
        public static byte[] SpriteToPng(Sprite s)
        {
            Texture2D src = s.texture;
            Rect r = s.textureRect;
            var trim = Trim(s);
            int fullW = Mathf.RoundToInt(s.rect.width), fullH = Mathf.RoundToInt(s.rect.height);
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var o = new Texture2D(fullW, fullH, TextureFormat.RGBA32, false);
                o.SetPixels32(new Color32[fullW * fullH]); // прозрачный фон под обрезанные края
                o.ReadPixels(new Rect(r.x, r.y, r.width, r.height), trim.left, trim.bottom);
                o.Apply();
                byte[] png = o.EncodeToPNG();
                UnityEngine.Object.Destroy(o);
                return png;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
