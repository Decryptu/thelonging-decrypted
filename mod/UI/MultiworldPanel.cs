using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TheLongingDecrypted.Archipelago;
using TheLongingDecrypted.Cosmetics;
using TheLongingDecrypted.Generated;
using TheLongingDecrypted.Patches;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLongingDecrypted.UI
{
    /// <summary>
    /// The card for everything that comes from other worlds: joining a room, talking, hints, and the places left to look.
    /// Opens from the squares in the frame, from the plank on the title screen, or with a key. Server fields stay plain and
    /// readable; everything else speaks with the Shade's voice.
    /// </summary>
    [HarmonyPatch]
    internal sealed class MultiworldPanel : MonoBehaviour
    {
        public enum Page
        {
            Here,
            Voices,
            Whispers,
            Places,
        }

        private enum VoiceFilter
        {
            Everything,
            AboutMe,
            Talk,
        }

        private enum PlaceFilter
        {
            Reach,
            Shut,
            Found,
        }

        private const float SmallWidth = 800f;
        private const float WideWidth = 1180f;
        private const float Height = 800f;
        private const float Left = 50f;
        private const float Top = 194f;

        private static MultiworldPanel _instance;
        private static float _closedAt = -10f;

        private Canvas _canvas;
        private RectTransform _titlePlank;
        private RectTransform _card;
        private RectTransform _body;
        private float _width;
        private Page _page;
        private string _shape;
        private float _nextRefresh;
        private TextMeshProUGUI _status;

        // Myself
        private InputField _host;
        private InputField _port;
        private InputField _slot;
        private InputField _password;
        private Text _details;
        private string _fieldProblem;

        // Voices
        private readonly List<string> _said = new List<string>();
        private int _saidAt;
        private string _draft = string.Empty;
        private InputField _say;
        private InkList _voices;
        private VoiceFilter _voiceFilter;
        private int _voicesVersion;
        private bool _focusSay;

        // Whispers and places
        private InkList _hints;
        private InkList _items;
        private InkList _places;
        private Text _question;
        private NativeButton _ask;
        private readonly NativeButton[] _placeTabs = new NativeButton[3];
        private PlaceFilter _placeFilter;
        private string _chosenItem;
        private string _chosenPlace;
        private string _listed;

        public static bool JustClosed => Time.unscaledTime - _closedAt < 0.4f;

        public static bool IsOpen => _instance != null && _instance._card != null;

        /// <summary>True while the chat itself is on screen, where every line shows up anyway.</summary>
        public static bool ShowsVoices => IsOpen && _instance._page == Page.Voices;

        private static ArchipelagoSessionManager Session => Plugin.Session;

        private void Awake()
        {
            _instance = this;
        }

        public static void Toggle()
        {
            if (_instance == null)
            {
                return;
            }
            if (IsOpen)
            {
                _instance.Close();
            }
            else
            {
                _instance.Open(Session.Journal.Unread > 0 ? Page.Voices : Page.Here);
            }
        }

        /// <summary>Opens a page, or closes the card when that page is already open.</summary>
        public static void Show(Page page)
        {
            if (_instance == null)
            {
                return;
            }
            if (!Session.HasSlot)
            {
                page = Page.Here;
            }
            if (IsOpen && _instance._page == page)
            {
                _instance.Close();
            }
            else
            {
                _instance.Open(page);
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(Plugin.PanelKeyConfig.Value))
            {
                Toggle();
            }
            else if (Input.GetKeyDown(Plugin.VoicesKeyConfig.Value))
            {
                Show(Page.Voices);
            }
            else if (Input.GetKeyDown(Plugin.PlacesKeyConfig.Value))
            {
                Show(Page.Places);
            }
            UpdateTitlePlank();
            if (_card == null)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                FocusNext();
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (_host != null)
                {
                    Connect();
                }
                else if (_say != null)
                {
                    Speak();
                }
            }
            if (_say != null)
            {
                UpdateSay();
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                if (Shape() != _shape)
                {
                    Open(_page);
                }
                else
                {
                    Refresh();
                }
            }
        }

        // ---- canvas -----------------------------------------------------------------------------------------------------

        private bool EnsureCanvas()
        {
            if (!NativeUi.Ready || NativeUi.Card() == null)
            {
                return false;
            }
            if (_canvas != null)
            {
                return true;
            }
            var go = new GameObject("DecryptedCanvas");
            DontDestroyOnLoad(go);
            go.layer = LayerMask.NameToLayer("UI");
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 1001;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            return true;
        }

        // Escape closes the open card first and must not open the menu behind it.
        [HarmonyPatch(typeof(GameManagerScript), nameof(GameManagerScript.ClickMenuInteraction))]
        [HarmonyPrefix]
        private static bool KeepMenuClosed()
        {
            return !Input.GetKeyDown(KeyCode.Escape)
                || !(IsOpen || JustClosed || Peddler.PeddlerPanel.IsOpen || Peddler.PeddlerPanel.JustClosed);
        }

        // Letters typed into the card are not footsteps.
        [HarmonyPatch(typeof(GameManagerScript), nameof(GameManagerScript.BlockMovementUIActive))]
        [HarmonyPostfix]
        private static void StandStill(ref bool __result)
        {
            __result |= IsOpen;
        }

        private static bool OnTitle => !GameManagerScript.IsGameRunning() && SceneManager.GetActiveScene().buildIndex < 3;

        private void UpdateTitlePlank()
        {
            // The opening film plays over the title scene, with every canvas of the game switched off.
            bool wanted = _card == null && OnTitle && GameObject.Find("Canvas") != null;
            if (!wanted)
            {
                if (_titlePlank != null && _titlePlank.gameObject.activeSelf)
                {
                    _titlePlank.gameObject.SetActive(false);
                }
                return;
            }
            if (_titlePlank == null)
            {
                if (!EnsureCanvas() || NativeUi.Plank(1) == null)
                {
                    return;
                }
                var plank = NativeUi.PlankButton("FarWorlds", _canvas.transform, Lines.MultiworldName, 30f, () => Open(Page.Here));
                _titlePlank = (RectTransform)plank.transform;
                _titlePlank.anchorMin = _titlePlank.anchorMax = new Vector2(1f, 0f);
                _titlePlank.pivot = new Vector2(1f, 0f);
                _titlePlank.anchoredPosition = new Vector2(-118f, 104f);
                _titlePlank.sizeDelta = new Vector2(330f, 92f);
            }
            if (!_titlePlank.gameObject.activeSelf)
            {
                _titlePlank.gameObject.SetActive(true);
            }
        }

        // ---- card -----------------------------------------------------------------------------------------------------------

        /// <summary>The card is only built anew when this changes; everything else is refreshed in place.</summary>
        private static string Shape() => $"{Session.HasSlot}/{Session.State == LinkState.Idle}";

        private void Open(Page page)
        {
            if (!EnsureCanvas())
            {
                return;
            }
            if (_card != null)
            {
                Forget();
            }
            _page = page;
            _shape = Shape();
            _width = Session.HasSlot ? WideWidth : SmallWidth;
            var card = NativeUi.Image("MultiworldCard", _canvas.transform, NativeUi.Card(), true);
            _card = card.rectTransform;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(_width, Height);

            var title = NativeUi.Text("Title", _card, 36f, NativeUi.Accent, TextAlignmentOptions.Top);
            title.text = Lines.MultiworldName;
            NativeUi.Place(title.rectTransform, 60f, 30f, _width - 120f, 48f);

            var close = NativeUi.CloseButton(_card, Close);
            NativeUi.Place((RectTransform)close.transform, _width - 46f, 0f, 46f, 42f);

            _status = NativeUi.Text("Status", _card, 23f, NativeUi.Ink, TextAlignmentOptions.Top).Fit(15f);
            NativeUi.Place(_status.rectTransform, 50f, 76f, _width - 100f, Session.HasSlot ? 34f : 74f);

            if (Session.HasSlot)
            {
                BuildTabs();
            }
            _body = NativeUi.Stretch(NativeUi.Rect("Page", _card));
            switch (page)
            {
                case Page.Voices:
                    BuildVoices();
                    break;
                case Page.Whispers:
                    BuildWhispers();
                    break;
                case Page.Places:
                    BuildPlaces();
                    break;
                default:
                    BuildHere();
                    break;
            }
            Refresh();
        }

        private void BuildTabs()
        {
            string[] names = { Lines.PageHere, Lines.PageVoices, Lines.PageWhispers, Lines.PagePlaces };
            for (int i = 0; i < names.Length; i++)
            {
                var page = (Page)i;
                var tab = NativeUi.PlankButton("Tab", _card, names[i], 26f, () => Open(page));
                Choose(tab, page == _page);
                NativeUi.Place((RectTransform)tab.transform, Left + i * 273f, 114f, 261f, 68f);
            }
        }

        /// <summary>The chosen plank stays pressed.</summary>
        private static void Choose(NativeButton button, bool chosen)
        {
            button.Normal = NativeUi.Plank(chosen ? 3 : 1);
            button.Refresh();
        }

        private void Close()
        {
            if (_card != null)
            {
                Forget();
                _closedAt = Time.unscaledTime;
            }
        }

        private void Forget()
        {
            if (_say != null)
            {
                _draft = _say.text;
            }
            Destroy(_card.gameObject);
            _card = _body = null;
            _host = _port = _slot = _password = _say = null;
            _voices = _hints = _items = _places = null;
            _details = _question = null;
            _ask = null;
            _listed = null;
            _voicesVersion = -1;
        }

        private void Refresh()
        {
            var session = Session;
            _status.text = _fieldProblem ?? session.Problem ?? (
                session.State == LinkState.Connected ? Lines.MultiworldAwake
                : session.State == LinkState.Idle ? Lines.MultiworldAsleep : Lines.MultiworldListening);
            if (_details != null)
            {
                _details.text = Details();
            }
            if (_voices != null)
            {
                session.Journal.MarkRead();
                if (_voicesVersion != session.Journal.Version)
                {
                    _voicesVersion = session.Journal.Version;
                    _voices.Show(VoiceLines(), follow: true);
                }
            }
            if (_question != null)
            {
                RefreshLists();
            }
        }

        private Text Words(string name, float x, float y, float width, float height, float size, Color color, TextAnchor alignment)
        {
            var text = NativeUi.Handwriting(name, _body, size, color, alignment);
            NativeUi.Place(text.rectTransform, x, y, width, height);
            return text;
        }

        // ---- myself ---------------------------------------------------------------------------------------------------------

        private void BuildHere()
        {
            if (Session.State == LinkState.Idle)
            {
                _host = Field("Server", Plugin.DefaultHostConfig.Value, 0, false);
                _port = Field("Port", Plugin.DefaultPortConfig.Value.ToString(), 1, false);
                _slot = Field("Player", Plugin.DefaultSlotConfig.Value, 2, false);
                _password = Field("Password", Plugin.DefaultPasswordConfig.Value, 3, true);
                _host.onValueChanged.AddListener(OnHostFieldChanged);
                PlaceButton(NativeUi.PlankButton("Connect", _body, "Listen", 30f, Connect), _width * 0.5f - 160f, 466f, 320f, 84f);
            }
            else
            {
                _details = Words("Details", 70f, Top + 10f, _width - 140f, 250f, 25f, NativeUi.Ink, TextAnchor.UpperCenter);
                _details.lineSpacing = 1.15f;
                PlaceButton(NativeUi.PlankButton("Leave", _body, "Stop listening", 28f, () => Session.Disconnect()),
                    _width * 0.5f - 160f, 466f, 320f, 84f);
            }
            BuildHabits();
        }

        private static void PlaceButton(NativeButton button, float x, float y, float width, float height)
        {
            NativeUi.Place((RectTransform)button.transform, x, y, width, height);
        }

        /// <summary>Things that only concern how the cave looks to this player.</summary>
        private void BuildHabits()
        {
            var line = NativeUi.Image("Line", _body, FrameHud.SolidSprite());
            line.color = NativeUi.Muted;
            NativeUi.Place(line.rectTransform, 70f, 572f, _width - 140f, 2f);

            float middle = _width * 0.5f;
            Habit(middle - 350f, 590f, () => "My color: " + Wardrobe.Tints[Wardrobe.Tint].Name, () => Wardrobe.Tint++);
            Habit(middle + 10f, 590f, () => FanficBookPatches.IsAo3ModeActive ? "My books: indecent" : "My books: the classics", FanficBookPatches.ToggleAo3Mode);
            Habit(middle - 350f, 682f, () => "I notice: " + NoticeNames[(int)Plugin.NoticesConfig.Value],
                () => Plugin.NoticesConfig.Value = (NoticeLevel)(((int)Plugin.NoticesConfig.Value + 1) % NoticeNames.Length));
            Habit(middle + 10f, 682f, () => "Support bundle", ExportSupportBundle);
        }

        private static readonly string[] NoticeNames = { "everything", "things, not voices", "nothing" };

        private void Habit(float x, float y, Func<string> label, Action change)
        {
            NativeButton button = null;
            button = NativeUi.PlankButton("Habit", _body, label(), 24f, () =>
            {
                change();
                button.Label.text = label();
            });
            PlaceButton(button, x, y, 340f, 84f);
        }

        private string Details()
        {
            var session = Session;
            if (!session.HasSlot)
            {
                return string.Empty;
            }
            var config = session.ActiveConfig;
            string text = $"{Journal.Plain(session.ConnectedSlot)}, {session.ConnectedHost}\n{Lines.Goal(config.Goal)}";
            if (session.GoalSent)
            {
                text += " " + Lines.GoalReached;
            }
            else if (config.Goal == "crystal_book_hunt" && config.RequiredCrystals + config.RequiredBooks > 0)
            {
                text += "\n" + Lines.Hunt(Plugin.Delivery.ReceivedCrystals, config.RequiredCrystals, Plugin.Delivery.ReceivedBooks, config.RequiredBooks);
            }
            else
            {
                text += " " + Lines.GoalNeeds(session.Reach.MissingForGoal(config.Goal));
            }
            text += "\n" + Lines.Found(session.CheckedCount, session.TotalLocations);
            if (session.UnsentCount > 0 && !session.IsConnected)
            {
                text += " " + Lines.Unsent(session.UnsentCount);
            }
            text += $"\n{Lines.Pace(TimeAndMovementPatches.WalkSpeedTier)} {Lines.TimeRate(Mathf.RoundToInt(TimeAndMovementPatches.GetEffectiveTimeRate()))}";
            if (session.GoalSent)
            {
                text += $"\n<color=#8C6F47><size=19>{Journal.Plain(session.FormatRunSummary())}</size></color>";
            }
            if (UpdateChecker.HasUpdate)
            {
                text += $"\n<color=#B48C46><size=19>Update available: v{UpdateChecker.LatestVersion} (current v{Plugin.PluginVersion})</size></color>";
            }
            foreach (var note in Plugin.Delivery.LatestNotes(2))
            {
                text += $"\n<color=#745C4F><size=20>{Journal.Plain(note)}</size></color>";
            }
            return text;
        }

        private InputField Field(string label, string value, int row, bool secret)
        {
            float y = Top + row * 64f, x = _width * 0.5f - 150f;
            var name = NativeUi.Text("Label", _body, 25f, NativeUi.Accent, TextAlignmentOptions.MidlineRight);
            name.text = label;
            NativeUi.Place(name.rectTransform, x - 190f, y, 170f, 54f);
            return Field(x, y, 460f, value, null, secret);
        }

        private InputField Field(float x, float y, float width, string value, string prompt, bool secret)
        {
            var box = NativeUi.Image("Box", _body, NativeUi.DarkPlank(), true);
            NativeUi.Place(box.rectTransform, x, y, width, 54f);
            var area = NativeUi.Stretch(NativeUi.Rect("Area", box.transform), 6f);
            area.offsetMin += new Vector2(12f, 0f);
            area.offsetMax -= new Vector2(12f, 0f);
            area.gameObject.AddComponent<RectMask2D>();
            var text = NativeUi.Handwriting("Text", area, 24f, NativeUi.Accent, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            NativeUi.Stretch(text.rectTransform);

            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            if (prompt != null)
            {
                var hint = NativeUi.Handwriting("Prompt", area, 24f, NativeUi.Muted, TextAnchor.MiddleLeft);
                hint.text = prompt;
                NativeUi.Stretch(hint.rectTransform);
                field.placeholder = hint;
            }
            field.transition = Selectable.Transition.None;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.caretColor = NativeUi.Accent;
            field.customCaretColor = true;
            field.caretWidth = 2;
            field.selectionColor = new Color(0.74f, 0.54f, 0.46f, 0.35f);
            // The font has no asterisk.
            field.asteriskChar = 'x';
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = secret ? InputField.ContentType.Password : InputField.ContentType.Standard;
            field.text = value ?? string.Empty;
            return field;
        }

        private void FocusNext()
        {
            if (_host == null)
            {
                return;
            }
            var order = new[] { _host, _port, _slot, _password };
            int at = Array.FindIndex(order, f => f.isFocused);
            Focus(order[(at + 1) % order.Length]);
        }

        private static void Focus(InputField field)
        {
            EventSystem.current?.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        private bool _parsingUri;

        private void OnHostFieldChanged(string raw)
        {
            if (_parsingUri || _host == null || !ArchipelagoSessionManager.TryParseArchipelagoUri(raw, out string parsedHost, out int? parsedPort, out string parsedSlot, out string parsedPassword))
            {
                return;
            }
            _parsingUri = true;
            try
            {
                _host.text = parsedHost;
                if (parsedPort.HasValue && _port != null)
                {
                    _port.text = parsedPort.Value.ToString();
                }
                if (!string.IsNullOrEmpty(parsedSlot) && _slot != null)
                {
                    _slot.text = parsedSlot;
                }
                if (!string.IsNullOrEmpty(parsedPassword) && _password != null)
                {
                    _password.text = parsedPassword;
                }
            }
            finally
            {
                _parsingUri = false;
            }
        }

        private void ExportSupportBundle()
        {
            try
            {
                string path = SupportBundle.Export();
                _fieldProblem = $"Saved support bundle: {System.IO.Path.GetFileName(path)}";
                Session.Journal.Add(JournalKind.Talk, true, $"Support bundle exported to {path}");
                FrameHud.Say("Support bundle", System.IO.Path.GetFileName(path), "icons/ink_bundle.png", NoticeKind.Plain);
            }
            catch (Exception ex)
            {
                _fieldProblem = $"Support bundle failed: {ex.Message}";
                Plugin.Log.LogWarning($"Support bundle export failed: {ex}");
            }
            Refresh();
        }

        private void Connect()
        {
            string host = _host.text.Trim(), portText = _port.text.Trim(), slot = _slot.text.Trim(), password = _password.text;
            if (ArchipelagoSessionManager.TryParseArchipelagoUri(host, out string uriHost, out int? uriPort, out string uriSlot, out string uriPassword))
            {
                host = uriHost;
                if (uriPort.HasValue) portText = uriPort.Value.ToString();
                if (!string.IsNullOrEmpty(uriSlot)) slot = uriSlot;
                if (!string.IsNullOrEmpty(uriPassword)) password = uriPassword;
                _parsingUri = true;
                try
                {
                    _host.text = host;
                    _port.text = portText;
                    _slot.text = slot;
                    _password.text = password;
                }
                finally
                {
                    _parsingUri = false;
                }
            }
            else
            {
                // Rooms are shared as "archipelago.gg:12345", so take that as well.
                int colon = host.LastIndexOf(':');
                if (colon > 0 && int.TryParse(host.Substring(colon + 1), out int pasted))
                {
                    portText = pasted.ToString();
                    host = host.Substring(0, colon);
                }
            }
            if (host.Length == 0 || slot.Length == 0)
            {
                _fieldProblem = Lines.FieldsMissing;
            }
            else if (!int.TryParse(portText, out int port) || port < 1 || port > 65535)
            {
                _fieldProblem = Lines.PortWrong;
            }
            else
            {
                _fieldProblem = null;
                Plugin.DefaultHostConfig.Value = host;
                Plugin.DefaultPortConfig.Value = port;
                Plugin.DefaultSlotConfig.Value = slot;
                Plugin.DefaultPasswordConfig.Value = password;
                Session.Connect(host, port, slot, password);
            }
            Refresh();
        }

        // ---- voices ---------------------------------------------------------------------------------------------------------

        private void BuildVoices()
        {
            _voices = InkList.Create(_body, Left, Top, _width - Left * 2f, 484f);
            _say = Field(Left, 692f, 690f, _draft, Lines.VoicesPrompt, false);
            _say.characterLimit = 400;
            _focusSay = true;
            PlaceButton(NativeUi.PlankButton("Say", _body, "Say", 26f, Speak), Left + 700f, 685f, 140f, 68f);
            NativeButton filter = null;
            string FilterName() => new[] { "I hear everything", "Only about me", "Only voices" }[(int)_voiceFilter];
            filter = NativeUi.PlankButton("Filter", _body, FilterName(), 22f, () =>
            {
                _voiceFilter = (VoiceFilter)(((int)_voiceFilter + 1) % 3);
                filter.Label.text = FilterName();
                _voicesVersion = -1;
                Refresh();
            });
            PlaceButton(filter, Left + 848f, 685f, 232f, 68f);
            Words("Help", Left + 10f, 756f, 1060f, 26f, 18f, NativeUi.Muted, TextAnchor.MiddleLeft).text = Lines.VoicesHelp;
        }

        private List<InkLine> VoiceLines()
        {
            var lines = Session.Journal.Entries
                .Where(entry => _voiceFilter == VoiceFilter.Everything
                    || (_voiceFilter == VoiceFilter.AboutMe ? entry.Mine : entry.Kind == JournalKind.Talk))
                .Select(entry => new InkLine { Text = entry.Text })
                .ToList();
            if (lines.Count == 0)
            {
                lines.Add(new InkLine { Text = Lines.VoicesEmpty });
            }
            return lines;
        }

        private void UpdateSay()
        {
            if (_focusSay)
            {
                _focusSay = false;
                Focus(_say);
                _say.MoveTextEnd(false);
            }
            if (!_say.isFocused || _said.Count == 0)
            {
                return;
            }
            int step = Input.GetKeyDown(KeyCode.UpArrow) ? -1 : Input.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            if (step != 0)
            {
                _saidAt = Mathf.Clamp(_saidAt + step, 0, _said.Count);
                _say.text = _saidAt < _said.Count ? _said[_saidAt] : string.Empty;
                _say.MoveTextEnd(false);
            }
        }

        private void Speak()
        {
            string line = _say.text.Trim();
            if (line.Length > 0)
            {
                if (string.Equals(line, "/support", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(line, "/bundle", StringComparison.OrdinalIgnoreCase))
                {
                    _say.text = string.Empty;
                    ExportSupportBundle();
                }
                else if (string.Equals(line, "/stats", StringComparison.OrdinalIgnoreCase))
                {
                    _say.text = string.Empty;
                    Session.Journal.Add(JournalKind.Talk, true, Session.FormatRunSummary());
                }
                else if (Session.Say(line))
                {
                    _said.Remove(line);
                    _said.Add(line);
                    _saidAt = _said.Count;
                    _say.text = string.Empty;
                }
                else
                {
                    Session.Journal.Add(JournalKind.Talk, true, Lines.NobodyHears);
                }
            }
            _focusSay = true;
            Refresh();
        }

        // ---- whispers -------------------------------------------------------------------------------------------------------

        private void BuildWhispers()
        {
            _hints = InkList.Create(_body, Left, Top, 640f, 484f);
            _items = InkList.Create(_body, Left + 655f, Top, 425f, 484f);
            BuildQuestion(() => Session.AskForItem(_chosenItem));
        }

        private void BuildQuestion(Action ask)
        {
            _question = Words("Question", Left + 10f, 684f, 850f, 84f, 23f, NativeUi.Ink, TextAnchor.MiddleLeft);
            _ask = NativeUi.PlankButton("Ask", _body, Lines.Ask, 28f, () =>
            {
                ask();
                _chosenItem = _chosenPlace = null;
                // The answer arrives as a voice.
                Open(Page.Voices);
            });
            PlaceButton(_ask, Left + 880f, 688f, 200f, 76f);
        }

        private void RefreshLists()
        {
            var session = Session;
            bool whispers = _hints != null;
            string chosen = whispers ? _chosenItem : _chosenPlace;
            string scene = SceneManager.GetActiveScene().name;
            string listed = $"{session.Version}/{scene}/{_placeFilter}/{chosen}/{session.HintPoints}/{session.HintCost}/{session.IsConnected}";
            if (listed == _listed)
            {
                return;
            }
            _listed = listed;
            if (whispers)
            {
                _hints.Show(HintLines());
                _items.Show(ItemLines());
            }
            else
            {
                ShowPlaces(scene);
            }
            string price = session.IsConnected ? Lines.AskPrice(session.HintCost, session.HintPoints) : Lines.NobodyHears;
            _question.text = chosen == null ? $"{(whispers ? Lines.WhispersSelect : Lines.PlacesSelect)} {price}" : $"{chosen}. {price}";
            _ask.Interactable = chosen != null && session.IsConnected;
        }

        private static List<InkLine> HintLines()
        {
            var lines = new List<InkLine>();
            var open = Session.Hints.Where(hint => !hint.Found).ToList();
            void Section(string title, IEnumerable<HeardHint> hints, Func<HeardHint, string> describe)
            {
                var texts = hints.Select(describe).ToList();
                if (texts.Count > 0)
                {
                    lines.Add(new InkLine { Text = title, Heading = true });
                    lines.AddRange(texts.Select(text => new InkLine { Text = text }));
                }
            }

            string Item(HeardHint hint) => Journal.Paint(hint.Item, Journal.ItemColor(hint.Flags));
            string Place(HeardHint hint) => Journal.Paint(hint.Place, Journal.PlaceColor)
                + (string.IsNullOrEmpty(hint.Entrance) || hint.Entrance == "Vanilla" ? string.Empty : $" ({Journal.Plain(hint.Entrance)})");
            string Within(HeardHint hint) => WorldRegistryData.LocationsById.TryGetValue(hint.PlaceId, out var place)
                ? $", {(Session.Reach.Open(place) ? Lines.PlacesReach : Lines.PlacesShut).ToLowerInvariant()}" : string.Empty;

            Section(Lines.WhispersForMe, open.Where(hint => hint.ForMe), hint => $"{Item(hint)}: {Place(hint)}"
                + (hint.InMyWorld ? Within(hint) : $", {Journal.Paint(hint.Finder, Journal.PlayerColor)}"));
            Section(Lines.WhispersForOthers, open.Where(hint => !hint.ForMe),
                hint => $"{Item(hint)}, {Journal.Paint(hint.Owner, Journal.PlayerColor)}: {Place(hint)}{Within(hint)}");
            Section(Lines.WhispersFound, Session.Hints.Where(hint => hint.Found), hint => Journal.Paint($"{hint.Item}: {hint.Place}", Journal.QuietColor));
            if (lines.Count == 0)
            {
                lines.Add(new InkLine { Text = Lines.WhispersNone });
            }
            return lines;
        }

        private List<InkLine> ItemLines()
        {
            var needed = new List<string>();
            var goal = Session.Reach.MissingForGoal(Session.ActiveConfig.Goal);
            foreach (string need in goal.Concat(Session.Places.Where(place => !Session.IsLocationChecked(place.Id)).SelectMany(Session.Reach.Missing)))
            {
                // "Cavern Moss x4" asks for Cavern Moss.
                string item = WorldRegistryData.ItemsById.Values.Select(entry => entry.Name).FirstOrDefault(name => need == name || need.StartsWith(name + " x", StringComparison.Ordinal));
                if (item != null && !needed.Contains(item))
                {
                    needed.Add(item);
                }
            }

            var lines = new List<InkLine> { new InkLine { Text = Lines.AskItemTitle, Heading = true } };
            void Add(string item) => lines.Add(new InkLine
            {
                Text = item + (Session.ReceivedCount(item) > 0 ? Journal.Paint($" ({Session.ReceivedCount(item)})", Journal.QuietColor) : string.Empty),
                Chosen = item == _chosenItem,
                Clicked = () =>
                {
                    _chosenItem = _chosenItem == item ? null : item;
                    Refresh();
                },
            });
            if (needed.Count > 0)
            {
                lines.Add(new InkLine { Text = Lines.AskNeeded, Heading = true });
                needed.ForEach(Add);
                lines.Add(new InkLine { Text = Lines.AskOthers, Heading = true });
            }
            foreach (string item in WorldRegistryData.ItemsById.Values
                .Where(entry => entry.Action != "trap" && entry.Action != "filler").Select(entry => entry.Name)
                .Distinct().Where(name => !needed.Contains(name)).OrderBy(name => name, StringComparer.Ordinal))
            {
                Add(item);
            }
            return lines;
        }

        // ---- places ---------------------------------------------------------------------------------------------------------

        private void BuildPlaces()
        {
            for (int i = 0; i < _placeTabs.Length; i++)
            {
                var filter = (PlaceFilter)i;
                _placeTabs[i] = NativeUi.PlankButton("Filter", _body, string.Empty, 23f, () =>
                {
                    _placeFilter = filter;
                    _chosenPlace = null;
                    Refresh();
                    _places.ToTop();
                });
                PlaceButton(_placeTabs[i], Left + 70f + i * 315f, Top - 4f, 300f, 60f);
            }
            _places = InkList.Create(_body, Left, Top + 62f, _width - Left * 2f, 422f);
            BuildQuestion(() => Session.AskAboutPlace(_chosenPlace));
        }

        private void ShowPlaces(string scene)
        {
            var session = Session;
            var sorted = session.Places.ToLookup(place => session.IsLocationChecked(place.Id) ? PlaceFilter.Found
                : session.Reach.Open(place) ? PlaceFilter.Reach : PlaceFilter.Shut);
            string[] names = { Lines.PlacesReach, Lines.PlacesShut, Lines.PlacesFound };
            for (int i = 0; i < names.Length; i++)
            {
                _placeTabs[i].Label.text = $"{names[i]} ({sorted[(PlaceFilter)i].Count()})";
                Choose(_placeTabs[i], (PlaceFilter)i == _placeFilter);
            }

            var lines = new List<InkLine>();
            // The caves around the Shade come first.
            foreach (var region in sorted[_placeFilter].GroupBy(place => place.Region)
                .OrderByDescending(group => WorldRegistryData.LocationsById.Values.Any(place => place.Region == group.Key && place.Scene == scene)))
            {
                lines.Add(new InkLine { Text = $"{region.Key} ({region.Count()})", Heading = true });
                foreach (var place in region.OrderByDescending(place => place.Scene == scene))
                {
                    lines.Add(PlaceLine(place, scene));
                }
            }
            if (lines.Count == 0)
            {
                lines.Add(new InkLine { Text = Lines.PlacesNothing });
            }
            _places.Show(lines);
        }

        private InkLine PlaceLine(LocationRegistryEntry place, string scene)
        {
            string text = place.Name;
            var known = Session.GetShopOffer(place.Id);
            if (known != null)
            {
                string owner = known.IsMine ? string.Empty : ", " + Journal.Paint(known.PlayerName, Journal.PlayerColor);
                text += $": {Journal.Paint(known.ItemName, "#E5B14F")}{owner}";
            }
            if (_placeFilter == PlaceFilter.Found)
            {
                return new InkLine { Text = text };
            }
            if (_placeFilter == PlaceFilter.Shut)
            {
                text += Journal.Paint($". {Lines.Needs(Session.Reach.Missing(place))}.", Journal.QuietColor);
            }
            else if (place.Scene == scene)
            {
                text += Journal.Paint($", {Lines.PlacesHere}", Journal.MyColor);
            }
            return new InkLine
            {
                Text = text,
                Chosen = place.Name == _chosenPlace,
                Clicked = () =>
                {
                    _chosenPlace = _chosenPlace == place.Name ? null : place.Name;
                    Refresh();
                },
            };
        }
    }
}
