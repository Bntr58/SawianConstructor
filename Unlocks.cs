using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class UnlockRule
    {
        public Dictionary<string, int> Kill = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Craft = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Pickup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public int Depth;
        public int Deaths;
        public List<string> Win;
        public List<string> Endings = new List<string>();
        public List<string> Achievements = new List<string>();
        public bool Any;

        public static readonly string[] EndingNames = { "biopod", "escape", "merc" };
        private static readonly HashSet<string> Keys = new HashSet<string>
            { "kill", "craft", "pickup", "depth", "deaths", "win", "ending", "achievement", "mode" };

        public static UnlockRule Parse(JToken t, CustomCharacter c)
        {
            if (!(t is JObject o))
            {
                c.AddError("\"unlock\" должен быть блоком { ... }.", "\"unlock\" must be a { ... } block.");
                return null;
            }
            var r = new UnlockRule();
            foreach (var p in o.Properties())
                if (!Keys.Contains(p.Name))
                    c.AddError($"unlock: неизвестное условие «{p.Name}». Можно: {string.Join(", ", Keys)}.",
                               $"unlock: unknown condition \"{p.Name}\". Allowed: {string.Join(", ", Keys)}.");

            Counts(o["kill"], r.Kill, "kill", c);
            Counts(o["craft"], r.Craft, "craft", c);
            Counts(o["pickup"], r.Pickup, "pickup", c);
            r.Depth = (int?)o["depth"] ?? 0;
            r.Deaths = (int?)o["deaths"] ?? 0;

            var win = o["win"];
            if (win != null)
            {
                if (win.Type == JTokenType.Boolean) r.Win = (bool)win ? new List<string>() : null;
                else r.Win = List(win);
            }
            r.Endings = List(o["ending"]);
            foreach (var e in r.Endings)
                if (!EndingNames.Contains(e, StringComparer.OrdinalIgnoreCase))
                    c.AddError($"unlock: концовка «{e}» неизвестна. Можно: biopod, escape, merc.",
                               $"unlock: unknown ending \"{e}\". Allowed: biopod, escape, merc.");
            r.Achievements = List(o["achievement"]).Select(a => a.ToUpperInvariant()).ToList();

            string mode = (string)o["mode"] ?? "all";
            if (mode.Equals("any", StringComparison.OrdinalIgnoreCase)) r.Any = true;
            else if (!mode.Equals("all", StringComparison.OrdinalIgnoreCase))
                c.AddError($"unlock: mode может быть \"all\" или \"any\", а не «{mode}».", $"unlock: mode must be \"all\" or \"any\", not \"{mode}\".");

            if (r.Goals().Count == 0)
                c.AddWarning("unlock: нет ни одного условия, персонаж открыт сразу.", "unlock: no conditions, the character is unlocked right away.");
            return r;
        }

        private static List<string> List(JToken t)
        {
            if (t == null) return new List<string>();
            if (t is JArray a) return a.Select(x => ((string)x ?? "").Trim()).Where(x => x != "").ToList();
            return new List<string> { ((string)t ?? "").Trim() };
        }

        private static void Counts(JToken t, Dictionary<string, int> into, string name, CustomCharacter c)
        {
            if (t == null) return;
            if (t is JObject o)
            {
                foreach (var p in o.Properties())
                {
                    if (p.Value.Type != JTokenType.Integer || (int)p.Value < 1)
                        c.AddError($"unlock.{name}: у «{p.Name}» нужно целое число от 1.", $"unlock.{name}: \"{p.Name}\" needs a whole number from 1.");
                    else into[p.Name.Trim()] = (int)p.Value;
                }
            }
            else foreach (var id in List(t)) into[id] = 1;
        }

        public class Goal
        {
            public string Ru, En;
            public int Have, Need;
            public bool Done => Have >= Need;
        }

        public List<Goal> Goals()
        {
            var g = new List<Goal>();
            void Add(string ru, string en, int have, int need) => g.Add(new Goal { Ru = ru, En = en, Have = Math.Min(have, need), Need = need });

            foreach (var k in Kill)
            {
                string n = k.Key == "any" ? null : Locale.GetBuilding(k.Key);
                Add(n == null ? "Убить любых существ" : $"Убить: {n}", n == null ? "Kill any creatures" : $"Kill: {n}", UnlockProgress.Get("kill:" + k.Key), k.Value);
            }
            foreach (var k in Craft)
            {
                string n = k.Key == "any" ? null : Locale.GetItem(k.Key);
                Add(n == null ? "Скрафтить что угодно" : $"Скрафтить: {n}", n == null ? "Craft anything" : $"Craft: {n}", UnlockProgress.Get("craft:" + k.Key), k.Value);
            }
            foreach (var k in Pickup)
            {
                string n = Locale.GetItem(k.Key);
                Add($"Найти: {n}", $"Find: {n}", UnlockProgress.Get("pickup:" + k.Key), k.Value);
            }
            if (Depth > 0)
                Add($"Добраться до слоя {Depth}", $"Reach layer {Depth}", UnlockProgress.MaxDepth(), Depth);
            if (Deaths > 0)
                Add($"Умереть {Deaths} раз", $"Die {Deaths} times", PlayerPrefs.GetInt("deathcount"), Deaths);
            if (Win != null)
            {
                if (Win.Count == 0) Add("Пройти игру", "Beat the game", UnlockProgress.AnyWin() ? 1 : 0, 1);
                else foreach (var w in Win)
                {
                    string n = UnlockProgress.CharName(w);
                    Add($"Пройти игру за: {n}", $"Beat the game as: {n}", UnlockProgress.Won(w) ? 1 : 0, 1);
                }
            }
            if (Endings.Count > 0)
            {
                string ru = string.Join(" / ", Endings.Select(e => EndingRu(e)));
                string en = string.Join(" / ", Endings.Select(e => EndingEn(e)));
                Add($"Концовка: {ru}", $"Ending: {en}", Endings.Any(e => UnlockProgress.Get("ending:" + e.ToLowerInvariant()) > 0) ? 1 : 0, 1);
            }
            foreach (var a in Achievements)
                Add($"Достижение: {a}", $"Achievement: {a}", UnlockProgress.HasAchievement(a) ? 1 : 0, 1);
            return g;
        }

        public static string EndingRu(string e)
        {
            switch (e.ToLowerInvariant()) { case "biopod": return "биокапсула"; case "escape": return "побег"; case "merc": return "наёмники"; default: return e; }
        }

        public static string EndingEn(string e)
        {
            switch (e.ToLowerInvariant()) { case "biopod": return "biopod"; case "escape": return "escape"; case "merc": return "mercenaries"; default: return e; }
        }

        public bool Complete()
        {
            var g = Goals();
            if (g.Count == 0) return true;
            return Any ? g.Any(x => x.Done) : g.All(x => x.Done);
        }

        public string Describe()
        {
            bool ru = CustomCharacter.IsRussian();
            var sb = new StringBuilder();
            sb.Append(Any ? (ru ? "Выполни любое:" : "Do any of these:") : (ru ? "Выполни всё:" : "Do all of these:"));
            foreach (var x in Goals())
            {
                sb.Append('\n');
                sb.Append(x.Done ? "<color=#7dff8a>[+] " : "<color=#bbbbbb>[ ] ");
                sb.Append(ru ? x.Ru : x.En);
                if (x.Need > 1) sb.Append($"  {x.Have}/{x.Need}");
                sb.Append("</color>");
            }
            return sb.ToString();
        }
    }

    internal static class UnlockProgress
    {
        private const string Key = "sawian_progress";
        private static Dictionary<string, int> data;
        private static HashSet<string> unlocked;

        private static Dictionary<string, int> Data
        {
            get
            {
                if (data != null) return data;
                data = new Dictionary<string, int>();
                try
                {
                    string s = PlayerPrefs.GetString(Key, "");
                    if (s != "")
                        foreach (var p in JObject.Parse(s).Properties()) data[p.Name] = (int)p.Value;
                }
                catch (Exception e) { Plugin.Log.LogWarning("Прогресс разблокировок не прочитан: " + e.Message); }
                return data;
            }
        }

        private static void Save()
        {
            var o = new JObject();
            foreach (var p in Data) o[p.Key] = p.Value;
            PlayerPrefs.SetString(Key, o.ToString(Newtonsoft.Json.Formatting.None));
        }

        public static int Get(string key) => Data.TryGetValue(key.ToLowerInvariant(), out var v) ? v : 0;

        public static int MaxDepth() => Math.Max(Get("depth"), PlayerPrefs.GetInt("deepestlayer"));

        public static bool HasAchievement(string a)
        {
            if (Get("ach:" + a) > 0) return true;
            try
            {
                var set = SteamManager.instance != null ? Traverse.Create(SteamManager.instance).Field("unlockedAchievements").GetValue<HashSet<string>>() : null;
                return set != null && set.Contains(a);
            }
            catch { return false; }
        }

        public static int VanillaIndex(string name) =>
            Array.FindIndex(CustomCharacter.BaseNames, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

        public static bool Won(string who)
        {
            int v = VanillaIndex(who);
            if (v >= 0 && PlayerPrefs.GetInt("wonchar" + v) > 0) return true;
            return Get("win:" + who) > 0;
        }

        public static bool AnyWin() =>
            Enumerable.Range(0, 3).Any(i => PlayerPrefs.GetInt("wonchar" + i) > 0) || Data.Keys.Any(k => k.StartsWith("win:"));

        public static string CharName(string who)
        {
            var c = Plugin.Working.FirstOrDefault(x => x.Id.Equals(who, StringComparison.OrdinalIgnoreCase));
            if (c != null) return c.GetMenuText("name") ?? c.Id;
            int v = VanillaIndex(who);
            if (v >= 0)
            {
                string n = Locale.GetOther("char" + v + "name");
                return string.IsNullOrEmpty(n) || n == "char" + v + "name" ? CustomCharacter.BaseNames[v] : n;
            }
            return who;
        }

        private static bool InRun =>
            WorldGeneration.world != null && WorldGeneration.world.biomeOverride != WorldGeneration.OverrideSceneType.Tutorial
            && PlayerCamera.main != null && PlayerCamera.main.body != null;

        public static void Add(string key, int amount = 1, bool force = false)
        {
            if (!force && !InRun) return;
            key = key.ToLowerInvariant();
            Data[key] = (Data.TryGetValue(key, out var v) ? v : 0) + amount;
            if (Plugin.LogUnlockEvents.Value) Plugin.Log.LogInfo($"[разблокировки] {key} = {Data[key]}");
            Save();
            Check();
        }

        public static void SetMax(string key, int value)
        {
            if (!InRun) return;
            key = key.ToLowerInvariant();
            if (Data.TryGetValue(key, out var v) && v >= value) return;
            Data[key] = value;
            if (Plugin.LogUnlockEvents.Value) Plugin.Log.LogInfo($"[разблокировки] {key} = {value}");
            Save();
            Check();
        }

        private static HashSet<string> Unlocked
        {
            get
            {
                if (unlocked != null) return unlocked;
                unlocked = new HashSet<string>(PlayerPrefs.GetString("sawian_unlocked", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
                return unlocked;
            }
        }

        public static bool IsUnlocked(CustomCharacter c)
        {
            if (Unlocked.Contains(c.Id)) return true;
            if (!c.Unlock.Complete()) return false;
            MarkUnlocked(c, alert: false);
            return true;
        }

        private static void MarkUnlocked(CustomCharacter c, bool alert)
        {
            Unlocked.Add(c.Id);
            PlayerPrefs.SetString("sawian_unlocked", string.Join("|", Unlocked));
            PlayerPrefs.Save();
            Plugin.Log.LogInfo($"[{c.Id}] персонаж разблокирован");
            if (alert && PlayerCamera.main != null)
            {
                string n = c.GetMenuText("name") ?? c.Id;
                PlayerCamera.main.DoAlert(CustomCharacter.IsRussian() ? $"Открыт новый персонаж: {n}" : $"New character unlocked: {n}", true);
            }
        }

        public static void Check()
        {
            foreach (var c in Plugin.Working)
                if (c.Unlock != null && !Unlocked.Contains(c.Id) && c.Unlock.Complete())
                    MarkUnlocked(c, alert: true);
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey("sawian_unlocked");
            PlayerPrefs.Save();
            data = null;
            unlocked = null;
            Plugin.Log.LogInfo("Разблокировки паков сброшены (ResetUnlocks)");
        }

        public static void Validate()
        {
            foreach (var c in Plugin.Working.ToList())
                if (c.Unlock?.Win != null)
                    foreach (var w in c.Unlock.Win)
                        if (VanillaIndex(w) < 0 && !Plugin.Characters.Any(x => x.Id != null && x.Id.Equals(w, StringComparison.OrdinalIgnoreCase)))
                            c.AddWarning($"unlock.win: персонажа «{w}» нет. Можно Experiment, Milky, Dune или id пака.",
                                         $"unlock.win: there is no character \"{w}\". Use Experiment, Milky, Dune or a pack id.");
            foreach (var c in Plugin.Working)
                if (c.Unlock != null && !c.AlwaysUnlocked)
                    Plugin.Log.LogInfo($"[{c.Id}] " + (Unlocked.Contains(c.Id) ? "уже открыт" : "условия открытия:\n" + System.Text.RegularExpressions.Regex.Replace(c.Unlock.Describe(), "<[^>]+>", "")));
        }

        private static readonly HashSet<int> counted = new HashSet<int>();

        public static void Kill(GameObject go, string id)
        {
            if (go == null || string.IsNullOrEmpty(id) || !counted.Add(go.GetInstanceID())) return;
            var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (body == null || Vector2.Distance(go.transform.position, body.transform.position) > 32f) return;
            Add("kill:" + id);
            Add("kill:any");
        }

        public static void Pickup(Item item)
        {
            if (item == null || string.IsNullOrEmpty(item.id) || !counted.Add(item.GetInstanceID())) return;
            Add("pickup:" + item.id);
        }
    }

    [HarmonyPatch(typeof(BuildingEntity), nameof(BuildingEntity.CheckDamage))]
    internal static class UnlockKillPatch
    {
        private static readonly AccessTools.FieldRef<BuildingEntity, bool> Done = AccessTools.FieldRefAccess<BuildingEntity, bool>("didDestroyRoutine");

        private static void Prefix(BuildingEntity __instance, out bool __state) => __state = Done(__instance);

        private static void Postfix(BuildingEntity __instance, bool __state)
        {
            if (!__state && Done(__instance) && __instance.animal && !__instance.indestructible)
                UnlockProgress.Kill(__instance.gameObject, __instance.id);
        }
    }

    [HarmonyPatch(typeof(GuardScript), nameof(GuardScript.Die))]
    internal static class UnlockGuardPatch
    {
        private static void Postfix(GuardScript __instance)
        {
            var b = __instance.GetComponent<BuildingEntity>();
            UnlockProgress.Kill(__instance.gameObject, b != null && !string.IsNullOrEmpty(b.id) ? b.id : "guard");
        }
    }

    [HarmonyPatch(typeof(TraderScript), "OnWillRenderObject")]
    internal static class UnlockTraderPatch
    {
        private static readonly AccessTools.FieldRef<TraderScript, bool> Dead = AccessTools.FieldRefAccess<TraderScript, bool>("didDeathMoodDebuff");

        private static void Prefix(TraderScript __instance, out bool __state) => __state = Dead(__instance);

        private static void Postfix(TraderScript __instance, bool __state)
        {
            if (!__state && Dead(__instance)) UnlockProgress.Kill(__instance.gameObject, "trader");
        }
    }

    [HarmonyPatch(typeof(RecipeResult), nameof(RecipeResult.SpawnResult))]
    internal static class UnlockCraftPatch
    {
        private static void Prefix(RecipeResult __instance)
        {
            UnlockProgress.Add("craft:" + __instance.id);
            UnlockProgress.Add("craft:any");
        }
    }

    [HarmonyPatch(typeof(Body), nameof(Body.PickUpItem))]
    internal static class UnlockPickupPatch
    {
        private static void Postfix(Body __instance, Item item)
        {
            if (item != null && __instance == PlayerCamera.main?.body && __instance.HoldingItem(item)) UnlockProgress.Pickup(item);
        }
    }

    [HarmonyPatch(typeof(Body), "HandlePeriodicChecks")]
    internal static class UnlockDepthPatch
    {
        private static void Postfix()
        {
            var w = WorldGeneration.world;
            if (w != null) UnlockProgress.SetMax("depth", w.biomeDepth + 1);
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.EndSequence))]
    internal static class UnlockEndingPatch
    {
        private static void Prefix(PlayerCamera __instance, int type)
        {
            if (type < 1 || type > 3) return;
            UnlockProgress.Add("ending:" + UnlockRule.EndingNames[type - 1]);
            var c = Plugin.Active;
            int ct = __instance.body != null ? __instance.body.charType : 0;
            UnlockProgress.Add("win:" + (c != null ? c.Id : CustomCharacter.BaseNames[Mathf.Clamp(ct, 0, 2)]));
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.TryUnlockAchievement))]
    internal static class UnlockAchievementPatch
    {
        private static void Prefix(string type, bool force)
        {
            if (string.IsNullOrEmpty(type) || SteamManager.disableAchievements) return;
            UnlockProgress.Add("ach:" + type.ToUpperInvariant(), 1, force);
        }
    }
}
