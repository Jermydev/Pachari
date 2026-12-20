using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Trading with a campmate. A row of buttons on the camp screen (one per campmate), and a trade window that opens
    /// over everything when someone asks or is asked: your bank to pick from, both offers side by side, the fee, and
    /// accept. All the rules live in <see cref="TradeSync"/>; this only shows its state and passes on the clicks.
    /// </summary>
    public partial class MainScreenController
    {
        private TradeSync tradeLink;
        private VisualElement tradeRow, tradeWindow, tradeBankList, tradeMineList, tradeTheirList;
        private Label tradeTitle, tradeStatus, tradeFeeLabel, tradeGoldNote, tradeProblem;
        private TextField tradeGoldField;
        private Button tradeAccept, tradeYes, tradeNo, tradeCancel;
        private bool tradeDirty;
        private string tradeBankFilter = "", tradeRowShows;

        private void SetupCampTrade(VisualElement root)
        {
            root.Q("camp-trade-window")?.RemoveFromHierarchy();
            var campView = root.Q("camp-view");
            tradeRow = new VisualElement { name = "camp-trade-row" };
            tradeRow.AddToClassList("camp-trade-row");
            campView?.Q(className: "camp__header")?.parent.Insert(1, tradeRow);

            tradeWindow = new VisualElement { name = "camp-trade-window" };
            tradeWindow.AddToClassList("camp-trade");
            tradeWindow.style.display = DisplayStyle.None;
            var card = new VisualElement { name = "camp-trade-card" };
            card.AddToClassList("camp-trade__card");
            tradeTitle = new Label { enableRichText = false };
            tradeTitle.AddToClassList("camp-trade__title");
            tradeStatus = new Label { enableRichText = false };
            tradeStatus.AddToClassList("camp-trade__status");

            var columns = new VisualElement();
            columns.AddToClassList("camp-trade__columns");
            var bank = Column("YOUR BANK", out tradeBankList);
            var filter = new TextField { value = "" };
            filter.AddToClassList("camp-trade__filter");
            filter.tooltip = "Type to find an item";
            filter.textEdition.placeholder = "Find an item";
            filter.textEdition.hidePlaceholderOnFocus = true;
            filter.RegisterValueChangedCallback(e => { tradeBankFilter = e.newValue ?? ""; RefreshCampTrade(); });
            bank.Insert(1, filter);
            bank.AddToClassList("camp-trade__column--bank");
            var mine = Column("YOU GIVE", out tradeMineList);
            var theirs = Column("THEY GIVE", out tradeTheirList);
            columns.Add(bank); columns.Add(mine); columns.Add(theirs);

            var goldRow = new VisualElement();
            goldRow.AddToClassList("camp-trade__gold");
            var goldLabel = new Label("Gold you give") { name = "camp-trade-gold-label" };
            goldLabel.AddToClassList("camp-trade__gold-label");
            goldRow.Add(goldLabel);
            tradeGoldField = new TextField { value = "0", name = "camp-trade-gold" };
            tradeGoldField.AddToClassList("camp-trade__gold-field");
            tradeGoldField.RegisterCallback<FocusOutEvent>(_ => ApplyTradeGold());
            tradeGoldField.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) ApplyTradeGold(); });
            tradeGoldNote = new Label { enableRichText = false };
            tradeGoldNote.AddToClassList("camp-trade__note");
            goldRow.Add(tradeGoldField);
            goldRow.Add(tradeGoldNote);

            tradeFeeLabel = new Label { enableRichText = false };
            tradeFeeLabel.AddToClassList("camp-trade__note");
            tradeProblem = new Label { enableRichText = false };
            tradeProblem.AddToClassList("camp-trade__problem");
            var buttons = new VisualElement();
            buttons.AddToClassList("camp-trade__buttons");
            tradeYes = new Button(() => tradeLink?.Reply(true)) { text = "Trade" };
            tradeNo = new Button(() => tradeLink?.Reply(false)) { text = "No thanks" };
            tradeAccept = new Button(OnTradeAcceptClicked) { text = "Accept" };
            tradeCancel = new Button(() => tradeLink?.Cancel()) { text = "Cancel trade" };
            foreach (var b in new[] { tradeYes, tradeNo, tradeAccept, tradeCancel })
            {
                b.AddToClassList("button");
                buttons.Add(b);
            }
            tradeAccept.AddToClassList("button--primary");
            tradeYes.AddToClassList("button--primary");

            foreach (var part in new VisualElement[] { tradeTitle, tradeStatus, columns, goldRow, tradeFeeLabel, tradeProblem, buttons })
                card.Add(part);
            tradeWindow.Add(card);
            root.Add(tradeWindow);
            tradeWindow.schedule.Execute(() => { if (tradeDirty) RefreshCampTrade(); }).Every(200);

            static VisualElement Column(string heading, out VisualElement list)
            {
                var column = new VisualElement();
                column.AddToClassList("camp-trade__column");
                var head = new Label(heading);
                head.AddToClassList("camp-trade__heading");
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.AddToClassList("camp-trade__list");
                column.Add(head);
                column.Add(scroll);
                list = scroll;
                return column;
            }
        }

        private void BindCampTrade()
        {
            UnbindCampTrade();
            tradeLink = game != null ? game.Trade : null;
            if (tradeLink == null) return;
            tradeLink.Changed += MarkTradeDirty;
            tradeLink.Notice += OnTradeNotice;
            tradeLink.Completed += OnFeelTradeDone;
            if (currentSession != null)
            {
                currentSession.Inventory.Changed += OnTradeBankChanged;
                currentSession.GoldChanged += OnTradeGoldChanged;
            }
            RefreshCampTrade();
        }

        private void UnbindCampTrade()
        {
            if (tradeLink != null)
            {
                tradeLink.Changed -= MarkTradeDirty;
                tradeLink.Notice -= OnTradeNotice;
                tradeLink.Completed -= OnFeelTradeDone;
            }
            tradeLink = null;
            if (currentSession != null)
            {
                currentSession.Inventory.Changed -= OnTradeBankChanged;
                currentSession.GoldChanged -= OnTradeGoldChanged;
            }
        }

        private void MarkTradeDirty() => tradeDirty = true;
        private void OnTradeBankChanged(string id, long count) { if (tradeLink != null && tradeLink.Stage == TradeStage.Open) tradeDirty = true; }
        private void OnTradeGoldChanged(long gold) { if (tradeLink != null && tradeLink.Stage == TradeStage.Open) tradeDirty = true; }
        private void OnTradeNotice(string text) => ShowNotice(PlainNames(text));

        /// <summary>Other players choose their names: take out the marks that would be read as text tags.</summary>
        private static string PlainNames(string text) => text?.Replace("<", "").Replace(">", "");

        private void ApplyTradeGold()
        {
            if (tradeLink == null || tradeLink.Stage != TradeStage.Open) return;
            if (!long.TryParse(tradeGoldField.value.Replace(",", "").Trim(), out long gold) || gold < 0) gold = tradeLink.Mine.Gold;
            if (gold != tradeLink.Mine.Gold) tradeLink.SetGold(gold);
            tradeDirty = true;
        }

        private void OnTradeAcceptClicked()
        {
            if (tradeLink == null) return;
            if (tradeLink.MyAccepted) tradeLink.Unaccept(); else tradeLink.Accept();
            tradeDirty = true;
        }

        private string TradeItemName(string id) => database?.FindItem(id)?.DisplayName ?? id;

        private void RefreshCampTrade()
        {
            tradeDirty = false;
            if (tradeWindow == null) return;
            RefreshHeldGoods();
            var sync = tradeLink;
            var lobbyMates = sync != null ? sync.Campmates() : new List<LobbyMember>();

            // The buttons on the camp screen. Made anew only when other players are there.
            bool show = sync != null && lobbyMates.Count > 0;
            SetDisplay(tradeRow, show);
            RefreshCampTalk();
            string shows = string.Join("\n", lobbyMates.Select(m => m.Id + " " + m.Name));
            if (show && (shows != tradeRowShows || tradeRow.childCount == 0))
            {
                tradeRowShows = shows;
                tradeRow.Clear();
                var label = new Label("TRADE WITH");
                label.AddToClassList("camp-trade-row__label");
                tradeRow.Add(label);
                foreach (var mate in lobbyMates)
                {
                    ulong id = mate.Id;
                    var button = new Button(() => tradeLink?.Ask(id)) { text = mate.Name, enableRichText = false }; // names come from other players
                    button.AddToClassList("button");
                    tradeRow.Add(button);
                }
            }
            tradeRow.Query<Button>().ForEach(b => b.SetEnabled(show && sync.CanTrade));

            bool open = sync != null && sync.Stage != TradeStage.None;
            SetDisplay(tradeWindow, open);
            if (!open) return;

            var stage = sync.Stage;
            tradeTitle.text = stage == TradeStage.Open ? $"Trade with {sync.PartnerName}" : "Trade";
            SetDisplay(tradeYes, stage == TradeStage.Asked);
            SetDisplay(tradeNo, stage == TradeStage.Asked);
            SetDisplay(tradeAccept, stage == TradeStage.Open);
            SetDisplay(tradeCancel, stage != TradeStage.Asked);
            SetDisplay(tradeFeeLabel, stage == TradeStage.Open);
            SetDisplay(tradeBankList.parent.parent, stage == TradeStage.Open); // the row of three columns
            SetDisplay(tradeProblem, stage == TradeStage.Open);
            tradeWindow.Q("camp-trade-card").EnableInClassList("camp-trade__card--small", stage != TradeStage.Open);
            SetDisplay(tradeGoldField.parent, stage == TradeStage.Open);
            if (stage == TradeStage.Asking) { tradeStatus.text = $"Waiting for {sync.PartnerName} to answer..."; return; }
            if (stage == TradeStage.Asked) { tradeStatus.text = $"{sync.PartnerName} wants to trade with you."; return; }

            tradeStatus.text = sync.Locked
                ? (sync.TheirAccepted ? "Both accepted. Finishing..." : $"You accepted. Waiting for {sync.PartnerName}.")
                : sync.TheirAccepted ? $"{sync.PartnerName} has accepted. Look it over, then accept." : "Pick what to give. Both of you must accept.";
            bool locked = sync.Locked;

            FillBank(sync, locked);
            FillOffer(tradeMineList, sync.Mine, true, locked);
            FillOffer(tradeTheirList, sync.Theirs, false, locked);

            tradeGoldField.SetEnabled(!locked);
            if (!tradeGoldField.focusController?.focusedElement?.Equals(tradeGoldField) ?? true) tradeGoldField.SetValueWithoutNotify(sync.Mine.Gold.ToString());
            tradeGoldNote.text = $"{sync.PartnerName} gives {sync.Theirs.Gold:N0} gold";
            long fee = sync.FeePreview;
            tradeFeeLabel.text = fee > 0
                ? $"Fee for what you get: {fee:N0} gold, paid by you. You have {currentSession?.Gold ?? 0:N0}."
                : "No fee when you only get gold.";
            long theirFee = sync.TheirFeePreview;
            if (theirFee > 0) tradeFeeLabel.text += $" {sync.PartnerName} pays {theirFee:N0} gold for what you give.";
            tradeAccept.text = sync.MyAccepted ? "Take back" : "Accept";
            tradeAccept.SetEnabled(sync.MyAccepted || sync.WhyNotAccept() == null);
            string why = sync.MyAccepted ? null : sync.WhyNotAccept();
            tradeAccept.tooltip = why ?? "";
            tradeProblem.text = why ?? " "; // said in words, not only when hovering
            tradeProblem.style.visibility = why != null ? Visibility.Visible : Visibility.Hidden; // keeps its room, so the buttons do not move under the mouse
        }

        /// <summary>One row in the trade window. It stays the same while its item does, so a click is never lost to a redraw.</summary>
        private sealed class TradeLine
        {
            public string Id; // empty: gold
            public VisualElement Root;
            public Label Text;
            public readonly List<(Button button, long step)> Give = new();
            public Button Remove;
        }

        private const long GiveAll = 0;
        private static readonly (string text, long step)[] GiveSteps = { ("+1", 1), ("+10", 10), ("+100", 100), ("All", GiveAll) };
        private readonly List<TradeLine> tradeBankLines = new(), tradeMineLines = new(), tradeTheirLines = new();

        private void FillBank(TradeSync sync, bool locked)
        {
            string filter = tradeBankFilter.Trim();
            var rows = currentSession == null ? new List<(string id, string name, long count)>() : currentSession.Inventory.All
                .Where(p => p.Value > 0 && database?.FindItem(p.Key) != null)
                .Select(p => (id: p.Key, name: TradeItemName(p.Key), count: p.Value))
                .Where(r => filter.Length == 0 || r.name.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(r => r.name)
                .Take(120).ToList();
            KeepLines(tradeBankList, tradeBankLines, rows.Select(r => r.id).ToList(), line =>
            {
                foreach (var (text, step) in GiveSteps)
                {
                    var button = TradeSmall(text, () => GiveMore(line.Id, step));
                    line.Give.Add((button, step));
                    line.Root.Add(button);
                }
            });
            for (int i = 0; i < rows.Count; i++)
            {
                var (id, name, count) = rows[i];
                var line = tradeBankLines[i];
                bool itemLocked = TradeRules.IsItemLocked(currentSession, id); // locked in the bank: cannot be given
                line.Text.text = itemLocked ? $"{name}  x{count:N0}  (locked)" : $"{name}  x{count:N0}";
                line.Root.EnableInClassList("camp-trade__row--locked", itemLocked);
                foreach (var (button, step) in line.Give) button.SetEnabled(!locked && !itemLocked && count >= step);
            }
        }

        private void GiveMore(string id, long step)
        {
            if (tradeLink == null || currentSession == null) return;
            long given = tradeLink.Mine.Items.TryGetValue(id, out long n) ? n : 0;
            tradeLink.SetItem(id, given + (step == GiveAll ? currentSession.Inventory.Count(id) : step));
        }

        private void FillOffer(VisualElement list, TradeOffer offer, bool editable, bool locked)
        {
            var lines = editable ? tradeMineLines : tradeTheirLines;
            var ids = offer.Items.Keys.ToList();
            if (offer.Gold > 0) ids.Insert(0, "");
            KeepLines(list, lines, ids, line =>
            {
                if (!editable || line.Id.Length == 0) return;
                line.Remove = TradeSmall("Remove", () => tradeLink?.SetItem(line.Id, 0));
                line.Root.Add(line.Remove);
            });
            foreach (var line in lines)
            {
                line.Text.text = line.Id.Length == 0 ? $"Gold  {offer.Gold:N0}" : $"{TradeItemName(line.Id)}  x{offer.Items[line.Id]:N0}";
                line.Remove?.SetEnabled(!locked);
            }
            if (ids.Count > 0 || list.Q("camp-trade-empty") != null) return;
            var empty = new Label("Nothing yet") { name = "camp-trade-empty" };
            empty.AddToClassList("camp-trade__empty");
            list.Add(empty);
        }

        // Makes the rows anew only when there are other items than before.
        private void KeepLines(VisualElement list, List<TradeLine> lines, List<string> ids, System.Action<TradeLine> addButtons)
        {
            if (lines.Select(l => l.Id).SequenceEqual(ids) && (lines.Count == 0 || lines[0].Root.panel != null)) return;
            list.Clear();
            lines.Clear();
            foreach (string id in ids)
            {
                var line = new TradeLine { Id = id, Root = new VisualElement(), Text = new Label() };
                line.Root.AddToClassList("camp-trade__row");
                line.Text.AddToClassList("camp-trade__row-text");
                var icon = new Image { image = database?.FindItem(id)?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("camp-trade__row-icon");
                icon.EnableInClassList("camp-trade__row-icon--gold", id.Length == 0);
                GearLook.Mark(line.Root, database?.FindItem(id));
                RegisterItemTooltip(line.Root, database?.FindItem(id)); // what it does and is worth, before saying yes
                line.Root.Add(icon);
                line.Root.Add(line.Text);
                addButtons(line);
                lines.Add(line);
                list.Add(line.Root);
            }
        }

        private static Button TradeSmall(string text, System.Action action)
        {
            var button = new Button(action) { text = text };
            button.AddToClassList("button");
            button.AddToClassList("camp-trade__small");
            return button;
        }
    }
}
