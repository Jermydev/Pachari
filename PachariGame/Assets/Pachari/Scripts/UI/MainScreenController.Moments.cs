using System;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Friends' big moments: a small golden message, one at a time (see MomentSync), and the switch for them in the settings.</summary>
    public partial class MainScreenController
    {
        private MomentSync momentLink;

        private void SetupMoments(VisualElement root)
        {
            momentLink = game != null ? game.Moments : null;
            if (momentLink != null) momentLink.Show += OnFriendMoment;
            var neighbour = root.Q<Toggle>("settings-item-notifications");
            if (neighbour == null || root.Q("settings-friend-moments") != null) return;
            var toggle = new Toggle("Friends' big moments") { name = "settings-friend-moments", tooltip = "A golden message when a friend in your camp reaches level 50 or 99, finds something legendary or a companion, or wins a big fight. The camp chat says it either way." };
            toggle.AddToClassList("settings-panel__toggle");
            toggle.SetValueWithoutNotify(GameSettings.FriendMoments);
            toggle.RegisterValueChangedCallback(change => GameSettings.FriendMoments = change.newValue);
            neighbour.parent.Insert(neighbour.parent.IndexOf(neighbour) + 1, toggle);
        }

        private void UnbindMoments()
        {
            if (momentLink != null) momentLink.Show -= OnFriendMoment;
            momentLink = null;
        }

        private void OnFriendMoment(FriendMoment moment)
        {
            if (currentSession == null || !GameSettings.FriendMoments) return;
            string text = PlainNames(moment.Text);
            ulong who = moment.Who;
            ShowContentToast(MomentPicture(moment), "A friend's big moment", text, () => ShowFriend(who));
            if (contentToastStack != null && contentToastStack.childCount > 0) contentToastStack[contentToastStack.childCount - 1].AddToClassList("friend-moment");
            notifications.AddMessage(text, DateTime.Now);
            SoundEffects.PlayCue(Cue.RareDrop);
        }

        private Texture2D MomentPicture(FriendMoment moment) => (moment.Kind switch
        {
            "level" => database.Get(moment.Id.Substring(0, moment.Id.LastIndexOf('.')))?.Icon,
            "pet" => CompanionCatalog.Find(moment.Id) is { } pet ? CompanionArt.Icon(pet) : null,
            "raid" => RaidView.TrophyPicture(moment.Id),
            _ => null,
        }) ?? FriendPicture("big_moment");
    }
}
