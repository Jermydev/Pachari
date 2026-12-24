using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>Looking at a friend: what a card says, what it never says, and how it is kept.</summary>
    public partial class CampCoopTests
    {
        private static GameSession Dressed(string name = "Mira")
        {
            var db = Database();
            var session = GameSession.CreateNew(0, name, DateTime.UtcNow, db);
            session.Skills.SetXp("mining", XpTable.XpForLevel(42));
            session.Skills.SetXp("magic", XpTable.XpForLevel(60));
            foreach (string id in new[] { "oak_staff", "iron_pickaxe" })
            {
                var item = db.FindItem(id);
                session.Inventory.AddSilently(id, 1);
                Assert.IsTrue(session.Equipment.TryEquip(item.EquipmentSkillId, item.EquipmentSlot, item, session.Inventory, 99), id);
            }
            session.Companions.Add(CompanionCatalog.All[0]);
            session.Companions.Add(CompanionCatalog.ForSkill("mining"));
            return session;
        }

        private static (FakeLobby lobby, CardSync sync) JoinCards(Net net, ulong id, GameSession session)
        {
            var lobby = net.Join(id).lobby;
            var sync = new CardSync(lobby);
            sync.SetSession(session, Database());
            return (lobby, sync);
        }

        private static void Pass(Net net, float seconds, params CardSync[] all)
        {
            for (float t = 0; t < seconds; t += .5f) { foreach (var s in all) s.Tick(.5f); net.Deliver(); }
        }

        [Test]
        public void ACardSaysWhatThePlayerIsAndDoes()
        {
            var db = Database();
            var mira = Dressed();
            Assert.IsTrue(mira.Runner.TryStart(db.Get("mining").Actions.First(a => a.IsUnlocked(mira.Skills) && !a.IsSupply)));
            var card = FriendCard.Read(FriendCard.Of(mira, db).Write(), db);
            Assert.AreEqual(("Mira", "magic", 60, 42), (card.Name, card.Style, card.StyleLevel, card.Levels["mining"]));
            Assert.AreEqual(db.Skills.Sum(s => mira.Skills.GetLevel(s.Id)), card.TotalLevel);
            Assert.IsTrue(card.FightGear.Any(i => i.Id == "oak_staff"));
            Assert.AreEqual("mining", card.WorkSkill);
            Assert.IsTrue(card.WorkGear.Any(i => i.Id == "iron_pickaxe"));
            Assert.AreEqual("pet.mining", card.ActivePet, "the one that helps in what she does now");
            StringAssert.StartsWith("Mine ", card.DoingText(db, null));
            Assert.AreEqual(card.Write(), FriendCard.Read(card.Write(), db).Write(), "reading and writing again changes nothing");
            mira.Runner.Stop();
            Assert.AreEqual("Resting by the fire", FriendCard.Read(FriendCard.Of(mira, db).Write(), db).DoingText(db, null));
        }

        [Test]
        public void ACardShowsTheOneSkillThePlayerChose()
        {
            var db = Database();
            var mira = Dressed();
            FriendCard Sent() => FriendCard.Read(FriendCard.Of(mira, db).Write(), db);
            Assert.AreEqual("magic", Sent().OnShow().skill, "no choice yet: her highest");
            mira.CardSkill = "mining";
            var (skill, gear) = Sent().OnShow();
            Assert.AreEqual(("mining", "iron_pickaxe", 1), (skill, gear["Tool"].Id, gear.Count));
            Assert.AreEqual("mining", GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(mira.ToSaveData(DateTime.UtcNow))), db).CardSkill, "and it is saved");
            Assert.AreEqual("", GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>("{}"), db).CardSkill, "a save from before");
            mira.CardSkill = "no such skill";
            Assert.AreEqual("magic", Sent().OnShow().skill);

            // A knight with a shield and a potion: each at its own place.
            foreach (var (id, owner, slot) in new[] { ("iron_sword", "melee", EquipmentSlot.Tool), ("iron_helmet", "melee", EquipmentSlot.Helmet), ("steel_shield", "defence", EquipmentSlot.Tool), ("minor_health_potion", "combat", EquipmentSlot.Potion) })
            {
                mira.Inventory.AddSilently(id, 1);
                Assert.IsTrue(mira.Equipment.TryEquip(owner, slot, db.FindItem(id), mira.Inventory, 99), id);
            }
            foreach (string shown in new[] { "melee", "defence" })
            {
                mira.CardSkill = shown;
                (skill, gear) = Sent().OnShow();
                Assert.AreEqual(shown, skill);
                CollectionAssert.AreEquivalent(new[] { "Tool:iron_sword", "Helmet:iron_helmet", "Shield:steel_shield", "Potion:minor_health_potion" }, gear.Select(g => g.Key + ":" + g.Value.Id));
            }
            Assert.AreEqual(Sent().Write(), FriendCard.Read(Sent().Write(), db).Write());
        }

        [Test]
        public void OldAndNewGamesReadEachOthersCards()
        {
            var db = Database();
            var mira = Dressed();
            mira.CardSkill = "mining";
            var f = FriendCard.Of(mira, db).Write().Split('|');
            // What the game before this read: these fields, in this order, no more of them, and lists in which it skips what it does not know.
            Assert.AreEqual((15, "1", "magic"), (f.Length, f[0], f[4]));
            StringAssert.Contains("oak_staff", f[7]);
            var newer = f[12].Split(',').Where(a => AchievementCatalog.Find(a) == null).ToList();
            CollectionAssert.AreEqual(new[] { "show:mining", "wear:Tool:iron_pickaxe" }, newer);

            // And what it sent: without the choice. Then the page shows what they work on, or else what they fight in.
            f[12] = "first_gather";
            var old = FriendCard.Read(string.Join("|", f), db);
            Assert.AreEqual(("magic", "oak_staff"), (old.OnShow().skill, old.OnShow().gear["Tool"].Id));
            (f[8], f[9]) = ("mining", "iron_pickaxe");
            old = FriendCard.Read(string.Join("|", f), db);
            Assert.AreEqual(("mining", "iron_pickaxe"), (old.OnShow().skill, old.OnShow().gear["Tool"].Id));
            Assert.AreEqual("first_gather", old.Achievements.Single());
            Assert.AreEqual(string.Join("|", f), old.Write(), "kept for later as it came");

            // Nonsense is left out.
            foreach (string odd in new[] { "show:cooking,wear:Tool:iron_pickaxe", "show:mining,wear:Helmet:iron_pickaxe", "show:mining,wear:Hat:iron_pickaxe", "show:mining,wear:Tool:<b>", "show:mining,wear:Shield:steel_shield", "show:mining,wear:Tool" })
            {
                f[12] = odd;
                Assert.AreEqual(0, FriendCard.Read(string.Join("|", f), db).ShownGear.Count, odd);
            }
            f[12] = "show:nothing,wear:Tool:iron_pickaxe";
            Assert.AreEqual(("", "mining"), (FriendCard.Read(string.Join("|", f), db).ShownSkill, FriendCard.Read(string.Join("|", f), db).OnShow().skill));
        }

        [Test]
        public void NothingPrivateIsInACardAndNonsenseIsLeftOut()
        {
            var db = Database();
            string text = FriendCard.Of(Dressed("A|b<color=red>\n"), db).Write();
            Assert.AreEqual("Abcolor=red", FriendCard.Read(text, db).Name);
            StringAssert.DoesNotContain(Environment.UserName, text);
            StringAssert.DoesNotContain("gold", text);

            var f = text.Split('|');
            string With(int field, string value) { var copy = (string[])f.Clone(); copy[field] = value; return string.Join("|", copy); }
            foreach (string bad in new[] { null, "", "x", With(0, "2"), With(1, ""), With(1, "no spaces"), With(2, ""), text + "|more", new string('a', FriendCard.LongestText + 1) }) Assert.IsNull(FriendCard.Read(bad, db), bad);
            var odd = FriendCard.Read(With(6, "mining:9999,nothing:50,magic:-5,melee:x"), db);
            Assert.AreEqual((99, 1, 2), (odd.Levels["mining"], odd.Levels["magic"], odd.Levels.Count));
            Assert.AreEqual(0, FriendCard.Read(With(7, "oak_logs,nothing,<b>"), db).FightGear.Count, "only things one can wear");
            Assert.AreEqual(0, FriendCard.Read(With(10, "nothing"), db).Pets.Count);
            Assert.AreEqual(0, FriendCard.Read(With(12, "nothing"), db).Achievements.Count);
            Assert.AreEqual("", FriendCard.Read(With(13, "fight"), db).Doing);
        }

        [Test]
        public void CardsReachEverybodyAlsoThoseWhoComeLater()
        {
            var net = new Net();
            var (a, cardsA) = JoinCards(net, 1, Dressed("A"));
            var (b, cardsB) = JoinCards(net, 2, Dressed("B"));
            Pass(net, 2, cardsA, cardsB);
            Assert.AreEqual(("B", "A"), (cardsA.Of(2)?.Name, cardsB.Of(1)?.Name));
            var (c, cardsC) = JoinCards(net, 3, Dressed("C"));
            Pass(net, 2, cardsA, cardsB, cardsC);
            Assert.AreEqual(("A", "B", "C"), (cardsC.Of(1)?.Name, cardsC.Of(2)?.Name, cardsA.Of(3)?.Name));

            // Nobody takes over the card of another, and people from outside have none.
            string mine = "card:" + FriendCard.Of(Dressed("Fake"), Database()).Write();
            a.Receive(99, mine);
            Assert.IsNull(cardsA.Of(99));
            a.Receive(3, "card:" + cardsA.Of(2).Write());
            Assert.AreEqual("C", cardsA.Of(3).Name);
            a.Receive(3, "card:2|something|new");
            Assert.AreEqual("C", cardsA.Of(3).Name);
        }

        [Test]
        public void ACardThatCameTooEarlyComesAgain()
        {
            var net = new Net();
            GameSession one = Dressed("A");
            var (a, cardsA) = JoinCards(net, 1, one);
            var (b, cardsB) = JoinCards(net, 2, null);
            Pass(net, 2, cardsA, cardsB);
            cardsB.SetSession(Dressed("B"), Database()); // opens the profile only now
            Pass(net, 2, cardsA, cardsB);
            Assert.IsNotNull(cardsA.Of(2));
            Pass(net, CardSync.AgainSeconds + 10, cardsA, cardsB);
            Assert.AreEqual("A", cardsB.Of(1)?.Name);
        }

        [Test]
        public void AFriendWhoLeftIsShownAsLastSeenAlsoAfterARestart()
        {
            var net = new Net();
            var own = Dressed("A");
            var mira = Dressed();
            var (a, cardsA) = JoinCards(net, 1, own);
            var (b, cardsB) = JoinCards(net, 2, mira);
            var now = new DateTime(2027, 2, 3, 12, 0, 0, DateTimeKind.Utc);
            cardsA.NowUtc = () => now;
            Pass(net, 2, cardsA, cardsB);
            now = now.AddHours(2);
            net.Leave(b);
            Assert.IsNull(cardsA.Of(2));
            Assert.AreEqual(("Mira", now), (own.Friends.Cards.Single().card.Name, own.Friends.Cards.Single().seen));

            var saved = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(own.ToSaveData(now)));
            var opened = GameSession.FromSave(0, saved, Database());
            Assert.AreEqual((60, now), (opened.Friends.Cards.Single().card.StyleLevel, opened.Friends.Cards.Single().seen));
            var again = opened.ToSaveData(now);
            Assert.AreEqual((saved.friendCards[0].card, saved.friendCards[0].seenUtcTicks), (again.friendCards[0].card, again.friendCards[0].seenUtcTicks));
            saved.friendCards = null;
            Assert.AreEqual(0, GameSession.FromSave(0, saved, Database()).Friends.Cards.Count);
            StringAssert.DoesNotContain("76561", FriendCard.Of(mira, Database()).Write());
        }

        [Test]
        public void OnlyTheLastFriendsAreKeptAndDaysAreSaidInWords()
        {
            var book = new FriendBook(Database());
            var start = new DateTime(2027, 2, 3, 12, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < FriendBook.Most + 4; i++) book.Remember(new FriendCard { Profile = "p" + i, Name = "N" + i }, start.AddDays(i));
            book.Remember(new FriendCard { Profile = "p8", Name = "New name" }, start.AddDays(40));
            Assert.AreEqual((FriendBook.Most, "New name"), (book.Cards.Count, book.Cards[0].card.Name));
            Assert.AreEqual(("today", "yesterday", "5 days ago"), (FriendBook.Ago(start, start), FriendBook.Ago(start, start.AddDays(1)), FriendBook.Ago(start, start.AddDays(5))));
        }
    }
}
