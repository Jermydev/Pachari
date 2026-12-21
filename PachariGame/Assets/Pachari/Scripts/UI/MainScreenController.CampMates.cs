using System.Collections.Generic;
using Pachari.Camp;
using Pachari.Online;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The campmates in "Trade and chat": one line each, with the name in the seat's colour, trading and muting. A long name
    /// ends in dots, so the buttons after it always have their room.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class CampMateLine
        {
            public ulong Id;
            public Label Name;
            public Button Trade, Mute;
        }

        private readonly List<CampMateLine> mateLines = new();

        private VisualElement MateLine(LobbyMember mate)
        {
            ulong id = mate.Id;
            var root = new VisualElement();
            root.AddToClassList("camp-mate");
            var line = new CampMateLine
            {
                Id = id,
                Name = new Label(mate.Name) { enableRichText = false, tooltip = PlainNames(mate.Name) }, // names come from other players
                Trade = new Button(() => tradeLink?.Ask(id)) { text = "Trade" },
                Mute = new Button(() => chatLink?.SetMuted(id, !chatLink.IsMuted(id))),
            };
            line.Name.AddToClassList("camp-mate__name");
            MakeFriendLink(line.Name, () => ShowFriend(id));
            root.Add(line.Name);
            foreach (var button in new[] { line.Trade, line.Mute })
            {
                button.AddToClassList("button");
                button.AddToClassList("camp-mate__button");
                root.Add(button);
            }
            mateLines.Add(line);
            return root;
        }

        private void RefreshMates()
        {
            bool canTrade = tradeLink is { CanTrade: true }, canChat = chatLink is { CanChat: true };
            foreach (var line in mateLines)
            {
                line.Trade.SetEnabled(canTrade);
                SetDisplay(line.Mute, canChat);
                line.Mute.text = canChat && chatLink.IsMuted(line.Id) ? "Unmute" : "Mute";
                int seat = ChatSeat(line.Id);
                line.Name.style.color = seat >= 0 ? CampSeats.Color(seat) : StyleKeyword.Null;
            }
        }
    }
}
