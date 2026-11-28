using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CustomCharacters
{
    /// <summary>
    /// Каталог «хуков» — мест в коде игры, где навык что-то делает (эффект) или где начисляется опыт.
    /// Свой навык из character.json забирает хуки себе: в этих местах вместо STR/RES берётся его уровень,
    /// а опыт из этих источников идёт ему.
    ///
    /// Технически: один транспайлер проходит по каждому методу из таблицы и заменяет
    ///   skills.STRFrom10 / RESFrom10          ->  SkillRouter.From10(skills, хук)
    ///   skills.AddExp(stat, xp)                ->  SkillRouter.AddExp(skills, stat, xp, хук)
    /// Конкретное место узнаётся по числу рядом (например «* 0.025f» — боль), как в исходнике игры.
    /// </summary>
    internal static class SkillHooks
    {
        public enum Kind { Effect, Xp, Level }

        public class Hook
        {
            public string Id;
            public Kind Kind;
            public int Stat;               // 0 STR, 1 RES
            public Func<MethodBase> Target;
            public float Constant;         // число рядом, по которому узнаём место
            public string DescRu, DescEn;
            public int Index;
            public bool Applied;
        }

        public static readonly List<Hook> All = new List<Hook>();

        private static MethodBase M(Type t, string name) => AccessTools.Method(t, name);
        private static MethodBase Coroutine(Type t, string name) => AccessTools.EnumeratorMoveNext(AccessTools.Method(t, name));

        static SkillHooks()
        {
            void E(string id, int stat, Func<MethodBase> target, float c, string ru, string en) =>
                All.Add(new Hook { Id = id, Kind = Kind.Effect, Stat = stat, Target = target, Constant = c, DescRu = ru, DescEn = en });
            void X(string id, int stat, Func<MethodBase> target, float c, string ru, string en) =>
                All.Add(new Hook { Id = id, Kind = Kind.Xp, Stat = stat, Target = target, Constant = c, DescRu = ru, DescEn = en });
            // все чтения skills.INT в методе (там нет числа-метки, поэтому хук = метод целиком)
            void L(string id, Func<MethodBase> target, string ru, string en) =>
                All.Add(new Hook { Id = id, Kind = Kind.Level, Stat = 2, Target = target, DescRu = ru, DescEn = en });

            // ---- эффекты STR ----
            E("attackDamage", 0, () => M(typeof(Body), "Attack"), 0.0334f, "урон в ближнем бою (+3.34% за уровень от 10)", "melee damage (+3.34% per level from 10)");
            E("throwStrength", 0, () => M(typeof(Body), "ThrowVelocity"), 0.1f, "сила броска (+10% за уровень)", "throw strength (+10% per level)");
            E("carryCapacitySTR", 0, () => M(typeof(Body), "HandlePeriodicChecks"), 0.5f, "грузоподъёмность, часть от STR (берётся меньшая из STR и RES)", "carrying capacity, STR part (the lower of STR and RES counts)");
            E("minigameHandStrength", 0, () => M(typeof(MinigameBase), "UpdateHandPhysics"), 0.3f, "сила руки в мини-играх", "hand strength in minigames");
            E("pushupSpeed", 0, () => Coroutine(typeof(Body), "DoWorkout"), 0.07f, "скорость отжиманий", "push-up speed");

            // ---- эффекты RES ----
            E("painTolerance", 1, () => M(typeof(Body), "HandleBody"), 0.025f, "терпимость к боли (-2.5% боли за уровень)", "pain tolerance (-2.5% pain per level)");
            E("staminaRegen", 1, () => M(typeof(Body), "HandleBody"), 0.02f, "восстановление выносливости (+2% за уровень)", "stamina regeneration (+2% per level)");
            E("carryCapacityRES", 1, () => M(typeof(Body), "HandlePeriodicChecks"), 0.5f, "грузоподъёмность, часть от RES", "carrying capacity, RES part");
            E("handShake", 1, () => M(typeof(MinigameBase), "GetMousePos"), 0.06f, "дрожь рук в мини-играх (-6% за уровень выше 10)", "hand shake in minigames (-6% per level above 10)");
            E("squatSpeed", 1, () => Coroutine(typeof(Body), "DoWorkout"), 0.07f, "скорость приседаний", "squat speed");

            // ---- опыт STR ----
            X("pushups", 0, () => Coroutine(typeof(Body), "DoWorkout"), 0.5f, "отжимания", "push-ups");
            X("plankSTR", 0, () => Coroutine(typeof(Body), "DoWorkout"), 0.25f, "планка (часть STR)", "plank (STR part)");
            X("attack", 0, () => M(typeof(Body), "Attack"), 300f, "удары по врагам", "hitting enemies");
            X("overEncumberedSTR", 0, () => M(typeof(Body), "HandlePeriodicChecks"), 0.1f, "движение с перегрузом (часть STR)", "moving over-encumbered (STR part)");

            // ---- опыт RES ----
            X("squats", 1, () => Coroutine(typeof(Body), "DoWorkout"), 0.4f, "приседания", "squats");
            X("plankRES", 1, () => Coroutine(typeof(Body), "DoWorkout"), 0.25f, "планка (часть RES)", "plank (RES part)");
            X("landing", 1, () => M(typeof(Body), "OnCollisionEnter2D"), 0.5f, "жёсткое приземление с высоты", "hard landing from height");
            X("jump", 1, () => M(typeof(Body), "Jump"), 0.1f, "прыжок", "jump");
            X("wallJump", 1, () => M(typeof(Body), "Jump"), 0.05f, "прыжок от стены", "wall jump");
            X("pain", 1, () => M(typeof(Body), "HandleBody"), 0.0125f, "боль в сознании", "being in pain while conscious");
            X("overEncumberedRES", 1, () => M(typeof(Body), "HandlePeriodicChecks"), 0.1f, "движение с перегрузом (часть RES)", "moving over-encumbered (RES part)");
            X("creatureKill", 1, () => M(typeof(SpiderHandler), "AnimalDeath"), 100f, "убийство существ", "killing creatures");
            X("traderDeath", 1, () => M(typeof(TraderScript), "OnWillRenderObject"), 60f, "смерть торговца на глазах", "witnessing a trader's death");

            // ---- эффекты INT ----
            E("traderReputation", 2, () => M(typeof(TraderScript), "MeetPlayer"), 4f, "стартовая репутация у торговца (+4 за уровень от 10)", "starting reputation with traders (+4 per level from 10)");
            E("defibEstimate", 2, () => M(typeof(ManualDefibMinigame), "GetEstimationRange"), 5f, "точность ручной дефибрилляции (разброс −5 за уровень)", "manual defibrillation accuracy (−5 spread per level)");
            L("lockpicking", () => M(typeof(LockpingMinigame), "Start"), "уровень взлома отмычкой", "lockpicking level");
            L("lockpickingRequirement", () => M(typeof(Openable), "OnUse"), "можно ли вообще взламывать (нужно 10+)", "whether you can lockpick at all (needs 10+)");
            L("reading", () => AccessTools.PropertyGetter(typeof(Body), "canRead"), "умение читать (нужно 5+)", "being able to read (needs 5+)");
            L("itemRecognition", () => AccessTools.PropertyGetter(typeof(Recognition), "recognizable"), "распознавание предметов", "recognizing items");

            // ---- опыт INT ----
            X("haggle", 2, () => M(typeof(TraderScript), "TryHaggle"), 2.5f, "удачный торг", "successful haggling");
            X("traderBuy", 2, () => M(typeof(TraderScript), "TryPurchase"), 1f, "покупка у торговца", "buying from a trader");
            X("readPda", 2, () => M(typeof(EPdaScript), "Use"), 35f, "чтение КПК в первый раз", "reading a PDA for the first time");
            X("firstCraft", 2, () => M(typeof(Recipe), "TryMake"), 10f, "первый крафт рецепта", "crafting a recipe for the first time");
            X("depth", 2, () => M(typeof(WorldGeneration), "IncreaseDepthByLayer"), 80f, "спуск на новый слой", "descending to a new layer");

            for (int i = 0; i < All.Count; i++) All[i].Index = i;
        }

        public static Hook ById(string id) => All.FirstOrDefault(h => h.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

        // ---------- установка ----------

        private static readonly MethodInfo GetSTR = AccessTools.PropertyGetter(typeof(Skills), nameof(Skills.STRFrom10));
        private static readonly MethodInfo GetRES = AccessTools.PropertyGetter(typeof(Skills), nameof(Skills.RESFrom10));
        private static readonly MethodInfo GetINT = AccessTools.PropertyGetter(typeof(Skills), nameof(Skills.INTFrom10));
        private static readonly FieldInfo FieldINT = AccessTools.Field(typeof(Skills), nameof(Skills.INT));
        private static readonly MethodInfo RouteLevel = AccessTools.Method(typeof(SkillRouter), nameof(SkillRouter.Level));
        private static readonly MethodInfo AddExpMi = AccessTools.Method(typeof(Skills), nameof(Skills.AddExp));
        private static readonly MethodInfo RouteFrom10 = AccessTools.Method(typeof(SkillRouter), nameof(SkillRouter.From10));
        private static readonly MethodInfo RouteAddExp = AccessTools.Method(typeof(SkillRouter), nameof(SkillRouter.AddExp));

        public static void Apply(Harmony harmony)
        {
            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(SkillHooks), nameof(Transpile)));
            var methods = new HashSet<MethodBase>();
            foreach (var h in All)
            {
                MethodBase m = null;
                try { m = h.Target(); } catch { }
                if (m == null) { Plugin.Log.LogWarning($"Хук {h.Id}: метод игры не найден"); continue; }
                methods.Add(m);
            }
            foreach (var m in methods)
            {
                try { harmony.Patch(m, transpiler: transpiler); }
                catch (Exception e) { Plugin.Log.LogError($"Хуки: не удалось пропатчить {m.DeclaringType?.Name}.{m.Name}: {e.Message}"); }
            }
            var missing = All.Where(h => !h.Applied).Select(h => h.Id).ToList();
            Plugin.Log.LogInfo($"Хуки навыков: работает {All.Count - missing.Count} из {All.Count}" +
                               (missing.Count > 0 ? $". Не найдены (игра обновилась?): {string.Join(", ", missing)}" : ""));
        }

        private static bool IsFloat(CodeInstruction ci, float v) =>
            ci.opcode == OpCodes.Ldc_R4 && ci.operand is float f && Mathf.Abs(f - v) < 1e-5f;

        /// <summary>Номер навыка в AddExp(stat, …): ищем ldc.i4.0/1 назад от вызова.</summary>
        private static int StatBefore(List<CodeInstruction> code, int i)
        {
            for (int k = i - 1; k >= Math.Max(0, i - 12); k--)
            {
                if (code[k].opcode == OpCodes.Ldc_I4_0) return 0;
                if (code[k].opcode == OpCodes.Ldc_I4_1) return 1;
                if (code[k].opcode == OpCodes.Ldc_I4_2) return 2;
            }
            return -1;
        }

        private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = instructions.ToList();
            var mine = All.Where(h => { try { return h.Target() == original; } catch { return false; } }).ToList();
            for (int i = 0; i < code.Count; i++)
            {
                var ci = code[i];
                if (ci.LoadsField(FieldINT))
                {
                    var lv = mine.FirstOrDefault(x => x.Kind == Kind.Level);
                    if (lv == null) continue;
                    var ld = new CodeInstruction(OpCodes.Ldc_I4, lv.Index).MoveLabelsFrom(ci);
                    code[i] = new CodeInstruction(OpCodes.Call, RouteLevel);
                    code.Insert(i, ld);
                    i++;
                    lv.Applied = true;
                }
                else if ((ci.Calls(GetSTR) || ci.Calls(GetRES) || ci.Calls(GetINT)) && i + 1 < code.Count)
                {
                    int stat = ci.Calls(GetSTR) ? 0 : ci.Calls(GetRES) ? 1 : 2;
                    var h = mine.FirstOrDefault(x => x.Kind == Kind.Effect && x.Stat == stat && !x.Applied && IsFloat(code[i + 1], x.Constant));
                    if (h == null) continue;
                    var ld = new CodeInstruction(OpCodes.Ldc_I4, h.Index).MoveLabelsFrom(ci);
                    code[i] = new CodeInstruction(OpCodes.Call, RouteFrom10);
                    code.Insert(i, ld);
                    i++;
                    h.Applied = true;
                }
                else if (ci.Calls(AddExpMi))
                {
                    int stat = StatBefore(code, i);
                    Hook h = null;
                    for (int k = i - 1; k >= Math.Max(0, i - 10) && h == null; k--)
                        h = mine.FirstOrDefault(x => x.Kind == Kind.Xp && x.Stat == stat && !x.Applied && IsFloat(code[k], x.Constant));
                    if (h == null) continue;
                    var ld = new CodeInstruction(OpCodes.Ldc_I4, h.Index).MoveLabelsFrom(ci);
                    code[i] = new CodeInstruction(OpCodes.Call, RouteAddExp);
                    code.Insert(i, ld);
                    i++;
                    h.Applied = true;
                }
            }
            return code;
        }
    }

    /// <summary>Куда идёт значение навыка и опыт в каждом хуке — решает активный персонаж.</summary>
    public static class SkillRouter
    {
        private static bool IsPlayer(Skills s)
        {
            var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            return body != null && body.skills == s;
        }

        public static float From10(Skills s, int hook)
        {
            if (IsPlayer(s))
            {
                var owner = CustomSkills.EffectOwner(hook);
                if (owner != null) return owner.Level - 10f;
            }
            switch (SkillHooks.All[hook].Stat) { case 0: return s.STRFrom10; case 1: return s.RESFrom10; default: return s.INTFrom10; }
        }

        /// <summary>Вместо skills.INT (целый уровень) там, где игра сравнивает его напрямую.</summary>
        public static int Level(Skills s, int hook)
        {
            if (IsPlayer(s))
            {
                var owner = CustomSkills.EffectOwner(hook);
                if (owner != null) return owner.Level;
            }
            return s.INT;
        }

        public static void AddExp(Skills s, int stat, float xp, int hook)
        {
            if (IsPlayer(s) && CustomSkills.RouteXp(hook, xp)) return; // забрал свой навык
            s.AddExp(stat, xp);
        }
    }
}
