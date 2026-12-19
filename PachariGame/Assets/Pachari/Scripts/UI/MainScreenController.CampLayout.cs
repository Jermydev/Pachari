using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Where the parts of the camp screen sit. Goals, raids, trading and chat each build their own part; here they get
    /// their places: raids as a small line under the camp buttons, trading and chat in a column beside the fire. The
    /// column is empty while alone, so the fire has the whole width then. Nothing lies over the players at the fire, and
    /// the column is on the left because messages pop up at the bottom right.
    /// </summary>
    public partial class MainScreenController
    {
        private void ArrangeCamp(VisualElement root)
        {
            var campView = root.Q("camp-view");
            var actions = campView?.Q(className: "camp__actions");
            var stageHost = campView?.Q("camp-stage-host");
            if (actions == null || stageHost == null) return;

            var corner = campView.Q("camp-corner");
            if (corner == null)
            {
                corner = new VisualElement { name = "camp-corner" };
                corner.AddToClassList("camp__corner");
                actions.parent.Add(corner);
                corner.Add(actions);
            }
            var raids = campView.Q("camp-raids");
            if (raids != null) corner.Add(raids);

            var body = campView.Q("camp-body");
            if (body == null)
            {
                body = new VisualElement { name = "camp-body" };
                body.AddToClassList("camp__body");
                campView.Add(body);
                var column = new VisualElement { name = "camp-side" };
                column.AddToClassList("camp__side");
                body.Add(column);
                body.Add(stageHost);
            }
            var side = body.Q("camp-side");
            side.Clear(); // the screen can be set up again on the same root
            if (tradeRow != null) side.Add(tradeRow);
            if (chatPanel != null) side.Add(chatPanel);
        }
    }
}
