using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Puts the small life into the pictures of the skill pages: the big one behind the page, and the one on the card that is worked on.</summary>
    public partial class MainScreenController
    {
        private SceneLife pageLife, cardLife;

        private void SetupSceneLife()
        {
            if (skillBackdrop == null) return;
            pageLife?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            cardLife?.RemoveFromHierarchy();
            pageLife = new SceneLife();
            cardLife = new SceneLife();
            skillBackdrop.Add(pageLife);
            skillBackdrop.schedule.Execute(FollowRunningCard).Every(400);
        }

        // Cards are built again at every visit and level, so the running one is looked up now and then.
        private void FollowRunningCard()
        {
            VisualElement picture = null;
            if (SceneLife.IsWanted && selected != null && runner?.Current != null && cards.TryGetValue(runner.Current, out var card))
                picture = card.Root.Q(className: "landscape");
            if (cardLife.parent == picture) return;
            cardLife.RemoveFromHierarchy();
            // Over the ore or the tree, under the name of the place.
            picture?.Insert(Mathf.Min(2, picture.childCount), cardLife);
        }
    }
}
