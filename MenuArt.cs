using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CustomCharacters
{
    /// <summary>
    /// Арт в главном меню: игра рисует последнего сыгранного персонажа (MenuExperimentBlink):
    /// три кадра моргания (sprites[0] открыты, [1] полуприкрыты, [2] закрыты), обводку (outline) и блик (shine).
    /// Пак кладёт свои картинки в sprites/ui/:
    ///   menu_idle.png        — основная поза (обязательно, остальное по желанию)
    ///   menu_blink_half.png  — глаза полуприкрыты
    ///   menu_blink.png       — глаза закрыты
    ///   menu_outline.png     — обводка (нет — строится из menu_idle, как в меню выбора)
    ///   menu_shine.png       — блик (нет — блик базы скрывается)
    /// Шаблоны игры: _dump/menu_art/&lt;персонаж&gt;/ при DumpTemplates.
    /// </summary>
    [HarmonyPatch(typeof(MenuExperimentBlink), "Start")]
    internal static class MenuArt
    {
        public const string LastPackKey = "sawian_lastpack";
        private static readonly string[] Names = { "Experiment", "Milky", "Dune" };

        private static void Postfix(MenuExperimentBlink __instance)
        {
            try
            {
                if (Plugin.DumpTemplates.Value) Dump(__instance);

                var c = Plugin.ById(PlayerPrefs.GetString(LastPackKey, ""));
                if (c == null) return;
                string idleFile = c.UiFile("menu_idle.png");
                if (!File.Exists(idleFile)) return;

                var idleRaw = SpriteSwap.LoadTexture(idleFile);
                if (idleRaw == null) return;
                var frames = __instance.sprites;
                if (frames == null || frames.Length < 3 || frames[0] == null) return;
                Sprite baseIdle = frames[0];
                int W = Mathf.RoundToInt(baseIdle.rect.width), H = Mathf.RoundToInt(baseIdle.rect.height);

                // арт не во весь экран — ставим его туда, где сидит персонаж базы (рост и ноги как у базы)
                Placement place = null;
                if (idleRaw.width != W || idleRaw.height != H)
                {
                    var baseTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    baseTex.LoadImage(SpriteSwap.SpriteToPng(baseIdle));
                    place = Placement.Fit(Bounds(baseTex), Bounds(idleRaw));
                }
                Texture2D Prep(Texture2D t) => t == null ? null : place == null ? t : place.Compose(t, W, H);

                var idle = Prep(idleRaw);
                Sprite idleSprite = SpriteSwap.MakeLike(baseIdle, idle, warnSize: false);
                Sprite Frame(string file, Sprite orig)
                {
                    string p = c.UiFile(file);
                    var t = File.Exists(p) ? Prep(SpriteSwap.LoadTexture(p)) : null;
                    return t != null ? SpriteSwap.MakeLike(orig, t, warnSize: false) : idleSprite; // нет кадра — не моргает
                }
                frames[1] = Frame("menu_blink_half.png", frames[1]);
                frames[2] = Frame("menu_blink.png", frames[2]);
                frames[0] = idleSprite;
                var img = __instance.GetComponent<Image>();
                if (img != null) img.sprite = idleSprite;

                if (__instance.outline != null && __instance.outline.sprite != null)
                {
                    string op = c.UiFile("menu_outline.png");
                    var ot = File.Exists(op) ? Prep(SpriteSwap.LoadTexture(op)) : Menu.MakeOutline(idle);
                    __instance.outline.sprite = SpriteSwap.MakeLike(__instance.outline.sprite, ot, warnSize: false);
                }
                if (__instance.shine != null)
                {
                    string sp = c.UiFile("menu_shine.png");
                    if (File.Exists(sp) && __instance.shine.sprite != null)
                        __instance.shine.sprite = SpriteSwap.MakeLike(__instance.shine.sprite, Prep(SpriteSwap.LoadTexture(sp)), warnSize: false);
                    else __instance.shine.enabled = false; // блик базы на чужом арте только мешает
                }
                if (place != null)
                    Plugin.Log.LogInfo($"[{c.Id}] арт меню {idleRaw.width}x{idleRaw.height} поставлен на место базы: масштаб {place.K:0.###}, низ-центр ({place.DstCx:0}, {place.DstBottom:0})");
                Plugin.Log.LogInfo($"[{c.Id}] арт в главном меню: {Path.GetFileName(idleFile)} {idleRaw.width}x{idleRaw.height}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Арт в главном меню: " + e.Message);
            }
        }

        /// <summary>Видимые пиксели картинки: xMin, yMin, xMax, yMax (y снизу, как в текстуре).</summary>
        internal static RectInt Bounds(Texture2D t)
        {
            var px = t.GetPixels32();
            int w = t.width, h = t.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 40) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            return x1 < 0 ? new RectInt(0, 0, w, h) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        /// <summary>Как поставить арт: масштаб по высоте персонажа базы, низ-центр к низу-центру базы.</summary>
        internal class Placement
        {
            public float K, SrcCx, SrcBottom, DstCx, DstBottom;

            public static Placement Fit(RectInt dst, RectInt src) => new Placement
            {
                K = dst.height / (float)Mathf.Max(1, src.height),
                SrcCx = src.x + src.width / 2f, SrcBottom = src.y,
                DstCx = dst.x + dst.width / 2f, DstBottom = dst.y,
            };

            /// <summary>Холст W x H, на нём арт в масштабе K (билинейно — это рисунок, а не пиксель-арт).</summary>
            public Texture2D Compose(Texture2D src, int W, int H)
            {
                var o = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var d = new Color32[W * H];
                int x0 = Mathf.Max(0, Mathf.FloorToInt(DstCx - SrcCx * K)), x1 = Mathf.Min(W, Mathf.CeilToInt(DstCx + (src.width - SrcCx) * K));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(DstBottom - SrcBottom * K)), y1 = Mathf.Min(H, Mathf.CeilToInt(DstBottom + (src.height - SrcBottom) * K));
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        float sx = (x + 0.5f - DstCx) / K + SrcCx, sy = (y + 0.5f - DstBottom) / K + SrcBottom;
                        if (sx < 0 || sy < 0 || sx >= src.width || sy >= src.height) continue;
                        d[y * W + x] = src.GetPixelBilinear(sx / src.width, sy / src.height);
                    }
                o.SetPixels32(d);
                o.Apply();
                return o;
            }
        }

        /// <summary>Оригиналы игры для всех трёх персонажей — как шаблоны размера и позы.</summary>
        private static void Dump(MenuExperimentBlink m)
        {
            string root = Path.Combine(Plugin.PluginDir, "_dump", "menu_art");
            if (Directory.Exists(root)) return;
            for (int i = 0; i < 3; i++)
            {
                string dir = Path.Combine(root, Names[i]);
                Directory.CreateDirectory(dir);
                void Save(Sprite s, string name)
                {
                    if (s != null) File.WriteAllBytes(Path.Combine(dir, name), SpriteSwap.SpriteToPng(s));
                }
                if (m.reserveCharSprites != null && m.reserveCharSprites.Length >= i * 3 + 3)
                {
                    Save(m.reserveCharSprites[i * 3], "menu_idle.png");
                    Save(m.reserveCharSprites[i * 3 + 1], "menu_blink_half.png");
                    Save(m.reserveCharSprites[i * 3 + 2], "menu_blink.png");
                }
                if (m.outlineSprites != null && m.outlineSprites.Length > i) Save(m.outlineSprites[i], "menu_outline.png");
                if (m.shineSprites != null && m.shineSprites.Length > i) Save(m.shineSprites[i], "menu_shine.png");
            }
            // размеры: картинки и рамки на экране (в единицах интерфейса) — чтобы рисовать в том же масштабе
            var sb = new System.Text.StringBuilder();
            var img = m.GetComponent<Image>();
            void Line(string what, Sprite s, Image on)
            {
                if (s == null) return;
                sb.AppendLine($"{what}: {s.rect.width}x{s.rect.height} px" +
                              (on != null ? $", на экране рамка {on.rectTransform.rect.width:0}x{on.rectTransform.rect.height:0} (≈ x{on.rectTransform.rect.width / s.rect.width:0.##})" : ""));
            }
            for (int i = 0; i < 3; i++)
            {
                sb.AppendLine($"== {Names[i]}");
                if (m.reserveCharSprites != null && m.reserveCharSprites.Length >= i * 3 + 3)
                    Line("menu_idle / blink_half / blink", m.reserveCharSprites[i * 3], img);
                if (m.outlineSprites != null && m.outlineSprites.Length > i) Line("menu_outline", m.outlineSprites[i], m.outline);
                if (m.shineSprites != null && m.shineSprites.Length > i) Line("menu_shine", m.shineSprites[i], m.shine);
            }
            File.WriteAllText(Path.Combine(root, "sizes.txt"), sb.ToString());
            Plugin.Log.LogInfo("Шаблоны арта главного меню: " + root + "\n" + sb);
        }
    }
}
