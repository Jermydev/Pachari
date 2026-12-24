using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>"Working with Mira: +5% XP" on the skill page, and the same for the signs at the camp fire (see CampTraining.Together).</summary>
    public partial class MainScreenController
    {
        private VisualElement togetherLine;
        private Label togetherText;

        internal static Texture2D FriendPicture(string name) => Resources.Load<Texture2D>("Pachari/Friends/" + name);

        private void SetupWorkingTogether(VisualElement root)
        {
            root.Q("working-together")?.RemoveFromHierarchy();
            var identity = root.Q(className: "detail__identity");
            if (identity == null) return;
            togetherLine = Div("together");
            togetherLine.name = "working-together";
            var picture = new Image { image = FriendPicture("together"), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("together__picture");
            togetherLine.Add(picture);
            togetherLine.Add(togetherText = Words("", "together__text"));
            togetherText.enableRichText = false; // names come from other players
            identity.Add(togetherLine);
            identity.schedule.Execute(RefreshWorkingTogether).Every(500); // another page or another task: a moment later it is right
            RefreshWorkingTogether();
        }

        private void RefreshWorkingTogether()
        {
            if (togetherLine == null || (!IsShown(togetherLine) && (campLink == null || campLink.Players.Count < 2))) return;
            string skillId = selected?.Id;
            var names = new List<string>();
            if (currentSession != null && campLink != null && CampTraining.IsShared(skillId))
                foreach (var player in campLink.Players)
                    if (!player.IsLocal && player.SkillId == skillId) names.Add(player.Name);
            SetDisplay(togetherLine, names.Count > 0);
            if (names.Count == 0) return;
            bool working = currentSession.ActiveSkillId == skillId;
            togetherText.text = TogetherText(names, working);
            togetherLine.EnableInClassList("together--on", working);
            togetherLine.tooltip = $"Each friend who does the same skill at the same time gives both of you +{CampTraining.TogetherXpPercent}% XP, up to +{CampTraining.MostTogetherXpPercent}%. You are also a little faster.";
        }

        internal static string TogetherText(List<string> names, bool working)
        {
            string who = names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[^1];
            string bonus = $"+{CampTraining.XpForFriends(names.Count)}% XP";
            return working ? $"Working with {who}: {bonus}" : $"{who} {(names.Count == 1 ? "does" : "do")} this now. Join in for {bonus}.";
        }

        /// <summary>What a player at the fire gets now from those who do the same skill, for the mark on their sign; 0 for nothing.</summary>
        private int TogetherAtTheFire(string skillId)
        {
            if (campLink == null || !CampTraining.IsShared(skillId)) return 0;
            int same = 0;
            foreach (var player in campLink.Players) if (player.SkillId == skillId) same++;
            return CampTraining.XpForFriends(same - 1);
        }
    }
}
