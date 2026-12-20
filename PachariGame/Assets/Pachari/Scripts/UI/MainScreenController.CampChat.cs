using System.Collections.Generic;
using Pachari.Camp;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Camp chat: the last lines in each player's seat colour, a box to type in, a few reactions that appear above the
    /// player's figure, and a mute button for each campmate. Only shown while in a camp with others.
    /// </summary>
    public partial class MainScreenController
    {
        private ChatSync chatLink;
        private VisualElement chatPanel, chatMutes;
        private ScrollView chatLog;
        private TextField chatField;
        private bool chatDirty;

        private void SetupCampChat(VisualElement root)
        {
            var campView = root.Q("camp-view");
            if (campView == null) return;
            campView.Q("camp-chat")?.RemoveFromHierarchy();
            chatPanel = new VisualElement { name = "camp-chat" };
            chatPanel.AddToClassList("camp-chat");
            chatLog = new ScrollView(ScrollViewMode.Vertical); // all the kept lines, newest at the bottom
            chatLog.AddToClassList("camp-chat__log");
            var input = new VisualElement();
            input.AddToClassList("camp-chat__input");
            chatField = new TextField { maxLength = CampChat.MaxLength, value = "", name = "camp-chat-field" };
            chatField.AddToClassList("camp-chat__field");
            chatField.tooltip = "Say something to the camp. Press Enter to send.";
            chatField.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                SendChat();
                e.StopPropagation();
            });
            var send = new Button(SendChat) { text = "Say" };
            send.AddToClassList("button");
            input.Add(chatField);
            input.Add(send);
            var reactions = new VisualElement();
            reactions.AddToClassList("camp-chat__reactions");
            foreach (var (id, label) in CampChat.Reactions)
            {
                string reaction = id;
                var button = new Button(() => chatLink?.React(reaction)) { text = label };
                button.AddToClassList("button");
                button.AddToClassList("camp-chat__reaction");
                button.iconImage = Background.FromTexture2D(ReactionPicture(id));
                reactions.Add(button);
            }
            chatMutes = new VisualElement();
            chatMutes.AddToClassList("camp-chat__mutes");
            reactions.Add(chatMutes);
            chatPanel.Add(chatLog);
            chatPanel.Add(input);
            chatPanel.Add(reactions);
            chatPanel.style.display = DisplayStyle.None;
            campView.Add(chatPanel);
            chatPanel.schedule.Execute(() => { if (chatDirty) RefreshCampChat(); }).Every(200);
        }

        private void BindCampChat()
        {
            UnbindCampChat();
            chatLink = game != null ? game.Chat : null;
            if (chatLink == null) return;
            chatLink.Changed += MarkChatDirty;
            chatLink.ReactionReceived += OnChatReaction;
            chatLink.Notice += OnChatNotice;
            chatLink.LineReceived += OnFeelChat;
            RefreshCampChat();
        }

        private void UnbindCampChat()
        {
            if (chatLink == null) return;
            chatLink.Changed -= MarkChatDirty;
            chatLink.ReactionReceived -= OnChatReaction;
            chatLink.Notice -= OnChatNotice;
            chatLink.LineReceived -= OnFeelChat;
            chatLink = null;
        }

        private void MarkChatDirty() => chatDirty = true;
        private void OnChatNotice(string text) => ShowNotice(PlainNames(text), false);

        private void OnChatReaction(ulong from, string reaction)
        {
            int seat = ChatSeat(from);
            if (seat >= 0) camp?.ShowReaction(seat, CampChat.LabelOf(reaction), ReactionPicture(reaction));
        }

        private static Texture2D ReactionPicture(string id) => Resources.Load<Texture2D>("Pachari/Reactions/" + id);

        private int ChatSeat(ulong id)
        {
            if (campLink != null) foreach (var player in campLink.Players) if (player.Id == id) return player.Seat;
            return -1;
        }

        private void SendChat()
        {
            if (chatLink == null || chatField == null) return;
            if (chatLink.Say(chatField.value)) chatField.value = "";
        }

        private bool chatGoesDown;

        private void RefreshCampChat()
        {
            chatDirty = false;
            if (chatPanel == null) return;
            var sync = chatLink;
            bool show = sync != null && sync.CanChat;
            SetDisplay(chatPanel, show);
            RefreshCampTalk();
            if (!show) return;

            chatLog.contentContainer.Clear();
            bool atEnd = chatGoesDown || chatLog.verticalScroller.value >= chatLog.verticalScroller.highValue - 2;
            var history = sync.History;
            for (int i = 0; i < history.Count; i++)
            {
                var line = history[i];
                var row = new VisualElement();
                row.AddToClassList("camp-chat__line");
                var name = new Label(line.Name + TitleAfterName(line.From) + ":") { enableRichText = false };
                name.AddToClassList("camp-chat__name");
                ulong from = line.From;
                name.AddToClassList("friend-link");
                name.tooltip = "Click to look at this player";
                name.RegisterCallback<ClickEvent>(_ => ShowFriend(from));
                int seat = ChatSeat(line.From);
                if (seat >= 0) name.style.color = CampSeats.Color(seat);
                var text = new Label(line.Text) { enableRichText = false }; // other players wrote it
                text.AddToClassList("camp-chat__text");
                row.Add(name);
                row.Add(text);
                chatLog.Add(row);
            }
            if (history.Count == 0)
            {
                var hint = new Label("Nothing said yet.");
                hint.AddToClassList("camp-chat__text");
                chatLog.Add(hint);
            }

            chatGoesDown = atEnd; // several lines at once: the first has not scrolled yet when the next comes
            if (atEnd) chatLog.schedule.Execute(() => { chatGoesDown = false; chatLog.verticalScroller.value = chatLog.verticalScroller.highValue; }).StartingIn(60);

            chatMutes.Clear();
            if (tradeLink != null)
                foreach (var mate in tradeLink.Campmates())
                {
                    ulong id = mate.Id;
                    bool muted = sync.IsMuted(id);
                    var button = new Button(() => chatLink?.SetMuted(id, !chatLink.IsMuted(id))) { text = (muted ? "Unmute " : "Mute ") + mate.Name, enableRichText = false };
                    button.AddToClassList("button");
                    button.AddToClassList("camp-chat__reaction");
                    chatMutes.Add(button);
                }
        }
    }
}
