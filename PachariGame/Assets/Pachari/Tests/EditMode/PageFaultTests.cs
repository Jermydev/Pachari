using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Small faults a reader found on the pages: a click that did something else than it said, and things of the profile before.</summary>
    public class PageFaultTests : PageTests
    {
        private static void Click(VisualElement element)
        {
            using var click = NavigationSubmitEvent.GetPooled();
            click.target = element;
            element.SendEvent(click);
        }

        private SkillAction Looked => (SkillAction)Get("selectedCraftingRecipe");
        private void Look(SkillAction recipe) =>
            Call("OpenRecipe", new SearchEntry { Group = SearchGroup.Recipes, Id = recipe.Id, Name = recipe.DisplayName, Extra = recipe.Skill.Id });

        [Test]
        public void ALinkOpensItsRecipeWhileAnotherOneIsMade()
        {
            var session = Play(99, true);
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting))
            {
                var recipes = skill.Actions.Where(a => a != null).ToList();
                Assert.IsTrue(session.Runner.TryStart(recipes[0]), recipes[0].Id);
                foreach (var recipe in new[] { recipes[1], recipes[recipes.Count / 2], recipes[^1] })
                {
                    Look(recipe);
                    Assert.AreEqual(recipe.Id, Looked.Id);
                }
                Call("Select", skill);
                Assert.AreEqual(recipes[0].Id, Looked.Id, "opened in the usual way the page shows what is made");
            }
        }

        [Test]
        public void ANewLevelLeavesThePlayerAtTheRecipeTheyLookAt()
        {
            var session = Play(10, true);
            var skill = database.Get("smithing");
            var open = skill.Actions.Where(a => a != null && a.IsUnlocked(session.Skills)).ToList();
            Call("Select", skill);
            Assert.IsTrue(session.Runner.TryStart(open[0]));
            Call("SelectCraftingRecipe", open[^1]);
            int next = skill.Actions.Where(a => a != null && a.RequiredLevel > 10).Min(a => a.RequiredLevel);
            session.Skills.AddXp("smithing", XpTable.XpForLevel(next) - session.Skills.GetXp("smithing"));
            Assert.AreEqual(next, session.Skills.GetLevel("smithing"));
            Assert.AreEqual(open[^1].Id, Looked.Id);
        }

        [Test]
        public void TheSwitchForButtonSoundsSaysWhatItIs()
        {
            bool before = SoundEffects.UiMuted;
            try
            {
                SoundEffects.UiMuted = false;
                Call("OnPachariLocaleChanged"); // writes every word of the settings again
                var button = root.Q<Button>("ui-button");
                string on = button.text;
                void Press() { using var click = ClickEvent.GetPooled(); click.target = button; button.SendEvent(click); }
                Press();
                Assert.IsTrue(SoundEffects.UiMuted);
                Assert.AreNotEqual(on, button.text);
                Assert.IsTrue(button.ClassListContains("sound-panel__toggle--off"));
                Press();
                Assert.AreEqual(on, button.text);
                Assert.IsFalse(button.ClassListContains("sound-panel__toggle--off"));
            }
            finally { SoundEffects.UiMuted = before; }
        }

        [Test]
        public void TheCrossOfAGoalTakesItOffTheProfileThatIsOpen()
        {
            GameSession Open()
            {
                var session = GameSession.CreateNew(0, "Goals", DateTime.UtcNow, database);
                session.Pins.Pin(GoalKind.Level, "mining", 20);
                Call("Bind", session);
                Call("SetGoalsOpen", true);
                Call("RefreshGoalBox");
                return session;
            }
            var first = Open();
            Call("Unbind");
            var second = Open();
            Click(root.Query<Button>(className: "goal-box__drop").First());
            Assert.AreEqual((1, 0), (first.Pins.Goals.Count, second.Pins.Goals.Count));
        }

        [Test]
        public void TheSmallWindowSaysWhatReallyGoesOn()
        {
            var session = Play(60, true);
            string Title() { Call("RefreshStrip"); return ((Label)Get("stripTitle")).text; }
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("woodcutting.pine")));
            StringAssert.Contains("Woodcutting", Title());
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            Assert.AreEqual("Climbing the Endless Tower", Title());
            Assert.AreEqual("", ((Label)Get("stripLevel")).text);
        }

        [Test]
        public void TheSmallWindowTellsOfAFall()
        {
            var session = Play(1, true);
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            typeof(CombatManager).GetMethod("Die", Hidden).Invoke(session.Combat, new object[] { area.Enemies[0].DisplayName });
            Assert.IsTrue(session.Combat.IsDead);
            Call("RefreshStrip");
            Assert.AreEqual("You fell", ((Label)Get("stripTitle")).text);
        }

        [Test]
        public void NoWindowOfTheBankOutlivesItsProfile()
        {
            Play(10, true);
            Call("ShowSoldLately");
            Assert.IsNotNull(root.Q("sold-lately-window"));
            Call("BankTabPanel", "New tab");
            Assert.IsNotNull(root.Q("bank-tab-window"));
            ((RecentGains)Get("recentGains")).Add("Pine Logs", 5);
            Call("Unbind");
            Assert.IsNull(root.Q("sold-lately-window"));
            Assert.IsNull(root.Q("bank-tab-window"));
            Assert.IsEmpty(((RecentGains)Get("recentGains")).Entries);
        }

        [Test]
        public void ABowTakenOffWithItsStringDrawnIsGone()
        {
            var bow = database.AllItems.First(i => i.EquipmentSlot == EquipmentSlot.Tool && i.EquipmentSkillId == "ranged" && !i.IsCrossbow && i.Icon != null);
            var figure = new FighterFigure(new Image());
            bool Shown(string part) => ((VisualElement)typeof(FighterFigure).GetField(part, Hidden).GetValue(figure)).style.display == DisplayStyle.Flex;
            var frame = new FighterFrame { Draw = .8f, Flight = -1 };
            figure.Dress("plain", true, "ranged", slot => slot == EquipmentSlot.Tool ? bow : null, null);
            figure.Show(frame, 0, 0, Vector2.zero, Color.white, new Scale(Vector3.one));
            Assert.IsTrue(Shown("bow") && Shown("arrow"));
            figure.Dress("plain", true, "ranged", _ => null, null);
            figure.Show(frame, 0, 0, Vector2.zero, Color.white, new Scale(Vector3.one));
            Assert.IsFalse(Shown("bow") || Shown("arrow"));
        }

        [Test]
        public void AllSellsAllThereIsAtTheSecondClick()
        {
            var session = Play(10, false);
            string item = "pine_logs", other = "copper_ore";
            session.Inventory.Set(item, 30);
            session.Inventory.Set(other, 30);
            var bank = (BankView)Get("bank");
            var choices = root.Q("bank-sell-choices");
            void Pick(string id) => bank.Select(id);
            void All() => Click(choices.Children().Last());
            Call("ShowBank");
            Pick(item);
            All();
            Assert.AreEqual(30, session.Inventory.Count(item), "asked first");
            session.Inventory.Add(item, 7);
            bank.Refresh();
            StringAssert.Contains("37", ((Button)choices.Children().Last()).text);
            All();
            Assert.AreEqual(0, session.Inventory.Count(item), "and what came in between goes, too");

            session.Inventory.Set(item, 30);
            Pick(item);
            All();
            Pick(other);
            All();
            Assert.AreEqual((30L, 30L), (session.Inventory.Count(item), session.Inventory.Count(other)), "another item asks anew");
            Pick(item);
            All();
            session.Inventory.Marks.SetLocked(item, true);
            typeof(BankView).GetMethod("Sell", Hidden).Invoke(bank, new object[] { 30L, true });
            Assert.AreEqual(30, session.Inventory.Count(item), "locked stays");
        }

        [Test]
        public void ThePotionShopIsDrawnAgainOnlyWhenItLooksDifferent()
        {
            var session = Play(50, false);
            Call("ShowShop");
            Set("shopSelectedCategory", ShopTabs.PotionsKey);
            Call("RefreshShopView");
            bool Same() => (bool)Call("GoldShopUnchanged");
            Assert.IsTrue(Same());
            session.Inventory.Add("pine_logs", 5);
            Assert.IsTrue(Same(), "logs are not on this page");
            var list = (VisualElement)Get("shopList");
            var row = list[0];
            session.GiveGold(1_000_000);
            Assert.AreNotSame(row, list[0], "now the packs can be paid");
            Assert.IsTrue(Same());
            while (!session.Inventory.IsFull) session.Inventory.Set("filler" + session.Inventory.UsedSlots, 1);
            Assert.IsFalse(Same(), "the bank is full");
        }

        [Test]
        public void ALinkToAnAnimalOfAnotherAreaShowsItsCard()
        {
            var session = Play(99, true);
            var hunting = database.Get("hunting");
            Call("Select", hunting);
            Call("OpenArea", "Caldera");
            var animal = hunting.Actions.First(a => a != null);
            bool HasCard() => ((System.Collections.IDictionary)Get("cards")).Contains(animal);
            Assert.IsFalse(HasCard());
            Look(animal);
            Assert.IsTrue(HasCard());
            Call("Unbind");
            Call("Bind", session);
            Call("Select", hunting);
            Assert.AreEqual("Caldera", Get("areaShown"), "another profile begins where its best animal is");
        }

        [Test]
        public void TheTrophyShelfShowsTheTrophiesOfThisProfile()
        {
            Texture ShelfOf(string boss)
            {
                var data = GameSession.CreateNew(0, "Trophies", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
                data.raidTrophies.Add(boss);
                var view = (RaidView)Get("raidView");
                view.Bind(GameSession.FromSave(0, data, database));
                typeof(RaidView).GetMethod("RefreshTrophies", Hidden).Invoke(view, new object[] { true });
                var shelf = (VisualElement)typeof(RaidView).GetField("trophyShelf", Hidden).GetValue(view);
                return shelf.Query<Image>().First().image;
            }
            Assert.AreNotSame(ShelfOf(RaidCatalog.Bosses[0].Id), ShelfOf(RaidCatalog.Bosses[1].Id));
        }

        [Test]
        public void TheSpaceKeyIsFreeAgainAfterAStoryWindow()
        {
            Play(10, false);
            Set("actSpaceHeld", true); // it closed the last page, and comes up when the window is gone
            Call("RemoveActEnding");
            Assert.IsFalse((bool)Get("actSpaceHeld"));
        }

        [Test]
        public void ARodThatIsTooWeakIsOnlyYoursWhenYouHaveIt([Values(false, true)] bool owned)
        {
            var session = Play(99, false);
            var deep = database.Get("fishing").Actions.Where(a => a != null && a.CatchesFromTool).OrderByDescending(a => a.RequiredToolTier).First();
            var rod = database.ToolForTier("fishing", 1);
            Assert.Less(rod.ToolTier, deep.RequiredToolTier);
            if (owned) session.Inventory.Set(rod.Id, 1);
            Look(deep);
            Set("fishingPreviewRodId", rod.Id);
            Call("RefreshFishingPanel", true);
            StringAssert.StartsWith((owned ? "Your " : "A ") + rod.DisplayName + " can't reach", root.Q<Label>(className: "fishing-table__weak").text);
        }

        [Test]
        public void OnePotionIsBrewing()
        {
            var session = Play(99, true);
            session.Tools.Grant(ToolUpgrades.Find(database, "up.alchemy.cauldron.1"), database);
            Look(database.Get(Cauldrons.SkillId).Actions.First(a => a != null && a.Quantity == 1 && Cauldrons.CanBrew(a)));
            Call("FillCauldron", 0, 1);
            Assert.AreEqual(1, session.Cauldrons.All[0].Potions);
            var told = ((System.Collections.Generic.List<string>)Get("heldNotices")).Append(((Label)Get("statusText")).text); // said at once, or as soon as there is room
            StringAssert.EndsWith(" is brewing", told.First(t => t.Contains("brewing")));
        }

        /// <summary>As in the town: the potions in the slot go to a friend only after a yes.</summary>
        [Test]
        public void AFriendGetsThePotionsOfTheSlotOnlyAfterAYes()
        {
            const string potion = "tiny_health_potion";
            var camp = new TownGiftTests.Camp();
            TownGiftTests.Player friend = TownGiftTests.NewPlayer(camp, 1), me = TownGiftTests.NewPlayer(camp, 2);
            using RequestSync theirs = new(friend.Lobby), mine = new(me.Lobby);
            theirs.SetSession(friend.Session, database);
            mine.SetSession(me.Session, database);
            Assert.IsTrue(friend.Session.Requests.Ask(potion, 40));
            theirs.Tick(1f);
            camp.Deliver();
            var stock = me.Session.Inventory;
            stock.Set(potion, 100);
            me.Session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(potion), stock, 99);
            Assert.IsTrue(me.Session.IsInUse(potion));
            Call("Bind", me.Session);
            Set("requestLink", mine);
            Call("ShowRequests", null, 10);
            Button Give() => root.Q("requests-window").Query<Button>().Where(b => b.text == "Give 40").First();

            Click(Give());
            Assert.AreEqual(100, stock.Count(potion));
            Click(root.Q<Button>("leave-stay"));
            Assert.AreEqual((100L, true), (stock.Count(potion), root.Q("leave-question") == null));
            Click(Give());
            Click(root.Q<Button>("leave-anyway"));
            Assert.AreEqual((60L, 40), (stock.Count(potion), me.Session.Requests.Held.Single().count));

            // Out of the slot they are goods like any other.
            friend.Session.Requests.Ask("oak_logs", 10);
            theirs.Tick(1f);
            camp.Deliver();
            stock.Set("oak_logs", 10);
            Call("DrawRequests");
            Click(root.Q("requests-window").Query<Button>().Where(b => b.text == "Give 10" && b.enabledSelf).First());
            Assert.AreEqual((0L, true), (stock.Count("oak_logs"), root.Q("leave-question") == null));
        }

        [Test]
        public void EveryNeedOfTheTownHasItsPictureAndTheItemCard()
        {
            var session = TownConditionTests.Opened(Play(10, false));
            Call("ShowTown");
            ((TownView)Get("town")).Select("apothecary");
            Call("RefreshTownRebuild");
            var needs = session.Town.NextNeeds("apothecary");
            var rows = root.Q("town-rebuild").Query(className: "town-need").ToList();
            Assert.Greater(needs.Count(n => !n.IsGold), 0);
            for (int i = 0; i < needs.Count; i++)
            {
                var item = needs[i].IsGold ? null : database.FindItem(needs[i].ItemId);
                var picture = rows[i].Q<Image>(className: "town-need__picture");
                Assert.AreEqual(needs[i].IsGold, picture.ClassListContains("town-need__picture--gold"));
                Assert.AreEqual(item?.Icon, picture.image);
                foreach (var part in new VisualElement[] { picture, rows[i].Q(className: "town-need__name"), rows[i].Q(className: "town-need__where") })
                {
                    Assert.AreEqual(item == null ? null : part, ItemHover.MarkedAt(part, out var shown));
                    Assert.AreEqual(item, shown);
                    Assert.IsTrue(string.IsNullOrEmpty(part.tooltip), "never two boxes");
                    if (item != null) Assert.AreSame(rows[i], ItemHover.WholeOf(part), "beside the row, not over its button");
                }
                Assert.IsNull(ItemHover.MarkedAt(rows[i].Q(className: "town-need__give"), out _));
                if (item == null) continue;
                Call("ShowEquipmentTooltip", item, picture);
                string places = root.Q(className: "equipment-tooltip__stat--places")?.Q<Label>(className: "equipment-tooltip__stat-value").text ?? "";
                Assert.AreEqual(rows[i].Q<Label>(className: "town-need__where").text.Length > 0, places.Length > 0, item.Id);
                Assert.LessOrEqual(places.Split('\n').Length, 4);
                session.Inventory.Set(item.Id, 1204);
                Call("RefreshTownRebuild");
                Assert.AreEqual($"You have {1204:N0}", root.Q<Label>("card-count").text, "also while the card is open");
            }
            Call("HideEquipmentTooltip");
        }

        /// <summary>A guest's gift finishes the level while the question about the potions of the slot stands there: a yes was about those potions and nothing else.</summary>
        [Test]
        public void AYesGivesTheTownOnlyWhatTheQuestionNamed()
        {
            const string house = "apothecary", potion = "tiny_health_potion";
            var session = TownConditionTests.Opened(Play(10, false));
            var needs = session.Town.NextNeeds(house);
            int at = needs.ToList().FindIndex(n => n.ItemId == potion);
            string next = TownNeeds.For(house, 2)[at].ItemId;
            Assert.AreNotEqual(potion, next);
            for (int i = 0; i < needs.Count; i++) if (i != at) session.Town.Give(house, i, needs[i].Count);
            session.Inventory.Set(next, 500);
            session.Inventory.Set(potion, 10);
            session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(potion), session.Inventory, 99);
            Call("ShowTown");
            ((TownView)Get("town")).Select(house);
            void Ask()
            {
                Call("RefreshTownRebuild");
                Click(root.Q("town-rebuild").Query<Button>(className: "town-need__give").Where(b => b.text == "Give these too").First());
            }

            Ask();
            session.Inventory.Set(potion, 100); // brewed meanwhile
            Click(root.Q<Button>("leave-anyway"));
            Assert.AreEqual((10L, 90L), (session.Town.Given(house, at), session.Inventory.Count(potion)));

            Ask();
            session.Town.GiveFromGuest(house, at, session.Town.Remaining(house, at));
            Assert.AreEqual(1, session.Town.GetLevel(house));
            Click(root.Q<Button>("leave-anyway"));
            Assert.AreEqual((0L, 500L, 90L), (session.Town.Given(house, at), session.Inventory.Count(next), session.Inventory.Count(potion)));
        }

        [Test]
        public void TheProgressIsWhereTheHelpSaysItIs()
        {
            Play(10, false);
            using (var click = ClickEvent.GetPooled())
            {
                var badge = root.Q("total-level-badge");
                click.target = badge;
                badge.SendEvent(click);
            }
            Assert.IsNotNull(root.Query<Button>().Where(b => b.text == "Progress").First(), "a tab beside the skills");
        }

        private static readonly BindingFlags AnyKind = Hidden | BindingFlags.Public;
        private object OnPanel(string name) => typeof(CombatPanel).GetMethod(name, AnyKind, null, Type.EmptyTypes, null).Invoke(Get("combatPanel"), null);

        [Test]
        public void TheWeakSpotsAreThereForAFighterWhoComesBackToTheSameEnemy()
        {
            var session = Play(60, false);
            Call("ShowFightingPage", "melee");
            int Signs() { OnPanel("RefreshEnemies"); return root.Q(className: "enemy-card__details").Query(className: "damage-sign").ToList().Count; }
            OnPanel("BuildRows");
            int before = Signs();
            Assert.Greater(before, 0);
            OnPanel("BuildRows"); // the same place once more
            Assert.AreEqual(before, Signs());
            ((CombatPanel)Get("combatPanel")).Bind(session.Combat, database); // and the profile opened again
            OnPanel("BuildRows");
            Assert.AreEqual(before, Signs());
        }

        [Test]
        public void AFindWaitsForTheWholeWindow()
        {
            const string small = "pachari.settings.small-window"; // the editor does not let the setting itself be changed
            var session = Play(60, false);
            int? was = PlayerPrefs.HasKey(small) ? PlayerPrefs.GetInt(small) : null;
            try
            {
                PlayerPrefs.SetInt(small, 1);
                session.GiveFoundGear(database.AllItems.First(i => i.GearRarity == GearRarity.Rare));
                Call("ShowNextFind");
                Assert.AreEqual(1, session.UnseenFinds.Count, "behind the small window nobody sees it");
                PlayerPrefs.SetInt(small, 0);
                Call("ShowNextFind");
                Assert.AreEqual(0, session.UnseenFinds.Count);
            }
            finally { if (was is { } value) PlayerPrefs.SetInt(small, value); else PlayerPrefs.DeleteKey(small); }
        }

        [Test]
        public void TheBarSaysWhatTheWorkReallyGives()
        {
            var session = Play(60, true);
            var mining = database.Get("mining");
            Call("Select", mining);
            var action = mining.Actions.First(a => a != null && a.IsUnlocked(session.Skills) && !a.CatchesFromTool);
            Assert.IsTrue(session.Runner.TryStart(action)); // the bar is there while the skill works
            Call("SetForecastAction", action);
            string Bar() { Call("RefreshSkillForecast"); return root.Q<Label>("forecast-xp-rate").text; }
            string Real() => $"{Call("FormatForecastRate", BestXp.PerHour(session.Runner, action))} XP / hr";
            string plain = Bar();
            Assert.AreEqual(Real(), plain);
            Assert.IsTrue(session.ConsumeFood(database.AllItems.First(i => i.HasSkillBuff && i.SkillBuffSkillId == "mining").Id, database));
            Assert.AreEqual(Real(), Bar(), "with a meal");
            Assert.AreNotEqual(plain, Bar());
        }

        [Test]
        public void NothingIsTriedOutForAFighterWhoLeft()
        {
            Play(60, false);
            Call("ShowFightingPage", "melee");
            var panel = (CombatPanel)Get("combatPanel");
            var flags = new[] { "areCardsTryingOut", "isTryingOut" }.Select(f => typeof(CombatPanel).GetField(f, AnyKind)).ToList();
            foreach (var flag in flags) flag.SetValue(panel, true);
            panel.Unbind();
            foreach (var flag in flags) Assert.IsFalse((bool)flag.GetValue(panel), flag.Name);
            panel.UpdateAnimation(1, .02f);
        }

        /// <summary>A click is the press and the release on the same button. With another round of work in between it still has to be there.</summary>
        [Test]
        public void NoButtonIsTakenAwayUnderTheFingerWhileWorkGoesOn()
        {
            var session = Play(60, false);
            // What sells: the numbers grow, the buttons stay.
            var bank = (BankView)Get("bank");
            session.Inventory.Set("pine_logs", 30);
            Call("ShowBank");
            bank.Select("pine_logs");
            var choices = root.Q("bank-sell-choices").Children().Cast<Button>().ToList();
            var half = choices.Single(b => b.text.StartsWith("Half"));
            StringAssert.Contains("15", half.text);
            session.Inventory.Add("pine_logs", 4);
            bank.Refresh();
            Assert.IsNotNull(half.panel);
            StringAssert.Contains("17", half.text);
            Click(half);
            Assert.AreEqual(17, session.Inventory.Count("pine_logs"), "it sells what it says");

            // What a recipe takes and makes.
            var smithing = database.Get("smithing");
            Call("Select", smithing);
            var recipe = smithing.Actions.First(a => a != null && a.IsUnlocked(session.Skills) && a.Ingredients.Count > 0 && a.Item != null);
            Look(recipe);
            Call("RefreshCraftingPanels");
            var rows = root.Q("crafting-inputs").Query(className: "crafting-item-row").ToList();
            var need = recipe.Ingredients[0];
            session.Inventory.Set(need.item.Id, need.quantity + 5);
            Call("RefreshCraftingPanels");
            CollectionAssert.AreEqual(rows, root.Q("crafting-inputs").Query(className: "crafting-item-row").ToList());
            Assert.AreEqual($"{need.quantity + 5:N0} / {need.quantity:N0}", rows[0].Q<Label>(className: "crafting-item-row__amount").text);
            Assert.IsFalse(rows[0].ClassListContains("crafting-item-row--missing"));

            // What can be worn.
            Call("Select", database.Get("mining"));
            var tool = database.AllItems.First(i => i.Fits("mining", EquipmentSlot.Tool) && i.RequiredSkillLevel <= 60 && i.Id != session.Equipment.GetItemId("mining", EquipmentSlot.Tool));
            session.Inventory.Set(tool.Id, 1);
            Call("OpenSkillEquipmentPicker", EquipmentSlot.Tool);
            var choice = root.Q(className: "skill-equipment-choice");
            session.Inventory.Set(tool.Id, 2);
            Call("RefreshSkillEquipmentPicker");
            Assert.AreSame(choice, root.Q(className: "skill-equipment-choice"));
            Assert.AreEqual("×2", choice.Q<Label>(className: "skill-equipment-choice__count").text);
        }

        [Test]
        public void EveryPriceIsTheOneTheBankPays()
        {
            var session = Play(60, false);
            session.Town.SetLevel("market", 5);
            var item = database.AllItems.First(i => i.BaseValue >= 100 && i.IsEquipment && !i.IsChest);
            session.Inventory.Set(item.Id, 3);
            long one = session.SellPrice(1, item.BaseValue);
            Assert.Greater(one, item.BaseValue, "the Market pays more");
            Call("ShowBank");
            ((BankView)Get("bank")).Select(item.Id);
            StringAssert.Contains($"worth {one:N0} gold each, {session.SellPrice(3, item.BaseValue):N0} gold in all", root.Q<Label>("bank-item-info").text);
            Assert.AreEqual($"{one:N0} gold each", ((System.Collections.Generic.List<ItemFact>)Call("MoreFactsOf", item)).Single(f => f.Name == "Worth").Value);
        }

        /// <summary>Arrows and bolts have a price for ten: "10 gold for 10" read like a riddle.</summary>
        [Test]
        public void ThePriceOfArrowsIsPerTenEverywhere()
        {
            var session = Play(60, false);
            var arrows = database.FindItem("maple_arrows");
            session.Inventory.Set(arrows.Id, 12_498);
            string ten = $"{session.SellPrice(10, arrows):N0} gold per 10";
            Call("ShowBank");
            var bank = (BankView)Get("bank");
            bank.Select(arrows.Id);
            StringAssert.StartsWith($"You have 12,498, {ten}, {session.SellPrice(12_498, arrows):N0} gold in all", root.Q<Label>("bank-item-info").text);
            Assert.AreEqual(ten, ((System.Collections.Generic.List<ItemFact>)Call("MoreFactsOf", arrows)).Single(f => f.Name == "Worth").Value);
            Call("ShowEquipmentTooltip", arrows, root);
            Assert.AreEqual(ten.Replace(" gold", ""), ((Label)Get("equipmentTooltipValue")).text);
        }
    }
}
