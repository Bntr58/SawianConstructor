using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CustomCharacters
{
    [BepInPlugin(Guid, "SawianLib", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "customcharacters.casualtiesunknown";
        public const string Version = "0.1.0";

        /// <summary>Первый свободный номер персонажа (0..2 заняты Экспи, Милки, Дюной).</summary>
        public const int FirstCustomIndex = 3;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> DumpTemplates;
        internal static ConfigEntry<bool> LogMenuLayout;
        internal static ConfigEntry<bool> NewSelectScreen;

        /// <summary>Все загруженные персонажи, по порядку слотов (номер 3, 4, 5...).</summary>
        internal static readonly List<CustomCharacter> Characters = new List<CustomCharacter>();

        /// <summary>Персонаж, за которого сейчас идёт забег (null — ванильный).</summary>
        internal static CustomCharacter Active;

        /// <summary>Не null только во время Instantiate префаба игрока (чтобы Body.Awake получил наши статы).</summary>
        internal static CustomCharacter Spawning;

        /// <summary>Папка, где лежит dll библиотеки.</summary>
        internal static string PluginDir;

        private void Awake()
        {
            Log = Logger;
            PluginDir = Path.GetDirectoryName(Info.Location);
            DumpTemplates = Config.Bind("Debug", "DumpTemplates", false,
                "Для авторов паков: сохранять в папку персонажа _dump/ оригиналы игры (спрайты, реплики, параметры, панель навыков) как шаблоны. Включи, нарисуй, выключи.");
            NewSelectScreen = Config.Bind("Menu", "NewSelectScreen", true,
                "Новый экран выбора: сетка персонажей слева, описание справа. false — ванильная раскладка (сетка в верхней полосе).");
            LogMenuLayout = Config.Bind("Debug", "LogMenuLayout", true,
                "Писать в лог структуру меню выбора персонажа (полезно, если слот встал криво).");

            LoadCharacters();
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            SkillHooks.Apply(harmony);
            VanillaQuirks.Apply(harmony);
            Log.LogInfo($"Загружено персонажей: {Characters.Count}");
        }

        /// <summary>
        /// Ищет character.json по всей BepInEx/plugins (до 3 уровней вложенности), включая папку самой dll.
        /// Так работает любая раскладка архива: plugins/Munchkin/{dll, character.json}
        /// или plugins/CustomCharacters/{dll, Munchkin/character.json}.
        /// </summary>
        private static IEnumerable<string> FindCharacterFolders()
        {
            var result = new List<string>();
            void Walk(string dir, int depth)
            {
                if (File.Exists(Path.Combine(dir, "character.json"))) result.Add(dir);
                if (depth >= 3) return;
                string[] subs;
                try { subs = Directory.GetDirectories(dir); } catch { return; }
                foreach (string sub in subs)
                    if (!Path.GetFileName(sub).StartsWith("_")) Walk(sub, depth + 1);
            }
            Walk(Paths.PluginPath, 0);
            return result.Distinct().OrderBy(d => d, System.StringComparer.OrdinalIgnoreCase);
        }

        private void LoadCharacters()
        {
            int index = FirstCustomIndex;
            foreach (string dir in FindCharacterFolders())
            {
                CustomCharacter c;
                try
                {
                    c = CustomCharacter.Load(dir, index);
                }
                catch (System.Exception e)
                {
                    c = CustomCharacter.Broken(dir, index,
                        "Не удалось загрузить пак: " + e.Message, "Failed to load the pack: " + e.Message);
                }
                Characters.Add(c);
                index++;
            }

            // одинаковый id: непонятно, чей это персонаж (сохранения привязаны к id) — блокируем всех с этим id
            foreach (var g in Characters.Where(c => !string.IsNullOrEmpty(c.Id)).GroupBy(c => c.Id).Where(g => g.Count() > 1))
            {
                string folders = string.Join(", ", g.Select(c => c.FolderName));
                foreach (var c in g)
                    c.AddError($"Одинаковый id «{g.Key}» у папок: {folders}. Поменяй \"id\" в character.json одной из них.",
                               $"Same id \"{g.Key}\" in folders: {folders}. Change \"id\" in character.json of one of them.");
            }

            foreach (var c in Characters)
            {
                if (c.IsBroken) Log.LogError($"[{c.FolderName}] пак заблокирован: {c.ErrorRu}");
                else Log.LogInfo($"[{c.Id}] база {c.BasePrefab} (charType {c.BaseType}), папка {c.FolderName}");
            }
        }

        internal static CustomCharacter ByIndex(int index) => Characters.FirstOrDefault(c => c.Index == index);

        /// <summary>Только рабочие паки — сломанным играть нельзя.</summary>
        internal static CustomCharacter ById(string id) =>
            string.IsNullOrEmpty(id) ? null : Characters.FirstOrDefault(c => c.Id == id && !c.IsBroken);

        internal static IEnumerable<CustomCharacter> Working => Characters.Where(c => !c.IsBroken);
    }
}
