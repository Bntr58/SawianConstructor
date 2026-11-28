using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomCharacters
{
    /// <summary>
    /// Панель навыков с прокруткой (справа сверху в меню медицины).
    ///
    /// Из картинки свечения (ui/screenSkillsGlow.png пака, а если её нет — игровой) вырезается ОДНА строка-шаблон:
    /// её находим по линии с пунктиром под полоской опыта, высота строки — расстояние между такими линиями.
    /// Нарисованная подпись (STR/RES/...) в шаблоне стирается, вместо неё ставится текст.
    /// Шаблон повторяется для каждого стата из skillPanelRows; видно столько строк, сколько в игровой панели (3),
    /// остальное прокручивается колесом мыши. STR/RES/INT — игровые числа и полоски, свои навыки — копии строки RES.
    /// </summary>
    internal static class SkillPanel
    {
        private class Row
        {
            public RectTransform bar, lv, min, cur, max, mouse;
            public IEnumerable<RectTransform> All => new[] { bar, lv, min, cur, max, mouse }.Where(r => r != null);
        }

        private static int builtFor;
        private static bool built;
        private static readonly Dictionary<SkillState, Row> customRows = new Dictionary<SkillState, Row>();

        /// <summary>Панель последнего забега собралась без ошибок.</summary>
        public static bool Working => built;

        /// <summary>Своя панель нужна, если у персонажа есть свои навыки.</summary>
        public static bool Wanted(CustomCharacter c) => c != null && !c.IsBroken && c.Skills.Count > 0;

        private static Texture2D embeddedRow;

        /// <summary>Шаблон строки, вшитый в SawianLib.dll (Resources/skillRow.png). null — не удалось прочитать.</summary>
        private static Texture2D EmbeddedRow()
        {
            if (embeddedRow != null) return embeddedRow;
            using (var st = typeof(SkillPanel).Assembly.GetManifestResourceStream("SawianLib.skillRow.png"))
            {
                if (st == null) return null;
                var ms = new MemoryStream();
                st.CopyTo(ms);
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                if (!t.LoadImage(ms.ToArray())) return null;
                embeddedRow = t;
            }
            return embeddedRow;
        }

        public static bool Built(WoundView v) => v != null && builtFor == v.GetInstanceID() && built;

        public static void TryBuild(WoundView view)
        {
            var c = Plugin.Active;
            if (!Wanted(c)) return;
            if (builtFor == view.GetInstanceID()) return;
            builtFor = view.GetInstanceID();
            built = false;
            customRows.Clear();
            try { Build(view, c); built = true; }
            catch (Exception e) { Plugin.Log.LogError("Панель навыков: " + e); }
        }

        /// <summary>Каждое обновление панели — заполняем строки своих навыков (игровые заполняет игра).</summary>
        public static void Update(WoundView view)
        {
            if (!Built(view)) return;
            foreach (var kv in customRows)
            {
                var s = kv.Key; var row = kv.Value;
                var bar = row.bar != null ? row.bar.GetComponent<FilledImagePP>() : null;
                if (bar != null) bar.fillAmount = Mathf.Clamp01((s.Exp - s.Min) / Mathf.Max(1f, s.Max - s.Min));
                SetText(row.lv, s.Level.ToString());
                SetText(row.min, s.Min.ToString());
                SetText(row.cur, Mathf.RoundToInt(s.Exp).ToString());
                SetText(row.max, s.Max.ToString());
            }
        }

        private static void SetText(RectTransform rt, string s)
        {
            var t = rt != null ? rt.GetComponent<TMP_Text>() : null;
            if (t != null) t.text = s;
        }

        private static void Build(WoundView view, CustomCharacter c)
        {
            var back = view.skillBars[0].transform.parent as RectTransform;
            var glowImg = back.GetComponentsInChildren<Image>(true)
                .FirstOrDefault(i => i.transform.parent == back && i.sprite != null && i.GetComponent<FilledImagePP>() == null);
            if (glowImg == null) throw new Exception("не найдено свечение панели");
            var glow = glowImg.rectTransform;

            // --- 1. меряем игровую панель: где стоят числа и полоски относительно линии своей строки ---
            var rows = new Row[3];
            for (int r = 0; r < 3; r++)
                rows[r] = new Row
                {
                    bar = view.skillBars[r].transform as RectTransform,
                    lv = view.skillTexts[r].rectTransform,
                    min = view.skillTexts[3 + r].rectTransform,
                    cur = view.skillTexts[6 + r].rectTransform,
                    max = view.skillTexts[9 + r].rectTransform,
                    mouse = back.Find("Mouseover" + (r + 1)) as RectTransform,
                };
            float scale = glow.rect.height / glowImg.sprite.rect.height;
            var vanillaGlow = ReadableCopy(glowImg.sprite);
            List<int> oldLines = Underlines(vanillaGlow);
            if (oldLines.Count != 3) throw new Exception($"в игровой панели найдено строк: {oldLines.Count}, ожидалось 3");
            var offsets = new Dictionary<RectTransform, Vector2>();
            float glowLeft = GlowLeft(glow);
            for (int r = 0; r < 3; r++)
            {
                float lineY = LineY(glow, oldLines[r], scale);
                foreach (var rt in rows[r].All) offsets[rt] = new Vector2(rt.localPosition.x - glowLeft, rt.localPosition.y - lineY);
            }

            // --- 2. строка-шаблон ---
            Texture2D src = EmbeddedRow() ?? vanillaGlow;
            var lines = Underlines(src);
            if (lines.Count == 0) throw new Exception("на картинке свечения не найдено ни одной строки (линии с пунктиром слева)");
            int vanillaPitch = oldLines[1] - oldLines[0];
            int pitch, lineInRow, bandTop;
            if (lines.Count >= 2)
            {
                // целая панель: строка — от середины между линиями
                pitch = lines[1] - lines[0];
                lineInRow = pitch / 2;
                bandTop = lines[0] - lineInRow;
            }
            else
            {
                // одна строка-шаблон: верх картинки = верх строки, ниже линии — место под числа, высота как в игре
                lineInRow = lines[0];
                bandTop = 0;
                pitch = Mathf.Max(vanillaPitch, src.height);
            }
            int labelW = FindDivider(src, bandTop, lineInRow);
            if (labelW < 0) throw new Exception("не найден разделитель подписи (вертикальная линия от подписи вниз до линии под полоской)");
            var tpl = CutRow(src, bandTop, pitch, lineInRow, labelW, out Color glowColor);

            // выравниваем шаблон с игровой строкой по разделителю подписи, а не по левому краю
            int vanillaDivider = FindDivider(vanillaGlow, oldLines[0] - vanillaPitch / 2, vanillaPitch / 2);
            float dx = vanillaDivider >= 0 ? (vanillaDivider - labelW) * scale : 0f;
            var rowSprite = Sprite.Create(tpl, new Rect(0, 0, tpl.width, tpl.height), new Vector2(0f, 1f), glowImg.sprite.pixelsPerUnit);
            Plugin.Log.LogInfo($"панель навыков: шаблон строки из {(src == vanillaGlow ? "игровой панели" : "SawianLib.dll")} {src.width}x{src.height}, " +
                               $"высота строки {pitch}px, линия на {lineInRow}px, разделитель {labelW}px (в игре {vanillaDivider}px)");

            // --- 3. окно с маской поверх игрового свечения: видно 3 строки, как в игре ---
            float rowH = pitch * scale;
            int visible = 3;
            float vpTop = LineY(glow, oldLines[0], scale) + (lineInRow + 0.5f) * scale;
            float vpW = tpl.width * scale, vpH = visible * rowH;
            glowImg.enabled = false;

            var vp = (RectTransform)new GameObject("CC_SkillRows", typeof(RectTransform), typeof(RectMask2D)).transform;
            vp.SetParent(back, false);
            vp.SetSiblingIndex(glow.GetSiblingIndex() + 1);
            vp.anchorMin = vp.anchorMax = glow.anchorMin;
            vp.pivot = new Vector2(0f, 1f);
            vp.sizeDelta = new Vector2(vpW, vpH);
            vp.localPosition = new Vector3(glowLeft + dx, vpTop, 0f);

            string[] order = c.SkillPanelRows ?? new[] { "STR", "RES", "INT" };
            var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(vp, false);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(vpW, order.Length * rowH);
            content.anchoredPosition = Vector2.zero;

            var font = view.skillTexts[0].font;
            float fontSize = view.skillTexts[0].fontSize;
            var used = new HashSet<int>();
            for (int k = 0; k < order.Length; k++)
            {
                string stat = order[k];
                float top = -k * rowH;
                float lineY = top - (lineInRow + 0.5f) * scale;

                // картинка строки
                var img = (RectTransform)new GameObject("Row_" + stat, typeof(RectTransform), typeof(Image)).transform;
                img.SetParent(content, false);
                img.anchorMin = img.anchorMax = new Vector2(0f, 1f);
                img.pivot = new Vector2(0f, 1f);
                img.sizeDelta = new Vector2(vpW, rowH);
                img.anchoredPosition = new Vector2(0f, top);
                var im = img.GetComponent<Image>();
                im.sprite = rowSprite;
                im.raycastTarget = false;

                // числа и полоска
                Row target, from;
                SkillState state = null;
                if (stat == "STR" || stat == "RES" || stat == "INT")
                {
                    int r = stat == "STR" ? 0 : stat == "RES" ? 1 : 2;
                    target = from = rows[r];
                    used.Add(r);
                }
                else
                {
                    state = CustomSkills.ById(stat);
                    if (state == null) continue;
                    from = rows[1];
                    target = CloneRow(from, content, state);
                    customRows[state] = target;
                }
                foreach (var (dst, f) in Pairs(target, from))
                {
                    dst.SetParent(content, true);
                    dst.localPosition = new Vector3(offsets[f].x - dx, lineY + offsets[f].y, 0f);
                }

                // подпись текстом
                string label = c.GetSkillText(stat + ".short", stat);
                var lt = (RectTransform)new GameObject("Label_" + stat, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
                lt.SetParent(content, false);
                lt.anchorMin = lt.anchorMax = new Vector2(0f, 1f);
                lt.pivot = new Vector2(0f, 1f);
                lt.sizeDelta = new Vector2((labelW - 2) * scale, (lineInRow - 1) * scale);
                lt.anchoredPosition = new Vector2(2f * scale, top - 1f * scale);
                var t = lt.GetComponent<TextMeshProUGUI>();
                t.font = font;
                t.text = label;
                t.color = state != null && ColorUtility.TryParseHtmlString(state.Def.Color, out var sc) ? sc : glowColor;
                t.alignment = TextAlignmentOptions.Right;
                t.enableAutoSizing = true;
                t.fontSizeMin = 8f;
                t.fontSizeMax = fontSize;
                t.enableWordWrapping = false;
                t.raycastTarget = false;
            }
            for (int r = 0; r < 3; r++)
                if (!used.Contains(r)) foreach (var rt in rows[r].All) rt.gameObject.SetActive(false);

            // --- 4. прокрутка: колесо над панелью + тонкая полоса справа ---
            var scroller = vp.gameObject.AddComponent<GridScroller>();
            scroller.viewport = vp;
            scroller.content = content;
            scroller.step = rowH;
            if (order.Length > visible)
            {
                var track = (RectTransform)new GameObject("CC_SkillScroll", typeof(RectTransform), typeof(Image)).transform;
                track.SetParent(back, false);
                track.anchorMin = track.anchorMax = glow.anchorMin;
                track.pivot = new Vector2(0f, 1f);
                track.sizeDelta = new Vector2(1.5f * scale, vpH);
                track.localPosition = new Vector3(glowLeft + dx + vpW + 1f * scale, vpTop, 0f);
                var ti = track.GetComponent<Image>();
                ti.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.25f);
                ti.raycastTarget = false;

                var handle = (RectTransform)new GameObject("Handle", typeof(RectTransform), typeof(Image)).transform;
                handle.SetParent(track, false);
                handle.anchorMin = new Vector2(0f, 1f);
                handle.anchorMax = new Vector2(1f, 1f);
                handle.pivot = new Vector2(0.5f, 1f);
                handle.GetComponent<Image>().color = glowColor;
                handle.gameObject.AddComponent<GridScrollHandle>().scroller = scroller;
                scroller.track = track;
                scroller.handle = handle;
            }

            Plugin.Log.LogInfo($"[{c.Id}] панель навыков: {order.Length} строк ({string.Join(", ", order)}), видно {visible}");
        }

        /// <summary>
        /// Вырезает строку [bandTop, bandTop+pitch) и стирает нарисованную подпись: всё левее
        /// вертикального разделителя в верхней половине строки (над линией).
        /// </summary>
        /// <summary>
        /// Разделитель подписи: первый столбец правее 8px, который сверху доходит вниз до самой линии под полоской
        /// (две точки прямо над линией). Буквы подписи кончаются выше, поэтому их с ним не спутать.
        /// </summary>
        private static int FindDivider(Texture2D src, int bandTop, int lineInRow)
        {
            int w = src.width, h = src.height;
            Color32[] s = src.GetPixels32();
            bool On(int x, int top) => top >= 0 && top < h && s[(h - 1 - top) * w + x].a > 128;
            for (int x = 8; x < Mathf.Min(w, 60); x++)
            {
                int up = 0;
                for (int r = 0; r < lineInRow; r++) if (On(x, bandTop + r)) up++;
                if (up >= 3 && On(x, bandTop + lineInRow - 1) && On(x, bandTop + lineInRow - 2)) return x;
            }
            return -1;
        }

        /// <summary>Вырезает строку [bandTop, bandTop+pitch) и стирает нарисованную подпись левее разделителя (над линией).</summary>
        private static Texture2D CutRow(Texture2D src, int bandTop, int pitch, int lineInRow, int labelW, out Color glowColor)
        {
            int w = src.width, h = src.height;
            Color32[] s = src.GetPixels32();
            Color32 At(int x, int top)
            {
                int y = h - 1 - top;
                return (top < 0 || top >= h) ? new Color32(0, 0, 0, 0) : s[y * w + x];
            }

            // цвет свечения — самый частый непрозрачный цвет строки
            var counts = new Dictionary<int, int>();
            for (int r = 0; r < pitch; r++)
                for (int x = 0; x < w; x++)
                {
                    var c = At(x, bandTop + r);
                    if (c.a <= 128) continue;
                    int key = (c.r << 16) | (c.g << 8) | c.b;
                    counts[key] = counts.TryGetValue(key, out int v) ? v + 1 : 1;
                }
            int best = counts.Count > 0 ? counts.OrderByDescending(kv => kv.Value).First().Key : 0x2FE081;
            glowColor = new Color32((byte)(best >> 16), (byte)(best >> 8), (byte)best, 255);

            var o = new Texture2D(w, pitch, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var d = new Color32[w * pitch];
            for (int r = 0; r < pitch; r++)
                for (int x = 0; x < w; x++)
                {
                    var c = At(x, bandTop + r);
                    if (r < lineInRow && x < labelW) c = new Color32(0, 0, 0, 0); // подпись
                    d[(pitch - 1 - r) * w + x] = c;
                }
            o.SetPixels32(d);
            o.Apply();
            return o;
        }

        private static IEnumerable<(RectTransform, RectTransform)> Pairs(Row a, Row b)
        {
            if (a.bar && b.bar) yield return (a.bar, b.bar);
            if (a.lv && b.lv) yield return (a.lv, b.lv);
            if (a.min && b.min) yield return (a.min, b.min);
            if (a.cur && b.cur) yield return (a.cur, b.cur);
            if (a.max && b.max) yield return (a.max, b.max);
            if (a.mouse && b.mouse) yield return (a.mouse, b.mouse);
        }

        private static Row CloneRow(Row src, RectTransform parent, SkillState s)
        {
            RectTransform Dup(RectTransform rt, string name)
            {
                if (rt == null) return null;
                var go = UnityEngine.Object.Instantiate(rt.gameObject, parent);
                go.name = name;
                go.SetActive(true);
                return go.transform as RectTransform;
            }
            var row = new Row
            {
                bar = Dup(src.bar, "Bar_" + s.Def.Id),
                lv = Dup(src.lv, "LV_" + s.Def.Id),
                min = Dup(src.min, s.Def.Id + "Min"),
                cur = Dup(src.cur, s.Def.Id + "Cur"),
                max = Dup(src.max, s.Def.Id + "Max"),
                mouse = Dup(src.mouse, "Mouseover_" + s.Def.Id),
            };
            var tip = row.mouse != null ? row.mouse.GetComponent<UITooltip>() : null;
            if (tip != null)
            {
                tip.skipLocale = true;
                tip.tipName = CustomSkills.Name(s.Def);
                tip.tipDesc = CustomSkills.Desc(s.Def);
            }
            return row;
        }

        // ---------- поиск строк на картинке ----------

        /// <summary>
        /// Линии под полоской опыта: длинная горизонтальная линия, у которой слева пунктир.
        /// Возвращает номера строк пикселей сверху вниз.
        /// </summary>
        private static List<int> Underlines(Texture2D t)
        {
            var res = new List<int>();
            Color32[] px = t.GetPixels32();
            int w = t.width, h = t.height;
            int prefix = Mathf.Min(28, w);
            for (int top = 0; top < h; top++)
            {
                int y = h - 1 - top; // в текстуре y снизу
                int opaque = 0, transitions = 0;
                bool prev = false;
                for (int x = 0; x < w; x++)
                {
                    bool on = px[y * w + x].a > 128;
                    if (on) opaque++;
                    if (x < prefix && x > 0 && on != prev) transitions++;
                    prev = on;
                }
                if (opaque >= w * 0.6f && transitions >= 6) res.Add(top);
            }
            return res;
        }

        private static Texture2D ReadableCopy(Sprite s)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(SpriteSwap.SpriteToPng(s));
            return t;
        }

        /// <summary>Y центра строки пикселей картинки свечения в локальных координатах панели.</summary>
        private static float LineY(RectTransform glow, int pxFromTop, float scale)
        {
            float top = glow.localPosition.y + (1f - glow.pivot.y) * glow.rect.height;
            return top - (pxFromTop + 0.5f) * scale;
        }

        private static float GlowLeft(RectTransform glow) =>
            glow.localPosition.x - glow.pivot.x * glow.rect.width;

    }
}
