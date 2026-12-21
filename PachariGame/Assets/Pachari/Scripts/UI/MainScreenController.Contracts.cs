using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Garrick Thorn's window: the job the player is on or three to choose from, and what he gives for contract marks.</summary>
    public partial class MainScreenController
    {
        private const string GarrickPicture = "Pachari/Contracts/garrick_thorn", MarkPicture = "Pachari/Contracts/contract_mark";
        private VisualElement contractsBody;
        private bool contractsShop, contractsGiveBackAsked;
        private Button garrickButton;
        private Label garrickNote, contractCount;
        private VisualElement contractFill;
        private GameSession contractsSession;

        private void SetupContracts(VisualElement root)
        {
            var town = root.Q("town-view");
            if (town == null) return;
            town.Q("town-garrick")?.RemoveFromHierarchy();
            garrickButton = new Button(() => ShowContracts()) { name = "town-garrick", tooltip = "The monster hunter gives jobs and rewards" };
            garrickButton.AddToClassList("button");
            garrickButton.AddToClassList("garrick-card");
            garrickButton.Add(ContractImage(GarrickPicture, "garrick-card__picture"));
            var words = Div("garrick-card__words");
            words.pickingMode = PickingMode.Ignore;
            words.Add(Words($"{Contracts.HunterName}, monster hunter", "garrick-card__name"));
            words.Add(garrickNote = Words("", "garrick-card__note"));
            garrickButton.Add(words);
            garrickButton.RegisterCallback<GeometryChangedEvent>(_ => this.town?.PlaceHunter()); // it is wider when he says more
            town.Add(garrickButton);
        }

        private void BindContracts(GameSession session)
        {
            contractsSession = session;
            session.Contracts.Changed += OnContractsChanged;
            session.Contracts.Counted += OnContractCounted;
            session.Contracts.Finished += OnContractFinished;
            if (combatPanel != null) combatPanel.ContractLine = ContractLine;
            RefreshGarrick();
        }

        private void UnbindContracts()
        {
            if (contractsSession == null) return;
            contractsSession.Contracts.Changed -= OnContractsChanged;
            contractsSession.Contracts.Counted -= OnContractCounted;
            contractsSession.Contracts.Finished -= OnContractFinished;
            contractsSession = null;
        }

        private void OnContractsChanged()
        {
            RefreshGarrick();
            if (IsContractsOpen) DrawContracts();
        }

        // Only the numbers: drawing the window again could swallow a click.
        private void OnContractCounted()
        {
            RefreshGarrick();
            if (IsContractsOpen && contractCount?.panel != null && currentSession.Contracts.Current is { } job) ShowContractCount(job);
        }

        private void ShowContractCount(Contract job)
        {
            contractFill.style.width = Length.Percent(100f * job.Progress / job.Goal);
            contractCount.text = $"{job.Progress:N0} of {job.Goal:N0}";
        }

        private void OnContractFinished(Contract job)
        {
            SoundEffects.PlayCue(Cue.QuestDone);
            ShowNotice(currentSession.Contracts.LastMessage);
        }

        private bool IsContractsOpen => IsFightWindowOpen && contractsBody?.panel != null;

        private void RefreshGarrick()
        {
            if (garrickNote == null || currentSession == null) return;
            var contracts = currentSession.Contracts;
            garrickNote.text = !contracts.IsOpen ? $"Has work from fighting level {Contracts.MinimumLevel}"
                : contracts.Current is { } job ? $"{job.Progress:N0} of {job.Goal:N0} × {contracts.EnemyOf(job)?.DisplayName}" : "Has new contracts for you";
        }

        /// <summary>The line under a fight that counts for the contract, or empty.</summary>
        private string ContractLine(string enemyId) =>
            currentSession?.Contracts.Current is { } job && job.EnemyId == enemyId ? $"Contract: {job.Progress:N0} of {job.Goal:N0}" : "";

        private void ShowContracts() => ShowContracts(false);

        private void ShowContracts(bool shop)
        {
            if (uiRoot == null || currentSession == null) return;
            contractsShop = shop;
            contractsGiveBackAsked = false;
            var panel = OpenFightWindow("contracts-window", "Contracts", "hunting");
            panel.Add(contractsBody = Div("contracts"));
            DrawContracts();
        }

        private void DrawContracts()
        {
            var contracts = currentSession.Contracts;
            contracts.Look(); // a job that ends while the window is open makes room for three new ones
            string focused = (contractsBody.panel?.focusController.focusedElement as VisualElement)?.name;
            contractsBody.Clear();

            var top = Div("contracts__top");
            top.Add(ContractImage(GarrickPicture, "contracts__garrick"));
            var talk = Div("contracts__talk");
            talk.Add(Words(Contracts.HunterName, "contracts__name"));
            talk.Add(Words(GarrickSays(contracts), "contracts__says"));
            top.Add(talk);
            var purse = Div("contracts__purse");
            purse.tooltip = "Contract marks. You get them for finished contracts.";
            purse.Add(ContractImage(MarkPicture, "contracts__mark"));
            purse.Add(Words($"{contracts.Marks:N0} marks", "contracts__marks"));
            top.Add(purse);
            contractsBody.Add(top);

            var tabs = Div("fights-tabs");
            foreach (bool shop in new[] { false, true })
            {
                bool chosen = shop;
                var tab = SmallButton(shop ? "Rewards" : "Contracts", () => { contractsShop = chosen; contractsGiveBackAsked = false; DrawContracts(); });
                tab.name = shop ? "contracts-shop" : "contracts-jobs";
                tab.EnableInClassList("records-selected", shop == contractsShop);
                tabs.Add(tab);
            }
            contractsBody.Add(tabs);

            if (contractsShop) DrawContractShop(contracts);
            else if (!contracts.IsOpen) contractsBody.Add(Words($"Reach level {Contracts.MinimumLevel} in Melee, Ranged or Magic first.", "contracts__closed"));
            else if (contracts.Current != null) DrawContractNow(contracts, contracts.Current);
            else DrawContractOffers(contracts);

            // A redraw must not take the place of a keyboard or controller player away.
            if (!string.IsNullOrEmpty(focused)) (contractsBody.Q<Button>(focused) is { enabledSelf: true } same ? same : contractsBody.Q<Button>(contractsShop ? "contracts-shop" : "contracts-jobs"))?.Focus();
        }

        private string GarrickSays(Contracts contracts) =>
            contractsShop ? "Marks buy these. Gold does not."
            : !contracts.IsOpen ? "Come back when you can handle a weapon."
            : contracts.LastMessage.Length > 0 ? contracts.LastMessage
            : contracts.Current != null ? "Every one you beat counts, also while the game is closed."
            : LaterTexts.Or(LaterTexts.Garrick, "Pick one. There is no hurry, and I pay as soon as it is done.", currentSession.Quests);

        private void DrawContractOffers(Contracts contracts)
        {
            var cards = Div("contracts__cards");
            int number = 0;
            foreach (var offer in contracts.Offered.ToList())
            {
                var job = offer;
                var enemy = contracts.EnemyOf(job);
                var card = Div("contract-card");
                card.Add(ContractImage(enemy.Icon, "contract-card__picture"));
                card.Add(Words($"Defeat {job.Goal:N0} × {enemy.DisplayName}", "contract-card__name"));
                card.Add(Words($"Level {enemy.Level}, {contracts.AreaOf(job).DisplayName}", "contract-card__text"));
                card.Add(Words($"About {AboutTime(contracts.HoursLeft(job))} of fighting", "contract-card__text"));
                if (contracts.IsRisky(job)) card.Add(Words(ContractRisk, "contract-card__text", "contract-card__risk"));
                AddContractPay(card, job);
                var take = new Button(() => { contracts.Take(job); contractsBody.Q<Button>("contract-go")?.Focus(); }) { text = "Take it", name = $"contract-take-{++number}" };
                take.AddToClassList("button");
                take.AddToClassList("button--primary");
                card.Add(take);
                cards.Add(card);
            }
            contractsBody.Add(cards);
            var foot = Div("specials__foot");
            foot.Add(Words("One contract at a time.", "specials__hint"));
            var other = SmallButton($"Show three others · {contracts.RerollCost:N0} gold", () => contracts.Reroll());
            other.name = "contracts-others";
            Allow(other, GoldShort(contracts.RerollCost));
            foot.Add(other);
            contractsBody.Add(foot);
        }

        private void DrawContractNow(Contracts contracts, Contract job)
        {
            var enemy = contracts.EnemyOf(job);
            var card = Div("contract-now");
            card.Add(ContractImage(enemy.Icon, "contract-now__picture"));
            var words = Div("contract-now__words");
            words.Add(Words($"Defeat {job.Goal:N0} × {enemy.DisplayName}", "contract-card__name"));
            words.Add(Words($"Level {enemy.Level}, {contracts.AreaOf(job).DisplayName}", "contract-card__text"));
            var bar = Div("contract-now__bar");
            bar.Add(contractFill = Div("contract-now__fill"));
            bar.Add(contractCount = Words("", "contract-now__count"));
            ShowContractCount(job);
            words.Add(bar);
            words.Add(Words($"About {AboutTime(contracts.HoursLeft(job))} of fighting left", "contract-card__text"));
            if (contracts.IsRisky(job)) words.Add(Words(ContractRisk, "contract-card__text", "contract-card__risk"));
            AddContractPay(words, job);
            card.Add(words);
            contractsBody.Add(card);

            var foot = Div("specials__foot");
            var back = SmallButton(contractsGiveBackAsked ? "Click again: what you did is lost" : "Give it back", () =>
            {
                if (!contractsGiveBackAsked && job.Progress > 0) { contractsGiveBackAsked = true; DrawContracts(); return; }
                contractsGiveBackAsked = false;
                contracts.GiveBack();
            });
            back.name = "contract-back";
            foot.Add(back);
            var go = new Button(() => { OpenFound(new SearchEntry { Group = SearchGroup.Areas, Id = contracts.AreaOf(job).Id, Name = contracts.AreaOf(job).DisplayName }); PointOut(uiRoot, enemy.DisplayName); }) { text = $"Go to {contracts.AreaOf(job).DisplayName}", name = "contract-go" };
            go.AddToClassList("button");
            go.AddToClassList("button--primary");
            foot.Add(go);
            contractsBody.Add(foot);
        }

        private const string ContractRisk = "One blow can take all your health there: your armor is far too weak";

        private static void AddContractPay(VisualElement parent, Contract job)
        {
            var pay = Div("contract-pay");
            pay.Add(Words($"+{job.Gold:N0} gold", "contract-pay__part"));
            pay.Add(Words($"+{job.Xp:N0} XP", "contract-pay__part"));
            var marks = Div("contract-pay__marks");
            marks.Add(ContractImage(MarkPicture, "contract-pay__mark"));
            marks.Add(Words($"+{job.Marks:N0}", "contract-pay__part"));
            marks.tooltip = $"{job.Marks:N0} contract marks";
            pay.Add(marks);
            parent.Add(pay);
        }

        private void DrawContractShop(Contracts contracts)
        {
            var grid = new ScrollView { name = "contract-goods" };
            grid.AddToClassList("contract-goods");
            foreach (var sold in Contracts.Goods)
            {
                var good = sold;
                var tile = Div("contract-good");
                tile.EnableInClassList("contract-good--yours", contracts.Owns(good));
                tile.Add(GoodPicture(contracts, good));
                var words = Div("contract-good__words");
                words.Add(Words(contracts.NameOf(good), "contract-good__name"));
                words.Add(Words(contracts.TextOf(good), "contract-good__text"));
                tile.Add(words);
                string whyNot = contracts.WhyNot(good);
                var buy = new Button(() => BuyContractGood(good)) { name = "contract-buy-" + good.Id, text = contracts.Owns(good) ? "Yours" : $"{good.Price:N0} marks" };
                buy.AddToClassList("button");
                buy.AddToClassList("contract-good__buy");
                Allow(buy, whyNot.Length > 0 ? whyNot : null, $"Buy it for {good.Price:N0} marks");
                tile.Add(buy);
                grid.Add(tile);
            }
            contractsBody.Add(grid);
        }

        private void BuyContractGood(ContractGood good)
        {
            if (!currentSession.Contracts.Buy(good)) return;
            SoundEffects.PlayCue(Cue.Buy);
            ShowNotice($"You got: {currentSession.Contracts.NameOf(good)}");
            RefreshCamp();
        }

        private VisualElement GoodPicture(Contracts contracts, ContractGood good)
        {
            if (Wardrobe.Find(good.Id) is { } look)
            {
                if (!look.IsDye) return ContractImage(LookArt.Outfit(look.Id), "contract-good__picture");
                var swatch = Div("outfits__swatch", "contract-good__swatch");
                swatch.style.backgroundColor = LookArt.Tint(look);
                return swatch;
            }
            if (contracts.ItemOf(good) is { } item)
            {
                var picture = ContractImage(item.Icon, "contract-good__picture");
                return picture;
            }
            if (good.Id == Contracts.SecondSet) return ContractImage(SpecialAttacks.Of("melee")[0].Picture, "contract-good__picture");
            // The Golden Eyes: an enemy as it looks when it is golden.
            var golden = ContractImage(database.CombatAreas[0].Enemies[0].Icon, "contract-good__picture");
            golden.tintColor = CombatPanel.GoldenTint;
            return golden;
        }

        private static Image ContractImage(string path, string style) => ContractImage(Resources.Load<Texture2D>(path), style);
        private static Image ContractImage(Texture2D texture, string style)
        {
            var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList(style);
            return image;
        }

        /// <summary>"35 minutes", "1 hour 20 minutes": rounded to five minutes, for a guess.</summary>
        internal static string AboutTime(double hours)
        {
            int minutes = Math.Max(5, (int)Math.Round(hours * 60 / 5) * 5);
            string rest = minutes % 60 == 0 ? "" : $"{minutes % 60} minutes";
            return minutes < 60 ? rest : $"{minutes / 60} hour{(minutes < 120 ? "" : "s")} {rest}".Trim();
        }
    }
}
