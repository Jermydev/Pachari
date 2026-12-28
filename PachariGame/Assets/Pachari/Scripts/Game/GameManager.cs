using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// Owns the loaded profile: starts, creates and deletes profiles in the 3 save slots,
    /// runs the active action each frame, applies offline progress on load, and autosaves.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private SkillDatabase database;
        [Tooltip("Seconds between autosaves while playing.")]
        [SerializeField, Min(5f)] private float autosaveInterval = 30f;

        private readonly SaveClock saveClock = new();

        public SkillDatabase Database => database;
        public SaveSystem Saves { get; private set; }
        public GameSession Current { get; private set; }
        /// <summary>Who is in the camp lobby, their seats and what each is training.</summary>
        public CampSync Camp { get; private set; }
        /// <summary>Trading with a campmate: the offer window's state and actions.</summary>
        public TradeSync Trade => trade;
        /// <summary>Camp chat and reactions.</summary>
        public ChatSync Chat => chat;
        private CampGoalSync campGoals;
        private TownShareSync townShare;
        private RaidSync raidLink;
        private TradeSync trade;
        private ChatSync chat;
        private FindSync finds;
        /// <summary>News of legendary finds for the camp.</summary>
        public FindSync Finds => finds;
        private RequestSync requests;
        private TownGiftSync townGifts;
        /// <summary>The camp request board.</summary>
        public RequestSync Requests => requests;
        /// <summary>The host's town, and what this player gives to it.</summary>
        public TownGiftSync TownGifts => townGifts;
        private CardSync cards;
        /// <summary>The cards of the friends in the camp.</summary>
        public CardSync Cards => cards;
        private MomentSync moments;
        /// <summary>Big moments of the friends in the camp.</summary>
        public MomentSync Moments => moments;
        private VersionSync versions;
        private GameSession campAppliedTo;
        private readonly FriendStatus friendStatus = new();
        private PlatformAchievements platformAchievements;

        /// <summary>Raised when a profile is loaded or created. The report is null for a new profile.</summary>
        public event Action<GameSession, OfflineReport> SessionStarted;

        /// <summary>Raised after the current profile is saved and closed.</summary>
        public event Action SessionEnded;

        private void Awake()
        {
            GameSettings.InBackground = false;
            GameSettings.ApplyDrawing();
            Saves = new SaveSystem(SaveSystem.DefaultDirectory);
            Camp = new CampSync(OnlineServices.Lobby, id => database?.Get(id) != null);
            Camp.Changed += OnCampChanged;
            campGoals = new CampGoalSync(OnlineServices.Lobby);
            townShare = new TownShareSync(OnlineServices.Lobby);
            raidLink = new RaidSync(OnlineServices.Lobby);
            trade = new TradeSync(OnlineServices.Lobby);
            chat = new ChatSync(OnlineServices.Lobby);
            finds = new FindSync(OnlineServices.Lobby) { NameOfLegendary = id => database?.FindItem(id) is { GearRarity: Pachari.Items.GearRarity.Legendary } item ? item.DisplayName : null };
            finds.Found += chat.AddNews;
            requests = new RequestSync(OnlineServices.Lobby) { IsMuted = chat.IsMuted };
            requests.Thanked += chat.AddNews;
            townGifts = new TownGiftSync(OnlineServices.Lobby);
            cards = new CardSync(OnlineServices.Lobby);
            moments = new MomentSync(OnlineServices.Lobby) { IsMuted = chat.IsMuted };
            moments.News += chat.AddNews;
            finds.Found += moments.HearLegendary;
            trade.Completed += SaveNow;
            trade.SaveRequested += SaveNow;
            trade.IsMuted = chat.IsMuted;
            trade.SaveNow = TrySave;
            versions = new VersionSync(OnlineServices.Lobby);
            trade.WhyClosed = WhyCampClosed;
            OnlineServices.Registered += OnLobbyRegistered;
            OnlineServices.SwitchingCamp += trade.BeforeLeaving;
            platformAchievements = new PlatformAchievements();
            PlatformServices.Registered += OnPlatformRegistered;
            OnPlatformRegistered();
        }

        private void OnDestroy()
        {
            OnlineServices.Registered -= OnLobbyRegistered;
            if (trade != null) OnlineServices.SwitchingCamp -= trade.BeforeLeaving;
            PlatformServices.Registered -= OnPlatformRegistered;
            platformAchievements?.Dispose();
            Camp?.Dispose();
            campGoals?.Dispose();
            townShare?.Dispose();
            raidLink?.Dispose();
            trade?.Dispose();
            chat?.Dispose();
            finds?.Dispose();
            requests?.Dispose();
            townGifts?.Dispose();
            cards?.Dispose();
            moments?.Dispose();
            versions?.Dispose();
        }

        /// <summary>Why trading and raids are closed in this camp (someone has another version of the game); empty while they are open.</summary>
        public string WhyCampClosed() => versions?.Problem ?? "";

        private void OnLobbyRegistered()
        {
            Camp.Bind(OnlineServices.Lobby);
            campGoals.Bind(OnlineServices.Lobby);
            townShare.Bind(OnlineServices.Lobby);
            raidLink.Bind(OnlineServices.Lobby);
            trade.Bind(OnlineServices.Lobby);
            chat.Bind(OnlineServices.Lobby);
            finds.Bind(OnlineServices.Lobby);
            requests.Bind(OnlineServices.Lobby);
            townGifts.Bind(OnlineServices.Lobby);
            cards.Bind(OnlineServices.Lobby);
            moments.Bind(OnlineServices.Lobby);
            versions.Bind(OnlineServices.Lobby);
        }

        private void OnPlatformRegistered()
        {
            platformAchievements.Bind(PlatformServices.Current);
            friendStatus.Bind(PlatformServices.Current);
        }

        /// <summary>The switch in Settings was used: friends see the change at once.</summary>
        public void RefreshFriendStatus() => friendStatus.LookNow();

        private void OnCampChanged() => campAppliedTo = null;

        /// <summary>Tells the others what this player trains, and the open profile what they train.</summary>
        private void UpdateCamp(string activeSkill)
        {
            if (Camp == null) return;
            string style = Current?.CampStyle ?? "melee";
            Camp.SetLocalTraining(activeSkill, Current?.TeachingLevel ?? 0, style, Current?.Skills.GetLevel(style) ?? XpTable.MinLevel);
            Camp.SetLocalLook(Current?.Wardrobe.Look);
            Camp.SetLocalTitle(Current?.Titles.Shown);
            Camp.SetLocalPet(Current?.Companions.CampText);
            Camp.SetLocalTrophies(Current?.Trophies.Shown);
            Camp.Tick(Time.unscaledDeltaTime);
            campGoals.SetGoals(Current?.Goals);
            campGoals.Tick(Time.unscaledDeltaTime);
            townShare.SetTown(Current?.Town);
            townShare.Tick(Time.unscaledDeltaTime);
            versions.Tick(Time.unscaledDeltaTime);
            if (Current != null && Current.Raids.SaveNow == null) (Current.Raids.SaveNow, Current.Raids.WhyClosed) = (TrySave, WhyCampClosed);
            raidLink.SetRaids(Current?.Raids);
            Current?.Raids.Tick(Time.unscaledDeltaTime);
            raidLink.Tick(Time.unscaledDeltaTime);
            trade.SetSession(Current, database);
            trade.Tick(Time.unscaledDeltaTime);
            chat.Tick(Time.unscaledDeltaTime);
            finds.Tick(Time.unscaledDeltaTime);
            if (Current != null) Current.Requests.SaveNow ??= TrySave;
            requests.SetSession(Current, database);
            requests.Tick(Time.unscaledDeltaTime);
            if (Current != null) Current.TownGifts.SaveNow ??= TrySave;
            townGifts.SetSession(Current);
            townGifts.Tick(Time.unscaledDeltaTime);
            cards.SetSession(Current, database);
            cards.Tick(Time.unscaledDeltaTime);
            moments.SetSession(Current, database);
            moments.Tick(Time.unscaledDeltaTime);
            if (Current == null || campAppliedTo == Current) return;
            campAppliedTo = Current;
            Current.Raids.Settled -= SaveNow; // this runs again whenever the camp changes
            Current.Raids.Settled += SaveNow;
            Current.Raids.IsTrading = () => trade.Stage != TradeStage.None;
            Current.Raids.FightStarted -= CloseTradeForFight;
            Current.Raids.FightStarted += CloseTradeForFight;
            var campmates = new List<(string, int)>();
            foreach (var player in Camp.Players) if (!player.IsLocal) campmates.Add((player.SkillId, player.Level));
            Current.Camp.SetCampmates(campmates);
        }

        /// <summary>A trade was open when the host started the raid or the dungeon: nothing lies over a fight, and everything goes back to the banks.</summary>
        private void CloseTradeForFight()
        {
            if (Current?.Raids.IsFighting == true && trade.Stage != TradeStage.None) trade.Cancel();
        }

        /// <summary>
        /// Loads a slot and applies offline progress. False if the slot is empty or unreadable, or if the player has to
        /// pick between two saves first (SaveSystem.FindClash), or update the game first (SaveSystem.NeedsNewerGame).
        /// </summary>
        public bool Play(int slot)
        {
            if (IsCounting || Saves.FindClash(slot) != null) return false;
            var data = Saves.Load(slot);
            if (data == null) return false;

            CloseCurrent();
            Open(slot, data);
            return true;
        }

        // The profile that is being opened while its time away is counted. Until then Current is null: nothing is saved, sent or played.
        private ProfileOpening opening;
        // This much is counted at once. Only what takes longer gets the loading picture and a piece in every frame.
        private const int AtOnceMilliseconds = 50, PieceMilliseconds = 10;

        /// <summary>The time away of a profile is being counted, and there is no open profile yet.</summary>
        public bool IsCounting => opening != null;
        /// <summary>How much of it is counted, from 0 to 1.</summary>
        public float CountedPart => opening?.Part ?? 0;

        /// <summary>Raised when the count takes a while. SessionStarted follows, or SessionEnded if it went wrong.</summary>
        public event Action CountingStarted;

        private void Open(int slot, SaveData data)
        {
            var begun = new ProfileOpening(slot, data, database, DateTime.UtcNow, () => Saves.Load(slot));
            if (CountFor(begun, AtOnceMilliseconds)) { StartSession(begun); return; }
            Current = null;
            opening = begun;
            CountingStarted?.Invoke();
        }

        private static bool CountFor(ProfileOpening profile, int milliseconds)
        {
            var now = DateTime.UtcNow;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            return profile.Count(now, () => watch.ElapsedMilliseconds >= milliseconds);
        }

        private void CountOn()
        {
            try { if (!CountFor(opening, PieceMilliseconds)) return; }
            catch (Exception e)
            {
                // Back to the title screen, with the save as it was.
                Debug.LogError($"Opening slot {opening.Slot + 1} failed: {e}");
                opening = null;
                SessionEnded?.Invoke();
                return;
            }
            var done = opening;
            opening = null;
            StartSession(done);
        }

        private void StartSession(ProfileOpening done)
        {
            Current = done.Session;
            SaveNow();
            SessionStarted?.Invoke(Current, done.Report);
        }

        private readonly SleepWatch sleepWatch = new();
        private long lastFrameTicks; // the profile's time in the last frame

        /// <summary>
        /// The computer slept with the game open. Without this the time would be gone, while closing the game first would have
        /// paid it: so the profile is closed as it was before the sleep and opened again, welcome back window and all.
        /// </summary>
        private void PlayTimeAsleep()
        {
            Unlink(); // the camp is gone by now, and open trades end as they do when the game closes
            var data = Current.SaveDataAsOf(lastFrameTicks);
            campGoals?.SetGoals(null);
            townShare?.SetTown(null);
            // If the game is closed while the time is counted, the next start begins here.
            try { Saves.Save(Current.Slot, data); }
            catch (Exception e) { Debug.LogError($"Saving slot {Current.Slot + 1} failed: {e}"); }
            Open(Current.Slot, data);
        }

        public void CreateProfile(int slot, string profileName)
        {
            if (IsCounting || Saves.NeedsNewerGame(slot)) return; // it came while the title screen was open
            profileName = string.IsNullOrWhiteSpace(profileName) ? HeroNames.Pick(UnityEngine.Random.Range(0, HeroNames.All.Length)) : profileName.Trim();
            CloseCurrent();
            Current = GameSession.CreateNew(slot, profileName, DateTime.UtcNow, database);
            SaveNow();
            SessionStarted?.Invoke(Current, null);
        }

        public void DeleteProfile(int slot)
        {
            if (IsCounting || Saves.NeedsNewerGame(slot)) return;
            if (Current != null && Current.Slot == slot) { Unlink(); Current = null; }
            Saves.Delete(slot);
        }

        /// <summary>Saves and closes the current profile, returning to profile select.</summary>
        public void ExitToProfiles()
        {
            CloseCurrent();
            SessionEnded?.Invoke();
        }

        public void SaveNow() => TrySave();

        /// <summary>The last try to save did not reach the disk. The game keeps trying by itself.</summary>
        public bool IsSaveFailing => saveClock.IsFailing;

        /// <summary>Saves the open profile; false if nothing reached the disk.</summary>
        public bool TrySave()
        {
            if (Current == null) return false;
            autosave = null; // this one is newer, so only it counts
            try
            {
                Saves.Save(Current.Slot, Current.ToSaveData(DateTime.UtcNow));
                saveClock.Worked();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Saving slot {Current.Slot + 1} failed: {e}");
                saveClock.Failed(autosaveInterval);
                return false;
            }
        }

        // The autosave another thread is writing; null when there is none.
        private Task autosave;

        /// <summary>The save every half minute: the disk may take its time, so the game does not wait for it.</summary>
        private void AutosaveWhenDue()
        {
            if (autosave != null)
            {
                if (!autosave.IsCompleted) return;
                if (autosave.IsFaulted) AutosaveFailed(autosave.Exception.GetBaseException());
                else saveClock.Worked();
                autosave = null;
            }
            if (!saveClock.IsDue(autosaveInterval)) return;
            try { autosave = Saves.SaveInBackground(Current.Slot, Current.ToSaveData(DateTime.UtcNow)); }
            catch (Exception e) { AutosaveFailed(e); }
        }

        private void AutosaveFailed(Exception e)
        {
            Debug.LogError($"Saving slot {Current.Slot + 1} failed: {e}");
            saveClock.Failed(autosaveInterval);
        }

        private void CloseCurrent()
        {
            if (Current == null) return;
            Unlink();
            SaveNow();
            Current = null;
        }

        /// <summary>
        /// Before the last save: from here on no message may reach this profile, or it could give or take something that is
        /// never written down. Open trades end, and the campmates are told.
        /// </summary>
        private void Unlink()
        {
            Current?.NoteGroupDungeon(); // leaving the camp ends that fight, and the save that follows would not know it any more
            trade?.SetSession(null, null);
            raidLink?.SetRaids(null);
            requests?.SetSession(null, null);
            townGifts?.SetSession(null);
            cards?.SetSession(null, null);
            moments?.SetSession(null, null);
        }

        private void Update()
        {
            var asleep = sleepWatch.Look(UpTime.Milliseconds);
            if (asleep > TimeSpan.Zero && Current != null && !Application.isEditor) { PlayTimeAsleep(); return; }
            if (IsCounting) { CountOn(); return; }

            // In a raid the player's own action waits and goes on where it was afterwards. An own fight begins again from its start (LeaveForAnotherFight).
            // The Endless Tower is the same: everything else goes on when the player is down again.
            bool inRaid = Current != null && (Current.Raids.IsFighting || Current.Tower.IsRunning);
            string activeSkill = inRaid ? "" : Current?.ActiveSkillId ?? "";
            // Farming has no part in the camp: a player with only crops growing counts as idle there.
            string campSkill = activeSkill == "farming" ? "" : activeSkill;
            UpdateCamp(campSkill);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PACHARI_TEST
            TestParty.Tick(Current, Time.unscaledDeltaTime);
#endif
            if (Camp == null) return; // scripts were recompiled during Play Mode
            platformAchievements.SetSession(Current);
            platformAchievements.Tick(Time.unscaledDeltaTime);
            friendStatus.Tick(Current, Mathf.Max(0, Camp.Players.Count - 1), Time.unscaledDeltaTime);
            if (Current == null) return;
            if (inRaid) Current.Statistics.RecordPlaytime(Time.unscaledDeltaTime); // the action is paused, so its skill gets no time
            else Current.TrackOnlineTime(Time.unscaledDeltaTime);
            Current.TickSkillEvents(Time.deltaTime, activeSkill);
            Current.Camp.Tick(Time.deltaTime, campSkill);
            Current.TickFoodBuff(Time.deltaTime);
            Current.TickAlchemy(Time.deltaTime, !inRaid);
            Current.Goals.Tick(Time.deltaTime, DateTime.UtcNow);
            Current.TickContent(Time.deltaTime);
            Current.Events.Tick(Time.deltaTime, inRaid || Current.Combat.IsActive || !GameSettings.RandomEvents);
            if (!inRaid) Current.Runner.Tick(Time.deltaTime);
            Current.Farming.Tick(Current.CropTimeUtc);
            if (!inRaid) Current.Combat.Tick(Time.deltaTime);
            if (!inRaid) Current.Combat.JudgeNextRun(Time.unscaledDeltaTime);
            if (!Current.Raids.IsFighting) Current.Tower.Tick(Time.deltaTime);
            Current.Merchant.Tick(Time.deltaTime);

            saveClock.Tick(Time.unscaledDeltaTime);
            AutosaveWhenDue();
            lastFrameTicks = Current.TimeMark.Ticks;
        }

        private void OnApplicationFocus(bool focused)
        {
            // Phones stop the game in the background themselves.
            if (!Application.isMobilePlatform) GameSettings.InBackground = !focused;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        private void OnApplicationQuit()
        {
            Unlink();
            SaveNow();
        }

        private void OnDisable() => SaveNow();
    }
}
