using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TheLongingDecrypted.Archipelago;
using TheLongingDecrypted.Cosmetics;
using TheLongingDecrypted.Patches;
using TheLongingDecrypted.Peddler;
using TheLongingDecrypted.Relics;
using TheLongingDecrypted.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheLongingDecrypted
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.decrypt.thelongingdecrypted";
        public const string PluginName = "The Longing Decrypted";
        public const string PluginVersion = "1.4.2";

        internal static ManualLogSource Log { get; private set; }
        internal static ItemDeliveryService Delivery { get; private set; }
        internal static ArchipelagoSessionManager Session { get; private set; }

        internal static ConfigEntry<bool> IsolateSavesConfig { get; private set; }
        internal static ConfigEntry<string> DefaultHostConfig { get; private set; }
        internal static ConfigEntry<int> DefaultPortConfig { get; private set; }
        internal static ConfigEntry<string> DefaultSlotConfig { get; private set; }
        internal static ConfigEntry<string> DefaultPasswordConfig { get; private set; }
        internal static ConfigEntry<int> FallbackTimeRateConfig { get; private set; }

        internal static ConfigEntry<NoticeLevel> NoticesConfig { get; private set; }
        internal static ConfigEntry<KeyCode> PanelKeyConfig { get; private set; }
        internal static ConfigEntry<KeyCode> VoicesKeyConfig { get; private set; }
        internal static ConfigEntry<KeyCode> PlacesKeyConfig { get; private set; }
        internal static ConfigEntry<bool> CheckForUpdatesConfig { get; private set; }

        private void Awake()
        {
            Log = Logger;

            IsolateSavesConfig = Config.Bind(
                "Saves",
                "IsolateRandomizerSaves",
                true,
                "Keep randomizer saves in AppData/LocalLow/Studio Seufz/The Longing/Archipelago/ so your vanilla 400-day save stays untouched."
            );
            DefaultHostConfig = Config.Bind("Archipelago", "Host", "archipelago.gg", "Archipelago server hostname.");
            DefaultPortConfig = Config.Bind("Archipelago", "Port", 38281, "Archipelago server port.");
            DefaultSlotConfig = Config.Bind("Archipelago", "SlotName", "Shade", "Player slot name from your YAML.");
            DefaultPasswordConfig = Config.Bind("Archipelago", "Password", "", "Optional room password.");
            FallbackTimeRateConfig = Config.Bind("Pacing", "OfflineTimeRate", 12, "Time multiplier before connecting to an Archipelago slot.");

            NoticesConfig = Config.Bind("Interface", "Notices", NoticeLevel.Everything,
                "Which notices appear in the cave: everything, only items and hints, or nothing. The Voices page always keeps the full log.");
            PanelKeyConfig = Config.Bind("Interface", "FarWorldsKey", KeyCode.F8, "Opens and closes the far worlds card.");
            VoicesKeyConfig = Config.Bind("Interface", "VoicesKey", KeyCode.F9, "Opens the chat and message log.");
            PlacesKeyConfig = Config.Bind("Interface", "PlacesKey", KeyCode.F10, "Opens the list of places within reach.");
            CheckForUpdatesConfig = Config.Bind("Interface", "CheckForUpdates", true, "Check GitHub Releases on startup for a newer mod version.");

            if (IsolateSavesConfig.Value)
            {
                SaveIsolationPatches.SetDefaultRandomizerProfile();
            }

            Delivery = new ItemDeliveryService();
            Session = new ArchipelagoSessionManager(Delivery);

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(SaveIsolationPatches));
            harmony.PatchAll(typeof(AntiCheatPatches));
            harmony.PatchAll(typeof(TimeAndMovementPatches));
            harmony.PatchAll(typeof(LocationCheckPatches));
            harmony.PatchAll(typeof(ProgressionPatches));
            harmony.PatchAll(typeof(WaypointRecallPatches));
            harmony.PatchAll(typeof(WaypointPicturePatches));
            harmony.PatchAll(typeof(PeddlerStall));
            harmony.PatchAll(typeof(RelicBag));
            harmony.PatchAll(typeof(MultiworldPanel));
            harmony.PatchAll(typeof(FanficBookPatches));

            SceneManager.sceneLoaded += LocationCheckPatches.OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            var runtime = new GameObject("TheLongingDecrypted");
            DontDestroyOnLoad(runtime);
            // When the game starts over (after a death, for example) it destroys every object it can find.
            // Hidden objects are not found.
            runtime.hideFlags = HideFlags.HideAndDontSave;
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            ThreadingHelper.Instance.gameObject.hideFlags = HideFlags.HideAndDontSave;
            runtime.AddComponent<ModRuntime>();
            runtime.AddComponent<FrameHud>();
            runtime.AddComponent<TroubleOverlay>();
            runtime.AddComponent<MultiworldPanel>();
            runtime.AddComponent<PeddlerPanel>();
            runtime.AddComponent<ShadeDresser>();

            Log.LogInfo($"{PluginName} v{PluginVersion} initialized (BepInEx 5 x86).");
            UpdateChecker.StartIfEnabled();
        }

        private void OnDestroy()
        {
            // The patches stay: without them the game would go on writing into the vanilla save.
            Session?.Disconnect();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            NativeUi.OnSceneChanged();
            PeddlerStall.OnSceneLoaded(scene, mode);
        }

        internal static void ActivateSlotSaveIsolation(string seedName, string slotName)
        {
            if (IsolateSavesConfig.Value)
            {
                SaveIsolationPatches.SetIsolatedSlot(seedName, slotName);
            }
        }
    }
}
