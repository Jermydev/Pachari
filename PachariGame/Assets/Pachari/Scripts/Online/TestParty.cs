#if UNITY_EDITOR || DEVELOPMENT_BUILD || PACHARI_TEST
using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Pachari.Online
{
    /// <summary>
    /// Development only: fills the camp with three made-up players, to try raids and dungeons together alone. Each one is a
    /// whole second game behind the normal lobby messages, so everything works as it does with friends. They say ready when
    /// the player does, bring the supplies that are still missing, and each fights in a class of their own.
    /// What the player wins this way is real: it goes into the open profile.
    /// </summary>
    public static class TestParty
    {
        private const int Mates = 3;
        private const float ThinkSeconds = .5f;
        internal static readonly string[] Names = { "Robin", "Clover", "Juniper", "Teasel", "Rowan", "Sage", "Fern", "Hazel", "Flint", "Briar", "Linden", "Marlow" };

        private static readonly List<Lobby> lobbies = new();
        private static readonly List<Mate> mates = new();
        private static readonly Queue<(ulong from, ulong to, string text)> mail = new();
        private static ILobbyService before;
        private static GameSession player;
        private static bool wasOpenForTesting;

        public static bool IsOn => lobbies.Count > 0;

        /// <summary>Why the camp can't be filled now; empty when it can.</summary>
        public static string WhyNot(GameSession session) =>
            session == null ? "Open a profile first."
            : !IsOn && OnlineServices.Lobby.State is LobbyState.InLobby or LobbyState.Creating or LobbyState.Joining ? "Close your camp first." : "";

        public static void Fill(GameSession session, SkillDatabase database)
        {
            if (IsOn || WhyNot(session).Length > 0) return;
            player = session;
            before = OnlineServices.Lobby;
            lobbies.Add(new Lobby(1, session.ProfileName));
            var names = Names.OrderBy(_ => Random.value).Take(Mates).ToList();
            int level = RaidFighter.Styles.Max(style => session.Skills.GetLevel(style));
            int firstStyle = Random.Range(0, RaidFighter.Styles.Length); // one of each, in any order
            for (int i = 0; i < Mates; i++)
            {
                var lobby = new Lobby((ulong)(i + 2), names[i]);
                lobbies.Add(lobby);
                // Never below the player, or they could not go where the player can.
                mates.Add(new Mate(lobby, MakePlayer(names[i], Math.Min(XpTable.MaxLevel, level + Random.Range(0, 4)), database), database, 1f + i, RaidFighter.Styles[(firstStyle + i) % RaidFighter.Styles.Length]));
            }
            wasOpenForTesting = session.Raids.OpenForTesting;
            session.Raids.OpenForTesting = true; // raids on any day
            OnlineServices.Register(lobbies[0]);
            foreach (var lobby in lobbies.ToList()) lobby.Raise();
        }

        /// <summary>They go, and the real lobby is back.</summary>
        public static void Empty()
        {
            if (!IsOn) return;
            var me = lobbies[0];
            var (session, real) = (player, before);
            lobbies.Clear();
            mail.Clear();
            (player, before) = (null, null);
            foreach (var mate in mates) mate.Dispose();
            mates.Clear();
            me.Raise();
            session.Raids.OpenForTesting = wasOpenForTesting;
            OnlineServices.Register(real);
        }

        /// <summary>Their games run on. Called once a frame with the profile that is open.</summary>
        public static void Tick(GameSession session, float deltaSeconds)
        {
            if (!IsOn) return;
            if (session != player) { Empty(); return; }
            foreach (var mate in mates) mate.Tick(player.Raids, deltaSeconds);
            for (int left = mail.Count; left > 0 && mail.Count > 0; left--) // answers wait for the next frame, as on a real line
            {
                var (from, to, text) = mail.Dequeue();
                lobbies.Find(l => l.Id == to)?.Hear(from, text);
            }
        }

        // The editor keeps static fields between plays (domain reload is off): start clean each time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            lobbies.Clear();
            mates.Clear();
            mail.Clear();
            (player, before) = (null, null);
        }

        /// <summary>Somebody of this level in the best gear that can be crafted for it, with every dungeon open to them.</summary>
        internal static GameSession MakePlayer(string name, int level, SkillDatabase database)
        {
            var session = GameSession.CreateNew(-1, name, DateTime.UtcNow, database);
            foreach (var skill in database.Skills) if (skill != null) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            var craftable = database.Skills.Where(s => s != null).SelectMany(s => s.Actions).Where(a => a?.Item != null).Select(a => a.Item).Distinct().ToList();

            void Wear(string skill, EquipmentSlot slot, Func<ItemDefinition, double> worth)
            {
                var best = craftable.Where(i => i.Fits(skill, slot) && i.RequiredSkillLevel <= level && !i.IsBoltAmmo && !i.IsCrossbow && !i.IsHeavy() && !i.IsSpear() && worth(i) > 0)
                    .OrderByDescending(worth).FirstOrDefault();
                if (best == null) return;
                session.Equipment.Restore(skill, slot, best.Id, database, level);
                if (best.IsAmmo) session.Inventory.Set(best.Id, 1_000_000);
            }
            foreach (string style in RaidFighter.Styles)
            {
                Wear(style, EquipmentSlot.Tool, i => i.CombatPower);
                foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                    Wear(style, slot, i => i.CombatGuard + i.CombatPower);
            }
            Wear("ranged", EquipmentSlot.Ammo, i => 1 + i.AmmoDamagePercent); // stone ones add nothing, but a bow needs them
            foreach (var runes in database.GearFor("magic", EquipmentSlot.Ammo).Where(i => i.RequiredSkillLevel <= level)) session.Inventory.Set(runes.Id, 1_000_000);
            Wear("defence", EquipmentSlot.Tool, i => Shields.WorthOf(i));
            Wear("combat", EquipmentSlot.Charm, i => i.CombatPower);
            foreach (string style in RaidFighter.Styles) GearPath.KeepWholeSet(session, database, style, craftable);

            var potion = database.Get("alchemy")?.Actions.Where(a => a?.Item != null && a.Item.HealingAmount > 0 && a.RequiredLevel <= level)
                .Select(a => a.Item).OrderByDescending(i => i.HealingAmount).FirstOrDefault();
            if (potion != null)
            {
                session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
                session.Inventory.Set(potion.Id, 100_000);
                session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory);
            }
            // Every fight that opens a dungeon counts as fought.
            const int often = 50;
            foreach (var area in database.CombatAreas) foreach (var enemy in area.Enemies) if (enemy != null) session.Combat.Records[enemy.Id] = often;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = often;
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
            return session;
        }

        /// <summary>One made-up player: their game, and the same links to the camp that a real one has.</summary>
        private sealed class Mate : IDisposable
        {
            private readonly GameSession session;
            private readonly CampSync camp;
            private readonly RaidSync raid;
            private readonly VersionSync version;
            private readonly float slowness; // seconds until they do what the player did
            private readonly string trains;
            private float sinceThought, wantsRaid, wantsDungeon;
            private int supplying;

            public Mate(Lobby lobby, GameSession session, SkillDatabase database, float slowness, string style)
            {
                this.session = session;
                this.slowness = slowness;
                session.Raids.SaveNow = () => true; // nothing of them is ever written down
                session.Raids.UseStyle(style);
                var work = database.Skills.Where(s => s != null && CampTraining.IsShared(s.Id)).ToList();
                trains = work.Count > 0 ? work[Random.Range(0, work.Count)].Id : "";
                var outfits = Wardrobe.Items.Where(item => !item.IsDye).ToList();
                camp = new CampSync(lobby, id => database.Get(id) != null);
                camp.SetLocalLook(Wardrobe.LookText(outfits[Random.Range(0, outfits.Count)].Id, ""));
                var pet = CompanionCatalog.All[Random.Range(0, CompanionCatalog.All.Count)];
                camp.SetLocalPet(pet.SkillId + ":" + Random.Range(CompanionGrowth.Small, CompanionGrowth.Grown + 1));
                version = new VersionSync(lobby);
                raid = new RaidSync(lobby);
                raid.SetRaids(session.Raids);
            }

            public void Dispose()
            {
                camp.Dispose();
                version.Dispose();
                raid.Dispose();
            }

            public void Tick(Raids host, float deltaSeconds)
            {
                camp.SetLocalTraining(trains, trains.Length > 0 ? session.Skills.GetLevel(trains) : 0, session.Raids.Style, session.Skills.GetLevel(session.Raids.Style));
                camp.Tick(deltaSeconds);
                version.Tick(deltaSeconds);
                session.Raids.Tick(deltaSeconds);
                raid.Tick(deltaSeconds);
                if ((sinceThought += deltaSeconds) < ThinkSeconds) return;
                Think(host, sinceThought);
                sinceThought = 0;
            }

            private void Think(Raids host, float seconds)
            {
                var mine = session.Raids;
                if (mine.Result != null) mine.CloseResult();
                if (mine.Fighter != null)
                {
                    return;
                }
                wantsRaid = host.IsReady ? wantsRaid + seconds : 0;
                wantsDungeon = host.IsReadyForDungeon ? wantsDungeon + seconds : 0;
                mine.SetReady(wantsRaid >= slowness);
                mine.SetReadyForDungeon(wantsDungeon >= slowness);
                if (wantsRaid >= slowness) Supply(mine, mine.Chosen);

                // The giant: they bring the rest once the player brought something, and come along when the player fights it.
                var giant = RaidCatalog.Giant;
                if (!mine.Board.giant.supplied && giant.Supplies.Any(s => mine.Stocked(giant, s.ItemId) > 0)) Supply(mine, giant);
                if (host.Fighter?.Boss.IsGiant == true) mine.JoinGiant();
            }

            // One kind at a time, as a gift has to be answered before the next.
            private void Supply(Raids mine, RaidBoss boss)
            {
                if (mine.IsGiving || boss.Supplies.Count == 0) return;
                var supply = boss.Supplies[supplying++ % boss.Supplies.Count];
                int missing = mine.Needed(boss, supply) - mine.Stocked(boss, supply.ItemId);
                if (missing <= 0) return;
                int part = Math.Min(missing, supply.PerPlayer);
                // On top of what they have: a supply can be the very potion they drink.
                session.Inventory.Add(supply.ItemId, part);
                mine.Give(boss, supply.ItemId, part, alsoInUse: true);
            }
        }

        private sealed class Lobby : ILobbyService
        {
            public Lobby(ulong id, string name) { Id = id; PlatformName = name; }

            public ulong Id { get; }
            public string PlatformName { get; private set; }
            private bool In => lobbies.Contains(this);
            public LobbyState State => In ? LobbyState.InLobby : LobbyState.Idle;
            public string Status => In ? "Testing with three made-up players. What you win is real." : "";
            public bool IsHost => In && lobbies[0] == this;
            public IReadOnlyList<LobbyMember> Members => In
                ? lobbies.Select(l => new LobbyMember(l.Id, l.PlatformName, l == lobbies[0], l == this)).ToList() : new List<LobbyMember>();

            public event Action Changed;
            public event Action<ulong, string> MessageReceived;

            public void Raise() => Changed?.Invoke();
            public void Hear(ulong from, string text) => MessageReceived?.Invoke(from, text);
            public void Host(string profileName) { }
            public void SetProfileName(string profileName)
            {
                if (string.IsNullOrEmpty(profileName) || profileName == PlatformName) return;
                PlatformName = profileName;
                foreach (var lobby in lobbies.ToList()) lobby.Raise();
            }
            public void Leave() { if (IsHost) Empty(); }
            public void OpenInviteDialog() { }
            public void SendToAll(string message) { foreach (var other in lobbies) if (other != this) mail.Enqueue((Id, other.Id, message)); }
            public void SendTo(ulong memberId, string message) => mail.Enqueue((Id, memberId, message));
        }
    }
}
#endif
