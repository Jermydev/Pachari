using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The rules behind the parts of the game that were made faster: the same answers as before, with less work.</summary>
    public class SpeedTests
    {
        [Test]
        public void TheGamesOwnMethodsAreMadeReadyAheadTheRulesBeforeTheScreens()
        {
            var methods = ReadyAhead.Methods(typeof(GameSession).Assembly).ToList();
            int open = methods.FindIndex(m => m.DeclaringType == typeof(GameSession) && m.Name == nameof(GameSession.FromSave));
            int bind = methods.FindIndex(m => m.DeclaringType == typeof(MainScreenController) && m.Name == "Bind");
            Assert.GreaterOrEqual(open, 0);
            Assert.Greater(bind, open);
            Assert.IsFalse(methods.Any(m => m.IsAbstract || m.ContainsGenericParameters || (m.Attributes & MethodAttributes.PinvokeImpl) != 0));
        }

        [Test]
        public void MakingMethodsReadyStopsWhenTheTimeIsUpAndEndsWithTheLastOne()
        {
            using var few = ReadyAhead.Methods(typeof(GameSession).Assembly).Take(3).GetEnumerator();
            Assert.IsTrue(ReadyAhead.Work(few, 0)); // no time left after the first one
            Assert.IsFalse(ReadyAhead.Work(few, 60000));
        }

        /// <summary>
        /// Making methods ready also runs what a class sets up once, on the title screen, before the language is loaded. A name in
        /// the player's language, a setting or a picture kept there would be the wrong one for the whole game.
        /// </summary>
        [Test]
        public void WhatAClassSetsUpOnceNeedsNoLanguageSettingOrPicture()
        {
            var game = typeof(GameSession).Assembly;
            var early = new[] { typeof(Pachari.Localization.PachariLocalization), typeof(GameSettings), typeof(UnityEngine.Resources), typeof(UnityEngine.PlayerPrefs), typeof(UnityEngine.Application) };
            int looked = 0;
            foreach (var type in game.GetTypes().Where(t => !t.ContainsGenericParameters && t.TypeInitializer != null && !early.Contains(t)))
            {
                byte[] code = type.TypeInitializer.GetMethodBody()?.GetILAsByteArray();
                if (code == null) continue;
                looked++;
                for (int i = 0; i + 4 < code.Length; i++)
                {
                    if (code[i] != 0x28 && code[i] != 0x6F) continue; // call and callvirt; other bytes that look like one lead to no method
                    MethodBase called;
                    try { called = game.ManifestModule.ResolveMethod(System.BitConverter.ToInt32(code, i + 1)); }
                    catch (System.Exception) { continue; }
                    Assert.IsFalse(early.Contains(called?.DeclaringType) || called?.Name == "get_DisplayName", $"{type.Name} calls {called?.DeclaringType?.Name}.{called?.Name} while it is set up");
                }
            }
            Assert.Greater(looked, 100);
        }

        [Test]
        public void TheBankCountsItsChanges()
        {
            var bank = new Inventory(3);
            int before = bank.Version;
            Assert.IsTrue(bank.Add("log", 2));
            Assert.Greater(bank.Version, before);
            before = bank.Version;
            Assert.IsTrue(bank.TryRemove("log", 1));
            Assert.Greater(bank.Version, before);
            before = bank.Version;
            bank.Set("log", 0);
            Assert.Greater(bank.Version, before);
            before = bank.Version;
            Assert.IsFalse(bank.TryRemove("log", 1));
            Assert.AreEqual(before, bank.Version, "nothing changed");
        }

        [Test]
        public void APieceOfGearIsWorthTheSumOfWhatItDoes()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            int special = 0;
            foreach (var item in database.AllItems.Where(i => i != null && i.IsEquipment))
            {
                double worth = item.RequiredSkillLevel * .001 + GearPerks.Of(item).Sum(p => p.amount * SkillGear.Weight(p.perk));
                Assert.AreEqual(worth, SkillGear.Worth(item), 1e-9, item.Id);
                if (item.GearPerks.Count > 0) special++;
            }
            Assert.Greater(special, 100);
        }

        [Test]
        public void TheKeptListsOfGearHoldEverythingThatFitsInTheSameOrder()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            foreach (string style in new[] { "melee", "ranged", "magic", "defence", "combat", "mining" })
                foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
                    CollectionAssert.AreEqual(database.AllItems.Where(i => i != null && i.IsEquipment && i.Fits(style, slot)).ToList(), database.GearFor(style, slot), $"{style} {slot}");
            Assert.Greater(database.GearFor("melee", EquipmentSlot.Helmet).Count, 5);
            Assert.IsEmpty(database.GearFor(null, EquipmentSlot.Helmet));
        }

        [Test]
        public void ALargeBankShowsEveryChangeOfWhatIsOnScreen()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var page = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Pachari/UI/MainScreen.uxml").Instantiate();
            var view = new BankView(page.Q("bank-view")) { Visible = false };
            var items = new Inventory(400);
            foreach (var item in database.AllItems.Where(i => i != null).Take(200)) items.Add(item.Id, 5);
            view.Bind(items, database);
            view.Visible = true;
            var slots = page.Query(className: "bank-slot").ToList();
            Assert.Greater(slots.Count, 200);
            string newest = items.Slots[199], second = items.Slots[198];
            string Count(int slot) => slots[slot].Q<Label>(className: "bank-slot__count").text;
            Assert.AreEqual("5", Count(0));

            items.Add(newest, 7);
            view.Refresh();
            Assert.AreEqual("12", Count(0));
            Assert.AreEqual("5", Count(1));

            typeof(BankView).GetMethod("OnSlotClicked", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(view, new object[] { 1 }); // a click needs a window
            Assert.IsTrue(slots[1].ClassListContains("bank-slot--selected"));
            Assert.IsFalse(slots[0].ClassListContains("bank-slot--selected"));
            items.Marks.SetLocked(newest, true);
            view.Refresh();
            Assert.AreEqual(DisplayStyle.Flex, slots[0].Q("LOCK").style.display.value);
            Assert.IsNull(slots[1].Q("LOCK"));

            items.TryRemove(newest, 12); // the next one moves up into its slot, without its lock
            view.Refresh();
            Assert.AreEqual(database.FindItem(second).DisplayName, slots[0].Q<Label>(className: "bank-slot__name").text);
            Assert.IsTrue(slots[0].ClassListContains("bank-slot--selected"));
            Assert.AreEqual(DisplayStyle.None, slots[0].Q("LOCK").style.display.value);
            // Far down the list nothing is drawn, though every slot keeps its place.
            Assert.AreEqual(Visibility.Hidden, slots[190].style.visibility.value);
            Assert.AreNotEqual(Visibility.Hidden, slots[0].style.visibility.value);
        }
    }

    /// <summary>The same on the real screen: what changes all the time is only written anew, not built anew.</summary>
    public class SpeedPageTests : PageTests
    {
        [Test]
        public void AnArrowOrAPotionLessKeepsTheGearSlotsAndChangesOnlyTheirNumbers()
        {
            var session = Play(60, true);
            Call("Select", database.Get("ranged"));
            var arrows = database.GearFor("ranged", EquipmentSlot.Ammo).First(i => i.IsAmmo && i.RequiredSkillLevel <= 60 && session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, i));
            var potion = database.HealingItems.First(i => session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, i));
            void Redraw() => typeof(CombatPanel).GetMethod("RefreshState", Hidden).Invoke(Get("combatPanel"), null); // the panel itself waits for the next frame
            Redraw();
            var slots = root.Q("combat-equipment-slots");
            Button Slot(ItemDefinition item) => slots.Query<Button>().ToList().Single(b => ItemHover.MarkedAt(b, out var its) == b && its == item);
            string Number(ItemDefinition item) => Slot(item).Q<Label>(className: "combat-equipment-slot__item--short").text;
            var (arrowSlot, potionSlot) = (Slot(arrows), Slot(potion));

            session.Inventory.Set(arrows.Id, 41);
            session.Inventory.Set(potion.Id, 17);
            Redraw();
            Assert.AreSame(arrowSlot, Slot(arrows));
            Assert.AreSame(potionSlot, Slot(potion));
            Assert.AreEqual("41", Number(arrows));
            Assert.AreEqual("17", Number(potion));
            StringAssert.Contains("41 left", arrowSlot.tooltip);
            StringAssert.Contains("17 in bank", potionSlot.tooltip);
            Assert.AreEqual("17\nin bank", potionSlot.Query<Label>(className: "combat-equipment-slot__item").First().text);

            // The kind is used up: another one is drunk now, and that is another slot.
            session.Inventory.Set(potion.Id, 0);
            Redraw();
            Assert.IsNull(potionSlot.panel);
            Assert.AreEqual(session.Combat.NextPotion == null ? "0" : "500", Number(session.Combat.NextPotion ?? potion));
        }

        /// <summary>
        /// A word and a number that just do not fit beside each other in a gear slot: the slot decides once how they stand. When it went back and forth the whole page was laid out
        /// ten times for every picture, for as long as the number stayed about the same.
        /// </summary>
        [Test]
        public void TheWordAndTheNumberInAGearSlotComeToRest()
        {
            Play(60, true);
            Call("Select", database.Get("ranged"));
            Picture(20);
            foreach (float scale in new[] { .9595f, 1.28f, .72f })
            {
                PixelsPerPoint(scale);
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                box.style.width = box.style.height = 2000;
                root.Q("combat-equipment-slots").Add(box);
                int moved = 0;
                foreach (string word in new[] { "Aetherite", "Silver", "Divine", "Cobalt" })
                    foreach (int number in new[] { 485, 6935, 13564 })
                        for (float wide = 76f; wide < 106f; wide += .7f)
                        {
                            var slot = new VisualElement();
                            slot.AddToClassList("combat-equipment-slot");
                            slot.style.position = Position.Absolute;
                            slot.style.width = wide;
                            slot.style.height = 98.7f;
                            box.Add(slot);
                            var picture = new Image();
                            slot.Add(picture);
                            new GearSlot(slot, picture).Say(word, left: number);
                            slot.Q<Label>(className: "gear-slot__word").RegisterCallback<GeometryChangedEvent>(_ => moved++);
                        }
                for (int i = 0; i < 5; i++) Picture(20);
                Assert.Greater(moved, 0);
                Assert.IsTrue(box.Query<Label>(className: "gear-slot__word").ToList().Any(w => w.resolvedStyle.fontSize < 13f), "no word had to get smaller, so nothing was tried");
                moved = 0;
                for (int i = 0; i < 3; i++) Picture(20);
                Assert.AreEqual(0, moved, $"still going back and forth at {scale}");
                box.RemoveFromHierarchy();
            }
        }

        [Test]
        public void ExperienceDrawsTheRecipeOnceAndNotAtOnce()
        {
            var session = Play(60, true);
            var smithing = database.Get("smithing");
            Call("Select", smithing);
            Set("selectedCraftingRecipe", smithing.Actions.First(a => a != null && a.IsUnlocked(session.Skills)));
            Call("RefreshCraftingPanels");
            var row = root.Q(className: "crafting-item-row");
            session.Skills.AddXp("smithing", 1);
            Assert.IsNotNull(row.panel, "it waits for the next frame, when the bank has changed as well");
            Assert.IsTrue((bool)Get("craftingDirty"));
        }

        [Test]
        public void WhatNextIsSearchedForWhenThereIsRoomForItOrTheGoalsAreOpen()
        {
            Play(60, true);
            bool before = GameSettings.SkillListCollapsed;
            try
            {
                GameSettings.SkillListCollapsed = false;
                Call("ApplySkillListCollapsed");
                Assert.Greater(((System.Collections.ICollection)Get("whatNext")).Count, 0);
                GameSettings.SkillListCollapsed = true;
                Call("ApplySkillListCollapsed");
                var old = Get("whatNext");
                Call("RefreshWhatNext");
                Assert.AreSame(old, Get("whatNext"), "nobody sees it");
                Assert.AreEqual(DisplayStyle.None, ((VisualElement)Get("whatNextBox")).style.display.value);
                Call("SetGoalsOpen", true);
                Assert.AreNotSame(old, Get("whatNext"));
            }
            finally { GameSettings.SkillListCollapsed = before; }
        }
    }
}
