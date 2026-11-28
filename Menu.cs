using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CustomCharacters
{
    /// <summary>
    /// Меню выбора: добавляет карточки паков (копии слота Дюны) и собирает всё в сетку 3 в ряд с прокруткой.
    /// Сломанные паки — красные карточки с текстом ошибки, играть ими нельзя.
    /// </summary>
    internal static class Menu
    {
        public static void AddSlots(PreRunScript pr)
        {
            if (pr.charImages == null || pr.charImages.Count < 3) return;
            if (pr.charImages.Exists(i => i != null && i.name.StartsWith("CustomChar_"))) return; // уже добавлены

            if (Plugin.LogMenuLayout.Value) LogLayout(pr);

            // --- совместимость с чужими модами персонажей ---
            // Они могли уже добавить свои слоты в ванильные списки. Их не трогаем, а свои номера
            // берём ПОСЛЕ всех существующих. Списки выравниваем по длине, чтобы номера совпадали.
            int foreign = pr.charImages.Count - Plugin.FirstCustomIndex;
            if (foreign > 0)
                Plugin.Log.LogInfo($"В меню уже есть чужие слоты: {foreign} ({string.Join(", ", pr.charImages.GetRange(Plugin.FirstCustomIndex, foreign).ConvertAll(i => i ? i.name : "null"))}) — оставляю их, свои ставлю после");
            while (pr.charInnerImages.Count < pr.charImages.Count) pr.charInnerImages.Add(null);
            while (pr.charPodiums.Count < pr.charImages.Count) pr.charPodiums.Add(null);
            int nextIndex = pr.charImages.Count;
            foreach (var ch in Plugin.Characters) ch.Index = nextIndex++;

            Image src = pr.charImages[2];
            Image prev = pr.charImages[1];
            Vector2 step = src.rectTransform.anchoredPosition - prev.rectTransform.anchoredPosition;
            if (src.transform.parent != prev.transform.parent || step.sqrMagnitude < 1f)
                step = new Vector2(src.rectTransform.rect.width * 1.1f, 0f);

            if (Plugin.DumpTemplates.Value) DumpScreen(pr);

            int k = 0;
            foreach (var c in Plugin.Characters)
            {
                k++;
                Vector2 offset = step * k;
                if (Plugin.DumpTemplates.Value && !c.IsBroken) Templates.DumpVanilla(c, pr);

                // основная картинка (с кнопкой)
                GameObject go = Object.Instantiate(src.gameObject, src.transform.parent);
                go.name = "CustomChar_" + c.Id;
                foreach (var tip in go.GetComponentsInChildren<UITooltip>(true)) Object.DestroyImmediate(tip);
                var outer = go.GetComponent<Image>();
                outer.rectTransform.anchoredPosition = src.rectTransform.anchoredPosition + offset;

                Image inner = CloneRelated(pr.charInnerImages[2], src, go, offset);
                Image podium = CloneRelated(pr.charPodiums[2], src, go, offset);

                if (Plugin.DumpTemplates.Value && !c.IsBroken) Templates.DumpMenu(c, outer, inner);

                // свои картинки слота
                string portraitFile = c.UiFile("portrait.png");
                string outerFile = c.UiFile("portrait_outer.png");

                // нет своего портрета — показываем портрет базы (слот склонирован с Дюны)
                if (!c.IsBroken && !File.Exists(portraitFile) && !File.Exists(outerFile) && c.BaseType != 2)
                    CopySlotLook(pr, c.BaseType, outer, inner, podium);
                if (File.Exists(outerFile))
                    SetSprite(outer, SpriteSwap.LoadTexture(outerFile), "portrait_outer.png");
                else if (File.Exists(portraitFile))
                    SetSprite(outer, MakeOutline(SpriteSwap.LoadTexture(portraitFile)), "обводка из portrait.png");
                SetSprite(inner, File.Exists(portraitFile) ? SpriteSwap.LoadTexture(portraitFile) : null, "portrait.png");

                var button = go.GetComponent<Button>();
                if (button != null)
                {
                    button.onClick = new Button.ButtonClickedEvent(); // убираем вызов SelectCharacter(2)
                    int idx = c.Index;
                    button.onClick.AddListener(() => pr.SelectCharacter(idx));
                    // сломанный пак кликается — чтобы справа показать ошибку; старт при этом заблокирован
                    button.interactable = c.IsBroken || IsUnlocked(c);
                }
                if (c.IsBroken)
                {
                    AddErrorLabel(go, pr, c);
                    var tip = go.AddComponent<UITooltip>();
                    tip.skipLocale = true;
                    tip.tipName = (CustomCharacter.IsRussian() ? "Ошибка пака " : "Pack error ") + c.FolderName;
                    tip.tipDesc = c.Error;
                }
                else if (!IsUnlocked(c))
                {
                    var tip = go.AddComponent<UITooltip>();
                    tip.skipLocale = true;
                    tip.tipName = Locale.GetOther("characterunlock");
                    tip.tipDesc = Locale.GetOther("characterunlockdsc");
                }

                // списки должны совпадать по длине и индексу с номером персонажа
                pr.charImages.Add(outer);
                pr.charInnerImages.Add(inner);
                pr.charPodiums.Add(podium);
            }

            BuildGrid(pr);
            if (Plugin.LogMenuLayout.Value) LogLayout(pr);
        }

        // ===================== Новый экран выбора =====================
        //
        //  ┌──────────── CharSelect (1728 x 1080) ────────────┐
        //  │  Slide (левая половина)   │  Bottom (правая)      │
        //  │  сетка 3 в ряд + прокрутка│  Name / Stats / Desc  │
        //  │                           │  ───── Separator ──── │
        //  │                           │  Gameplay (особ.)     │
        //  │                           │  [ START      ][BACK] │
        //  └───────────────────────────┴───────────────────────┘

        public const int Columns = 3;

        /// <summary>Ноги всех ванильных персонажей стоят на 51 единицу выше низа слота (там подиум).</summary>
        private const float FeetOffset = 51f;

        private static void BuildGrid(PreRunScript pr)
        {
            var slots = pr.charImages;
            var slide = slots[0].transform.parent as RectTransform;
            var charSelect = slide != null ? slide.parent as RectTransform : null;
            if (slide == null || charSelect == null) return;

            if (Plugin.NewSelectScreen.Value) LayoutRightPanel(pr, charSelect);

            // --- левая половина: Slide растягиваем на всю высоту ---
            if (Plugin.NewSelectScreen.Value)
            {
                slide.anchorMin = new Vector2(0f, 0f);
                slide.anchorMax = new Vector2(0.5f, 1f);
                slide.offsetMin = slide.offsetMax = Vector2.zero;
            }

            // карточки: всё, что лежит в Slide (ванильные, паки, чужие моды, положившие слот туда же)
            var cards = new System.Collections.Generic.List<Image>();
            foreach (var s in slots) if (s != null && s.transform.parent == slide) cards.Add(s);

            float W = slide.rect.width, H = slide.rect.height;
            float pad = 24f, barW = 12f, barGap = 18f;
            float vpW = W - pad * 2 - barW - barGap, vpH = H - pad * 2;

            float maxW = 0f, maxH = 0f;
            foreach (var c in cards) { maxW = Mathf.Max(maxW, c.rectTransform.rect.width); maxH = Mathf.Max(maxH, c.rectTransform.rect.height); }
            float colW = vpW / Columns;
            float scale = Mathf.Min(1f, colW * 0.9f / maxW);
            float pitch = (maxH + FeetOffset + 24f) * scale;
            int rows = (cards.Count + Columns - 1) / Columns;
            float contentH = rows * pitch;

            // viewport: маска по прямоугольнику
            var vpGo = new GameObject("CC_CharGrid", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var vp = (RectTransform)vpGo.transform;
            vp.SetParent(slide, false);
            vp.SetSiblingIndex(0);
            vp.anchorMin = vp.anchorMax = new Vector2(0f, 1f);
            vp.pivot = new Vector2(0f, 1f);
            vp.sizeDelta = new Vector2(vpW, vpH);
            vp.anchoredPosition = new Vector2(pad, -pad);
            vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(vp, false);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(vpW, contentH);
            content.anchoredPosition = Vector2.zero;

            for (int g = 0; g < cards.Count; g++)
            {
                int col = g % Columns, row = g / Columns;
                var rt = cards[g].rectTransform;
                rt.SetParent(content, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one * scale;
                float h = rt.rect.height * scale;
                float rowBottom = -(row + 1) * pitch;
                rt.anchoredPosition = new Vector2(colW * (col + 0.5f), rowBottom + FeetOffset * scale + h * 0.5f);
            }

            // прокрутка — своя: колесо над сеткой + перетаскивание ползунка
            var scroller = vpGo.AddComponent<GridScroller>();
            scroller.viewport = vp;
            scroller.content = content;
            scroller.step = pitch * 0.5f;

            if (contentH > vpH + 1f)
            {
                var track = (RectTransform)new GameObject("CC_Scrollbar", typeof(RectTransform), typeof(Image)).transform;
                track.SetParent(slide, false);
                track.anchorMin = track.anchorMax = new Vector2(0f, 1f);
                track.pivot = new Vector2(0f, 1f);
                track.sizeDelta = new Vector2(barW, vpH);
                track.anchoredPosition = new Vector2(pad + vpW + barGap, -pad);
                track.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);

                var handle = (RectTransform)new GameObject("Handle", typeof(RectTransform), typeof(Image)).transform;
                handle.SetParent(track, false);
                handle.anchorMin = new Vector2(0f, 1f);
                handle.anchorMax = new Vector2(1f, 1f);
                handle.pivot = new Vector2(0.5f, 1f);
                handle.GetComponent<Image>().color = Color.white;
                var drag = handle.gameObject.AddComponent<GridScrollHandle>();
                drag.scroller = scroller;

                scroller.track = track;
                scroller.handle = handle;
            }

            Plugin.Log.LogInfo($"Сетка персонажей: {cards.Count} карточек, {rows} ряд(а), масштаб {scale:0.00}, шаг ряда {pitch:0}, видно {vpH:0} из {contentH:0}");
        }

        /// <summary>Правая половина: инфо сверху, черта, особенности, внизу START и BACK.</summary>
        private static void LayoutRightPanel(PreRunScript pr, RectTransform charSelect)
        {
            var bottom = pr.charSelectName != null ? pr.charSelectName.transform.parent as RectTransform : null;
            if (bottom == null) return;

            // правая половина; верх/низ/правый край рамки уводим за экран, остаётся левая граница — разделитель
            bottom.anchorMin = new Vector2(0.5f, 0f);
            bottom.anchorMax = new Vector2(1f, 1f);
            bottom.offsetMin = new Vector2(0f, -30f);
            bottom.offsetMax = new Vector2(30f, 30f);

            const float m = 32f;     // поля
            const float line = 0.5f; // доля высоты, где горизонтальная черта (от низа)
            const float btnH = 96f;

            RectTransform Child(string name) => bottom.Find(name) as RectTransform;
            void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
            {
                if (rt == null) return;
                rt.anchorMin = aMin; rt.anchorMax = aMax;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = offMin; rt.offsetMax = offMax;
            }

            // Bottom вылезает на 30 за экран сверху/снизу/справа — учитываем в отступах
            const float o = 30f;
            Place(Child("Name"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(m, -o - m - 56f), new Vector2(-o - m, -o - m));
            Place(Child("Stats"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(m, -o - m - 56f - 130f), new Vector2(-o - m, -o - m - 66f));
            Place(Child("Description"), new Vector2(0f, line), new Vector2(1f, 1f), new Vector2(m, m), new Vector2(-o - m, -o - m - 56f - 140f));
            Place(Child("Separator"), new Vector2(0f, line), new Vector2(1f, line), new Vector2(0f, -1.5f), new Vector2(-o, 1.5f));
            Place(Child("Gameplay"), new Vector2(0f, 0f), new Vector2(1f, line), new Vector2(m, o + btnH + m), new Vector2(-o - m, -m));
            Place(Child("Start"), new Vector2(0f, 0f), new Vector2(0.72f, 0f), new Vector2(0f, o), new Vector2(0f, o + btnH));
            Place(Child("Back"), new Vector2(0.72f, 0f), new Vector2(1f, 0f), new Vector2(0f, o), new Vector2(-o, o + btnH));

            Plugin.Log.LogInfo("Экран выбора: инфо перенесено в правую половину");
        }

        /// <summary>Внешний вид ванильного слота (картинки, размеры, подиум) — на карточку пака.</summary>
        private static void CopySlotLook(PreRunScript pr, int from, Image outer, Image inner, Image podium)
        {
            void Copy(Image src, Image dst)
            {
                if (src == null || dst == null) return;
                dst.sprite = src.sprite;
                dst.rectTransform.sizeDelta = src.rectTransform.sizeDelta;
                dst.rectTransform.anchoredPosition = src.rectTransform.anchoredPosition;
            }
            var so = pr.charImages[from];
            if (so != null && outer != null)
            {
                outer.sprite = so.sprite;
                outer.rectTransform.sizeDelta = so.rectTransform.sizeDelta;
            }
            Copy(pr.charInnerImages.Count > from ? pr.charInnerImages[from] : null, inner);
            Copy(pr.charPodiums.Count > from ? pr.charPodiums[from] : null, podium);
        }

        /// <summary>Красная надпись «ОШИБКА» поверх карточки сломанного пака.</summary>
        private static void AddErrorLabel(GameObject card, PreRunScript pr, CustomCharacter c)
        {
            var rt = card.transform as RectTransform;
            var go = new GameObject("CC_ErrorLabel", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            var lrt = (RectTransform)go.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = new Vector2(0f, 0.3f);
            lrt.anchorMax = new Vector2(1f, 0.7f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var t = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (pr.charSelectName != null) t.font = pr.charSelectName.font;
            bool ru = CustomCharacter.IsRussian();
            string first = c.Error.Split('\n')[0];
            if (first.Length > 70) first = first.Substring(0, 67) + "...";
            t.text = $"<b>{(ru ? "ОШИБКА" : "ERROR")}</b>\n<size=55%>{c.FolderName}\n{first}</size>";
            t.color = new Color(1f, 0.33f, 0.33f);
            t.alignment = TMPro.TextAlignmentOptions.Center;
            t.enableWordWrapping = true;
            t.fontSize = rt.rect.width * 0.16f;
            t.raycastTarget = false;
        }

        /// <summary>Разметка всего экрана выбора — в _dump рядом с dll, для отладки раскладки.</summary>
        private static void DumpScreen(PreRunScript pr)
        {
            try
            {
                string dir = Path.Combine(Plugin.PluginDir, "_dump");
                string file = Path.Combine(dir, "select_screen_layout.txt");
                if (File.Exists(file) || pr.runSettingsScreen == null) return;
                Directory.CreateDirectory(dir);
                PanelDump.DumpTree(pr.runSettingsScreen.transform, file);
                Plugin.Log.LogInfo("Разметка экрана выбора: " + file);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Не удалось выгрузить разметку экрана: " + e.Message); }
        }

        public static bool IsUnlocked(CustomCharacter c) =>
            c.AlwaysUnlocked || PlayerPrefs.GetInt("wonchar" + c.BaseType) > 0;

        /// <summary>Находит копию связанного элемента внутри клона, либо клонирует его отдельно.</summary>
        private static Image CloneRelated(Image related, Image srcRoot, GameObject cloneRoot, Vector2 offset)
        {
            if (related == null) return null;
            if (related == srcRoot) return cloneRoot.GetComponent<Image>();
            if (related.transform.IsChildOf(srcRoot.transform))
            {
                string path = RelativePath(srcRoot.transform, related.transform);
                var t = cloneRoot.transform.Find(path);
                if (t != null) return t.GetComponent<Image>();
            }
            var copy = Object.Instantiate(related.gameObject, related.transform.parent);
            copy.name = related.gameObject.name + "_" + cloneRoot.name;
            var img = copy.GetComponent<Image>();
            img.rectTransform.anchoredPosition = related.rectTransform.anchoredPosition + offset;
            return img;
        }

        private static string RelativePath(Transform root, Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null && p != root; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        /// <summary>
        /// Обводка как у игры: силуэт портрета, расширенный на 1 пиксель во все 8 сторон,
        /// на холсте на 2 пикселя больше (97x170 -> 99x172), сплошной белый.
        /// </summary>
        internal static Texture2D MakeOutline(Texture2D src)
        {
            if (src == null) return null;
            int w = src.width, h = src.height;
            Color32[] s = src.GetPixels32();
            var o = new Texture2D(w + 2, h + 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var d = new Color32[(w + 2) * (h + 2)];
            for (int y = 0; y < h + 2; y++)
            for (int x = 0; x < w + 2; x++)
            {
                bool on = false;
                for (int dy = -1; dy <= 1 && !on; dy++)
                for (int dx = -1; dx <= 1 && !on; dx++)
                {
                    int sx = x - 1 + dx, sy = y - 1 + dy;
                    if (sx >= 0 && sy >= 0 && sx < w && sy < h && s[sy * w + sx].a > 0) on = true;
                }
                d[y * (w + 2) + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
            o.SetPixels32(d);
            o.Apply();
            return o;
        }

        internal static void SetSprite(Image img, Texture2D tex, string file)
        {
            if (img == null || tex == null) return;
            if (img.sprite != null)
            {
                // картинка другого размера: растягиваем рамку слота так, чтобы пиксели остались того же размера
                Vector2 origSize = img.sprite.rect.size;
                var rt = img.rectTransform;
                if (origSize.x > 0 && origSize.y > 0 && (tex.width != (int)origSize.x || tex.height != (int)origSize.y))
                {
                    Vector2 k = new Vector2(tex.width / origSize.x, tex.height / origSize.y);
                    rt.sizeDelta = new Vector2(rt.rect.width * k.x, rt.rect.height * k.y) - (rt.rect.size - rt.sizeDelta);
                    Plugin.Log.LogInfo($"{Path.GetFileName(file)}: {tex.width}x{tex.height} вместо {origSize.x}x{origSize.y}, рамка растянута");
                }
                img.sprite = SpriteSwap.MakeLike(img.sprite, tex, warnSize: false);
            }
            else img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static string PathOf(Transform t)
        {
            if (t == null) return "-";
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        private static void LogLayout(PreRunScript pr)
        {
            for (int i = 0; i < pr.charImages.Count; i++)
            {
                var img = pr.charImages[i];
                var inner = pr.charInnerImages.Count > i ? pr.charInnerImages[i] : null;
                var pod = pr.charPodiums.Count > i ? pr.charPodiums[i] : null;
                string owner = i < Plugin.FirstCustomIndex ? "игра" : Plugin.ByIndex(i) is CustomCharacter c ? "пак " + c.Id : "чужой мод";
                Plugin.Log.LogInfo($"slot {i} [{owner}]: image={PathOf(img ? img.transform : null)} pos={(img ? img.rectTransform.anchoredPosition.ToString() : "-")}" +
                                   $" inner={PathOf(inner ? inner.transform : null)} podium={PathOf(pod ? pod.transform : null)}");
            }
        }
    }
}
