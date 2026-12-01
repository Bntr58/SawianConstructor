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
    internal static class PanelDump
    {
        private static bool done;

        public static void TryDump(WoundView view)
        {
            if (done || !Plugin.DumpTemplates.Value || Plugin.Active == null || view == null) return;
            if (!view.gameObject.activeInHierarchy) return;

            string dir = Path.Combine(Plugin.Active.Folder, "_dump", "uni_health");
            if (Directory.Exists(dir)) { done = true; return; }
            done = true;

            try
            {
                var anchors = new Component[] { view.speciesText, view.versionText, view.bodyStatText, view.brainHealthText, view.bpmText, view.limbNameText }
                    .Where(x => x != null).Select(x => x.transform).ToList();
                Transform root = anchors.Count > 0 ? CommonAncestor(anchors) : view.transform;

                Directory.CreateDirectory(dir);
                DumpSprites(root, dir);

                string fields = Path.Combine(dir, "variants");
                Directory.CreateDirectory(fields);
                foreach (var f in typeof(WoundView).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                {
                    if (f.FieldType == typeof(Sprite))
                        SaveSprite(f.GetValue(view) as Sprite, fields, f.Name);
                    else if (f.FieldType == typeof(Sprite[]) && f.GetValue(view) is Sprite[] arr)
                        for (int i = 0; i < arr.Length; i++) SaveSprite(arr[i], fields, $"{f.Name}_{i}");
                }

                DumpTree(root, Path.Combine(dir, "layout.txt"));
                if (root is RectTransform rt) view.StartCoroutine(Screenshot(rt, Path.Combine(dir, "_screenshot.png")));
                Plugin.Log.LogInfo($"[{Plugin.Active.Id}] панель UNI-HEALTH выгружена: {dir}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Не удалось выгрузить панель UNI-HEALTH: " + e);
            }
        }

        private static void SaveSprite(Sprite s, string dir, string prefix)
        {
            if (s == null) return;
            string name = string.Concat((prefix + " (" + s.name + ")").Split(Path.GetInvalidFileNameChars()));
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), SpriteSwap.SpriteToPng(s));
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
