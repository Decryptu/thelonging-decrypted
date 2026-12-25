using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;
using HarmonyLib;
using TheLongingDecrypted.Generated;
using TheLongingDecrypted.Patches;
using TheLongingDecrypted.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheLongingDecrypted.Archipelago
{
    /// <summary>What lies at one of this world's places, and whose it is.</summary>
    public sealed class ShopOffer
    {
        public string ItemName { get; }
        public string PlayerName { get; }
        public bool IsMine { get; }
        public long ItemId { get; }

        public ShopOffer(string itemName, string playerName, bool isMine, long itemId)
        {
            ItemName = itemName;
            PlayerName = playerName;
            IsMine = isMine;
            ItemId = itemId;
        }
    }

    /// <summary>One of this world's hints, with every name already looked up.</summary>
    public sealed class HeardHint
    {
        public string Item;
        public string Place;
        public string Finder;
        public string Owner;
        public string Entrance;
        public long PlaceId;
        public long ItemId;
        public ItemFlags Flags;
        public bool ForMe;
        public bool InMyWorld;
        public bool Found;
    }

    public enum LinkState
    {
        /// <summary>Nobody asked to listen.</summary>
        Idle,
        Connecting,
        Connected,

        /// <summary>The link dropped by itself; the next attempt is scheduled.</summary>
        Waiting,
    }

    public sealed class ArchipelagoSessionManager
    {
        public const string GameName = "The Longing";
        private const string ReceivedIndexPrefKey = "AP_RECEIVED_ITEM_INDEX";
        private const string CountdownAppliedPrefKey = "AP_COUNTDOWN_INITIALIZED";
        private const string GoalSentPrefKey = "AP_GOAL_COMPLETED";
        private const string UnsentPrefKey = "AP_UNSENT_CHECKS";
        private const string BeenInLibraryPrefKey = "AP_BEEN_IN_LIBRARY";
        private const string BeenInMinesPrefKey = "AP_BEEN_IN_MINES";
        internal const string RunStartUtcPrefKey = "AP_RUN_START_UTC";
        internal const string DeathsSentPrefKey = "AP_DEATHS_SENT";
        internal const string DeathLinksReceivedPrefKey = "AP_DEATHLINKS_RECEIVED";
        internal const string TrapsReceivedPrefKey = "AP_TRAPS_RECEIVED";
        private const float ScoutPatience = 10f;
        private static readonly float[] RetryDelays = { 3f, 5f, 10f, 20f, 40f, 60f };

        private sealed class Target
        {
            public string Host;
            public int Port;
            public string Slot;
            public string Password;
            public string Address => $"{Host}:{Port}";
        }

        private sealed class ScoutRequest
        {
            public long[] Ids;
            public Action Heard;
            public float Deadline;
        }

        private readonly ItemDeliveryService _delivery;

        // Filled by the network threads, emptied on the main thread.
        private readonly ConcurrentQueue<Action> _arrivals = new ConcurrentQueue<Action>();
        private readonly HashSet<long> _checkedLocations = new HashSet<long>();
        private readonly SortedSet<long> _unsent = new SortedSet<long>();
        private readonly Dictionary<long, ShopOffer> _known = new Dictionary<long, ShopOffer>();
        private readonly Dictionary<string, int> _received = new Dictionary<string, int>();
        private readonly Queue<ScoutRequest> _scouts = new Queue<ScoutRequest>();

        private static readonly FieldInfo RawSocketField = AccessTools.Field(typeof(ArchipelagoSocketHelper), "Socket");

        private ArchipelagoSession _session;

        // Set by the network threads. The socket itself still claims to be open after the other side has vanished.
        private volatile ArchipelagoSession _broken;
        private DeathLinkService _deathLinkService;
        private Target _target;
        private ScoutRequest _scouting;
        private DeathLink _pendingDeathLink;
        private Crossing _crossing;
        private List<HeardHint> _hints = new List<HeardHint>();
        private bool _initialSyncPending;
        private bool _initialCountdownPending;
        private bool _itemsWaiting;
        private bool _saveWanted;
        private int _attempt;
        private int _retries;
        private float _retryAt;
        private float _connectedAt;

        public LinkState State { get; private set; } = LinkState.Idle;
        public bool IsConnected => _session != null && _session != _broken && _session.Socket.Connected;

        /// <summary>True from the first successful connection on, also while the link is down.</summary>
        public bool HasSlot => !string.IsNullOrEmpty(ConnectedSlot);

        /// <summary>Why the last attempt failed. Null when there is nothing to report.</summary>
        public string Problem { get; private set; }
        public string ConnectedHost { get; private set; } = string.Empty;
        public string ConnectedSlot { get; private set; } = string.Empty;
        public string SeedName { get; private set; } = string.Empty;
        public SlotConfig ActiveConfig { get; private set; } = new SlotConfig();
        public Reach Reach { get; private set; }
        internal Journal Journal { get; } = new Journal();

        /// <summary>Changes whenever places, items, or hints do.</summary>
        public int Version { get; private set; }
        public int CheckedCount => _checkedLocations.Count;
        public int TotalLocations => ActiveConfig.EnabledLocationIds.Count;
        public int UnsentCount => _unsent.Count;
        public bool GoalSent => FileBasedPrefs.GetInt(GoalSentPrefKey, 0) > 0;
        public IReadOnlyList<HeardHint> Hints => _hints;
        public int HintPoints => _session?.RoomState?.HintPoints ?? 0;
        public int HintCost => _session?.RoomState?.HintCost ?? 0;

        public ArchipelagoSessionManager(ItemDeliveryService delivery)
        {
            _delivery = delivery;
            Reach = new Reach(ActiveConfig, ReceivedCount);
        }

        public bool IsLocationChecked(long locationId) => _checkedLocations.Contains(locationId);

        /// <summary>What is known to lie at a place, or null.</summary>
        public ShopOffer GetShopOffer(long locationId) => _known.TryGetValue(locationId, out var offer) ? offer : null;

        /// <summary>How many copies of the named item this slot was sent.</summary>
        public int ReceivedCount(string itemName) => _received.TryGetValue(itemName, out int count) ? count : 0;

        /// <summary>True once this slot was sent at least one copy of the named item.</summary>
        public bool HasReceived(string itemName) => ReceivedCount(itemName) > 0;

        /// <summary>The places of this world that take part, in registry order.</summary>
        public IEnumerable<LocationRegistryEntry> Places =>
            WorldRegistryData.LocationsById.Values.Where(entry => ActiveConfig.EnabledLocationIds.Contains(entry.Id));

        // ---- connecting ---------------------------------------------------------------------------------------------

        private static bool InCavern => GameManagerScript.IsGameRunning() && SceneManager.GetActiveScene().buildIndex >= 3;

        /// <summary>Starts listening to a room. The outcome shows in <see cref="State"/> and <see cref="Problem"/>.</summary>
        public void Connect(string host, int port, string slotName, string password)
        {
            Disconnect();
            _target = new Target { Host = host, Port = port, Slot = slotName, Password = string.IsNullOrEmpty(password) ? null : password };
            _retries = 0;
            BeginLogin();
        }

        /// <summary>Stops listening until <see cref="Connect"/> is called again.</summary>
        public void Disconnect()
        {
            _target = null;
            Problem = null;
            DropSession();
            State = LinkState.Idle;
        }

        private void DropSession()
        {
            // Logins still under way belong to an older attempt from here on.
            _attempt++;
            _crossing = null;
            _initialSyncPending = false;
            _pendingDeathLink = null;
            _scouts.Clear();
            _scouting = null;
            _deathLinkService = null;
            var session = _session;
            _session = null;
            if (session != null)
            {
                Close(session);
            }
            Version++;
        }

        private void Close(ArchipelagoSession session)
        {
            Task.Run(async () =>
            {
                try
                {
                    if (session != _broken)
                    {
                        // A goodbye that nobody answers must not keep the old connection around.
                        await Task.WhenAny(session.Socket.DisconnectAsync(), Task.Delay(3000));
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogDebug($"Closing the socket: {ex.Message}");
                }
                Abort(session);
                // The library's sender sleeps until it has something to send. Wake it so that it notices and ends.
                _ = session.Socket.SendPacketAsync(new SyncPacket());
            });
        }

        /// <summary>Ends the library's network loops, which otherwise keep reading from a dead socket.</summary>
        private static void Abort(ArchipelagoSession session)
        {
            try
            {
                (RawSocketField?.GetValue(session.Socket) as WebSocket)?.Abort();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogDebug($"Aborting the socket: {ex.Message}");
            }
        }

        private void OnSocketError(ArchipelagoSession session, Exception error, string message)
        {
            if (session == _broken)
            {
                return;
            }
            Plugin.Log.LogWarning($"Archipelago socket: {message}");
            if (error is WebSocketException || error?.GetBaseException() is SocketException || error?.GetBaseException() is IOException)
            {
                _broken = session;
                Abort(session);
            }
        }

        private void BeginLogin()
        {
            State = LinkState.Connecting;
            int attempt = ++_attempt;
            var target = _target;
            Plugin.Log.LogInfo($"Connecting to {target.Address}...");
            Task.Run(() =>
            {
                ArchipelagoSession session = null;
                LoginResult result;
                try
                {
                    session = ArchipelagoSessionFactory.CreateSession(target.Host, target.Port);
                    Subscribe(session);
                    result = session.TryConnectAndLogin(GameName, target.Slot, ItemsHandlingFlags.AllItems,
                        new Version(0, 6, 8), null, null, target.Password, true);
                }
                catch (Exception ex)
                {
                    result = new LoginFailure(ex.GetBaseException().Message);
                }
                _arrivals.Enqueue(() => FinishLogin(attempt, target, session, result));
            });
        }

        /// <summary>
        /// Listens before logging in, so nothing said in between is missed. All of it is handled on the main thread, and
        /// dropped when another session has taken over.
        /// </summary>
        private void Subscribe(ArchipelagoSession session)
        {
            session.Socket.ErrorReceived += (error, message) => OnSocketError(session, error, message);
            session.Items.ItemReceived += _ => Arrive(session, () => _itemsWaiting = true);
            session.MessageLog.OnMessageReceived += message => Arrive(session, () => OnServerMessage(message));
            session.Socket.PacketReceived += packet =>
            {
                if (packet is RoomUpdatePacket update)
                {
                    Arrive(session, () => OnRoomUpdate(update));
                }
            };
        }

        private void Arrive(ArchipelagoSession session, Action action)
        {
            _arrivals.Enqueue(() =>
            {
                if (_session == session)
                {
                    action();
                }
            });
        }

        private void FinishLogin(int attempt, Target target, ArchipelagoSession session, LoginResult result)
        {
            if (attempt != _attempt)
            {
                if (session != null)
                {
                    Close(session);
                }
                return;
            }

            if (result is LoginFailure failure)
            {
                Plugin.Log.LogWarning("Login failed: " + string.Join("; ", failure.Errors));
                if (session != null)
                {
                    Close(session);
                }
                bool refused = failure.ErrorCodes.Length > 0;
                Problem = refused ? Lines.Refused(failure.ErrorCodes[0], target.Slot) : Lines.NoAnswer(target.Address);
                if (!refused && _retries > 0)
                {
                    ScheduleRetry();
                }
                else
                {
                    State = LinkState.Idle;
                }
                return;
            }

            string seed = session.RoomState?.Seed ?? "default";
            // A room may come back on another port, so the address alone does not make it a different world.
            bool resumed = SeedName == seed && ConnectedSlot == target.Slot;
            if (InCavern && !resumed)
            {
                if (!Plugin.IsolateSavesConfig.Value)
                {
                    // Both worlds would write into the same save.
                    Close(session);
                    Problem = Lines.NeverKnock;
                    State = LinkState.Idle;
                    return;
                }
                _crossing = new Crossing { Attempt = attempt, Land = () => EnterRoom(target, session, seed, (LoginSuccessful)result, false) };
                return;
            }
            EnterRoom(target, session, seed, (LoginSuccessful)result, resumed);
            if (!InCavern && !resumed && Plugin.IsolateSavesConfig.Value && FileBasedPrefs.GetInt(BegunPrefKey) == 1)
            {
                // The title on screen belongs to an empty save and would begin this one anew. Go straight back into it.
                _crossing = new Crossing { Attempt = attempt, Land = () => { } };
            }
        }

        // Written by the game itself when a new game begins.
        private const string BegunPrefKey = "FIRSTFIRSTGAMESTART";

        /// <summary>
        /// The game never offers its title screen again once a save has begun, so a room joined from inside the caves leads
        /// through the first scene, which starts over from whichever save is active.
        /// </summary>
        private sealed class Crossing
        {
            public int Attempt;
            public Action Land;
            public int Tries;
            public float NextTry;
        }

        private void PumpCrossing()
        {
            if (_crossing == null || Time.unscaledTime < _crossing.NextTry)
            {
                return;
            }
            if (_crossing.Tries++ >= 10)
            {
                Disconnect();
                Problem = Lines.CannotLeave;
                return;
            }
            // Refused by the game while a door is opening or a scene is loading, so ask again.
            _crossing.NextTry = Time.unscaledTime + 2f;
            var game = UnityEngine.Object.FindObjectOfType<GameManagerScript>();
            if (game != null)
            {
                if (InCavern)
                {
                    TMan.SaveValues();
                    FileBasedPrefs.ManualySave();
                }
                game.RestartGameFromPause();
            }
        }

        /// <summary>
        /// Swaps the save between two worlds: the old caves have written everything by now, and the game has not read
        /// anything for the new ones yet.
        /// </summary>
        internal void OnGameStartsOver()
        {
            var crossing = _crossing;
            if (crossing == null || crossing.Tries == 0)
            {
                return;
            }
            _crossing = null;
            if (crossing.Attempt == _attempt)
            {
                crossing.Land();
            }
        }

        private void EnterRoom(Target target, ArchipelagoSession session, string seed, LoginSuccessful login, bool resumed)
        {
            if (!resumed)
            {
                _known.Clear();
                _unsent.Clear();
                _hints = new List<HeardHint>();
                Journal.Clear();
                _delivery.ForgetSlot();
            }
            bool returned = _retries > 0;
            _retries = 0;
            _session = session;
            _connectedAt = Time.unscaledTime;
            Problem = null;
            State = LinkState.Connected;
            ConnectedHost = target.Address;
            ConnectedSlot = target.Slot;
            SeedName = seed;
            ActiveConfig = SlotConfig.FromSlotData(login.SlotData);
            Reach = new Reach(ActiveConfig, ReceivedCount);
            WarnIfWorldVersionDiffers(ActiveConfig.WorldVersion);

            // Isolate the save folder per seed and slot before touching FileBasedPrefs.
            Plugin.ActivateSlotSaveIsolation(SeedName, target.Slot);

            CatchUpOnPlaces();
            if (GoalSent)
            {
                SendGoalStatus();
            }
            if (ActiveConfig.DeathLink)
            {
                _deathLinkService = session.CreateDeathLinkService();
                _deathLinkService.OnDeathLinkReceived += link => Arrive(session, () => _pendingDeathLink = link);
            }
            var deathLink = _deathLinkService;
            Task.Run(() =>
            {
                try
                {
                    // Both of these may wait for the network.
                    deathLink?.EnableDeathLink();
                    session.Hints.TrackHints(hints =>
                    {
                        if (hints != null)
                        {
                            var heard = hints.Select(hint => Describe(session, hint)).ToList();
                            Arrive(session, () => OnHints(heard));
                        }
                    });
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning($"Could not follow the room: {ex.GetBaseException().Message}");
                }
            });

            _itemsWaiting = true;
            _initialSyncPending = true;
            _initialCountdownPending = true;
            CountReceived();
            SyncSlotWhenWritable();
            if (ActiveConfig.AutoHints)
            {
                ScoutShopLocationsAsync();
            }
            // Only places that were already emptied, so nothing is given away.
            Scout(session.Locations.AllLocationsChecked.Where(id => !_known.ContainsKey(id)).ToArray(), null);

            Plugin.Log.LogInfo($"Connected ({target.Slot} @ {target.Address})");
            FrameHud.Say(Lines.MultiworldName, returned ? Lines.MultiworldBack : $"{Lines.MultiworldAwake} {Lines.Goal(ActiveConfig.Goal)}",
                "icons/ink_worlds.png");
            Version++;
        }

        private void WatchLink()
        {
            if (State == LinkState.Connected && !IsConnected)
            {
                Plugin.Log.LogWarning("The connection was lost.");
                DropSession();
                Journal.Add(JournalKind.Traffic, true, Lines.MultiworldLost);
                FrameHud.Say(Lines.MultiworldName, Lines.MultiworldLost, "icons/worlds_dim.png");
                ScheduleRetry();
            }
            else if (State == LinkState.Waiting && Time.unscaledTime >= _retryAt)
            {
                BeginLogin();
            }
        }

        private void ScheduleRetry()
        {
            _retryAt = Time.unscaledTime + RetryDelays[Math.Min(_retries, RetryDelays.Length - 1)];
            _retries++;
            State = LinkState.Waiting;
        }

        // ---- every frame --------------------------------------------------------------------------------------------

        public void PumpMainThread()
        {
            while (_arrivals.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"Main-thread AP callback error: {ex}");
                }
            }
            WatchLink();
            PumpCrossing();
            PumpScouts();

            // The game suppresses writes during loading and scripted sequences.
            if (FileBasedPrefs.BlockNewSaves || !HasSlot)
            {
                return;
            }

            SyncSlotWhenWritable();
            ApplyInitialCountdownIfReady();
            if (_itemsWaiting && IsConnected && !_initialSyncPending)
            {
                DrainReceivedItems(replaySilent: false);
            }
            if (!_initialCountdownPending)
            {
                _delivery.SpendBankedTime();
            }
            if (_saveWanted)
            {
                _saveWanted = false;
                FileBasedPrefs.ManualySave();
            }
            ApplyPendingDeathLink();
            CheckPassiveGoalCompletion();
        }

        // ---- places -------------------------------------------------------------------------------------------------

        /// <summary>Whether a place belongs to the multiworld. Stays true while the link is down.</summary>
        public bool IsLocationShuffled(long locationId)
        {
            return HasSlot && ActiveConfig.EnabledLocationIds.Contains(locationId);
        }

        public bool ReportLocationByUid(string gameUid)
        {
            return !string.IsNullOrEmpty(gameUid)
                && WorldRegistryData.LocationsByUid.TryGetValue(gameUid, out var entry)
                && ReportLocation(entry.Id, entry.Name);
        }

        /// <summary>Marks a place as emptied. Without a link it is remembered and sent later.</summary>
        public bool ReportLocation(long locationId, string displayName = null)
        {
            if (!IsLocationShuffled(locationId))
            {
                return false;
            }
            if (!_checkedLocations.Add(locationId))
            {
                return true;
            }

            _unsent.Add(locationId);
            StoreUnsent();
            Version++;
            string label = displayName ?? (WorldRegistryData.LocationsById.TryGetValue(locationId, out var e) ? e.Name : locationId.ToString());
            Plugin.Log.LogInfo($"Checked {label}");
            if (IsConnected)
            {
                _session.Locations.CompleteLocationChecksAsync(locationId);
            }
            else
            {
                Journal.Add(JournalKind.Item, true, Journal.Paint(label, Journal.PlaceColor) + ". " + Lines.KeptForLater);
                FrameHud.Say(label, Lines.KeptForLater, "icons/ink_bundle.png");
            }
            return true;
        }

        /// <summary>Marks the seed and slot the unsent places belong to, for players who share one save between rooms.</summary>
        private string UnsentPrefix => $"{SeedName}/{ConnectedSlot}:";

        private void CatchUpOnPlaces()
        {
            string stored = FileBasedPrefs.GetString(UnsentPrefKey, string.Empty);
            if (stored.StartsWith(UnsentPrefix, StringComparison.Ordinal))
            {
                foreach (string part in stored.Substring(UnsentPrefix.Length).Split(','))
                {
                    if (long.TryParse(part, out long id) && ActiveConfig.EnabledLocationIds.Contains(id))
                    {
                        _unsent.Add(id);
                    }
                }
            }
            _checkedLocations.Clear();
            _checkedLocations.UnionWith(_session.Locations.AllLocationsChecked);
            _unsent.ExceptWith(_checkedLocations);
            _checkedLocations.UnionWith(_unsent);
            StoreUnsent();
            if (_unsent.Count > 0)
            {
                Plugin.Log.LogInfo($"Sending {_unsent.Count} checks made while disconnected.");
                _session.Locations.CompleteLocationChecksAsync(_unsent.ToArray());
            }
        }

        private void StoreUnsent()
        {
            string line = _unsent.Count == 0
                ? string.Empty
                : UnsentPrefix + string.Join(",", _unsent.Select(id => id.ToString()).ToArray());
            if (FileBasedPrefs.GetString(UnsentPrefKey, string.Empty) != line)
            {
                FileBasedPrefs.SetString(UnsentPrefKey, line);
                _saveWanted = true;
            }
        }

        private void OnRoomUpdate(RoomUpdatePacket update)
        {
            if (update.CheckedLocations != null)
            {
                _checkedLocations.UnionWith(update.CheckedLocations);
                _unsent.ExceptWith(update.CheckedLocations);
                StoreUnsent();
            }
            Version++;
        }

        // ---- goal ---------------------------------------------------------------------------------------------------

        public void NotifyEndingReached(string endingType)
        {
            if (!HasSlot || GoalSent)
            {
                return;
            }
            if (ActiveConfig.Goal == "any_ending" || ActiveConfig.Goal == endingType)
            {
                CompleteGoal($"Goal achieved ({endingType})!");
            }
        }

        /// <summary>A hunt that asks for nothing still wants the library and the mines to be seen.</summary>
        public void NoteScene(string scene)
        {
            if (!HasSlot || ActiveConfig.Goal != "crystal_book_hunt")
            {
                return;
            }
            string key = scene == "library" ? BeenInLibraryPrefKey
                : scene.StartsWith("mine_", StringComparison.Ordinal) ? BeenInMinesPrefKey : null;
            if (key != null && FileBasedPrefs.GetInt(key, 0) == 0)
            {
                FileBasedPrefs.SetInt(key, 1);
                _saveWanted = true;
            }
        }

        private void CheckPassiveGoalCompletion()
        {
            if (ActiveConfig.Goal != "crystal_book_hunt" || GoalSent
                || _delivery.ReceivedCrystals < ActiveConfig.RequiredCrystals || _delivery.ReceivedBooks < ActiveConfig.RequiredBooks)
            {
                return;
            }
            if (ActiveConfig.RequiredCrystals == 0 && ActiveConfig.RequiredBooks == 0
                && (FileBasedPrefs.GetInt(BeenInLibraryPrefKey, 0) == 0 || FileBasedPrefs.GetInt(BeenInMinesPrefKey, 0) == 0
                    || Reach.MissingForGoal(ActiveConfig.Goal).Count > 0))
            {
                return;
            }
            CompleteGoal("Crystal & Book Hunt complete!");
        }

        private void CompleteGoal(string reason)
        {
            // Remembered first: without a link the server is told on the next connection.
            FileBasedPrefs.SetInt(GoalSentPrefKey, 1);
            _saveWanted = true;
            SendGoalStatus();
            string summary = FormatRunSummary();
            _delivery.Note(reason);
            Journal.Add(JournalKind.Talk, true, $"{reason}\n{summary}");
            Plugin.Log.LogInfo($"{reason} | {summary}");
            FrameHud.Say(Lines.GoalReachedName, $"{Lines.GoalReached} ({CheckedCount}/{TotalLocations})", "ink:icons_0035");
            Version++;
        }

        public string FormatRunSummary()
        {
            int totalReceived = _received.Values.Sum();
            int traps = FileBasedPrefs.GetInt(TrapsReceivedPrefKey, 0);
            int dlSent = FileBasedPrefs.GetInt(DeathsSentPrefKey, 0);
            int dlRecv = FileBasedPrefs.GetInt(DeathLinksReceivedPrefKey, 0);
            string elapsed = string.Empty;
            string startRaw = FileBasedPrefs.GetString(RunStartUtcPrefKey, string.Empty);
            if (DateTime.TryParse(startRaw, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime startedUtc))
            {
                TimeSpan span = DateTime.UtcNow - startedUtc;
                if (span.TotalSeconds >= 0)
                {
                    elapsed = span.TotalHours >= 1
                        ? $" | Real time: {(int)span.TotalHours}h {span.Minutes:D2}m"
                        : $" | Real time: {span.Minutes}m {span.Seconds:D2}s";
                }
            }
            long gameSeconds = Math.Max(0L, TMan.GetOverallTime());
            long gameDays = gameSeconds / 86400L;
            return $"Checks: {CheckedCount}/{TotalLocations} | Items: {totalReceived} (Crystals: {_delivery.ReceivedCrystals}, Books: {_delivery.ReceivedBooks}) | Cave days: {gameDays}{elapsed} | Traps: {traps} | DeathLinks: {dlSent} sent / {dlRecv} recv";
        }

        public static bool TryParseArchipelagoUri(string raw, out string host, out int? port, out string slot, out string password)
        {
            host = null;
            port = null;
            slot = null;
            password = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string trimmed = raw.Trim();
            if (!trimmed.StartsWith("archipelago://", StringComparison.OrdinalIgnoreCase)
                && !trimmed.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)
                && !trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri) || string.IsNullOrEmpty(uri.Host))
            {
                return false;
            }
            host = uri.Host;
            if (!uri.IsDefaultPort && uri.Port > 0 && uri.Port <= 65535)
            {
                port = uri.Port;
            }
            else if (trimmed.StartsWith("archipelago://", StringComparison.OrdinalIgnoreCase))
            {
                port = 38281;
            }
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                int sep = uri.UserInfo.IndexOf(':');
                if (sep >= 0)
                {
                    string s = Uri.UnescapeDataString(uri.UserInfo.Substring(0, sep));
                    string p = Uri.UnescapeDataString(uri.UserInfo.Substring(sep + 1));
                    if (!string.IsNullOrEmpty(s)) slot = s;
                    if (!string.IsNullOrEmpty(p)) password = p;
                }
                else
                {
                    string s = Uri.UnescapeDataString(uri.UserInfo);
                    if (!string.IsNullOrEmpty(s)) slot = s;
                }
            }
            if (!string.IsNullOrEmpty(uri.Query))
            {
                foreach (string pair in uri.Query.TrimStart('?').Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = Uri.UnescapeDataString(pair.Substring(0, eq));
                    string v = Uri.UnescapeDataString(pair.Substring(eq + 1));
                    if (string.Equals(k, "name", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                    {
                        slot = v;
                    }
                    else if (string.Equals(k, "password", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                    {
                        password = v;
                    }
                }
            }
            return true;
        }

        private void SendGoalStatus()
        {
            if (IsConnected)
            {
                _session.Socket.SendPacketAsync(new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal });
            }
        }

        public void SendDeathLink(string cause)
        {
            if (IsConnected && _deathLinkService != null)
            {
                FileBasedPrefs.SetInt(DeathsSentPrefKey, FileBasedPrefs.GetInt(DeathsSentPrefKey, 0) + 1);
                _saveWanted = true;
                _deathLinkService.SendDeathLink(new DeathLink(ConnectedSlot, cause));
            }
        }

        // ---- items --------------------------------------------------------------------------------------------------

        private void SyncSlotWhenWritable()
        {
            if (!_initialSyncPending || !IsConnected || FileBasedPrefs.BlockNewSaves)
            {
                return;
            }

            SaveIsolationPatches.EnsureSlotSaveExists();
            if (string.IsNullOrEmpty(FileBasedPrefs.GetString(RunStartUtcPrefKey, string.Empty)))
            {
                FileBasedPrefs.SetString(RunStartUtcPrefKey, DateTime.UtcNow.ToString("o"));
                _saveWanted = true;
            }
            ApplyInitialCountdownIfReady();
            DrainReceivedItems(replaySilent: true);
            _initialSyncPending = false;
            _delivery.AnnounceQuietArrivals();
        }

        private void CountReceived()
        {
            _received.Clear();
            foreach (var info in _session.Items.AllItemsReceived)
            {
                if (WorldRegistryData.ItemsById.TryGetValue(info.ItemId, out var entry))
                {
                    _received[entry.Name] = ReceivedCount(entry.Name) + 1;
                }
            }
            Version++;
        }

        private void DrainReceivedItems(bool replaySilent)
        {
            _itemsWaiting = false;
            CountReceived();
            var items = _session.Items.AllItemsReceived;
            int applied = FileBasedPrefs.GetInt(ReceivedIndexPrefKey, 0);
            if (applied >= items.Count)
            {
                return;
            }
            for (; applied < items.Count; applied++)
            {
                var info = items[applied];
                bool fromMyself = info.Player != null && info.Player.Slot == _session.ConnectionInfo.Slot;
                try
                {
                    _delivery.DeliverItem(info.ItemId, info.Player?.Alias, replaySilent, fromMyself, info.Flags);
                }
                catch (Exception ex)
                {
                    // One broken item must not hold back or repeat the others.
                    Plugin.Log.LogError($"Could not hand over item {info.ItemId}: {ex}");
                }
            }
            // Items and index only reach the disk together, so one write covers them all.
            FileBasedPrefs.SetInt(ReceivedIndexPrefKey, applied);
            FileBasedPrefs.ManualySave();
        }

        private void ApplyInitialCountdownIfReady()
        {
            if (!_initialCountdownPending || !HasSlot || FileBasedPrefs.BlockNewSaves)
            {
                return;
            }

            // The intro sets this flag before the timer processes its queued reset.
            if (FileBasedPrefs.GetInt("FIRSTFIRSTGAMESTART", 0) == 0)
            {
                return;
            }
            bool previouslyInitialized = FileBasedPrefs.GetInt(CountdownAppliedPrefKey, 0) > 0;
            if (SaveIsolationPatches.TryRestoreClock()
                || (previouslyInitialized && !Plugin.IsolateSavesConfig.Value))
            {
                _initialCountdownPending = false;
                return;
            }

            // The game sets FakeHudOff two seconds after starting the timer. Wait for
            // that handoff before saving the first checkpoint for a fresh slot.
            if (!previouslyInitialized && FileBasedPrefs.GetInt("FakeHudOff", 0) == 0)
            {
                return;
            }

            const long fourHundredDays = 34_560_000L;
            long targetSeconds = Math.Max(60L, Math.Min(fourHundredDays, ActiveConfig.CountdownSeconds));
            long initialAdvance = fourHundredDays - targetSeconds - TMan.GetOverallTime();
            if (initialAdvance != 0)
            {
                TMan.AddInstaTime(initialAdvance);
                TMan.SaveValues();
            }
            FileBasedPrefs.SetInt(CountdownAppliedPrefKey, 1);
            SaveIsolationPatches.EnableClockSaving();
            FileBasedPrefs.ManualySave();
            _initialCountdownPending = false;
        }

        private void ApplyPendingDeathLink()
        {
            if (_pendingDeathLink == null || !IsConnected || SceneManager.GetActiveScene().buildIndex < 3)
            {
                return;
            }

            var game = UnityEngine.Object.FindObjectOfType<GameManagerScript>();
            if (game == null)
            {
                return;
            }

            var dl = _pendingDeathLink;
            _pendingDeathLink = null;
            FileBasedPrefs.SetInt(DeathLinksReceivedPrefKey, FileBasedPrefs.GetInt(DeathLinksReceivedPrefKey, 0) + 1);
            _saveWanted = true;
            var cause = string.IsNullOrEmpty(dl.Cause) ? $"{dl.Source} succumbed" : dl.Cause;
            _delivery.Note($"DeathLink from {dl.Source}: {cause}");
            string body = string.IsNullOrEmpty(dl.Cause) ? Lines.DeathLink : $"{dl.Cause}. {Lines.DeathLink}";
            FrameHud.Say(dl.Source, body, "ink:icons_0032", NoticeKind.Plain, FrameHud.ItemColor(ItemFlags.Trap));
            game.LoadNewScene(4);
        }

        private void WarnIfWorldVersionDiffers(string roomVersion)
        {
            if (string.IsNullOrEmpty(roomVersion)) return;
            string[] roomParts = roomVersion.TrimStart('v', 'V').Split('.');
            string[] modParts = Plugin.PluginVersion.TrimStart('v', 'V').Split('.');
            if (roomParts.Length >= 2 && modParts.Length >= 2
                && (roomParts[0] != modParts[0] || roomParts[1] != modParts[1]))
            {
                string warning = $"World is v{roomVersion}, mod is v{Plugin.PluginVersion}.";
                Plugin.Log.LogWarning(warning);
                FrameHud.Say("Version mismatch", warning, "ink:icons_0032", NoticeKind.Plain, FrameHud.ItemColor(ItemFlags.Trap));
            }
        }

        // ---- voices -------------------------------------------------------------------------------------------------

        /// <summary>Says something to everybody in the room. Lines starting with "!" are commands for the server.</summary>
        public bool Say(string text)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text) || !IsConnected)
            {
                return false;
            }
            _session.Socket.SendPacketAsync(new SayPacket { Text = text });
            return true;
        }

        private void OnServerMessage(LogMessage message)
        {
            string line = Journal.Describe(message);
            switch (message)
            {
                case HintItemSendLogMessage hint:
                    bool mine = hint.IsReceiverTheActivePlayer || hint.IsSenderTheActivePlayer;
                    Journal.Add(JournalKind.Talk, mine, line);
                    // The server repeats old hints on every connection.
                    if (mine && !hint.IsFound && Time.unscaledTime - _connectedAt > 5f)
                    {
                        string place = hint.Item.LocationDisplayName;
                        FrameHud.Say(hint.Item.ItemDisplayName,
                            !hint.IsReceiverTheActivePlayer ? Lines.HintForOther(place, hint.Receiver.Alias)
                            : hint.IsSenderTheActivePlayer ? Lines.HintHere(place)
                            : Lines.HintAfar(place, hint.Sender.Alias),
                            "icons/ink_places.png", NoticeKind.Hint, FrameHud.ItemColor(hint.Item.Flags));
                    }
                    break;
                case ItemSendLogMessage sent:
                    Journal.Add(JournalKind.Item, sent.IsReceiverTheActivePlayer || sent.IsSenderTheActivePlayer, line);
                    if (sent.IsSenderTheActivePlayer && !(message is ItemCheatLogMessage))
                    {
                        string item = sent.Item.ItemDisplayName;
                        _known[sent.Item.LocationId] = new ShopOffer(item, sent.Receiver.Alias, sent.IsReceiverTheActivePlayer, sent.Item.ItemId);
                        Version++;
                        if (!sent.IsReceiverTheActivePlayer)
                        {
                            _delivery.Note($"I sent {item} to {sent.Receiver.Alias}.");
                            FrameHud.Say(item, Lines.SentAway(sent.Receiver.Alias), "icons/ink_bundle.png", NoticeKind.Item, FrameHud.ItemColor(sent.Item.Flags));
                        }
                    }
                    break;
                case ChatLogMessage chat:
                    bool own = chat.IsActivePlayer;
                    // Commands for the server are nobody else's business.
                    bool command = chat.Message.StartsWith("!", StringComparison.Ordinal);
                    Journal.Add(JournalKind.Talk, true, line, unread: !own && !command);
                    if (!own && !command)
                    {
                        FrameHud.Say(chat.Player.Alias, chat.Message, "ink:icons_0031", NoticeKind.Chat);
                    }
                    break;
                case ServerChatLogMessage server:
                    Journal.Add(JournalKind.Talk, true, line, unread: true);
                    FrameHud.Say(Lines.ServerName, server.Message, "ink:icons_0031", NoticeKind.Chat);
                    break;
                case GoalLogMessage goal:
                    Journal.Add(JournalKind.Talk, true, line);
                    if (!goal.IsActivePlayer)
                    {
                        FrameHud.Say(goal.Player.Alias, Lines.OtherGoal, "ink:icons_0035", NoticeKind.Chat);
                    }
                    break;
                case CountdownLogMessage countdown:
                    Journal.Add(JournalKind.Talk, true, line);
                    if (countdown.RemainingSeconds % 5 == 0)
                    {
                        FrameHud.Say(Lines.ServerName, Lines.Countdown(countdown.RemainingSeconds), "ink:icons_0023", NoticeKind.Chat);
                    }
                    break;
                case JoinLogMessage _:
                case LeaveLogMessage _:
                case TutorialLogMessage _:
                    Journal.Add(JournalKind.Traffic, false, line);
                    break;
                case TagsChangedLogMessage _:
                    // Comes with every connection and says nothing a player needs.
                    break;
                default:
                    // Command answers, releases, and collections.
                    Journal.Add(JournalKind.Talk, true, line);
                    break;
            }
        }

        // ---- hints --------------------------------------------------------------------------------------------------

        private static HeardHint Describe(ArchipelagoSession session, Hint hint)
        {
            var finder = session.Players.GetPlayerInfo(hint.FindingPlayer);
            var owner = session.Players.GetPlayerInfo(hint.ReceivingPlayer);
            int me = session.ConnectionInfo.Slot;
            return new HeardHint
            {
                Item = session.Items.GetItemName(hint.ItemId, owner?.Game) ?? $"Item: {hint.ItemId}",
                Place = session.Locations.GetLocationNameFromId(hint.LocationId, finder?.Game) ?? $"Location: {hint.LocationId}",
                Finder = finder?.Alias ?? Lines.Somebody,
                Owner = owner?.Alias ?? Lines.Somebody,
                Entrance = hint.Entrance,
                PlaceId = hint.LocationId,
                ItemId = hint.ItemId,
                Flags = hint.ItemFlags,
                ForMe = hint.ReceivingPlayer == me,
                InMyWorld = hint.FindingPlayer == me,
                Found = hint.Found,
            };
        }

        private void OnHints(List<HeardHint> hints)
        {
            _hints = hints;
            foreach (var hint in hints)
            {
                if (hint.InMyWorld)
                {
                    _known[hint.PlaceId] = new ShopOffer(hint.Item, hint.Owner, hint.ForMe, hint.ItemId);
                }
            }
            Version++;
        }

        /// <summary>Asks the server where an item of this world lies. Costs hint points.</summary>
        public bool AskForItem(string itemName) => Say("!hint " + itemName);

        /// <summary>Asks the server what lies at a place of this world. Costs hint points.</summary>
        public bool AskAboutPlace(string placeName) => Say("!hint_location " + placeName);

        // ---- scouting -----------------------------------------------------------------------------------------------

        /// <summary>The library only follows one question at a time, so they are asked one after another.</summary>
        private void Scout(long[] ids, Action heard)
        {
            if (ids.Length > 0)
            {
                _scouts.Enqueue(new ScoutRequest { Ids = ids, Heard = heard });
            }
        }

        private void PumpScouts()
        {
            if (_scouting != null && Time.unscaledTime > _scouting.Deadline)
            {
                Plugin.Log.LogWarning("The server did not answer a scout request.");
                _scouting = null;
            }
            if (_scouting != null || _scouts.Count == 0 || !IsConnected)
            {
                return;
            }

            var session = _session;
            var request = _scouting = _scouts.Dequeue();
            request.Deadline = Time.unscaledTime + ScoutPatience;
            session.Locations.ScoutLocationsAsync(request.Ids).ContinueWith(task => Arrive(session, () =>
            {
                if (_scouting != request)
                {
                    return;
                }
                _scouting = null;
                if (task.IsFaulted || task.IsCanceled || task.Result == null)
                {
                    Plugin.Log.LogWarning($"Scouting failed: {task.Exception?.GetBaseException().Message}");
                    return;
                }
                foreach (var found in task.Result)
                {
                    _known[found.Key] = Describe(session, found.Value);
                }
                Version++;
                request.Heard?.Invoke();
            }));
        }

        public void ScoutShopLocationsAsync()
        {
            if (IsConnected)
            {
                Scout(Places.Where(entry => entry.Pool == "shop" && !_known.ContainsKey(entry.Id)).Select(entry => entry.Id).ToArray(), null);
            }
        }

        private static ShopOffer Describe(ArchipelagoSession session, ScoutedItemInfo info)
        {
            bool mine = info.Player != null && info.Player.Slot == session.ConnectionInfo.Slot;
            return new ShopOffer(
                info.ItemDisplayName ?? info.ItemName ?? Lines.WrappedName,
                info.Player?.Alias ?? Lines.Somebody,
                mine,
                info.ItemId);
        }

        private List<long> UnheardLocations => ActiveConfig.EnabledLocationIds.Where(id => !_checkedLocations.Contains(id)).ToList();

        /// <summary>Whether there is anything left to whisper about.</summary>
        public bool CanWhisper => IsConnected && ActiveConfig.AutoHints && UnheardLocations.Count > 0;

        /// <summary>
        /// Asks what lies at a random unchecked location. Returns why that is impossible, or null once the answer is on
        /// its way to <paramref name="heard"/> on the main thread.
        /// </summary>
        public string Whisper(Action<string> heard, Func<string, string, string, bool, string> phrase = null)
        {
            if (!IsConnected || !ActiveConfig.AutoHints)
            {
                return Lines.ConchSilent;
            }
            var unheard = UnheardLocations;
            if (unheard.Count == 0)
            {
                return Lines.ConchNothingLeft;
            }
            // Prefer places nothing is known about yet.
            var unknown = unheard.Where(id => !_known.ContainsKey(id)).ToList();
            if (unknown.Count > 0)
            {
                unheard = unknown;
            }
            long target = unheard[UnityEngine.Random.Range(0, unheard.Count)];
            string place = WorldRegistryData.LocationsById.TryGetValue(target, out var entry) ? entry.Name : target.ToString();
            Scout(new[] { target }, () =>
            {
                if (!_known.TryGetValue(target, out var offer))
                {
                    return;
                }
                string line = (phrase ?? Lines.ConchWhisper)(place, offer.ItemName, offer.PlayerName, offer.IsMine);
                _delivery.Note(line);
                Journal.Add(JournalKind.Talk, true, Journal.Plain(line));
                heard(line);
            });
            return null;
        }
    }
}
