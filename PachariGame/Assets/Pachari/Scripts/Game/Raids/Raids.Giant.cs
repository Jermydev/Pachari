using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The giant of the weekend, as one of its fighters.</summary>
    public sealed partial class Raids
    {
        private readonly List<RaidFoughtGiant> foughtGiants = new();
        /// <summary>Why the player can't join the giant's fight now; empty when they can.</summary>
        public string WhyNotGiant()
        {
            if (!InCamp) return "The giant can only be fought with 2 or more players in the camp.";
            if (ClosedReason.Length > 0) return ClosedReason;
            if (!IsOpen) return "The giant walks the valley on Saturday and Sunday.";
            if (Board.giant.down) return "The giant has fallen. A new one comes next weekend.";
            if (IsFightOn && Board.fight.boss != RaidCatalog.Giant.Id) return FightOnReason;
            if (!Board.giant.supplied) return "The camp has to bring the supplies first.";
            return WhyNotReady(RaidCatalog.Giant);
        }

        public bool JoinGiant()
        {
            if (WhyNotGiant().Length > 0) return false;
            SetReady(false);
            leftFight = 0;
            asked.Add(RaidCatalog.Giant.Id);
            Tell("giant", Card(RaidCatalog.Giant.Id, true), HearGiant);
            TickFight(0);
            return true;
        }

        private RaidFoughtGiant FoughtGiant(int id) => foughtGiants.Find(g => g.giant == id);

        private void GiantHit(double damage)
        {
            if (FoughtGiant(Board.giant.id) is { } fought) fought.damage += damage;
            if (xpLevel != BestLevel)
            {
                xpLevel = BestLevel;
                xpPerDamage = RaidRewards.GiantXpPerDamage(database, xpLevel);
            }
            giantXp += damage * xpPerDamage;
            if (giantXp < 100) return;
            long whole = (long)giantXp;
            giantXp -= whole;
            var (weapon, guard) = GuardRules.Shared(session.Combat.StanceOf(Fighter.Style), whole);
            session.Skills.AddXp(Fighter.Style, (long)(weapon * (100 + session.Combat.XpBonusElsewhere(Fighter.Style, Fighter.Style)) / 100));
            session.Skills.AddXp("defence", (long)(guard * (100 + session.Combat.XpBonusElsewhere("defence", Fighter.Style)) / 100));
        }

        /// <summary>The reward for a giant that fell, also if the player had gone by then: the host keeps it for them.</summary>
        private void CollectGiant()
        {
            if (!InCamp || Result != null || Board.owed.Count == 0) return;
            // Lines for giants fought with another of the player's profiles wait for that one, and hold up nothing else.
            var mine = Board.owed.Find(o => o.player == LocalKey && MayCollect(o));
            if (mine == null) return;
            var fought = FoughtGiant(mine.giant);
            int level = OwedLevel(mine);
            if (!fought.paid)
            {
                fought.paid = true;
                var result = new RaidResult { Boss = RaidCatalog.Giant, Reason = $"{RaidCatalog.Giant.Name} has fallen. This is your reward." };
                RaidRewards.RollGiant(result, level, database, random);
                Pay(result, true);
            }
            if (!DecidesHere) Board.owed.Remove(mine); // until the host's next word
            // The host forgets the reward at this word, so it must be on this player's disk first. If it cannot be written, the host's next board asks again.
            if (DecidesHere || SaveFirst()) Tell("paid", new RaidPaidMessage { giant = mine.giant }, HearPaid);
        }

        private int OwedLevel(RaidOwedLine line) => Math.Clamp(line.level, 1, BestLevel);

        // A little less damage than the host asks for is enough: the last hits may be missing after a crash.
        private bool MayCollect(RaidOwedLine line) => FoughtGiant(line.giant) is { } fought &&
            (fought.paid || fought.damage >= RaidCatalog.GiantPool(OwedLevel(line)) * RaidCatalog.FairPart * .8);
    }
}
