using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Where the raids stand in this camp, as the host sees it. The host sends it to everyone and draws its own screen
    /// from it too, so all players see the same. Plain fields, so JsonUtility can write and read it.
    /// </summary>
    [Serializable]
    public sealed class RaidBoard
    {
        public bool open;
        /// <summary>Seconds until the raids close (while open) or open.</summary>
        public double untilChange;
        /// <summary>The boss the host has picked.</summary>
        public string boss = "";
        public List<string> ready = new();
        public List<RaidStockLine> stock = new();
        public List<RaidGiftLine> gifts = new();
        public RaidGiantLine giant = new();
        /// <summary>The running fight, or the last one; its id is 0 when there was none.</summary>
        public RaidFightLine fight = new();
        /// <summary>Players the host still has a giant's reward for.</summary>
        public List<RaidOwedLine> owed = new();
        /// <summary>The profile whose book this is (see GameSession.ProfileId). A gift names it, so no other camp of the same host takes it.</summary>
        public string camp = "";
        /// <summary>Getting ready for a dungeon together (Raids.Dungeons.cs).</summary>
        public RaidDungeonLine dungeon = new();
        /// <summary>The roles the players have picked for the next raid or dungeon. Who has none is not here.</summary>
        public List<RaidRoleLine> roles = new();
        /// <summary>The class and the level of everyone in the camp, as far as the host has heard them (Raids.Levels.cs).</summary>
        public List<RaidLevelLine> levels = new();

        /// <summary>The board as one player gets it: only their own rewards are on it.</summary>
        public RaidBoard For(string player)
        {
            var copy = (RaidBoard)MemberwiseClone();
            copy.owed = owed.FindAll(o => o.player == player);
            return copy;
        }
    }

    [Serializable] public sealed class RaidRoleLine { public string player, role; }
    /// <summary>How much of one supply the camp has put aside for a boss.</summary>
    [Serializable] public sealed class RaidStockLine { public string boss, item; public int count; }
    [Serializable] public sealed class RaidGiftLine { public string boss, name, item; public int count; }
    /// <summary>A giant's reward waiting for a player. Its age is the number of new giants since; it is not kept for ever.</summary>
    [Serializable] public sealed class RaidOwedLine { public string player; public int giant, level, age; }

    /// <summary>In a giver's own profile: supplies that left their bank, until the camp they were for has answered.</summary>
    [Serializable]
    public sealed class RaidHeldGift
    {
        public int gift, count;
        /// <summary>The host's profile, and the host's name for the player to read.</summary>
        public string camp, host, boss, item;
        public HeldWait wait = new();
        [NonSerialized] public float sinceAsked = float.MaxValue;
    }

    /// <summary>
    /// In the host's profile: the supplies of the raid that is going on, with who gave them. They are used up when the raid
    /// ends; if it is cut short (the host left or the game died) they go back to the camp. No fight: the number is 0.
    /// </summary>
    [Serializable]
    public sealed class RaidSuppliesInUse
    {
        public int fight;
        public List<RaidStockLine> stock = new();
        public List<RaidGiftLine> gifts = new();
    }

    /// <summary>In the host's profile: the last answers to givers, so the same gift asked again is never taken twice.</summary>
    [Serializable]
    public sealed class RaidAnsweredGift
    {
        public string giver;
        public int gift, count;
        /// <summary>It has reached the disk, so the giver may hear it.</summary>
        [NonSerialized] public bool saved;
    }
    /// <summary>In a player's own profile: a giant they fought and what they did to it. Only those can pay a reward.</summary>
    [Serializable] public sealed class RaidFoughtGiant { public int giant; public double damage; public bool paid; }

    [Serializable]
    public sealed class RaidGiantLine
    {
        /// <summary>Which giant this is: every camp's giant of every weekend has its own number.</summary>
        public int id;
        public double health, maximum;
        public bool supplied, down;
        public List<RaidGiantPart> parts = new();
    }

    /// <summary>One player's part in wearing down the weekend giant: their share of its health, and what they did.</summary>
    [Serializable]
    public sealed class RaidGiantPart
    {
        public string player, name;
        public int level;
        public double pool, damage;
    }

    [Serializable]
    public sealed class RaidFightLine
    {
        public int id, phase, temper, state;
        public string boss = "", reason = "";
        public double health, maximum, elapsed;
        public bool recovering, counting;
        public List<RaidFighterLine> fighters = new();
        public RaidState State => (RaidState)state;
        public RaidTemper Temper => (RaidTemper)temper;
        public RaidFighterLine Find(string player)
        {
            foreach (var line in fighters) if (line.player == player) return line; // every frame of a fight: no lambda, no garbage
            return null;
        }
    }

    [Serializable]
    public sealed class RaidFighterLine
    {
        public string player, name, style;
        /// <summary>The role they went in with; it stays the same to the end.</summary>
        public string role = "";
        public int health, maximum;
        public double damage;
        public float pause;
        public bool gone;
    }

    // What guests tell the host, and its answers.
    [Serializable] public sealed class RaidReadyMessage { public string boss; public bool ready; public string style; public RaidKit kit; }
    /// <summary>A gift and its answer: its number, the host's and the giver's profile, and how many (in the answer: how many were taken).</summary>
    [Serializable] public sealed class RaidGiftMessage { public int gift; public string camp, giver, boss, item; public int count; }
    /// <summary>A guest picked a role (empty: none).</summary>
    [Serializable] public sealed class RaidRoleMessage { public string role; }
    [Serializable] public sealed class RaidPaidMessage { public int giant; }
}
