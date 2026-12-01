using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CustomCharacters
{
    public class StartItem
    {
        public string Id;
        public string Pool;
        public int Count = 1;
        public List<StartItem> Contents;

        public override string ToString() => (Pool != null ? "pool:" + Pool : Id) + (Count > 1 ? " x" + Count : "");
    }

    internal static class StartItems
    {
        // Set by the multiplayer bridge (SCxCT): in co-op the server hands out start items, not the local client.
        public static Func<bool> SuppressLocal;

        public static readonly string[] Pools = { "container", "custom", "drug", "food", "medical", "tool", "trash", "unobtainable", "utility", "water" };

        private static readonly HashSet<string> Keys = new HashSet<string> { "id", "pool", "count", "contents" };

        // "startItems": { "flashlight", "bandage" }  |  [ "flashlight", { "id": "bandage", "count": 3 } ]  |  { "bandage": 3 }
        public static List<StartItem> Parse(JToken t, CustomCharacter c, string where = "startItems")
        {
            var list = new List<StartItem>();
            if (t == null || t.Type == JTokenType.Null) return list;
            if (t is JArray a)
            {
                foreach (var e in a)
                {
                    var it = ParseOne(e, c, where);
                    if (it != null) list.Add(it);
                }
            }
            else if (t is JObject o)
            {
                foreach (var p in o.Properties())
                {
                    StartItem it;
                    if (p.Value.Type == JTokenType.Integer) it = new StartItem { Id = p.Name.Trim(), Count = (int)p.Value };
                    else if (p.Value is JObject po)
                    {
                        var copy = (JObject)po.DeepClone();
                        copy["id"] = p.Name;
                        it = ParseOne(copy, c, where);
                    }
                    else
                    {
                        c.AddError($"{where}: у «{p.Name}» нужно число (сколько штук) или {{ ... }}.",
                                   $"{where}: \"{p.Name}\" needs a number (how many) or {{ ... }}.");
                        continue;
                    }
                    if (it == null) continue;
                    if (!CheckCount(it, c, where)) continue;
                    list.Add(it);
                }
            }
            else c.AddError($"{where}: нужен список предметов.", $"{where}: expected a list of items.");
            return list;
        }

        private static StartItem ParseOne(JToken e, CustomCharacter c, string where)
        {
            if (e.Type == JTokenType.String) return new StartItem { Id = ((string)e).Trim() };
            if (!(e is JObject o))
            {
                c.AddError($"{where}: элемент должен быть id предмета или {{ \"id\": ..., \"count\": ... }}.",
                           $"{where}: an entry must be an item id or {{ \"id\": ..., \"count\": ... }}.");
                return null;
            }
            foreach (var p in o.Properties())
                if (!Keys.Contains(p.Name))
                    c.AddError($"{where}: неизвестное поле «{p.Name}». Можно: id, pool, count, contents.",
                               $"{where}: unknown field \"{p.Name}\". Allowed: id, pool, count, contents.");
            var it = new StartItem
            {
                Id = ((string)o["id"])?.Trim(),
                Pool = ((string)o["pool"])?.Trim().ToLowerInvariant(),
            };
            if (o["count"] != null)
            {
                if (o["count"].Type != JTokenType.Integer)
                {
                    c.AddError($"{where}: count у «{it.Id ?? it.Pool}» должен быть целым числом.", $"{where}: count of \"{it.Id ?? it.Pool}\" must be a whole number.");
                    return null;
                }
                it.Count = (int)o["count"];
            }
            if ((it.Id == null) == (it.Pool == null))
            {
                c.AddError($"{where}: у предмета нужно указать либо \"id\", либо \"pool\".", $"{where}: an item needs either \"id\" or \"pool\".");
                return null;
            }
            if (it.Pool != null && !Pools.Contains(it.Pool))
            {
                c.AddError($"{where}: категории «{it.Pool}» нет. Есть: {string.Join(", ", Pools)}.",
                           $"{where}: there is no category \"{it.Pool}\". Available: {string.Join(", ", Pools)}.");
                return null;
            }
            if (!CheckCount(it, c, where)) return null;
            if (o["contents"] != null)
            {
                if (it.Pool != null)
                {
                    c.AddError($"{where}: contents можно только у конкретного предмета (id), не у pool.", $"{where}: contents only works with a specific item (id), not a pool.");
                    return null;
                }
                it.Contents = Parse(o["contents"], c, where + " → " + it.Id);
                if (it.Contents.Any(x => x.Contents != null))
                    c.AddError($"{where} → {it.Id}: контейнер в контейнере с содержимым игра не поддерживает.",
                               $"{where} → {it.Id}: the game doesn't allow a filled container inside a container.");
            }
            return it;
        }

        private static bool CheckCount(StartItem it, CustomCharacter c, string where)
        {
            if (it.Count >= 1 && it.Count <= 50) return true;
            c.AddError($"{where}: count у «{it.Id ?? it.Pool}» = {it.Count}, допустимо 1–50.", $"{where}: count of \"{it.Id ?? it.Pool}\" is {it.Count}, allowed 1–50.");
            return false;
        }

        // Called on load: unknown ids give a yellow warning, the rest of the kit is still given.
        public static void Validate(CustomCharacter c, List<StartItem> list, string where = "startItems")
        {
            foreach (var it in list)
            {
                if (it.Id == null) continue;
                GameObject prefab = null;
                try { prefab = Resources.Load<GameObject>(it.Id); } catch { }
                if (prefab == null || prefab.GetComponent<Item>() == null)
                {
                    c.AddWarning($"{where}: предмета «{it.Id}» нет в игре, он не будет выдан.",
                                 $"{where}: there is no item \"{it.Id}\" in the game, it won't be given.");
                    it.Id = null;
                    continue;
                }
                if (it.Contents != null)
                {
                    if (prefab.GetComponent<Container>() == null)
                        c.AddWarning($"{where}: «{it.Id}» — не контейнер, contents не положить.",
                                     $"{where}: \"{it.Id}\" is not a container, contents can't go in.");
                    Validate(c, it.Contents, where + " → " + it.Id);
                }
            }
        }

        public static void Give(Body body, CustomCharacter c)
        {
            Vector2 pos = body.transform.position;
            foreach (var it in c.StartItems)
                for (int n = 0; n < it.Count; n++)
                {
                    var item = Make(it, pos, c);
                    if (item == null) continue;
                    if (it.Contents != null && item.container != null)
                        foreach (var inner in it.Contents)
                            for (int k = 0; k < inner.Count; k++)
                            {
                                var ii = Make(inner, pos, c);
                                if (ii == null) continue;
                                if (item.container.CanHoldItem(ii)) item.container.LoadItem(ii);
                                else Plugin.Log.LogWarning($"[{c.Id}] startItems: {ii.id} не влез в {item.id}, лежит рядом");
                            }
                    body.AutoPickUpItem(item);
                }
            Plugin.Log.LogInfo($"[{c.Id}] выдана стартовая экипировка: {string.Join(", ", c.StartItems)}");
        }

        private static Item Make(StartItem it, Vector2 pos, CustomCharacter c)
        {
            string id = it.Id;
            if (it.Pool != null)
            {
                if (ItemLootPool.pool == null || !ItemLootPool.pool.TryGetValue(it.Pool, out var ids) || ids.Count == 0) return null;
                id = ids.PickRandom();
            }
            if (id == null) return null;
            try
            {
                var go = Utils.Create(id, pos, 0f);
                var item = go != null ? go.GetComponent<Item>() : null;
                if (item == null)
                {
                    if (go != null) UnityEngine.Object.Destroy(go);
                    Plugin.Log.LogWarning($"[{c.Id}] startItems: не удалось создать «{id}»");
                    return null;
                }
                // Magazines and ammo boxes always come full.
                var ammo = go.GetComponent<AmmoScript>();
                if (ammo != null && ammo.itemType == AmmoScript.AmmoItemType.Magazine && ammo.maxRounds > 0)
                {
                    ammo.rounds = ammo.maxRounds;
                    Plugin.Log.LogInfo($"[{c.Id}] startItems: {id} заряжен, патронов {ammo.rounds}");
                }
                // Guns come loaded: a full magazine (or full tube for shotguns) plus a round in the chamber.
                var gun = go.GetComponent<GunScript>();
                if (gun != null)
                {
                    if (gun.feedType == GunScript.FeedType.Mag)
                    {
                        var mag = Resources.Load<GameObject>(AmmoScript.AmmoTypeToMagazine(gun.ammoType));
                        var ms = mag != null ? mag.GetComponent<AmmoScript>() : null;
                        if (ms != null && ms.maxRounds > 0)
                        {
                            gun.hasMag = true;
                            gun.roundsInMag = ms.maxRounds;
                        }
                    }
                    else if (gun.magCapacity > 0) gun.roundsInMag = gun.magCapacity;
                    if (gun.hasMag || gun.feedType == GunScript.FeedType.Direct) gun.roundInChamber = GunScript.RoundInChamber.Round;
                    Plugin.Log.LogInfo($"[{c.Id}] startItems: {id} заряжен, в магазине {gun.roundsInMag} + 1 в патроннике");
                }
                return item;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[{c.Id}] startItems: «{id}» — {e.Message}");
                return null;
            }
        }
    }

    // The game hands out its own starting supplies right after PlaceBody on layer 0 (new run only).
    // Ours go one frame later, so the game's items keep their slots.
    [HarmonyPatch(typeof(Body), nameof(Body.PlaceBody))]
    internal static class StartItemsPatch
    {
        private static void Postfix(Body __instance)
        {
            var c = Plugin.Active;
            if (c == null || c.StartItems.Count == 0 || SaveSystem.loadedRun) return;
            if (StartItems.SuppressLocal != null && StartItems.SuppressLocal()) return;
            var w = WorldGeneration.world;
            if (w == null || w.biomeOverride != WorldGeneration.OverrideSceneType.None || w.biomeDepth != 0) return;
            if (PlayerCamera.main == null || PlayerCamera.main.body != __instance) return;
            __instance.StartCoroutine(Later(__instance, c));
        }

        private static IEnumerator Later(Body body, CustomCharacter c)
        {
            yield return null;
            if (body == null) yield break;
            try { StartItems.Give(body, c); }
            catch (Exception e) { Plugin.Log.LogError($"[{c.Id}] ошибка при выдаче стартовой экипировки: {e}"); }
        }
    }
}
