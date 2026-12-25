using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The camp request board: the button beside the fire, the window with the player's own wishes and what the friends need,
    /// and "Ask friends" where a material is missing. The rules are in CampRequests, the messages in RequestSync.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly int[] AskSteps = { 10, 100, 1000 };

        private RequestSync requestLink;
        private CampRequests requestBoard;      // the one whose words are heard now
        private VisualElement requestWindow, requestBody;
        private Label requestBanner;
        private Button askFriendsButton;
        private ItemDefinition askItem;         // picked in the window
        private int askCount;
        private bool askPicking;
        private string askSearch = "", requestDrawn;
        private readonly List<Action> requestLive = new(); // numbers that follow the bank, without building the rows again
        private bool IsRequestsOpen => requestWindow != null;

        private void SetupRequests(VisualElement root)
        {
            requestLink = game != null ? game.Requests : null;
            if (requestLink != null)
            {
                requestLink.Asked += OnFriendAsked;
                requestLink.Got += OnGiftArrived;
            }
            root.Q("camp-requests")?.RemoveFromHierarchy();
            var party = root.Q("camp-party");
            if (party?.parent != null)
            {
                var banner = new Button(() => ShowRequests()) { name = "camp-requests", tooltip = "Ask your friends for materials, or give them what they need" };
                banner.AddToClassList("camp-party");
                banner.AddToClassList("camp-requests");
                banner.Add(Picture(FriendPicture("request_board"), "camp-requests__picture"));
                banner.Add(requestBanner = Words("Camp requests", "camp-party__text"));
                foreach (var part in banner.Children()) part.pickingMode = PickingMode.Ignore;
                party.parent.Insert(party.parent.IndexOf(party) + 1, banner);
            }
            askFriendsButton?.RemoveFromHierarchy();
            if (craftingCreateButton?.parent is { } make)
            {
                askFriendsButton = SmallButton("Ask friends", AskForMissing);
                askFriendsButton.name = "crafting-ask-friends";
                askFriendsButton.AddToClassList("ask-friends");
                make.Insert(make.IndexOf(craftingCreateButton) + 1, askFriendsButton);
                SetDisplay(askFriendsButton, false);
            }
            root.schedule.Execute(TickRequests).Every(400);
        }

        private void UnbindRequests()
        {
            CloseRequests();
            if (requestLink != null)
            {
                requestLink.Asked -= OnFriendAsked;
                requestLink.Got -= OnGiftArrived;
            }
            if (requestBoard != null) requestBoard.Told -= OnRequestTold;
            requestLink = null;
            requestBoard = null;
        }

        private static Image Picture(Texture2D texture, string style)
        {
            var picture = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList(style);
            return picture;
        }

        private void TickRequests()
        {
            var board = currentSession?.Requests;
            if (board != requestBoard)
            {
                if (requestBoard != null) requestBoard.Told -= OnRequestTold;
                requestBoard = board;
                if (board != null) board.Told += OnRequestTold;
                CloseRequests();
            }
            if (board == null) return;
            if (requestBanner != null)
            {
                int open = requestLink?.Open().Count() ?? 0;
                string text = open == 0 ? "Camp requests" : $"Camp requests: {open} open";
                if (requestBanner.text != text) requestBanner.text = text;
                requestBanner.parent.EnableInClassList("camp-requests--open", open > 0);
            }
            var missing = IsShown(craftingPanels) ? MissingToAsk() : default;
            if (askFriendsButton != null)
            {
                SetDisplay(askFriendsButton, missing.item != null);
                if (missing.item != null) askFriendsButton.text = $"Ask friends for {missing.item.DisplayName}";
            }
            if (!IsRequestsOpen) return;
            if (RequestKey() != requestDrawn) DrawRequests();
            else foreach (var refresh in requestLive) refresh();
        }

        private void OnRequestTold(string text) => ShowNotice(PlainNames(text));

        private void OnFriendAsked(string name, IReadOnlyList<CampRequest> requests)
        {
            if (currentSession == null || database == null) return;
            string list = string.Join(", ", requests.Select(r => $"{r.Missing:N0} {database.FindItem(r.item)?.DisplayName}"));
            ShowNotice(PlainNames($"{name} asks for {list}."), listed: false);
            if (!IsRequestsOpen) ShowContentToast(FriendPicture("request_board"), PlainNames($"{name} needs help"), $"{list}. Click to look.", () => ShowRequests());
        }

        private void OnGiftArrived(string name, string itemId, int count)
        {
            if (database?.FindItem(itemId) is not { } item) return;
            string text = $"{name} gave you {count:N0} {item.DisplayName}";
            ShowContentToast(FriendPicture("gift"), "A gift from a friend", PlainNames(text) + ".", () => ShowRequests());
            notifications.AddMessage(PlainNames(text) + ".", DateTime.Now);
            SoundEffects.PlayCue(Cue.Gift);
        }

        // ---- From a recipe and from an item ----

        private (ItemDefinition item, int need) MissingToAsk()
        {
            var action = selectedCraftingRecipe;
            if (action == null || requestLink == null || currentSession == null || !requestLink.InCamp && !currentSession.Requests.KnowsSomebody || playerSkills == null || !action.IsUnlocked(playerSkills) || runner == null || runner.Current == action) return default;
            foreach (var input in action.Ingredients)
                if (input.item != null && CampRequests.CanAskFor(input.item) && database.Count(inventory, input) < input.quantity) return (input.item, input.quantity);
            return default;
        }

        private void AskForMissing()
        {
            var (item, need) = MissingToAsk();
            if (item != null) ShowRequests(item, Math.Max(need, 10));
        }

        // ---- The window ----

        private void CloseRequests()
        {
            requestWindow?.RemoveFromHierarchy();
            requestWindow = requestBody = null;
            requestLive.Clear();
        }

        /// <summary>Opens the board. With an item the question for it is filled in already.</summary>
        private void ShowRequests(ItemDefinition item = null, int count = 10)
        {
            if (uiRoot == null || currentSession == null || database == null) return;
            CloseRequests();
            HideEquipmentTooltip();
            CloseWelcome();
            CloseItemInfo();
            askPicking = item != null;
            askItem = item;
            askCount = currentSession.Requests.Own.FirstOrDefault(r => r.item == item?.Id)?.want ?? count;
            askSearch = "";
            var shade = requestWindow = RecordElement(uiRoot, new VisualElement { name = "requests-window", focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseRequests(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("requests-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            header.Add(Picture(FriendPicture("request_board"), "requests__board"));
            RecordLabel(header, "Camp requests", "title");
            header.Add(HelpMark("requests"));
            RecordButton(header, "Close", CloseRequests).name = "requests-close";
            requestBody = Div("requests__body");
            panel.Add(requestBody);
            DrawRequests();
            shade.Focus();
        }

        private bool AnyCampmates => boundLobby != null && boundLobby.State == LobbyState.InLobby && boundLobby.Members.Count > 1;

        // All that decides which rows there are. Numbers from the bank are not in it: they change all the time while one works.
        private string RequestKey()
        {
            var board = currentSession.Requests;
            return askPicking ? $"pick {askItem?.Id} {askSearch}"
                : RequestSync.Describe(board.Own) + "/" + AnyCampmates + "/" + string.Join(";", requestLink?.Open().Select(o => $"{o.id} {o.name} {o.request.id} {o.request.got}") ?? Array.Empty<string>())
                    + "/" + string.Join(";", board.Held.Select(g => $"{g.id} {requestLink?.IsWaiting(g)} {g.wait.DaysLeft}"));
        }

        private void DrawRequests()
        {
            requestDrawn = RequestKey();
            requestLive.Clear();
            string focused = (requestWindow.focusController?.focusedElement as VisualElement)?.name;
            requestBody.Clear();
            if (askPicking) DrawAsking(); else DrawBoard();
            foreach (var refresh in requestLive) refresh();
            // The rows are new, the place of the keyboard or controller stays.
            if (!string.IsNullOrEmpty(focused) && requestBody.Q(focused) is { } again) again.Focus(); else requestWindow.Focus();
        }

        private void DrawBoard()
        {
            var board = currentSession.Requests;
            requestBody.Add(Words(AnyCampmates || requestLink == null ? "Ask your friends for materials. Each of you can give with one click, all of it or a part."
                : "Nobody else is at your fire now. Your requests stay here, and friends see them when you play together.", "requests__about"));
            var list = RecordElement(requestBody, new ScrollView(ScrollViewMode.Vertical), "list");
            list.AddToClassList("requests__list");

            RecordLabel(list, $"You ask for ({board.Own.Count} of {CampRequests.Most})", "section");
            foreach (var request in board.Own)
            {
                var item = database.FindItem(request.item);
                var row = RequestRow(list, item, $"{request.want:N0} {item.DisplayName}", out var note);
                note.text = $"{request.got:N0} of {request.want:N0} given" + FeeText(item, request.Missing);
                string id = request.id;
                RowButton(row, "Change", "change-" + id, () => { askPicking = true; askItem = item; askCount = request.want; askSearch = ""; DrawRequests(); });
                RowButton(row, "Remove", "remove-" + id, () => { board.Remove(id); DrawRequests(); });
            }
            if (board.Own.Count < CampRequests.Most)
            {
                var ask = RecordButton(list, "Ask for something", () => { askPicking = true; askItem = null; askCount = 10; askSearch = ""; DrawRequests(); });
                ask.name = "requests-ask";
                ask.AddToClassList("requests__ask");
                ask.AddToClassList("button--primary");
            }

            RecordLabel(list, "Your friends need", "section");
            var open = requestLink?.Open().ToList() ?? new();
            if (open.Count == 0) RecordLabel(list, AnyCampmates ? "Nobody needs anything now." : "Invite a friend to your camp to see what they need.", "empty");
            foreach (var (friend, name, request) in open) DrawFriendRequest(list, friend, name, request);

            if (board.Held.Count == 0) return;
            RecordLabel(list, "On the way", "section");
            foreach (var gift in board.Held)
            {
                var item = database.FindItem(gift.item);
                RequestRow(list, item, $"{gift.count:N0} {item?.DisplayName ?? gift.item} for {gift.name}", out var note);
                note.text = requestLink?.IsWaiting(gift) == false ? "It arrives in a moment."
                    : "They get it when you play together again." + (gift.sure ? "" : $" If not, it comes back to you after {gift.wait.DaysLeft} more days of play.");
            }
        }

        private void DrawFriendRequest(VisualElement list, ulong friend, string name, CampRequest request)
        {
            var board = currentSession.Requests;
            var item = database.FindItem(request.item);
            var row = RequestRow(list, item, $"{name} needs {request.Missing:N0} {item.DisplayName}", out var note);
            var buttons = new List<(Button button, int count)>();
            foreach (int count in new[] { 10, 100, int.MaxValue })
            {
                int amount = count;
                var button = RowButton(row, "", $"give-{request.id}-{count}", () =>
                {
                    int give = Math.Min(amount, board.CanGive(request));
                    if (give > 0 && currentSession.IsInUse(item.Id)) AskToGiveInUse(item.Id, give, () => GiveToFriend(friend, request.id, give));
                    else GiveToFriend(friend, request.id, amount);
                });
                buttons.Add((button, count));
            }
            requestLive.Add(() =>
            {
                int can = board.CanGive(request);
                long have = inventory.Count(item.Id);
                note.text = inventory.IsLocked(item.Id) && have > 0 ? $"You have {have:N0}, but it is locked in your bank." : have == 0 ? "You have none." : $"You have {have:N0}.";
                foreach (var (button, count) in buttons)
                {
                    bool all = count == int.MaxValue;
                    SetDisplay(button, all ? can > 0 || have == 0 : can > count);
                    button.SetEnabled(can > 0);
                    button.text = !all ? $"Give {count:N0}" : can > 0 ? $"Give {can:N0}" : "Give";
                }
            });
        }

        private void GiveToFriend(ulong friend, string requestId, int count)
        {
            if (requestLink?.Give(friend, requestId, count) == true) SoundEffects.PlayCue(Cue.Donate);
            if (IsRequestsOpen) DrawRequests();
        }

        private static string RequestFee(long fee) => $"{fee:N0} gold fee";
        private string FeeText(ItemDefinition item, int count) => CampRequests.FeeFor(item, count, database) is > 0 and var fee ? $", {RequestFee(fee)} for the rest" : "";

        private VisualElement RequestRow(VisualElement list, ItemDefinition item, string title, out Label note)
        {
            var row = RecordElement(list, new VisualElement(), "row");
            row.AddToClassList("requests__row");
            var picture = Picture(item != null ? ItemImage(item) : null, "records-icon");
            row.Add(picture);
            if (item != null)
            {
                picture.pickingMode = PickingMode.Position;
                RegisterItemTooltip(picture, item);
            }
            var body = RecordElement(row, new VisualElement(), "body");
            RecordLabel(body, title, "name"); // a friend's name is in it, and this kind of label reads no tags
            note = RecordLabel(body, "", "note");
            return row;
        }

        private static Button RowButton(VisualElement row, string text, string name, Action click)
        {
            var button = RecordButton(row, text, click);
            button.name = name;
            button.AddToClassList("requests__button");
            return button;
        }

        // ---- Picking what to ask for ----

        private void DrawAsking()
        {
            var board = currentSession.Requests;
            var top = Div("requests__top");
            requestBody.Add(top);
            top.Add(Words(askItem == null ? "Pick what you need. First come the materials you are missing for recipes you know." : "How many do you need?", "requests__about"));
            RowButton(top, "Back", "requests-back", () => { if (askItem != null) askItem = null; else askPicking = false; DrawRequests(); });

            if (askItem != null) { DrawAmount(board); return; }
            var search = RecordElement(requestBody, new TextField("Search") { name = "requests-search", maxLength = 40, value = askSearch }, "search");
            var list = RecordElement(requestBody, new ScrollView(ScrollViewMode.Vertical), "list");
            list.AddToClassList("requests__list");
            search.RegisterValueChangedCallback(e => { askSearch = e.newValue; requestDrawn = RequestKey(); Fill(); });
            Fill();

            void Fill()
            {
                list.Clear();
                var found = askSearch.Trim().Length > 0 ? board.Find(askSearch, 30).Select(i => (item: i, need: 10)).ToList() : board.Short(30);
                if (found.Count == 0) RecordLabel(list, askSearch.Trim().Length > 0 ? "Nothing you know has that name. Gear and chests cannot be asked for." : "You have something of everything your recipes need. Use the search for more.", "empty");
                foreach (var (item, need) in found)
                {
                    var row = new Button(() => { askItem = item; askCount = board.Own.FirstOrDefault(r => r.item == item.Id)?.want ?? Math.Max(10, need); DrawRequests(); }) { name = "pick-" + item.Id };
                    RecordElement(list, row, "row");
                    row.AddToClassList("requests__row");
                    row.Add(Picture(ItemImage(item), "records-icon"));
                    var body = RecordElement(row, new VisualElement(), "body");
                    RecordLabel(body, item.DisplayName, "name");
                    RecordLabel(body, $"You have {inventory.Count(item.Id):N0}", "note");
                    row.Add(Words("Pick", "item-route__go"));
                }
            }
        }

        private void DrawAmount(CampRequests board)
        {
            var item = askItem;
            var row = RequestRow(requestBody, item, item.DisplayName, out var note);
            row.AddToClassList("requests__chosen");
            requestLive.Add(() => note.text = $"You have {inventory.Count(item.Id):N0}");
            var line = Div("requests__amount");
            requestBody.Add(line);
            var field = RecordElement(line, new TextField { name = "ask-count", maxLength = 7, value = askCount.ToString() }, "search");
            field.AddToClassList("requests__count");
            foreach (int step in AskSteps)
                RowButton(line, $"+{step:N0}", "ask-plus-" + step, () => field.value = Math.Min(CampRequests.MostPieces, (askCount == 10 && step > 10 ? 0 : askCount) + step).ToString());
            RowButton(line, "Clear", "ask-clear", () => field.value = "0");
            var about = Words("", "requests__about");
            requestBody.Add(about);
            Button ask = null;
            ask = RecordButton(requestBody, "Ask friends", () =>
            {
                if (!board.Ask(item.Id, askCount)) { Refresh(); return; }
                SoundEffects.PlayCue(Cue.Pin);
                askPicking = false;
                askItem = null;
                DrawRequests();
                requestBody.Q("requests-ask")?.Focus();
                if (!AnyCampmates) ShowNotice("Your friends see it when you are in a camp together.", listed: false);
            });
            ask.name = "ask-send";
            ask.AddToClassList("button--primary");
            ask.AddToClassList("requests__send");
            field.RegisterValueChangedCallback(_ => Refresh());
            Refresh();

            void Refresh()
            {
                string digits = new string(field.value.Where(char.IsDigit).ToArray());
                askCount = int.TryParse(digits, out int n) ? n : 0;
                string why = board.WhyNotAsk(item.Id, askCount);
                ask.SetEnabled(why == null);
                long fee = CampRequests.FeeFor(item, askCount, database);
                about.text = why ?? (board.Own.Any(r => r.item == item.Id) ? "You ask for this already. This starts it over with the new number. " : "")
                    + (fee > 0 ? $"This is valuable, so you pay a fee when you get it: {RequestFee(fee)} for all." : "There is no fee for this.");
                about.EnableInClassList("requests__about--no", why != null);
            }
        }
    }
}
