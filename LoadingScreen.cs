using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace CustomCharacters
{
    /// <summary>
    /// Окно загрузки (генерация мира): игра показывает персонажа в капсуле спуска —
    ///   podImages[charType]              — первый спуск (белый),
    ///   podImages[charType + половина]   — между слоями (красится в цвет глубины).
    /// Выбирается по номеру базы, поэтому без замены пак показывается как его база.
    /// В паке: sprites/ui/loading_pod.png и sprites/ui/loading_layer.png (необязательно, по отдельности).
    /// Шаблоны игры выгружаются в _dump/loading/ при DumpTemplates.
    /// </summary>
    [HarmonyPatch(typeof(WorldGeneration), "Start")]
    internal static class LoadingScreenPatch
    {
        private static void Postfix(WorldGeneration __instance)
        {
            var c = Plugin.Active;
            var pods = __instance.podImages;
            if (c == null || c.IsBroken || pods == null || pods.Length < 2) return;
            try
            {
                int half = pods.Length / 2;
                int first = c.BaseType, layer = c.BaseType + half;
                if (layer >= pods.Length) return;

                if (Plugin.DumpTemplates.Value) Dump(c, pods[first], pods[layer]);

                Sprite a = Load(c, "loading_pod.png", pods[first]);
                Sprite b = Load(c, "loading_layer.png", pods[layer]);
                if (a == null && b == null) return;

                // массив общий для всех персонажей — меняем копию, чтобы не задеть оригинал
                var copy = (Sprite[])pods.Clone();
                if (a != null) copy[first] = a;
                if (b != null) copy[layer] = b;
                __instance.podImages = copy;
                Plugin.Log.LogInfo($"[{c.Id}] окно загрузки: {(a != null ? "loading_pod.png " : "")}{(b != null ? "loading_layer.png" : "")}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Окно загрузки: " + e.Message);
            }
        }

        private static Sprite Load(CustomCharacter c, string file, Sprite orig)
        {
            string p = c.UiFile(file);
            if (orig == null || !File.Exists(p)) return null;
            var tex = SpriteSwap.LoadTexture(p);
            return tex != null ? SpriteSwap.MakeLike(orig, tex) : null;
        }

        private static void Dump(CustomCharacter c, Sprite first, Sprite layer)
        {
            string dir = Path.Combine(c.Folder, "_dump", "loading");
            if (Directory.Exists(dir)) return;
            Directory.CreateDirectory(dir);
            if (first != null) File.WriteAllBytes(Path.Combine(dir, "loading_pod.png"), SpriteSwap.SpriteToPng(first));
            if (layer != null) File.WriteAllBytes(Path.Combine(dir, "loading_layer.png"), SpriteSwap.SpriteToPng(layer));
            Plugin.Log.LogInfo($"[{c.Id}] шаблоны окна загрузки: {dir}");
        }
    }
}
