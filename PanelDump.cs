using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomCharacters
{
    /// <summary>
    /// Выгрузка панели навыков (STR / RES / INT) в _dump/original/skill_panel:
    /// все её спрайты, скриншот панели как она выглядит на экране и layout.txt с разметкой.
    /// Делается один раз, когда панель впервые видна на экране.
    /// </summary>
    internal static class PanelDump
    {
        private static bool done;

        public static void TryDump(WoundView view)
        {
            if (done || !Plugin.DumpTemplates.Value || Plugin.Active == null) return;
            if (view.skillTexts == null || view.skillTexts.Length < 3 || view.skillBars == null || view.skillBars.Length < 3) return;

            // отдельная папка: в старой skill_panel лежат твои правки, а спрайты там могли быть обрезаны атласом
            string dir = Path.Combine(Plugin.Active.Folder, "_dump", "original", "skill_panel_full");
            if (Directory.Exists(dir)) { done = true; return; }
            done = true;

            try
            {
                var parts = view.skillTexts.Select(t => t.transform)
                    .Concat(view.skillBars.Select(b => b.transform)).ToList();
                Transform root = CommonAncestor(parts);
                // рамка обычно — родитель строк; берём его, если он не слишком большой
                Transform dumpRoot = root.parent != null && root.parent.GetComponentsInChildren<Transform>(true).Length <= 80
                    ? root.parent : root;

                Directory.CreateDirectory(dir);
                DumpSprites(dumpRoot, dir);
                File.WriteAllText(Path.Combine(dir, "layout.txt"), Layout(view, root, dumpRoot), Encoding.UTF8);
                Plugin.Log.LogInfo($"[{Plugin.Active.Id}] панель навыков выгружена: {dir}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Не удалось выгрузить панель навыков: " + e);
            }
        }

        private static Transform CommonAncestor(List<Transform> ts)
        {
            var chain = new List<Transform>();
            for (var p = ts[0]; p != null; p = p.parent) chain.Add(p);
            return chain.First(a => ts.All(t => t.IsChildOf(a)));
        }

        private static void DumpSprites(Transform root, string dir)
        {
            var seen = new HashSet<string>();
            foreach (var s in SpriteSwap.AllSprites(root.gameObject))
            {
                string name = string.Concat(s.name.Split(Path.GetInvalidFileNameChars()));
                if (!seen.Add(name)) continue;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), SpriteSwap.SpriteToPng(s));
            }
        }

        private static string Layout(WoundView view, Transform rowsRoot, Transform dumpRoot)
        {
            var sb = new StringBuilder();
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            string V(Vector2 v) => $"({F(v.x)}, {F(v.y)})";

            sb.AppendLine("Панель навыков. Координаты — anchoredPosition / sizeDelta в единицах UI, спрайты лежат рядом как <имя>.png");
            sb.AppendLine($"Корень выгрузки: {TPath(dumpRoot)}");
            sb.AppendLine($"Общий предок строк: {TPath(rowsRoot)}");
            sb.AppendLine();
            for (int i = 0; i < view.skillBars.Length; i++)
                sb.AppendLine($"skillBars[{i}] = {TPath(view.skillBars[i].transform)}");
            string[] meaning = { "уровень", "мин. опыт", "опыт", "макс. опыт" };
            for (int i = 0; i < view.skillTexts.Length; i++)
                sb.AppendLine($"skillTexts[{i}] ({meaning[i / 3]} {new[] { "STR", "RES", "INT" }[i % 3]}) = {TPath(view.skillTexts[i].transform)}");
            sb.AppendLine();
            Walk(dumpRoot, 0, sb, F, V);
            return sb.ToString();
        }

        /// <summary>Дерево объектов UI с позициями, размерами, спрайтами и текстами — в текстовый файл.</summary>
        public static void DumpTree(Transform root, string file)
        {
            var sb = new StringBuilder();
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            string V(Vector2 v) => $"({F(v.x)}, {F(v.y)})";
            sb.AppendLine($"Корень: {TPath(root)}  (pos/size — anchoredPosition/sizeDelta в единицах UI)");
            sb.AppendLine();
            Walk(root, 0, sb, F, V);
            File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
        }

        private static void Walk(Transform t, int depth, StringBuilder sb, Func<float, string> F, Func<Vector2, string> V)
        {
            var rt = t as RectTransform;
            string pad = new string(' ', depth * 2);
            sb.Append(pad).Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append(" [выкл]");
            if (rt != null)
                sb.Append($"  pos={V(rt.anchoredPosition)} size={V(rt.sizeDelta)} rect={V(rt.rect.size)} anchors={V(rt.anchorMin)}-{V(rt.anchorMax)} pivot={V(rt.pivot)}");
            if (t.localScale != Vector3.one) sb.Append($" scale={V(t.localScale)}");
            var img = t.GetComponent<Image>();
            if (img != null)
            {
                sb.Append($"  Image[{(img.sprite ? img.sprite.name + " " + img.sprite.rect.width + "x" + img.sprite.rect.height : "нет спрайта")}, type={img.type}");
                if (img.type == Image.Type.Filled) sb.Append($", fill={img.fillMethod}");
                sb.Append($", color=#{ColorUtility.ToHtmlStringRGBA(img.color)}]");
            }
            var tmp = t.GetComponent<TMP_Text>();
            if (tmp != null)
                sb.Append($"  Text[\"{tmp.text.Replace("\n", "\\n")}\", size={F(tmp.fontSize)}, align={tmp.alignment}, font={(tmp.font ? tmp.font.name : "-")}]");
            if (t.GetComponent<FilledImagePP>() != null) sb.Append("  FilledImagePP");
            sb.AppendLine();
            foreach (Transform c in t) Walk(c, depth + 1, sb, F, V);
        }

        private static string TPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        /// <summary>Скриншот кадра, обрезанный по прямоугольнику панели на экране.</summary>
        private static IEnumerator Screenshot(RectTransform rt, string file)
        {
            yield return new WaitForEndOfFrame();
            if (rt == null) yield break;
            Texture2D shot = null;
            try
            {
                var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
                int x = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x)), 0, Screen.width - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, b.y)), 0, Screen.height - 1);
                int w = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(b.x - a.x)), 1, Screen.width - x);
                int h = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(b.y - a.y)), 1, Screen.height - y);
                shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(x, y, w, h), 0, 0);
                shot.Apply();
                File.WriteAllBytes(file, shot.EncodeToPNG());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Не удалось снять скриншот панели: " + e.Message);
            }
            finally
            {
                if (shot != null) UnityEngine.Object.Destroy(shot);
            }
        }
    }
}
