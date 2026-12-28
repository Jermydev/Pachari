using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Pachari.Online;
using Steamworks;
using UnityEngine;

namespace Pachari.Steam
{
    /// <summary>
    /// The camp lobby over Steam (PC builds and the editor only; this assembly isn't built for
    /// Android). Starts Steam when the game starts; if Steam isn't running the game plays solo
    /// and the camp screen says why.
    ///
    /// Lobby: friends-only, up to 4, opened by the host on their current profile; friends join
    /// from a Steam invite or the friends list. It closes when the host leaves. Messages go
    /// player to player over Steam networking (relayed by Steam, so no ports to open).
    ///
    /// The app ID is in steam_appid.txt next to the project (and next to the built .exe):
    /// 480, Valve's shared test app, until Pachari has its own. Lobbies carry game=pachari so
    /// other developers' test lobbies on 480 are ignored.
    /// </summary>
    public sealed class SteamLobbyService : MonoBehaviour, ILobbyService
    {
        public const int MaxMembers = 4;
        private const string GameKey = "game";
        private const string GameValue = "pachari";
        private const string NameKey = "name";
        private const string HostKey = "host";
        private const int Channel = 0;
        private const string Hello = "hello";
        private const string Welcome = "welcome";
        /// <summary>Steam has not answered for this long: the player can try again.</summary>
        private const float LongestWait = 20f;
        /// <summary>After leaving, the last words ("the trade is off") get this long to reach the others.</summary>
        private const float GoodbyeSeconds = 3f;

        private static SteamLobbyService instance;

        // Not kept across a script reload during Play Mode (editor only): Steam.NET's callback
        // dispatcher is reset by the reload, so pumping it afterwards throws every frame.
        // Steam then stays off until Play Mode restarts.
        [NonSerialized] private bool initialized;
        private string status = "";
        private string platformName = "";
        private string profileName = "";
        private LobbyState state = LobbyState.Offline;
        private CSteamID lobby = CSteamID.Nil;
        private CSteamID localId;
        private CSteamID hostId = CSteamID.Nil;
        private readonly List<LobbyMember> members = new();
        private readonly IntPtr[] incoming = new IntPtr[32];
        private readonly List<(ulong from, string text)> arrived = new();
        private readonly Dictionary<ulong, float> goodbyes = new();
        private LobbyInbox inbox;
        private readonly LineWatch line = new();
        private float waited;
        private CSteamID joining = CSteamID.Nil;
        private readonly HashSet<ulong> unreachable = new(); // said once in the log for each, not for every message

        private Callback<LobbyCreated_t> onLobbyCreated;
        private Callback<LobbyEnter_t> onLobbyEnter;
        private Callback<LobbyChatUpdate_t> onLobbyChatUpdate;
        private Callback<LobbyDataUpdate_t> onLobbyDataUpdate;
        private Callback<GameLobbyJoinRequested_t> onJoinRequested;
        private Callback<PersonaStateChange_t> onPersonaChange;
        private Callback<SteamNetworkingMessagesSessionRequest_t> onSessionRequest;
        private Callback<LobbyKicked_t> onLobbyKicked;

        public LobbyState State => state;
        public string PlatformName => platformName;
        public string Status => status;
        public bool IsTrouble => state == LobbyState.Idle && status != SignedIn;
        private string SignedIn => $"Signed in to Steam as {platformName}.";
        public bool IsHost => state == LobbyState.InLobby && hostId == localId;
        public IReadOnlyList<LobbyMember> Members => members;
        public event Action Changed;
        public event Action<ulong, string> MessageReceived;

        // The editor keeps static fields between plays (domain reload is off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Steam");
            DontDestroyOnLoad(go);
            go.AddComponent<SteamLobbyService>();
        }

        private void Awake()
        {
            instance = this;
            inbox = new LobbyInbox(IsMember, () => MessageReceived, Debug.LogException);
            try
            {
                if (!Packsize.Test() || !DllCheck.Test())
                    status = "Steam's files in this build are the wrong version; playing solo.";
                else
                {
                    var result = SteamAPI.InitEx(out string error);
                    initialized = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
                    if (!initialized)
                    {
                        status = result == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient
                            ? "Steam isn't running. Open Steam and restart Pachari to play together."
                            : "Couldn't connect to Steam; playing solo.";
                        Debug.Log($"Steam not started ({result}): {error}");
                    }
                }
            }
            catch (DllNotFoundException e)
            {
                status = "Steam's library is missing from this build; playing solo.";
                Debug.LogWarning("Steam library missing: " + e.Message);
            }

            if (initialized)
            {
                localId = SteamUser.GetSteamID();
                platformName = SteamFriends.GetPersonaName();
                state = LobbyState.Idle;
                status = SignedIn;
                onLobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
                onLobbyEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
                onLobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
                onLobbyDataUpdate = Callback<LobbyDataUpdate_t>.Create(update => { if (update.m_ulSteamIDLobby == lobby.m_SteamID) RefreshMembers(); });
                onJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
                // Steam tells every little thing about every friend: only those in the camp matter here.
                onPersonaChange = Callback<PersonaStateChange_t>.Create(change => { if (members.Exists(m => m.Id == change.m_ulSteamID)) RefreshMembers(); });
                onLobbyKicked = Callback<LobbyKicked_t>.Create(OnLobbyKicked);
                onSessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
                JoinFromCommandLine();
            }
            OnlineServices.Register(this);
        }

        private void Update()
        {
            if (!initialized) return;
            SteamAPI.RunCallbacks();
            ReceiveMessages();
            inbox.Tick(Time.unscaledDeltaTime);
            TickGoodbyes(Time.unscaledDeltaTime);
            if (state == LobbyState.InLobby && line.IsLost(Time.unscaledDeltaTime, IsCampThere)) LoseCamp();
            if (state != LobbyState.Creating && state != LobbyState.Joining) return;
            // Without this the button would say "Opening..." for ever when Steam lost its connection just now.
            if ((waited += Time.unscaledDeltaTime) < LongestWait) return;
            Leave();
            status = "Steam did not answer. Check your connection and try again.";
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (!initialized) return;
            Leave();
            // Unhook Steam's callbacks while Steam is still up; disposing them after shutdown throws.
            onLobbyCreated?.Dispose();
            onLobbyEnter?.Dispose();
            onLobbyChatUpdate?.Dispose();
            onLobbyDataUpdate?.Dispose();
            onJoinRequested?.Dispose();
            onPersonaChange?.Dispose();
            onSessionRequest?.Dispose();
            onLobbyKicked?.Dispose();
            SteamAPI.Shutdown();
            initialized = false;
        }

        // Lobby --------------------------------------------------------------------------------

        public void Host(string profile)
        {
            if (!initialized || state != LobbyState.Idle) return;
            profileName = profile ?? "";
            SetState(LobbyState.Creating, "Opening your camp...");
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxMembers);
        }

        public void SetProfileName(string profile)
        {
            profileName = profile ?? "";
            if (state == LobbyState.InLobby) SteamMatchmaking.SetLobbyMemberData(lobby, NameKey, profileName);
        }

        public void Leave()
        {
            if (!initialized) return;
            if (lobby != CSteamID.Nil)
            {
                foreach (var member in members) if (!member.IsLocal) goodbyes[member.Id] = GoodbyeSeconds;
                SteamMatchmaking.LeaveLobby(lobby);
            }
            lobby = CSteamID.Nil;
            hostId = CSteamID.Nil;
            joining = CSteamID.Nil;
            members.Clear();
            inbox.Clear();
            SetState(LobbyState.Idle, SignedIn);
        }

        public void OpenInviteDialog()
        {
            if (initialized && state == LobbyState.InLobby) SteamFriends.ActivateGameOverlayInviteDialog(lobby);
        }

        // The window for invitations is part of Steam's overlay. A game that was not started from Steam often has none, and nothing would happen.
        public string InviteAnotherWay => initialized && state == LobbyState.InLobby && !SteamUtils.IsOverlayEnabled()
            ? "Steam cannot open its invite window here. Open your friends list in Steam, right-click your friend and invite them from there." : "";

        // Closes what is open between this game and players it is no longer in a camp with, a moment after the last words.
        private void TickGoodbyes(float seconds)
        {
            if (goodbyes.Count == 0) return;
            foreach (ulong id in new List<ulong>(goodbyes.Keys))
            {
                if ((goodbyes[id] -= seconds) > 0f) continue;
                goodbyes.Remove(id);
                if (IsMember(id)) continue; // back already
                var identity = Identity(id);
                SteamNetworkingMessages.CloseSessionWithUser(ref identity);
            }
        }

        private void Join(CSteamID target)
        {
            if (!initialized || target == lobby || target == joining) return;
            if (state == LobbyState.InLobby)
            {
                OnlineServices.BeforeSwitchingCamp();
                Leave();
            }
            joining = target;
            SetState(LobbyState.Joining, "Joining a friend's camp...");
            SteamMatchmaking.JoinLobby(target);
        }

        // Steam says that the player lost their connection, so they are out of the camp.
        private void OnLobbyKicked(LobbyKicked_t kicked)
        {
            if (kicked.m_ulSteamIDLobby != lobby.m_SteamID || lobby == CSteamID.Nil) return;
            LoseCamp();
        }

        // Steam need not say it (LobbyKicked_t is "currently unused" in its own words), so this looks: signed in, and both this
        // player and the host still stand in the lobby. After a longer gap Steam is back, but without the player in the camp.
        private bool IsCampThere()
        {
            if (!SteamUser.BLoggedOn()) return false;
            bool isHere = false, isHostHere = false;
            for (int i = SteamMatchmaking.GetNumLobbyMembers(lobby) - 1; i >= 0; i--)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                isHere |= id == localId;
                isHostHere |= id == hostId;
            }
            return isHere && isHostHere;
        }

        private void LoseCamp()
        {
            Leave();
            status = "The connection to Steam was lost, so you left the camp.";
            Changed?.Invoke();
        }

        private void OnLobbyCreated(LobbyCreated_t result)
        {
            if (state != LobbyState.Creating)
            {
                // Too late: the profile was closed meanwhile, or the player went to a friend's camp.
                if (result.m_eResult == EResult.k_EResultOK && result.m_ulSteamIDLobby != lobby.m_SteamID) SteamMatchmaking.LeaveLobby(new CSteamID(result.m_ulSteamIDLobby));
                return;
            }
            if (result.m_eResult != EResult.k_EResultOK)
            {
                SetState(LobbyState.Idle, "Couldn't open a camp lobby on Steam (" + result.m_eResult + ").");
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(lobby, GameKey, GameValue);
            SteamMatchmaking.SetLobbyData(lobby, "version", Application.version);
            SteamMatchmaking.SetLobbyData(lobby, HostKey, localId.m_SteamID.ToString());
            // LobbyEnter follows for the host too, and finishes the set-up there.
        }

        private void OnLobbyEnter(LobbyEnter_t entered)
        {
            var place = new CSteamID(entered.m_ulSteamIDLobby);
            bool isIn = entered.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if (state != LobbyState.Creating && state != LobbyState.Joining || (state == LobbyState.Joining && place != joining))
            {
                // An answer nobody waits for any more: the player left or chose another camp meanwhile.
                if (isIn && place != lobby) SteamMatchmaking.LeaveLobby(place);
                return;
            }
            joining = CSteamID.Nil;
            if (!isIn)
            {
                lobby = CSteamID.Nil;
                SetState(LobbyState.Idle, "Couldn't join that camp: it's full, closed or private.");
                return;
            }
            lobby = place;
            if (SteamMatchmaking.GetLobbyData(lobby, GameKey) != GameValue)
            {
                Leave();
                status = "That lobby isn't a Pachari camp.";
                Changed?.Invoke();
                return;
            }
            hostId = SteamMatchmaking.GetLobbyOwner(lobby);
            // When a host goes, Steam makes someone else the owner until everyone has left: that is not a camp any more.
            if (SteamMatchmaking.GetLobbyData(lobby, HostKey) is { Length: > 0 } host && host != hostId.m_SteamID.ToString())
            {
                Leave();
                status = "The host closed their camp.";
                Changed?.Invoke();
                return;
            }
            SteamMatchmaking.SetLobbyMemberData(lobby, NameKey, profileName);
            inbox.Clear();
            line.Reset();
            state = LobbyState.InLobby;
            RefreshMembers();
            // A joining player says hello to the host, who answers: proof the two can talk.
            if (state == LobbyState.InLobby && hostId != localId) SendTo(hostId.m_SteamID, Hello);
        }

        private void OnLobbyChatUpdate(LobbyChatUpdate_t update)
        {
            if (update.m_ulSteamIDLobby != lobby.m_SteamID) return;
            // The camp is the host's: when the host goes, the lobby closes for everyone.
            var changed = (EChatMemberStateChange)update.m_rgfChatMemberStateChange;
            bool gone = (changed & (EChatMemberStateChange.k_EChatMemberStateChangeLeft
                | EChatMemberStateChange.k_EChatMemberStateChangeDisconnected)) != 0;
            if (gone && update.m_ulSteamIDUserChanged == hostId.m_SteamID && hostId != localId)
            {
                Leave();
                status = "The host closed their camp.";
                Changed?.Invoke();
                return;
            }
            RefreshMembers();
        }

        private void OnJoinRequested(GameLobbyJoinRequested_t request) => Join(request.m_steamIDLobby);

        /// <summary>Started by accepting a Steam invite while the game was closed: "+connect_lobby id".</summary>
        private void JoinFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id))
                    Join(new CSteamID(id));
        }

        private void RefreshMembers()
        {
            members.Clear();
            if (lobby == CSteamID.Nil || state != LobbyState.InLobby)
            {
                Changed?.Invoke();
                return;
            }
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                string name = SteamMatchmaking.GetLobbyMemberData(lobby, id, NameKey);
                if (string.IsNullOrWhiteSpace(name))
                    name = id == localId ? platformName : SteamFriends.GetFriendPersonaName(id);
                members.Add(new LobbyMember(id.m_SteamID, name, id == hostId, id == localId));
            }
            members.Sort((a, b) => b.IsHost.CompareTo(a.IsHost)); // host first
            status = IsHost
                ? (count > 1 ? $"Hosting your camp · {count} / {MaxMembers} players" : "Hosting your camp · invite friends to join")
                : $"In {HostName()}'s camp · {count} / {MaxMembers} players";
            Changed?.Invoke();
            inbox.MembersChanged();
        }

        private string HostName()
        {
            foreach (var member in members) if (member.IsHost) return member.Name;
            return "a friend";
        }

        private void SetState(LobbyState next, string line)
        {
            state = next;
            waited = 0f;
            status = line;
            Changed?.Invoke();
        }

        // Messages -----------------------------------------------------------------------------

        public void SendToAll(string message)
        {
            foreach (var member in members)
                if (!member.IsLocal) SendTo(member.Id, message);
        }

        public void SendTo(ulong memberId, string message)
        {
            if (!initialized || string.IsNullOrEmpty(message)) return;
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            var identity = Identity(memberId);
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                // "Restart": after a short break of the line, or when a friend left and came back, Steam would otherwise refuse
                // every further message to them without a word, for as long as the camp is open.
                // "NoNagle": it goes out now, also when the game is just closing.
                var result = SteamNetworkingMessages.SendMessageToUser(ref identity, handle.AddrOfPinnedObject(), (uint)bytes.Length,
                    Constants.k_nSteamNetworkingSend_ReliableNoNagle | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, Channel);
                if (result == EResult.k_EResultOK) unreachable.Remove(memberId);
                else if (unreachable.Add(memberId)) Debug.LogWarning($"Steam did not take a message for a friend in the camp: {result}");
            }
            finally
            {
                handle.Free();
            }
        }

        private void ReceiveMessages()
        {
            int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
            if (count <= 0) return;
            // All of them are taken from Steam first: whatever one of them leads to, the others are not lost.
            arrived.Clear();
            for (int i = 0; i < count; i++)
            {
                var message = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                if (message.m_cbSize is > 0 and <= LobbyInbox.LongestMessage)
                {
                    var bytes = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, bytes, 0, message.m_cbSize);
                    arrived.Add((message.m_identityPeer.GetSteamID().m_SteamID, Encoding.UTF8.GetString(bytes)));
                }
                SteamNetworkingMessage_t.Release(incoming[i]);
            }
            foreach (var (from, text) in arrived)
            {
                if (state != LobbyState.InLobby) return; // one of them closed the camp
                if (text == Hello && IsHost && IsMember(from)) SendTo(from, Welcome);
                else if (text == Welcome && from == hostId.m_SteamID)
                {
                    status = $"Connected to {HostName()}'s camp · {members.Count} / {MaxMembers} players";
                    Changed?.Invoke();
                }
                inbox.Receive(from, text); // only from people in the camp
            }
        }

        private void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
        {
            // Accept messages only from people in the same lobby.
            var remote = request.m_identityRemote;
            if (IsMember(remote.GetSteamID().m_SteamID)) SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
        }

        private bool IsMember(ulong id)
        {
            if (lobby == CSteamID.Nil) return false;
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == id) return true;
            return false;
        }

        private static SteamNetworkingIdentity Identity(ulong id)
        {
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(id);
            return identity;
        }
    }
}
