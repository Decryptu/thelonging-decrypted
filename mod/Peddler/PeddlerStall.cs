using System;
using System.Reflection;
using CodeStage.AntiCheat.ObscuredTypes;
using HarmonyLib;
using TheLongingDecrypted.Relics;
using TheLongingDecrypted.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLongingDecrypted.Peddler
{
    /// <summary>
    /// Sets up the Peddler's stall and the coal seam in the Pillared Gallery. The stall is a regular game interactable:
    /// the Shade walks up to it and the vanilla interaction plank appears.
    /// </summary>
    [HarmonyPatch]
    internal static class PeddlerStall
    {
        private const string GalleryScene = "gallery";
        private const int CoalSeamPriority = 60;
        private const int CoalMiningSeconds = 25;
        private const string CoalSeamUid = "AP_PeddlerCoalSeam";

        // Shares its place in the order with the Face; nothing else in the gallery comes close.
        private const int TalkPriority = 666;

        private static readonly Vector3 StallPosition = new Vector3(0.50f, -0.55f, 0f);
        private static readonly Vector3 SeamPosition = new Vector3(-2.25f, -1.72f, 0f);

        private static readonly FieldInfo PlankField = AccessTools.Field(typeof(GameManagerScript), "BFABPJGACKB");

        // Which prompt the plank currently shows. Cleared so the next prompt redraws its own picture.
        private static readonly FieldInfo DrawnIconField = AccessTools.Field(typeof(GameManagerScript), "OCPLNBACHIE");

        // The spider's feet, on the worn middle of the counter.
        private static readonly Vector3 CounterSpot = new Vector3(0f, -0.60f, 0f);

        private static SpriteRenderer _keeper;
        private static int _pose;

        public static bool InGallery => SceneManager.GetActiveScene().name == GalleryScene;

        public static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _keeper = null;
            if (scene.name != GalleryScene)
            {
                return;
            }
            try
            {
                BuildStall();
                BuildSeam();
                if (Plugin.Session.ActiveConfig.AutoHints)
                {
                    Plugin.Session.ScoutShopLocationsAsync();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not set up the Peddler: {ex}");
            }
        }

        private static void BuildStall()
        {
            var stall = Sketch("PeddlerStall", null, StallPosition, "shop/shop_stall.png", 2);
            _keeper = new GameObject("PeddlerSpider").AddComponent<SpriteRenderer>();
            _keeper.transform.SetParent(stall.transform, false);
            _keeper.transform.localPosition = CounterSpot;
            _keeper.sortingOrder = 3;
            _pose = -1;

            var glow = new GameObject("PeddlerLantern").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(stall.transform, false);
            glow.transform.localPosition = new Vector3(0.94f, 0.37f, -0.1f);
            glow.transform.localScale = Vector3.one * 2.4f;
            glow.sprite = Cosmetics.SoftGlow.Sprite;
            glow.color = new Color(1f, 0.72f, 0.36f, 0.22f);
            glow.sortingOrder = 3;

            var spot = new GameObject("PeddlerInteraction");
            spot.transform.position = new Vector3(StallPosition.x, -1.6f, 0f);
            var talk = spot.AddComponent<PeddlerInteractable>();
            talk.Prepare(TalkPriority);
        }

        private static GameObject Sketch(string name, Transform parent, Vector3 position, string asset, int order)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = CustomAssetLoader.LoadSprite(asset, new Vector2(0.5f, 0.5f));
            renderer.sortingOrder = order;
            return go;
        }

        private static void BuildSeam()
        {
            var seam = Sketch("CoalSeam", null, SeamPosition, "shop/coal_vein_infinite.png", 3);
            var stand = new GameObject("CoalSeamMiningPosition").transform;
            stand.SetParent(seam.transform, false);
            stand.localPosition = new Vector3(0.55f, -0.55f, 0f);

            // Match the Coal Mine's repeatable interaction and use a separate save key.
            var progress = seam.AddComponent<ProgressClass>();
            progress.ENMHNKMPDCI = CoalSeamUid;
            progress.PDHKCPKPOKJ = CoalMiningSeconds;
            progress.EKCPPNHNKLJ = true;

            var mining = seam.AddComponent<InteractableOutcome_HackIntoMine>();
            mining.JBIBKCNLLNN = stand;
            mining.JGFNIBEILGG = 0.4f;
            mining.EINHJIBDEDK = "walking";
            mining.AJCHDACLIPJ = -1f;
            mining.DBDLOHJODOL = 4f;
            mining.GLKAJJLMMEF = 2;
            mining.LJHHLHPGHHF = InteractableOutcome.MBCAAOKGHGG.viaPlayerAnimation;
            mining.BDFBCEGNMCA = new UnityEvent();
            mining.BDFBCEGNMCA.AddListener(mining.Event_FinalHack);
            mining.FOCPIGKFFGB = new UnityEvent();
            mining.FOCPIGKFFGB.AddListener(CollectMinedCoal);
            mining.FEPJAHLPDDC = new UnityEvent();
            mining.FEPJAHLPDDC.AddListener(CollectMinedCoal);
            mining.ABOBCKKJIJJ = new UnityEvent();
            mining.ABOBCKKJIJJ.AddListener(CollectMinedCoal);

            var needsMattock = seam.AddComponent<InteractableOutcome_Dialoge>();
            needsMattock.IGAMLFOJFII = "hack_17";
            needsMattock.AHHHHEODLKP = new Button.ButtonClickedEvent();

            var interaction = seam.AddComponent<PeddlerCoalInteractable>();
            interaction.EADPODFFHMB = 1f;
            interaction.KKFIJEOECEM = CoalSeamPriority;
            interaction.MGNCEFEMFJG = CoalSeamPriority;
            interaction.state = new Interactable.InteractableStateClass { outcomes = new InteractableOutcome[0] };
            interaction.OAMOIILLJCI = needsMattock;
            mining.BDFBCEGNMCA.AddListener(interaction.FinishRepeatCycle);
        }

        private static void CollectMinedCoal()
        {
            bool honed = RelicBag.ChiselHoned;
            RelicBag.Coal += honed ? 2 : 1;
            if (honed || RelicBag.Owned(RelicBag.Chisel))
            {
                FrameHud.Say("Coal", honed ? Lines.BonusCoal : Lines.MinedCoal, "icons/ink_coal.png");
            }
            else
            {
                ShadeSpeech.Think(Lines.MinedCoal);
            }
        }

        public static void Tick()
        {
            if (_keeper == null)
            {
                return;
            }
            int pose = SpiderKeeper.Pose;
            if (pose != _pose)
            {
                _pose = pose;
                _keeper.sprite = CustomAssetLoader.LoadSprite(SpiderKeeper.Small[pose], new Vector2(0.5f, 0.06f));
            }
            _keeper.transform.localPosition = CounterSpot + new Vector3(0f, SpiderKeeper.Lift * 0.16f, 0f);
            _keeper.transform.localScale = new Vector3(1f, 1f + SpiderKeeper.Breath, 1f);
        }

        // ---- prompt -----------------------------------------------------------------------------------------------------

        [HarmonyPatch(typeof(GameManagerScript), "CMDBEAFBOMH")]
        [HarmonyPostfix]
        private static void NamePeddlerPrompt(GameManagerScript __instance)
        {
            if (!InGallery || !(__instance.GetCurrentInteractable() is PeddlerInteractable))
            {
                return;
            }
            var plank = PlankField?.GetValue(__instance) as GameObject;
            if (plank == null)
            {
                return;
            }
            // The game already has a plank with a spider on it.
            var spider = NativeUi.GameSprite("icons_0015");
            var image = plank.GetComponent<Image>();
            if (spider != null && image != null)
            {
                image.sprite = spider;
                DrawnIconField?.SetValue(__instance, -1);
            }
            foreach (var label in plank.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "InteractionText")
                {
                    label.text = Lines.TalkToPeddler;
                }
            }
        }
    }

    [HarmonyPatch]
    internal sealed class PeddlerCoalInteractable : Interactable_HackWall
    {
        private static PeddlerCoalInteractable _betweenCycles;
        private float _completedAt;
        private bool _playedFinalSwing;
        private bool _finishedDialogue;

        // Vanilla plays the final swing and shows its completion dialogue on separate paths.
        [HarmonyPatch(typeof(InteractableOutcome_HackIntoMine), "LHCIBJLBCAN")]
        [HarmonyPrefix]
        private static void BeginRepeatCycle(InteractableOutcome_HackIntoMine __instance, bool __0)
        {
            if (!__0 || !RelicBag.Owned(RelicBag.Chisel))
            {
                return;
            }
            var seam = __instance.GetComponent<PeddlerCoalInteractable>();
            if (seam == null)
            {
                return;
            }
            seam._completedAt = Time.time;
            seam._playedFinalSwing = false;
            seam._finishedDialogue = false;
            _betweenCycles = seam;
        }

        public void FinishRepeatCycle()
        {
            _playedFinalSwing = true;
        }

        [HarmonyPatch(typeof(DialogSystem), nameof(DialogSystem.ShowDialogeWithoutOptions))]
        [HarmonyPostfix]
        private static void DismissMiningCompletion(DialogSystem __instance, string IGAMLFOJFII)
        {
            if (_betweenCycles == null || IGAMLFOJFII != "hack_00_A" || !RelicBag.Owned(RelicBag.Chisel))
            {
                return;
            }
            __instance.CloseViaRightclick();
            _betweenCycles._finishedDialogue = true;
        }

        private void LateUpdate()
        {
            if (_betweenCycles != this)
            {
                return;
            }
            var game = IOBFMOECLLM;
            if (game == null || !GameManagerScript.IsGameRunning() || FileBasedPrefs.BlockNewSaves
                || !RelicBag.Owned(RelicBag.Chisel) || ObscuredPrefs.GetInt(PeddlerTrade.MattockKey, 0) <= 0
                || game.AreOptionsActive() || PeddlerPanel.IsOpen || MultiworldPanel.IsOpen
                || Time.time - _completedAt > 5f)
            {
                _betweenCycles = null;
                return;
            }

            var input = game.GetInputManager();
            var player = game.GetPlayerTr();
            var movement = input.GetMovementScript();
            if (input.WasAbortClicked() || Input.GetKeyDown(KeyCode.Escape)
                || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(0)
                || player == null || !IsInteractable(player.position) || movement.IsInWalkState()
                || movement.IsAutoMoving())
            {
                _betweenCycles = null;
                return;
            }
            if (_playedFinalSwing && _finishedDialogue && !movement.IsHacking()
                && !game.GetDialogeSystem().DMActive() && IsInteractableAtAll() && !IsTriggered())
            {
                _betweenCycles = null;
                Interact();
            }
        }

        private void OnDestroy()
        {
            if (_betweenCycles == this)
            {
                _betweenCycles = null;
            }
        }

        private void Update()
        {
            if (IOBFMOECLLM == null && GameManagerScript.IsGameRunning())
            {
                var game = FindObjectOfType<GameManagerScript>();
                if (game != null)
                {
                    AACJGNKIILF(game);
                    game.RefreshInteractables();
                }
            }
        }

        public override bool IsInteractableAtAll()
        {
            return IOBFMOECLLM != null && base.IsInteractableAtAll();
        }
    }

    /// <summary>The spot in front of the counter.</summary>
    internal sealed class PeddlerInteractable : Interactable
    {
        private const float NoticeDistance = 2.6f;

        private bool _ready;
        private bool _noticed;

        public void Prepare(int priority)
        {
            KKFIJEOECEM = priority;
            MGNCEFEMFJG = priority;
            EADPODFFHMB = 1.35f;
            BGCFAHJOGOE = CAMKNGOHEIK.triggerAction;
            state = new InteractableStateClass { outcomes = new InteractableOutcome[0] };
            AIHFFFNKDNN = true;
        }

        private void Update()
        {
            if (_ready)
            {
                NoticeShade();
                return;
            }
            var game = FindObjectOfType<GameManagerScript>();
            if (game != null && GameManagerScript.IsGameRunning())
            {
                IOBFMOECLLM = game;
                game.RefreshInteractables();
                _ready = true;
            }
        }

        /// <summary>The spider raises its legs once whenever the Shade comes near.</summary>
        private void NoticeShade()
        {
            var shade = IOBFMOECLLM != null ? IOBFMOECLLM.GetPlayerTr() : null;
            if (shade == null)
            {
                return;
            }
            float distance = Mathf.Abs(shade.position.x - transform.position.x);
            if (!_noticed && distance < NoticeDistance)
            {
                _noticed = true;
                SpiderKeeper.Greet(1.4f);
            }
            else if (_noticed && distance > NoticeDistance + 0.8f)
            {
                _noticed = false;
            }
        }

        public override bool IsInteractableAtAll()
        {
            return _ready && !PeddlerPanel.IsOpen && !PeddlerPanel.JustClosed;
        }

        public override void Interact()
        {
            if (PeddlerPanel.IsOpen || PeddlerPanel.JustClosed)
            {
                return;
            }
            if (IOBFMOECLLM != null)
            {
                IOBFMOECLLM.GetInputManager()?.StopAutoMoving();
            }
            PeddlerPanel.Open();
        }
    }
}
