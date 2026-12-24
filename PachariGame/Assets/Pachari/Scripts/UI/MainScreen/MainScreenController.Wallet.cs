using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The gold in the header, and the meals and brews that work now.</summary>
    public partial class MainScreenController
    {
        private void OnGoldChanged(long amount)
        {
            RefreshGold();
            RefreshGoldShopIfNeeded();
            if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
        }

        // One brew works at a time: another one takes its place, so the player is asked first.
        private bool Drink(GameSession session, Brew brew)
        {
            if (session.BrewLostBy(brew) is not { } lost) return DrinkNow(session, brew);
            string name = database.FindItem(brew.ItemId).DisplayName, old = database.FindItem(lost.brew.ItemId).DisplayName;
            AskFirst($"Drink {name} instead of {old}?", $"Only one brew for {(brew.IsForFights ? "fights" : "work")} works at a time. Your {old} still has {WillLast.Format(TimeSpan.FromSeconds(lost.seconds))}. That time would be lost.",
                "Keep it", $"Drink {name}", () => DrinkNow(session, brew));
            return false;
        }

        private bool DrinkNow(GameSession session, Brew brew)
        {
            if (session.DrinkBrew(brew.ItemId)) return true;
            ShowNotice($"You drank {ActiveBrews.MostBottles} bottles of it already. Drink more when one of them has worn off.", false);
            return false;
        }

        // The meal and the brews that work, one line each.
        private string BuffSummary(GameSession session)
        {
            var lines = new[] { session.FoodBuffRemainingSeconds > 0 ? session.FoodBuffSummary(database) : "", session.BrewSummary(true), session.BrewSummary(false) }.Where(l => l.Length > 0).ToList();
            return lines.Count > 0 ? string.Join("\n", lines) : session.FoodBuffSummary(database);
        }

        private void OnFoodBuffChanged()
        {
            bank?.RefreshFoodBuffStatus();
            RefreshCraftingPanels();
        }

        private void RefreshGold()
        {
            if (goldBalance == null || currentSession == null) return;
            long gold = currentSession.Gold;
            if (goldCounter != null) goldCounter.Set(gold, GameSettings.ScreenEffects);
            else goldBalance.text = WalletAmount(gold);
            // The exact amount on hover once the wallet shortens it.
            goldBalance.parent.parent.tooltip = gold >= WalletShortFrom ? $"{gold:N0} gold" : "";
        }

        // The wallet shows the full amount up to 99,999,999; past that it shortens (123.4M, 4.56B) so
        // the header never runs out of room.
        private const long WalletShortFrom = 100_000_000;

        private static string WalletAmount(long gold)
        {
            if (gold < WalletShortFrom) return gold.ToString("N0");
            if (gold < 1_000_000_000L) return (gold / 1e6).ToString("0.#") + "M";
            if (gold < 1_000_000_000_000L) return (gold / 1e9).ToString(gold < 10_000_000_000L ? "0.##" : "0.#") + "B";
            if (gold < 1_000_000_000_000_000L) return (gold / 1e12).ToString("0.##") + "T";
            return (gold / 1e15).ToString("0.#") + "Q";
        }
    }
}
