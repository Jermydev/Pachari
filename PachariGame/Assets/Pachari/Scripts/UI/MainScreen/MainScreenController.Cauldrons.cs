using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The cauldrons on top of the Alchemy page, side by side: empty, bubbling with the time left, or ready. The recipe picked
    /// below is what an empty one is filled with.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class CauldronCard
        {
            public VisualElement Root, Fill, Track;
            public Image Picture, Potion;
            public CauldronBubbles Bubbles;
            public Label Name, Text;
            public Button First, Second;
            public ItemDefinition Item;
            public Action OnFirst, OnSecond;
        }

        private static readonly string[] CauldronNames = { "First Cauldron", "Second Cauldron", "Third Cauldron", "Fourth Cauldron", "Fifth Cauldron" };
        // How many potions an empty cauldron is filled with: as many as it holds, or fewer.
        private static readonly int[] FillAmounts = { 10, 50, 0 };

        private VisualElement cauldronPanel, fillAmounts;
        private Label cauldronFacts, cauldronBrews;
        private readonly List<CauldronCard> cauldronCards = new();
        private readonly Texture2D[] cauldronPictures = new Texture2D[3];
        private int fillAmount;
        private float cauldronTimer;
        private GameSession cauldronSession;

        private bool IsAlchemyShown => selected?.Id == Cauldrons.SkillId;

        private void BindCauldrons(GameSession session)
        {
            UnbindCauldrons();
            cauldronSession = session;
            session.Cauldrons.Changed += OnCauldronsChanged;
            session.Cauldrons.Finished += OnCauldronFinished;
            session.Brews.Changed += OnFoodBuffChanged;
            session.CauldronEmptied += OnCauldronEmptied;
        }

        private void UnbindCauldrons()
        {
            if (cauldronSession == null) return;
            cauldronSession.Cauldrons.Changed -= OnCauldronsChanged;
            cauldronSession.Cauldrons.Finished -= OnCauldronFinished;
            cauldronSession.Brews.Changed -= OnFoodBuffChanged;
            cauldronSession.CauldronEmptied -= OnCauldronEmptied;
            cauldronSession = null;
        }

        private void OnCauldronsChanged()
        {
            RefreshCauldronMark();
            RefreshCauldrons();
        }

        private void OnCauldronFinished(Cauldron cauldron)
        {
            string what = PotionsText(cauldron.Recipe.Item, cauldron.Potions);
            ShowContentToast(cauldron.Recipe.Item.Icon, "A cauldron is ready", $"{what}. Click to collect.", () => Select(database.Get(Cauldrons.SkillId)));
            notifications.AddEvent($"A cauldron is ready: {what}.", DateTime.Now);
        }

        /// <summary>"120 Medium Health Potions", "1 Clear Mind".</summary>
        internal static string PotionsText(ItemDefinition item, long count) =>
            $"{count:N0} {item?.DisplayName}{(count != 1 && item != null && (item.DisplayName.EndsWith("Potion", StringComparison.Ordinal) || item.DisplayName.EndsWith("Draught", StringComparison.Ordinal)) ? "s" : "")}";

        // "2 ready" beside the skill's name in the list.
        private void RefreshCauldronMark()
        {
            if (currentSession == null || !rows.TryGetValue(Cauldrons.SkillId, out var row) || row.Name?.parent == null) return;
            int ready = currentSession.Cauldrons.ReadyCount;
            var mark = row.Name.parent.Q<Label>("cauldron-mark");
            if (mark == null)
            {
                mark = new Label { name = "cauldron-mark", pickingMode = PickingMode.Ignore };
                mark.AddToClassList("cauldron-mark");
                row.Name.parent.Insert(row.Name.parent.IndexOf(row.Name) + 1, mark);
            }
            mark.text = $"{ready} ready";
            SetDisplay(mark, ready > 0);
            PlaceCampTags(row);
        }

        // ---- The page ----

        private void BuildCauldrons()
        {
            RefreshCauldronMark();
            if (!IsAlchemyShown)
            {
                if (cauldronPanel != null) SetDisplay(cauldronPanel, false); // it is made on the first look at the page
                return;
            }
            if (cauldronPanel == null || cauldronPanel.parent == null) MakeCauldronPanel();
            SetDisplay(cauldronPanel, true);
            RefreshCauldrons();
        }

        private void MakeCauldronPanel()
        {
            cauldronPanel = Div("cauldrons");
            cauldronPanel.name = "cauldron-panel";
            var head = Div("cauldrons__head");
            head.Add(Words("YOUR CAULDRONS", "section-title", "cauldrons__title"));
            var shop = new Button(() => OpenCauldronShop()) { name = "cauldron-shop", text = "Upgrades" };
            shop.tooltip = "More cauldrons, bigger ones and a better fire: in the shop";
            shop.AddToClassList("button");
            shop.AddToClassList("cauldrons__shop");
            head.Add(shop);
            cauldronPanel.Add(head);
            var lines = Div("cauldrons__lines");
            lines.Add(cauldronFacts = Words("", "cauldrons__facts"));
            lines.Add(cauldronBrews = Words("", "cauldrons__brews"));
            cauldronPanel.Add(lines);

            for (int i = 0; i < cauldronPictures.Length; i++)
                cauldronPictures[i] = Resources.Load<Texture2D>("Pachari/Cauldrons/" + new[] { "cauldron_empty", "cauldron_brewing", "cauldron_ready" }[i]);
            var list = Div("cauldrons__row");
            cauldronCards.Clear();
            for (int i = 0; i < Cauldrons.Most; i++)
            {
                var card = MakeCauldronCard();
                cauldronCards.Add(card);
                list.Add(card.Root);
            }
            cauldronPanel.Add(list);

            fillAmounts = Div("cauldrons__amounts");
            fillAmounts.Add(Words("Fill an empty one with", "cauldrons__caption"));
            foreach (int amount in FillAmounts)
            {
                int picked = amount;
                var button = new Button(() => { fillAmount = picked; RefreshCauldrons(); }) { text = picked == 0 ? "As many as fit" : $"{picked} potions", userData = picked };
                button.AddToClassList("button");
                button.AddToClassList("cauldrons__amount");
                fillAmounts.Add(button);
            }
            head.Insert(1, fillAmounts);
            actionsSection.parent.Insert(actionsSection.parent.IndexOf(actionsSection), cauldronPanel); // before it: the title of that part belongs to the recipes
        }

        private CauldronCard MakeCauldronCard()
        {
            var card = new CauldronCard { Root = Div("cauldron") };
            var scene = Div("cauldron__scene");
            card.Picture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            card.Picture.AddToClassList("cauldron__picture");
            card.Picture.Add(card.Bubbles = new CauldronBubbles(cauldronCards.Count));
            card.Potion = new Image { scaleMode = ScaleMode.ScaleToFit };
            card.Potion.AddToClassList("cauldron__potion");
            scene.Add(card.Picture);
            scene.Add(card.Potion);
            card.Root.Add(scene);
            card.Root.Add(card.Name = Words("", "cauldron__name"));
            card.Root.Add(card.Text = Words("", "cauldron__text"));
            ItemHover.MarkRow(card.Root, () => card.Item, card.Potion, card.Name, card.Text);
            card.Track = Div("cauldron__track");
            card.Track.Add(card.Fill = Div("cauldron__fill"));
            card.Root.Add(card.Track);
            var buttons = Div("cauldron__buttons");
            card.First = new Button(() => card.OnFirst?.Invoke());
            card.Second = new Button(() => card.OnSecond?.Invoke());
            foreach (var button in new[] { card.First, card.Second })
            {
                button.AddToClassList("button");
                button.AddToClassList("cauldron__button");
                buttons.Add(button);
            }
            card.Root.Add(buttons);
            return card;
        }

        /// <summary>The shop, at this step or at the first one that is not bought yet.</summary>
        private void OpenCauldronShop(string stepId = null)
        {
            var step = ToolUpgrades.Find(database, stepId) ?? ToolUpgrades.ForSkill(database, Cauldrons.SkillId).FirstOrDefault(u => !u.IsBankSpace && !currentSession.Tools.Owns(u.Id));
            OpenShopAt(new SearchEntry { Group = SearchGroup.Shop, Extra = step != null ? "upgrade" : Cauldrons.SkillId, Id = step?.Id, Name = step?.DisplayName });
        }

        private void RefreshCauldrons()
        {
            if (!IsAlchemyShown || cauldronPanel == null || currentSession == null || playerSkills == null) return;
            var cauldrons = currentSession.Cauldrons;
            bool tended = currentSession.TendsCauldrons;
            double each = cauldrons.SecondsPerPotionNow(tended);
            cauldronFacts.text = $"Each holds {cauldrons.Size:N0} potions and makes one every {each:0} seconds, whatever you do meanwhile. "
                + (tended ? "You brew by hand, so they are twice as fast now." : "Brew by hand as well, and they are twice as fast.");
            string brews = string.Join("\n", new[] { currentSession.BrewSummary(true), currentSession.BrewSummary(false) }.Where(b => b.Length > 0));
            cauldronBrews.text = brews;
            SetDisplay(cauldronBrews, brews.Length > 0);
            foreach (var child in fillAmounts.Children())
                if (child is Button { userData: int amount } button) button.EnableInClassList("cauldrons__amount--picked", amount == fillAmount);
            for (int i = 0; i < cauldronCards.Count; i++) RefreshCauldronCard(cauldronCards[i], i, tended);
        }

        private void RefreshCauldronCard(CauldronCard card, int index, bool tended)
        {
            var cauldrons = currentSession.Cauldrons;
            var cauldron = cauldrons.All[index];
            bool mine = index < cauldrons.Count;
            var state = mine ? cauldron.State : CauldronState.Empty;
            card.Root.EnableInClassList("cauldron--locked", !mine);
            card.Root.EnableInClassList("cauldron--brewing", state == CauldronState.Brewing);
            card.Root.EnableInClassList("cauldron--ready", state == CauldronState.Ready);
            card.Picture.image = cauldronPictures[(int)state];
            card.Bubbles.Brews = state == CauldronState.Brewing;
            // An empty one shows, faintly, what it would be filled with.
            var picked = selectedCraftingRecipe;
            card.Item = cauldron.Recipe?.Item ?? (mine && state == CauldronState.Empty && picked != null && Cauldrons.CanBrew(picked) && picked.IsUnlocked(playerSkills) ? picked.Item : null);
            card.Potion.image = card.Item?.Icon;
            card.Potion.EnableInClassList("cauldron__potion--picked", state == CauldronState.Empty);
            card.Potion.style.visibility = card.Item != null ? Visibility.Visible : Visibility.Hidden;
            card.Track.style.visibility = state == CauldronState.Empty ? Visibility.Hidden : Visibility.Visible;
            card.Fill.style.width = Length.Percent(cauldron.Progress * 100);
            card.First.EnableInClassList("button--primary", state != CauldronState.Brewing && mine);

            void Buttons(string first, Action onFirst, bool canFirst, string second, Action onSecond)
            {
                card.First.text = first;
                card.OnFirst = onFirst;
                card.First.SetEnabled(canFirst);
                card.Second.text = second ?? "";
                card.OnSecond = onSecond;
                SetDisplay(card.Second, second != null);
            }

            if (!mine)
            {
                var step = ToolUpgrades.Find(database, $"up.alchemy.cauldron.{index}");
                card.Name.text = CauldronNames[index];
                card.Text.text = step == null ? "" : $"Alchemy {step.RequiredLevel} · {step.GoldCost:N0} gold";
                Buttons("In the shop", () => OpenCauldronShop(step?.Id), true, null, null);
                return;
            }
            switch (state)
            {
                case CauldronState.Brewing:
                    card.Name.text = card.Item.DisplayName;
                    card.Text.text = $"{cauldron.PotionsDone:N0} of {cauldron.Potions:N0} · {WillLast.Format(cauldrons.TimeLeft(cauldron, tended))}";
                    Buttons("Take out", () => EmptyCauldron(index), true, null, null);
                    card.First.tooltip = "Gives you what is done, and the goods of the rest back";
                    return;
                case CauldronState.Ready:
                    card.Name.text = PotionsText(card.Item, cauldron.Potions);
                    card.Text.text = "Ready";
                    Buttons("Collect", () => EmptyCauldron(index), true, "Again", () => FillAgain(index));
                    card.First.tooltip = "";
                    card.Second.tooltip = "Collects it and fills it with the same again";
                    return;
                default:
                    var recipe = selectedCraftingRecipe;
                    int most = recipe != null && recipe.IsUnlocked(playerSkills) ? cauldrons.MostPotions(recipe) : 0;
                    int potions = most > 0 && fillAmount > 0 ? Math.Min(fillAmount, most) : most;
                    if (recipe != null) potions -= potions % Math.Max(1, recipe.Quantity);
                    card.Name.text = "Empty";
                    card.Text.text = recipe == null || !Cauldrons.CanBrew(recipe) || !recipe.IsUnlocked(playerSkills) ? "Pick a recipe below" : recipe.Item.DisplayName;
                    string last = cauldron.LastRecipe != null && cauldron.LastRecipe != recipe && cauldrons.MostPotions(cauldron.LastRecipe) > 0 ? $"Again: {cauldron.LastRecipe.Item.DisplayName}" : null;
                    Buttons(potions > 0 ? $"Fill with {potions:N0}" : "Goods missing", () => FillCauldron(index, potions), potions > 0, last, () => FillAgain(index));
                    card.First.tooltip = potions > 0 ? "" : "Pick a recipe below. It says what is missing and where to get it.";
                    return;
            }
        }

        private void FillCauldron(int index, int potions)
        {
            var recipe = selectedCraftingRecipe;
            if (currentSession.Cauldrons.Fill(index, recipe, potions) == CauldronAnswer.Done)
                ShowNotice($"{PotionsText(recipe.Item, currentSession.Cauldrons.All[index].Potions)} {(currentSession.Cauldrons.All[index].Potions == 1 ? "is" : "are")} brewing", false);
        }

        private void EmptyCauldron(int index)
        {
            if (currentSession.Cauldrons.Collect(index) == CauldronAnswer.BankFull) ShowNotice("Your bank is full. Make room for the potions first.");
        }

        private void FillAgain(int index)
        {
            var last = currentSession.Cauldrons.All[index].LastRecipe;
            switch (currentSession.Cauldrons.Again(index))
            {
                case CauldronAnswer.BankFull: ShowNotice("Your bank is full. Make room for the potions first."); break;
                case CauldronAnswer.NoMaterials: ShowNotice($"You are out of goods for more {last?.Item?.DisplayName}"); break;
            }
        }

        private void OnCauldronEmptied(SkillAction recipe, long potions, long xp) =>
            ShowNotice($"+{PotionsText(recipe.Item, potions)} · +{xp:N0} Alchemy XP");

        // The times on the cards, once a second.
        private void TickCauldronPage(float deltaSeconds)
        {
            cauldronTimer += deltaSeconds;
            if (cauldronTimer < 1f) return;
            cauldronTimer = 0;
            if (IsAlchemyShown && skillDetail.resolvedStyle.display != DisplayStyle.None) RefreshCauldrons();
        }

        // ---- The welcome window ----

        private void AddCauldronsToWelcome(VisualElement details, OfflineReport report)
        {
            if (report.CauldronsReady.Count == 0) return;
            details.Add(WelcomeLine("YOUR CAULDRONS ARE READY", "welcome__heading"));
            foreach (var (item, potions, _) in report.CauldronsReady) details.Add(WelcomeItem(item, $"{potions:N0} ready", false));
            details.Add(WelcomeLine("Collect them on the Alchemy page.", "welcome__note"));
        }
    }
}
