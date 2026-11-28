using HarmonyLib;
using UnityEngine;

namespace CustomCharacters
{
    /// <summary>
    /// Объём крови персонажа: "traits": { "blood": 1.5 } — крови в 1.5 раза больше.
    ///
    /// Игра считает кровь в процентах (bloodVolume, 100 = норма) и все пороги — обморок, смерть, сердце — от них.
    /// Поэтому объём меняем не порогами, а скоростью: любое изменение крови за кадр делится на объём.
    /// При blood = 1.5 то же кровотечение снимает в 1.5 раза меньше процентов, переливание добавляет меньше,
    /// восстановление идёт медленнее — как у тела, где крови просто больше. Ловим изменение из любого источника
    /// (раны, яд, рвота, предметы) одним компонентом в LateUpdate, без патчей по всему коду.
    /// Жёсткие установки игры (полное лечение до 100, воскрешение до 50, пределы -100/200) пропускаем как есть.
    /// Литры в меню медицины — через bloodScale игры (он только для отображения).
    /// </summary>
    internal class BloodVolume : MonoBehaviour
    {
        public Body body;
        public float volume = 1f;

        private float last;
        private bool synced;

        public void Resync()
        {
            if (body != null) { last = body.bloodVolume; synced = true; }
        }

        private void LateUpdate()
        {
            if (body == null) return;
            float now = body.bloodVolume;
            if (!synced) { Resync(); return; }
            float delta = now - last;
            if (Mathf.Abs(delta) > 1e-6f && !IsHardSet(now))
            {
                now = last + delta / volume;
                body.bloodVolume = now;
            }
            last = now;
        }

        private static bool IsHardSet(float v) =>
            v == 100f || v == 50f || v == 200f || v == -100f;

        public static void Attach(Body body, float volume)
        {
            var b = body.gameObject.GetComponent<BloodVolume>();
            if (b == null) b = body.gameObject.AddComponent<BloodVolume>();
            b.body = body;
            b.volume = volume;
            float baseScale = body.bloodScale;
            body.bloodScale *= volume;
            // литры в меню медицины = (2.5 + кровь% * 0.025) * bloodScale; при 100% — 5 л * bloodScale
            Plugin.Log.LogInfo($"объём крови: у базы bloodScale {baseScale:0.###} ({5f * baseScale:0.00} л при 100%), " +
                               $"×{volume} → {body.bloodScale:0.###} ({5f * body.bloodScale:0.00} л при 100%), сейчас {body.bloodVolume:0}%");
        }

        /// <summary>После загрузки сохранения кровь выставлена напрямую — это не кровотечение, не масштабируем.</summary>
        public static void ResyncPlayer()
        {
            var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            var b = body != null ? body.GetComponent<BloodVolume>() : null;
            if (b != null) b.Resync();
        }
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.TryLoadGame))]
    internal static class BloodLoadPatch
    {
        private static void Postfix() => BloodVolume.ResyncPlayer();
    }
}
