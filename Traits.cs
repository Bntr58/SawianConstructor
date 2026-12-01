using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class TraitSet
    {
        public HashSet<int> Quirks = new HashSet<int>();
        public float HeatResistance, ColdResistance;
        public bool NeuralBoosterUsed, BraingrowHollow;
        // null = as the base; false removes Milky's narcolepsy, true gives it to anyone.
        public bool? Narcolepsy;

        public bool Any => Quirks.Count > 0 || HeatResistance > 0 || ColdResistance > 0 || NeuralBoosterUsed || BraingrowHollow || Narcolepsy != null;

        public static TraitSet Parse(JObject t, CustomCharacter owner)
        {
            var s = new TraitSet();
            if (t == null) return s;
            if (t["quirks"] is JArray qa)
                foreach (var q in qa)
                {
                    string id = ((string)q ?? "").Trim();
                    int i = VanillaQuirks.All.FindIndex(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    if (i < 0)
                        owner.AddError($"Неизвестная особенность «{id}». Доступны: {string.Join(", ", VanillaQuirks.All.Select(x => x.Id))}",
                                       $"Unknown quirk \"{id}\". Available: {string.Join(", ", VanillaQuirks.All.Select(x => x.Id))}");
                    else s.Quirks.Add(i);
                }
            s.HeatResistance = Mathf.Clamp01((float?)t["heatResistance"] ?? 0f);
            s.ColdResistance = Mathf.Clamp01((float?)t["coldResistance"] ?? 0f);
            s.NeuralBoosterUsed = (bool?)t["neuralBoosterUsed"] ?? false;
            s.BraingrowHollow = (bool?)t["braingrowHollow"] ?? false;
            if (t["narcolepsy"] != null)
            {
                if (t["narcolepsy"].Type != JTokenType.Boolean)
                    owner.AddError("traits.narcolepsy: нужно true или false.", "traits.narcolepsy: expected true or false.");
                else s.Narcolepsy = (bool)t["narcolepsy"];
            }
            return s;
        }
    }

    internal static class VanillaQuirks
    {
        public class Quirk
        {
            public string Id, DescRu;
            public int CharType;
            public Func<MethodBase>[] Targets;
            public int Index;
        }

        public static readonly List<Quirk> All = new List<Quirk>
        {
            new Quirk { Id = "milky.marksman", CharType = 1, DescRu = "клавиши для огнестрела и счётчик патронов",
                Targets = new Func<MethodBase>[] { () => AccessTools.Method(typeof(PlayerCamera), "HandleInput"), () => AccessTools.Method(typeof(PlayerCamera), "HandleGunMenu") } },
            new Quirk { Id = "milky.nightVision", CharType = 1, DescRu = "ночное зрение",
                Targets = new Func<MethodBase>[] { () => AccessTools.Method(typeof(PlayerCamera), "HandleScreenShaders") } },
            new Quirk { Id = "milky.ironPsyche", CharType = 1, DescRu = "железная психика: вместо селфхарма — рвота, срыв только на самом дне; не обнимается без нужды",
                Targets = new Func<MethodBase>[] { () => AccessTools.Method(typeof(SelfHarmer), "AttemptHarm"), () => AccessTools.Method(typeof(TraderScript), "TryHug") } },
        };

        static VanillaQuirks() { for (int i = 0; i < All.Count; i++) All[i].Index = i; }

        private static readonly FieldInfo CharTypeField = AccessTools.Field(typeof(Body), nameof(Body.charType));
        private static readonly MethodInfo Route = AccessTools.Method(typeof(VanillaQuirks), nameof(CharTypeFor));

        public static int CharTypeFor(Body body, int quirk)
        {
            var c = Plugin.Active;
            if (c != null && c.Traits.Quirks.Contains(quirk) && PlayerCamera.main != null && PlayerCamera.main.body == body)
                return All[quirk].CharType;
            return body.charType;
        }

        public static void Apply(Harmony harmony)
        {
            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(VanillaQuirks), nameof(Transpile)));
            var done = new HashSet<MethodBase>();
            foreach (var q in All)
                foreach (var t in q.Targets)
                {
                    MethodBase m = null;
                    try { m = t(); } catch { }
                    if (m == null) { Plugin.Log.LogWarning($"Особенность {q.Id}: метод игры не найден"); continue; }
                    if (!done.Add(m)) continue;
                    try { harmony.Patch(m, transpiler: transpiler); }
                    catch (Exception e) { Plugin.Log.LogError($"Особенности: не удалось пропатчить {m.Name}: {e.Message}"); }
                }
        }

        private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = instructions.ToList();
            var mine = All.Where(q => q.Targets.Any(t => { try { return t() == original; } catch { return false; } })).ToList();
            int n = 0;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (!code[i].LoadsField(CharTypeField)) continue;
                int cmp = LdcValue(code[i + 1]);
                var q = mine.FirstOrDefault(x => x.CharType == cmp);
                if (q == null) continue;
                var ld = new CodeInstruction(OpCodes.Ldc_I4, q.Index).MoveLabelsFrom(code[i]);
                code[i] = new CodeInstruction(OpCodes.Call, Route);
                code.Insert(i, ld);
                i++; n++;
            }
            Plugin.Log.LogInfo($"Особенности: {original.DeclaringType?.Name}.{original.Name} — проверок подменено {n} ({string.Join(", ", mine.Select(x => x.Id))})");
            return code;
        }

        private static int LdcValue(CodeInstruction ci)
        {
            if (ci.opcode == OpCodes.Ldc_I4_0) return 0;
            if (ci.opcode == OpCodes.Ldc_I4_1) return 1;
            if (ci.opcode == OpCodes.Ldc_I4_2) return 2;
            if (ci.opcode == OpCodes.Ldc_I4_S && ci.operand is sbyte sb) return sb;
            if (ci.opcode == OpCodes.Ldc_I4 && ci.operand is int iv) return iv;
            return -1;
        }
    }

    internal class TemperatureTrait : MonoBehaviour
    {
        public Body body;
        public float heat, cold;
        private float last;
        private bool synced;

        public void Resync() { if (body != null) { last = body.temperature; synced = true; } }

        private void LateUpdate()
        {
            if (body == null) return;
            if (!synced) { Resync(); return; }
            float now = body.temperature, delta = now - last;
            if (delta > 0f && now > 37f && heat > 0f) now = last + delta * (1f - heat);
            else if (delta < 0f && now < 37f && cold > 0f) now = last + delta * (1f - cold);
            if (now != body.temperature) body.temperature = now;
            last = now;
        }
    }

    internal static class TraitApplier
    {
        private static bool braingrowHooked;

        public static void ApplyToBody(CustomCharacter c, Body body)
        {
            if (!braingrowHooked) { braingrowHooked = true; HookBraingrow(); }
            var t = c.Traits;
            if (!t.Any || body == null) return;

            if (t.HeatResistance > 0f || t.ColdResistance > 0f)
            {
                var tt = body.gameObject.GetComponent<TemperatureTrait>();
                if (tt == null) tt = body.gameObject.AddComponent<TemperatureTrait>();
                tt.body = body; tt.heat = t.HeatResistance; tt.cold = t.ColdResistance;
            }

            if (t.NeuralBoosterUsed && !body.usedNeuralBooster)
            {
                body.usedNeuralBooster = true;
                body.maxSpeed *= 1.25f;
                body.moveForce *= 1.25f;
                body.jumpSpeed *= 1.2f;
            }

            if (t.Narcolepsy != null) Narcolepsy.ApplyToBody(body, t.Narcolepsy.Value);

            Plugin.Log.LogInfo($"[{c.Id}] особенности: " + string.Join(", ", new[]
            {
                t.Quirks.Count > 0 ? string.Join(", ", t.Quirks.Select(i => VanillaQuirks.All[i].Id)) : null,
                t.HeatResistance > 0 ? $"жар −{t.HeatResistance:P0}" : null,
                t.ColdResistance > 0 ? $"холод −{t.ColdResistance:P0}" : null,
                t.NeuralBoosterUsed ? "нейробустер принят" : null,
                t.BraingrowHollow ? "мозгорост → опустошённость" : null,
                t.Narcolepsy == true ? "нарколепсия" : t.Narcolepsy == false ? "без нарколепсии" : null,
            }.Where(x => x != null)));
        }

        public static void HookBraingrow()
        {
            if (!Liquids.Registry.TryGetValue("braingrow", out var lt) || lt.onDrink == null)
            {
                Plugin.Log.LogWarning("Особенности: жидкость braingrow не найдена");
                return;
            }
            var orig = lt.onDrink;
            lt.onDrink = (ml, body) =>
            {
                orig(ml, body);
                var c = Plugin.Active;
                if (c == null || !c.Traits.BraingrowHollow || body == null || PlayerCamera.main == null || PlayerCamera.main.body != body) return;
                body.shock = Mathf.Max(body.shock, 10f);
                body.Ragdoll();
                if (!body.GetComponent<MindwipeScript>()) body.gameObject.AddComponent<MindwipeScript>();
                Plugin.Log.LogInfo($"[{c.Id}] мозгорост → опустошённость");
            };
        }

        public static void ResyncPlayer()
        {
            var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            var tt = body != null ? body.GetComponent<TemperatureTrait>() : null;
            if (tt != null) tt.Resync();
        }
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.TryLoadGame))]
    internal static class TraitLoadPatch
    {
        private static void Postfix() => TraitApplier.ResyncPlayer();
    }
}

namespace CustomCharacters
{
    // Milky's narcolepsy: a faster sleep cycle (Body.sleepCycleSpeed on her prefab)
    // and no "slept badly" debuff on waking (Body.WakeUp checks charType == 1).
    internal static class Narcolepsy
    {
        private static float? milkySpeed, expiSpeed;

        private static float PrefabSpeed(string prefab, ref float? cache)
        {
            if (cache == null)
            {
                var go = Resources.Load<GameObject>("Special/Characters/" + prefab);
                var b = go != null ? go.GetComponentInChildren<Body>(true) : null;
                cache = b != null ? b.sleepCycleSpeed : 1f;
            }
            return cache.Value;
        }

        public static void ApplyToBody(Body body, bool on)
        {
            body.sleepCycleSpeed = on ? PrefabSpeed("Milky", ref milkySpeed) : PrefabSpeed("Experiment", ref expiSpeed);
        }

        public static bool? ForBody(Body body)
        {
            var c = Plugin.Active;
            if (c == null || c.Traits.Narcolepsy == null || PlayerCamera.main == null || PlayerCamera.main.body != body) return null;
            return c.Traits.Narcolepsy;
        }
    }

    [HarmonyPatch(typeof(Body), nameof(Body.WakeUp))]
    internal static class NarcolepsyWakeUpPatch
    {
        private static void Prefix(Body __instance, out int __state)
        {
            __state = __instance.charType;
            var n = Narcolepsy.ForBody(__instance);
            if (n == null) return;
            if (n.Value) __instance.charType = 1;
            else if (__instance.charType == 1) __instance.charType = 0;
        }

        private static void Postfix(Body __instance, int __state) => __instance.charType = __state;
    }
}
