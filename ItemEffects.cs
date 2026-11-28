using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class ItemEffect
    {
        public HashSet<string> Ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<FieldInfo, float> Fields = new Dictionary<FieldInfo, float>();
        public float Over, Chance = 1f;
        public bool Vomit, Ragdoll, Hollow;
        public List<string> Say = new List<string>();

        public static ItemEffect Parse(JObject j, CustomCharacter owner)
        {
            var e = new ItemEffect
            {
                Over = Mathf.Max(0f, (float?)j["over"] ?? 0f),
                Chance = Mathf.Clamp01((float?)j["chance"] ?? 1f),
                Vomit = (bool?)j["vomit"] ?? false,
                Ragdoll = (bool?)j["ragdoll"] ?? false,
                Hollow = (bool?)j["hollow"] ?? false,
            };
            if (j["items"] is JArray ia) foreach (var t in ia) { var s = ((string)t ?? "").Trim(); if (s.Length > 0) e.Ids.Add(s); }
            else if (j["items"] != null) e.Ids.Add(((string)j["items"]).Trim());
            if (e.Ids.Count == 0)
                owner.AddError("В itemEffects есть запись без \"items\".", "An itemEffects entry has no \"items\".");

            if (j["effects"] is JObject fx)
                foreach (var p in fx.Properties())
                {
                    var f = AccessTools.Field(typeof(Body), p.Name);
                    if (f == null || f.FieldType != typeof(float))
                    {
                        owner.AddError($"itemEffects: у тела нет числового поля «{p.Name}» (например: sicknessAmount, happiness, hunger, thirst, temperature, energy).",
                                       $"itemEffects: the body has no numeric field \"{p.Name}\" (e.g. sicknessAmount, happiness, hunger, thirst, temperature, energy).");
                        continue;
                    }
                    e.Fields[f] = (float?)p.Value ?? 0f;
                }

            if (j["say"] is JArray sa) foreach (var t in sa) { var s = (string)t; if (!string.IsNullOrEmpty(s)) e.Say.Add(s); }
            else if (j["say"] != null) e.Say.Add((string)j["say"]);
            return e;
        }

        public void Fire(Body body, float scale)
        {
            if (UnityEngine.Random.value > Chance) return;
            if (Fields.Count > 0)
            {
                if (Over <= 0f) foreach (var kv in Fields) kv.Key.SetValue(body, (float)kv.Key.GetValue(body) + kv.Value * scale);
                else ItemEffectRunner.For(body).Spread(Fields, scale, Over);
            }
            if (Vomit && body.vomiter != null) body.vomiter.Vomit();
            if (Ragdoll) body.Ragdoll();
            if (Hollow && !body.GetComponent<MindwipeScript>()) body.gameObject.AddComponent<MindwipeScript>();
            if (Say.Count > 0 && body.talker != null)
            {
                string key = Say[UnityEngine.Random.Range(0, Say.Count)];
                var lines = Locale.GetCharacter(key);
                if (lines == null || lines.Count == 0 || (lines.Count == 1 && lines[0] == key))
                    Plugin.Log.LogWarning($"itemEffects: реплики «{key}» нет ни в паке, ни у базы");
                else body.talker.Talk(lines, null, true, true);
            }
        }
    }

    internal class ItemEffectRunner : MonoBehaviour
    {
        public static ItemEffectRunner For(Body body)
        {
            var r = body.GetComponent<ItemEffectRunner>();
            if (r == null) r = body.gameObject.AddComponent<ItemEffectRunner>();
            return r;
        }

        public void Spread(Dictionary<FieldInfo, float> fields, float scale, float seconds) =>
            StartCoroutine(Run(new Dictionary<FieldInfo, float>(fields), scale, seconds));

        private IEnumerator Run(Dictionary<FieldInfo, float> fields, float scale, float seconds)
        {
            var body = GetComponent<Body>();
            float t = 0f;
            while (t < seconds && body != null)
            {
                float dt = Mathf.Min(Time.deltaTime, seconds - t);
                t += dt;
                foreach (var kv in fields) kv.Key.SetValue(body, (float)kv.Key.GetValue(body) + kv.Value * scale * dt / seconds);
                yield return null;
            }
        }
    }

    internal static class ItemEffects
    {
        private static bool liquidsHooked;

        private static HashSet<string> AllIds() =>
            new HashSet<string>(Plugin.Working.SelectMany(c => c.ItemEffects).SelectMany(e => e.Ids), StringComparer.OrdinalIgnoreCase);

        private static void Fire(string id, Body body, float scale)
        {
            var c = Plugin.Active;
            if (c == null || body == null || PlayerCamera.main == null || PlayerCamera.main.body != body) return;
            foreach (var e in c.ItemEffects)
                if (e.Ids.Contains(id))
                {
                    try { e.Fire(body, scale); }
                    catch (Exception ex) { Plugin.Log.LogWarning($"[{c.Id}] itemEffects {id}: {ex.Message}"); }
                }
        }

        public static void HookItems()
        {
            var ids = AllIds();
            if (ids.Count == 0 || Item.GlobalItems == null) return;
            HookLiquids(ids);
            int n = 0;
            foreach (var id in ids)
            {
                if (Liquids.Registry.ContainsKey(id)) continue;
                if (!Item.GlobalItems.TryGetValue(id, out var info) || info == null)
                {
                    Plugin.Log.LogWarning($"itemEffects: в игре нет предмета или жидкости «{id}»");
                    continue;
                }
                var orig = info.useAction;
                string key = id;
                info.useAction = (b, it) => { orig?.Invoke(b, it); Fire(key, b, 1f); };
                n++;
            }
            Plugin.Log.LogInfo($"itemEffects: предметов под наблюдением {n}");
        }

        private static void HookLiquids(HashSet<string> ids)
        {
            if (liquidsHooked) return;
            liquidsHooked = true;
            int n = 0;
            foreach (var id in ids)
            {
                if (!Liquids.Registry.TryGetValue(id, out var lt) || lt == null) continue;
                var orig = lt.onDrink;
                string key = id;
                lt.onDrink = (ml, b) => { orig?.Invoke(ml, b); Fire(key, b, ml / 1000f); };
                n++;
            }
            Plugin.Log.LogInfo($"itemEffects: жидкостей под наблюдением {n}");
        }
    }

    [HarmonyPatch(typeof(Item), nameof(Item.SetupItems))]
    internal static class SetupItemsPatch
    {
        private static void Postfix()
        {
            try { ItemEffects.HookItems(); }
            catch (Exception e) { Plugin.Log.LogError("itemEffects: " + e); }
        }
    }
}
