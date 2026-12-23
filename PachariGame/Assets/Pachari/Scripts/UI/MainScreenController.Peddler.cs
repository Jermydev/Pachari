using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The Gloam Peddler: his button in the top bar, the message that he is here, and his window. The button is lit and counts
    /// down for as long as he stays, so the way back to him is on every page. The message is said once a visit, in the free part
    /// of the top bar beside his button: there it covers nothing. Without room for it a short line tells of him.
    /// </summary>
    public partial class MainScreenController
    {
        private const float PeddlerLookSeconds = .25f, PeddlerCallSeconds = 20f, PeddlerCallSeen = 3f, PeddlerCallWait = 2f, PeddlerCallMost = 330f, PeddlerCallLeast = 200f, PeddlerCallGap = 8f;

        private VisualElement peddlerRow;
        private Label peddlerRowCount, peddlerCallTitle, peddlerCallNote;
        private float peddlerTimer, peddlerCallLeft; // how long the message still stays, counted only while it can be seen
        private float peddlerClearFor;   // how long no window and no beginner tip has asked for the player's eyes
        private bool peddlerIsNew;       // he has not been looked at yet: his button goes up and down in light
        private bool peddlerSinceBefore; // the visit was going on when the profile was opened
        private string peddlerReply;     // what he said to the last purchase, until his window opens again
        private readonly List<(TravelingMerchantOffer offer, Label stock, Button buy)> peddlerRows = new();

        private bool IsPeddlerHere => currentSession?.Merchant.IsPresent == true;
        private bool IsPeddlerCallOpen => merchantToast?.style.display == DisplayStyle.Flex;
        private bool IsPeddlerOpen => merchantModal?.style.display == DisplayStyle.Flex;

        private VisualElement CreatePeddlerRow()
        {
            peddlerRow = CreateNavRow("G", "badge--peddler", "Peddler", merchantPortraitTexture, out peddlerRowCount);
            peddlerRow.AddToClassList("nav-half");
            peddlerRow.AddToClassList("nav-peddler");
            // Hood and shoulders only: the whole figure is too small to know at this size.
            if (peddlerRow.Q<Image>(className: "nav-tile__icon") is { } icon) icon.uv = new Rect(.283f, .681f, .479f, .319f);
            peddlerRow.RegisterCallback<ClickEvent>(_ => ShowMerchant());
            RefreshPeddlerRow();
            return peddlerRow;
        }

        private void SetupPeddler(VisualElement root)
        {
            peddlerRows.Clear(); // a new screen has an empty window
            merchantGoods?.Clear();
            peddlerCallTitle = root.Q<Label>("merchant-toast-title");
            peddlerCallNote = root.Q<Label>("merchant-toast-note");
            if (merchantPortrait != null) merchantPortrait.uv = new Rect(.09f, .362f, .8f, .638f); // to the knees
            // It stands in the top bar, which is part of the main screen.
            if (merchantToast != null) mainScreen?.Add(merchantToast);
        }

        /// <summary>A profile was opened. A visit that is still going on is told too, unless the player has heard of it.</summary>
        private void MeetPeddler()
        {
            wasMerchantPresent = false;
            ForgetPeddlerCall();
            SetDisplay(merchantModal, false);
            if (!IsPeddlerHere) return;
            wasMerchantPresent = true;
            if (!PeddlerTold.Knows(currentSession.ProfileName, currentSession.Merchant.SecondsRemaining)) CallPeddler(sinceBefore: true);
        }

        private void ForgetPeddlerCall()
        {
            peddlerCallLeft = 0;
            peddlerIsNew = false;
            SetDisplay(merchantToast, false);
        }

        private void CallPeddler(bool sinceBefore)
        {
            peddlerSinceBefore = sinceBefore;
            peddlerCallLeft = PeddlerCallSeconds;
            peddlerIsNew = true;
            notifications.AddEvent(PeddlerWords.Arrival(currentSession.Merchant, sinceBefore), DateTime.Now);
        }

        private void SummonMerchant()
        {
            if (currentSession?.Merchant == null) return;
            currentSession.Merchant.ForceAppear();
            CallPeddler(sinceBefore: false); // he may have been here already, and then nothing changed
            RefreshMerchantView();
        }

        private void OnMerchantChanged()
        {
            bool present = IsPeddlerHere;
            if (present && !wasMerchantPresent) CallPeddler(sinceBefore: false);
            else if (!present) ForgetPeddlerCall();
            wasMerchantPresent = present;
            RefreshPeddlerRow();
            RefreshMerchantView();
        }

        private void TickPeddler(float deltaSeconds)
        {
            peddlerTimer += deltaSeconds;
            if (currentSession == null || peddlerTimer < PeddlerLookSeconds) return;
            float passed = peddlerTimer;
            peddlerTimer = 0;
            RefreshPeddlerRow();
            RefreshMerchantCountdown();
            TickPeddlerCall(passed);
        }

        private void TickPeddlerCall(float passed)
        {
            if (peddlerCallLeft <= 0 || merchantToast == null) return;
            bool wasOpen = IsPeddlerCallOpen;
            // Not beside a window or a beginner tip, nor for a moment between two of them. Once it was there long enough to read
            // it does not come back.
            bool busy = IsWindowOpen() || IsShown(guideBox);
            peddlerClearFor = busy ? 0 : peddlerClearFor + passed;
            if (busy || !wasOpen && peddlerClearFor < PeddlerCallWait)
            {
                SetDisplay(merchantToast, false);
                if (peddlerCallLeft <= PeddlerCallSeconds - PeddlerCallSeen) peddlerCallLeft = 0;
                return;
            }
            if (PeddlerSpot() is not { } spot)
            {
                if (!wasOpen) ShowNotice($"{PeddlerWords.Arrival(currentSession.Merchant, peddlerSinceBefore)}. {PeddlerWords.Stay(currentSession.Merchant)}", listed: false);
                if (!wasOpen) TellPeddler();
                peddlerCallLeft = 0;
                SetDisplay(merchantToast, false);
                return;
            }

            merchantToast.style.left = spot.x;
            merchantToast.style.top = spot.y;
            merchantToast.style.width = spot.width;
            merchantToast.style.height = spot.height;
            if (peddlerCallTitle != null) peddlerCallTitle.text = PeddlerWords.Arrival(currentSession.Merchant, peddlerSinceBefore);
            if (peddlerCallNote != null) peddlerCallNote.text = PeddlerWords.Invitation(currentSession.Merchant);
            if (!wasOpen)
            {
                TellPeddler();
                SetDisplay(merchantToast, true);
                merchantToast.BringToFront();
            }
            PlaceNotice();
            peddlerCallLeft -= passed;
            if (peddlerCallLeft <= 0) SetDisplay(merchantToast, false); // his button stays lit
        }

        // Beside his button, as far as the top bar is free. Null without room.
        private Rect? PeddlerSpot()
        {
            if (phoneLayout || FreePartOfTopBar() is not { } free || free.width < PeddlerCallLeast + PeddlerCallGap * 2) return null;
            return new Rect(free.x + PeddlerCallGap, free.y + PeddlerCallGap, Mathf.Min(PeddlerCallMost, free.width - PeddlerCallGap * 2), free.height - PeddlerCallGap * 2);
        }

        private void TellPeddler()
        {
            if (!PeddlerTold.Knows(currentSession.ProfileName, currentSession.Merchant.SecondsRemaining)) SoundEffects.PlayCue(Cue.TradeAsked); // once, also when a window came in between
            PeddlerTold.Tell(currentSession.ProfileName, currentSession.Merchant.SecondsRemaining);
        }

        private void RefreshPeddlerRow()
        {
            if (peddlerRow == null) return;
            bool here = IsPeddlerHere;
            peddlerRow.EnableInClassList("nav-peddler--away", !here);
            peddlerRow.EnableInClassList("nav-peddler--here", here);
            // Without "Screen effects" the light stays on instead of going up and down.
            peddlerRow.EnableInClassList("nav-peddler--new", here && peddlerIsNew && (!GameSettings.ScreenEffects || Mathf.FloorToInt(Time.unscaledTime / GlowSeconds) % 2 == 0));
            string left = here ? PeddlerWords.Clock(currentSession.Merchant.SecondsRemaining) : "";
            if (peddlerRowCount.text == left) return;
            peddlerRowCount.text = left;
            SetDisplay(peddlerRowCount, here);
            peddlerRowCount.EnableInClassList("nav-tile__count--ready", here);
        }

        // His window ------------------------------------------------------------------------------

        /// <summary>Also opens while he is away: then it says when he comes.</summary>
        private void ShowMerchant()
        {
            if (currentSession == null) return;
            ForgetPeddlerCall();
            peddlerReply = null;
            SetDisplay(merchantModal, true);
            RefreshMerchantView();
        }

        /// <summary>Only the window closes. He stays until his time is up.</summary>
        private void CloseMerchant() => SetDisplay(merchantModal, false);

        private void RefreshMerchantView()
        {
            var merchant = currentSession?.Merchant;
            bool present = merchant?.IsPresent == true;
            bool shopOpen = shopView != null && shopView.style.display == DisplayStyle.Flex;
            if (shopMerchantButton != null) SetDisplay(shopMerchantButton, present && shopOpen);
            if (!IsPeddlerOpen) return;
            SetDisplay(merchantGoods, present);
            RefreshMerchantCountdown();
            if (merchantGold != null) merchantGold.text = currentSession.Gold.ToString("N0");
            if (merchantStatus != null) merchantStatus.text = !present ? PeddlerWords.OnTheRoad
                : peddlerReply ?? LaterTexts.Or(LaterTexts.Peddler, "He brings different wares every time, now and then a rare piece, and very rarely a legendary one.", currentSession.Quests);
            if (!present || merchantGoods == null) return;
            // The same rows as long as he has the same wares: the bank changes all the time while one works, and a click or the
            // place of the keyboard and controller would be lost with a new button.
            if (!peddlerRows.Select(r => r.offer).SequenceEqual(merchant.Offers))
            {
                merchantGoods.Clear();
                peddlerRows.Clear();
                foreach (var offer in merchant.Offers) merchantGoods.Add(MerchantOfferRow(offer));
            }
            foreach (var row in peddlerRows) RefreshMerchantOffer(row.offer, row.stock, row.buy);
        }

        private VisualElement MerchantOfferRow(TravelingMerchantOffer offer)
        {
            var row = new VisualElement();
            row.AddToClassList("merchant-offer");
            var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("merchant-offer__icon");
            var body = new VisualElement();
            body.AddToClassList("merchant-offer__body");
            var name = new Label(offer.Item.DisplayName);
            name.AddToClassList("merchant-offer__name");
            var rarity = new Label(offer.Rarity);
            rarity.AddToClassList("merchant-offer__rarity");
            GearLook.Mark(row, offer.Item);
            var detail = new Label(offer.Item.GearRarity != GearRarity.None ? $"{offer.Detail} · {GearLook.Effects(offer.Item)}" : offer.Detail);
            detail.AddToClassList("merchant-offer__detail");
            var stock = new Label();
            stock.AddToClassList("merchant-offer__stock");
            body.Add(name);
            body.Add(rarity);
            body.Add(detail);
            body.Add(stock);
            var buy = new Button(() => BuyMerchantOffer(offer.Item.Id));
            buy.AddToClassList("button");
            buy.AddToClassList("button--primary");
            buy.AddToClassList("merchant-offer__buy");
            row.Add(icon);
            row.Add(body);
            row.Add(buy);
            RegisterItemTooltip(row, offer.Item);
            peddlerRows.Add((offer, stock, buy));
            return row;
        }

        private void RefreshMerchantOffer(TravelingMerchantOffer offer, Label stock, Button buy)
        {
            bool owned = offer.Item.IsEquipment && (inventory.Count(offer.Item.Id) > 0 || equipment.All.Any(entry => entry.itemId == offer.Item.Id));
            bool bankCanAdd = inventory.CanAdd(offer.Item.Id);
            bool canBuy = offer.StockRemaining > 0 && !owned && currentSession.Gold >= offer.GoldCost && bankCanAdd;
            stock.text = offer.StockRemaining > 0 ? $"IN STOCK · {offer.StockRemaining} REMAINING" : "SOLD OUT";
            buy.text = offer.StockRemaining <= 0 ? "Sold out" : owned ? "Owned" : !bankCanAdd ? "Bank full" : $"Buy · {offer.GoldCost:N0} gold";
            Allow(buy, canBuy ? null : offer.StockRemaining <= 0 ? "The peddler has none left." : owned ? "You already have this." : !bankCanAdd ? "Your bank is full. Sell something first." : GoldShort(offer.GoldCost));
        }

        private void RefreshMerchantCountdown()
        {
            if (merchantCountdown == null || currentSession == null || !IsPeddlerOpen) return;
            var merchant = currentSession.Merchant;
            merchantCountdown.text = merchant.IsPresent ? $"LEAVES IN {PeddlerWords.Clock(merchant.SecondsRemaining)}" : PeddlerWords.Coming(merchant.SecondsUntilArrival);
        }

        private void BuyMerchantOffer(string itemId)
        {
            if (currentSession == null) return;
            bool bought = currentSession.Merchant.TryPurchase(itemId, currentSession);
            peddlerReply = bought ? "A fine choice. Your goods have been sent to the bank." : "That did not work. Check your gold, your bank space and what he has left.";
            RefreshMerchantView();
        }
    }
}
