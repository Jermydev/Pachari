using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The help cards, "What next", the pages the search finds, and better skill gear in the bank.</summary>
    public class HelpTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New() => GameSession.CreateNew(0, "Help", DateTime.UtcNow, database);

        [Test]
        public void EveryHelpWindowIsShortAndHasItsPictures()
        {
            CollectionAssert.AllItemsAreUnique(HelpBook.Pages.Select(p => p.Id));
            foreach (string id in new[] { "next", "gathering", "crafting", "farming", "combat", "specials", "hunting", "gear", "dungeons", "raids", "party", "tower", "bank", "shop", "camp", "town", "trade", "quests", "requests", "friends" })
                Assert.IsNotNull(HelpBook.Find(id), id);
            foreach (var page in HelpBook.Pages)
            {
                Assert.That(page.Cards.Count, Is.InRange(2, 5), page.Id);
                foreach (var card in page.Cards)
                {
                    string where = $"{page.Id}: {card.Title}";
                    // Two cards say it in three short sentences, as the texts were chosen.
                    int sentences = card.Title == "Easy on your computer" || card.Title == "How it goes" ? 3 : 2;
                    Assert.LessOrEqual(card.Text.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None).Length, sentences, where);
                    Assert.LessOrEqual(card.Text.Length, 190, where);
                    Assert.IsFalse((card.Title + card.Text).IndexOfAny(new[] { '\u2013', '\u2014' }) >= 0, where);
                    Assert.That(card.Pictures.Length, Is.InRange(1, 3), where);
                    foreach (string picture in card.Pictures)
                    {
                        string kind = picture.Split(':')[0], id = picture.Split(':')[1];
                        if (kind == "item") Assert.IsNotNull(database.FindItem(id)?.Icon, picture);
                        else if (kind == "skill") Assert.IsNotNull(database.Get(id)?.Icon, picture);
                        else if (kind == "slot") Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/EquipmentSlots/" + id.ToLowerInvariant()), picture);
                        else if (kind == "special") Assert.IsNotNull(SpecialAttacks.Find(id), picture);
                        else if (kind == "look") Assert.IsTrue(Wardrobe.Items.Any(l => l.Id == id), picture);
                        else if (kind == "pet") Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Pets/" + id), picture);
                        else if (kind == "journal") Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Journal/" + id), picture);
                        else if (kind == "friend") Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Friends/" + id), picture);
                        else if (kind == "boss") Assert.IsTrue(RaidCatalog.Bosses.Any(b => b.Id == id), picture);
                        else Assert.AreEqual("nav", kind, picture);
                    }
                }
            }
        }

        [Test]
        public void TheRulesThatHoldThroughAFightAreExplained()
        {
            Assert.AreEqual(3600, CombatManager.SecondsToRest, "the card says about an hour");
            string card = HelpBook.Find("fightgear").Cards.Single(c => c.Title == "What stays").Text;
            foreach (string part in new[] { "stays as it is after a fight", "in about an hour", "Your weapon stays", "the same ring only once" }) StringAssert.Contains(part, card);
        }

        [Test]
        public void ThereIsAlwaysSomethingToDoNext()
        {
            foreach (int level in new[] { 1, 5, 20, 45, 70, 99 })
            {
                var session = New();
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
                var steps = NextSteps.For(session, database);
                Assert.That(steps.Count, Is.InRange(1, NextSteps.Most), $"level {level}");
                CollectionAssert.AllItemsAreUnique(steps.Select(s => s.Id));
                foreach (var step in steps)
                {
                    Assert.IsNotNull(step.Link, step.Title);
                    Assert.Greater(step.Title.Length, 3);
                    Assert.Greater(step.Detail.Length, 3, step.Title);
                    if (step.Link.Group == SearchGroup.Pages) Assert.IsTrue(GamePages.Find(step.Link.Id) != null || step.Link.Id.StartsWith("equipment."), step.Link.Id);
                }
            }
        }

        [Test]
        public void ANewPlayerIsSentToTheFirstQuest()
        {
            var session = New();
            session.TickContent(.02f);
            var quest = session.Quests.GetActiveOrAvailable().First();
            var step = NextSteps.For(session, database)[0];
            Assert.AreEqual("quest", step.Id);
            StringAssert.Contains(quest.Title, step.Title);
            Assert.AreEqual(database.Get("woodcutting").Actions.First(a => a.Item?.Id == quest.Parts[0].TargetId).Id, step.Link.Id, "to where it is done");
        }

        [Test]
        public void GearInTheBankComesFirst()
        {
            var session = New();
            session.Skills.SetXp("melee", XpTable.XpForLevel(30));
            session.Skills.SetXp("defence", XpTable.XpForLevel(30));
            session.Inventory.Add("iron_sword", 1);
            var step = NextSteps.For(session, database)[0];
            Assert.AreEqual("gear", step.Id);
            StringAssert.Contains("Iron Sword", step.Title);
        }

        [Test]
        public void BetterSkillGearIsFoundInTheBank()
        {
            var session = New();
            var mining = database.Get("mining");
            session.Skills.SetXp("mining", XpTable.XpForLevel(10));
            CollectionAssert.IsEmpty(SkillGear.Better(session, database, mining));
            var starter = mining.EquipmentItems.Where(i => i.RequiredSkillLevel <= 10 && i.EquipmentSlot == EquipmentSlot.Helmet).First();
            session.Inventory.Add(starter.Id, 1);
            var found = SkillGear.Better(session, database, mining);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual(starter, found[0].item);
            Assert.IsTrue(session.Equipment.TryEquip("mining", found[0].slot, starter, session.Inventory, 10));
            session.Inventory.Add(starter.Id, 1);
            CollectionAssert.IsEmpty(SkillGear.Better(session, database, mining), "a second one is not better");
            CollectionAssert.IsEmpty(SkillGear.Better(session, database, database.Get("melee")), "fights have their own list");
        }

        [Test]
        public void TheSearchFindsPagesAndSettings()
        {
            var search = new EverythingSearch(New(), database);
            SearchEntry First(string text) => search.Find(text).Groups.SelectMany(g => g.entries).FirstOrDefault(e => e.Group == SearchGroup.Pages);
            Assert.AreEqual("bank", First("bank").Id);
            Assert.AreEqual("you.stats", First("statistics").Id);
            Assert.AreEqual("you.titles", First("titles").Id);
            Assert.AreEqual("you.achievements", First("achievements").Id);
            Assert.AreEqual("setting.settings-display-mode", First("fullscreen").Id, "by another word for it");
            Assert.AreEqual("setting.settings-larger-text", First("font").Id);
            Assert.AreEqual("setting.settings-ui-scale", First("ui scale").Id);
            Assert.AreEqual("help", First("help").Id);
            CollectionAssert.AllItemsAreUnique(GamePages.All.Select(p => p.Id));
            Assert.AreEqual(SearchGroup.Skills, search.Find("mining").Groups[0].group, "names still come before other words");
        }

        [Test]
        public void EverySettingTheSearchOffersIsOnTheSettingsPanel()
        {
            // A setting is made in the layout file or in the code of the screen; either way its name stands in the text.
            string uxml = System.IO.File.ReadAllText("Assets/Pachari/UI/MainScreen.uxml") +
                string.Concat(System.IO.Directory.GetFiles("Assets/Pachari/Scripts/UI", "*.cs", System.IO.SearchOption.AllDirectories).Select(System.IO.File.ReadAllText));
            foreach (var page in GamePages.All.Where(p => p.Id.StartsWith(GamePages.Setting, StringComparison.Ordinal)))
                StringAssert.Contains($"\"{page.Id[GamePages.Setting.Length..]}\"", uxml, page.Id);
        }

        [Test]
        public void TheHelpTellsHowPlacesOpenAndSpeaksOfNothingThatIsGone()
        {
            string Words(string page) => string.Join(" ", HelpBook.Find(page).Cards.Select(c => c.Title + " " + c.Text));
            StringAssert.DoesNotContain("Background sounds", string.Join(" ", HelpBook.Pages.Select(p => Words(p.Id))));
            StringAssert.Contains(CombatManager.MapForSure.ToString("N0") + " wins", Words("dungeons"), "the map is for sure after this many wins");
            StringAssert.Contains("hidden", Words("quests"), "later quests stay hidden");
        }
    }
}
