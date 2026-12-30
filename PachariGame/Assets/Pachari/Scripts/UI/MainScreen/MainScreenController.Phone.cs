using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The phone layout. The screen is laid out for a 1920x1080 monitor; on a phone that would
    /// leave text and buttons a third of a readable size. On a phone the whole panel, with every window
    /// and hover card in it, is laid out <see cref="PhoneLayoutHeight"/> units tall (PhonePanelScale),
    /// the root gets the "phone" class (MainScreen.Phone.uss and MainScreen.PhoneFonts.uss restyle
    /// under it), the skill list becomes a slide-out menu, and the content keeps clear of notches.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>How tall the phone layout is, in layout units, before it is scaled to the screen.</summary>
        internal const float PhoneLayoutHeight = 540f;
        /// <summary>A phone is a mobile screen whose short side is under this many inches; tablets keep the desktop layout.</summary>
        private const float PhoneMaxShortSideInches = 4.2f;
        private const string PhoneClass = "phone";
        private const string PhoneMenuOpenClass = "phone--menu-open";

#if UNITY_EDITOR
        /// <summary>Editor menu Pachari > Phone Layout Preview: shows the phone layout in the editor.</summary>
        public const string PhonePreviewPref = "Pachari.PhoneLayoutPreview";
#endif

        private VisualElement documentRoot, layoutRoot;
        private Button phoneMenuButton;
        private bool phoneLayout;
        private Rect appliedSafeArea;
        private Vector2 appliedPanelSize;
        private float safeAreaTimer;
        private float phoneMenuClosedAt = float.NegativeInfinity, phoneMenuToggledAt = float.NegativeInfinity;
        /// <summary>Seconds within which a second open/close from the same tap is ignored.</summary>
        private const float PhoneMenuTapWindow = 0.3f;

        /// <summary>True on a phone-sized mobile screen, or in the editor while the preview is on.</summary>
        private static bool WantsPhoneLayout()
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorPrefs.GetBool(PhonePreviewPref, false)) return true;
#endif
            if (!Application.isMobilePlatform) return false;
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
            return Mathf.Min(Screen.width, Screen.height) / dpi < PhoneMaxShortSideInches;
        }

        /// <summary>
        /// How much larger than on a computer the panel is drawn, so that the phone's height is PhoneLayoutHeight units. The panel
        /// itself already follows the screen's size, half by its width and half by its height, from 1920x1080 (PachariPanelSettings).
        /// </summary>
        internal static float PhonePanelScale(float width, float height)
        {
            if (width <= 0f || height <= 0f) return 1f;
            float already = Mathf.Sqrt(width / 1920f * (height / 1080f));
            return Mathf.Max(1f, height / PhoneLayoutHeight / already);
        }

        private void ApplyPanelScale()
        {
            var settings = GetComponent<UIDocument>()?.panelSettings;
            float scale = GameSettings.UiScale * (phoneLayout ? PhonePanelScale(Screen.width, Screen.height) : 1f);
            if (settings != null && !Mathf.Approximately(settings.scale, scale)) settings.scale = scale;
        }

        /// <summary>Called from OnEnable: finds the roots, adds the menu button, applies the current mode.</summary>
        private void SetUpPhoneLayout(VisualElement root)
        {
            documentRoot = root;
            layoutRoot = root.Q("root");
            if (phoneMenuButton == null)
            {
                phoneMenuButton = new Button(TogglePhoneMenu) { name = "phone-menu-button", tooltip = "Skills" };
                phoneMenuButton.AddToClassList("button");
                phoneMenuButton.AddToClassList("phone-menu-button");
                for (int i = 0; i < 3; i++)
                {
                    var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                    bar.AddToClassList("phone-menu-button__bar");
                    phoneMenuButton.Add(bar);
                }
            }
            var headerLeft = root.Q(className: "header__left");
            if (headerLeft != null && phoneMenuButton.parent != headerLeft) headerLeft.Insert(0, phoneMenuButton);

            root.RegisterCallback<GeometryChangedEvent>(_ => ApplyPhoneLayout());
            // Picking a skill from the menu closes it; so does a tap anywhere outside it.
            skillList?.RegisterCallback<ClickEvent>(e =>
            {
                for (var ve = e.target as VisualElement; ve != null && ve != skillList; ve = ve.parent)
                    if (ve.ClassListContains("skill-row")) { SetPhoneMenuOpen(false); return; }
            });
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!IsPhoneMenuOpen || e.target is not VisualElement target) return;
                // A touch can land on the button without the button being the event's target, so its
                // area is checked by position too; otherwise this would close the menu and the button
                // would open it again on the same tap.
                if (skillList.Contains(target) || phoneMenuButton.Contains(target)
                    || phoneMenuButton.worldBound.Contains(e.position)) return;
                SetPhoneMenuOpen(false);
                phoneMenuClosedAt = Time.unscaledTime;
            }, TrickleDown.TrickleDown);

            SetUpPhoneTouch(root);
            phoneLayout = !WantsPhoneLayout(); // force the first apply to run in full
            ApplyPhoneLayout();
        }

        /// <summary>The menu button: opens the skill menu, or closes it when it is open.</summary>
        private void TogglePhoneMenu()
        {
            // One tap, one change: ignore a click that follows a close on the same tap, or a repeat
            // click delivered twice for one touch.
            float now = Time.unscaledTime;
            if (now - phoneMenuClosedAt < PhoneMenuTapWindow || now - phoneMenuToggledAt < PhoneMenuTapWindow) return;
            phoneMenuToggledAt = now;
            SetPhoneMenuOpen(!IsPhoneMenuOpen);
        }

        private bool IsPhoneMenuOpen => documentRoot != null && documentRoot.ClassListContains(PhoneMenuOpenClass);

        private void SetPhoneMenuOpen(bool open) => documentRoot?.EnableInClassList(PhoneMenuOpenClass, open && phoneLayout);

        /// <summary>Called from Update: notices the preview toggle, rotations and a moving notch.</summary>
        private void UpdatePhoneLayout()
        {
            if (documentRoot == null) return;
            TickPhoneTouch();
            // Twice a second is plenty, and keeps the editor preview check off the registry every frame.
            safeAreaTimer += Time.unscaledDeltaTime;
            if (safeAreaTimer < 0.5f) return;
            safeAreaTimer = 0f;
            // Turning the phone round keeps the size but moves the notch to the other side.
            if (WantsPhoneLayout() != phoneLayout || (phoneLayout && Screen.safeArea != appliedSafeArea))
                ApplyPhoneLayout();
        }

        /// <summary>What a style sheet cannot move: also for a page that is made after the layout was chosen.</summary>
        private void ArrangeForPhone()
        {
            if (camp != null) camp.Lower = phoneLayout ? 50f : 0f;
            towerView?.ArrangeForPhone(phoneLayout);
            raidView?.ArrangeForPhone(phoneLayout);
        }

        /// <summary>How far from the left edge a card may begin: on a phone beside the camera, not under it.</summary>
        private float CardsBegin => phoneLayout ? cameraSide : 0f;
        private float cameraSide;

        private void ApplyPhoneLayout()
        {
            if (documentRoot == null || layoutRoot == null) return;
            bool phone = WantsPhoneLayout();
            var panelSize = new Vector2(documentRoot.layout.width, documentRoot.layout.height);
            bool modeChanged = phone != phoneLayout;
            if (!modeChanged && (!phone || (panelSize == appliedPanelSize && Screen.safeArea == appliedSafeArea))) return;
            phoneLayout = phone;
            appliedPanelSize = panelSize;
            appliedSafeArea = Screen.safeArea;

            documentRoot.EnableInClassList("computer", !phone); // for styles that a phone must not get
            documentRoot.EnableInClassList(PhoneClass, phone);
            documentRoot.EnableInClassList("big-slots", !phone); // GearSlot
            PhoneWords.On = phone;
            if (phone && modeChanged) documentRoot.Query<TextElement>().ForEach(SayForPhone);
            if (modeChanged)
            {
                SetPhoneMenuOpen(false);
                RefreshBottomBarVisibility(); // the "last action" row is desktop-only
                // The menu slides over the content, so it is drawn last; on the desktop it is the first column.
                if (phone) skillList?.BringToFront();
                else skillList?.SendToBack();
                ApplySkillListCollapsed(); // the collapsed list is desktop-only
                ArrangeForPhone();
                FrameHeader();
                // A phone has the four fighting skills in the list, a computer on the Combat page; and a phone has no squares and no groups of tabs.
                if (currentSession != null)
                {
                    BuildSkillList();
                    if (selected != null) Select(selected);
                }
                PlaceSidePanels();
            }

            ApplyPanelScale(); // if this changes something the panel is measured anew, which leads back here
            if (!phone || float.IsNaN(panelSize.x) || panelSize.y <= 0)
            {
                foreach (var screen in layoutRoot.Children())
                {
                    if (!screen.ClassListContains("screen")) continue;
                    screen.style.left = screen.style.right = screen.style.top = screen.style.bottom = StyleKeyword.Null;
                }
                return;
            }

            // Keep the screens clear of the notch and rounded corners. Screen.safeArea is in pixels, measured
            // from the bottom; the screens are absolutely placed, so the gap goes on their edges, not padding.
            var safe = Screen.safeArea;
            float toLayout = Screen.width > 0 ? panelSize.x / Screen.width : 0f;
            float left = cameraSide = Mathf.Max(0f, safe.xMin) * toLayout;
            float right = Mathf.Max(0f, Screen.width - safe.xMax) * toLayout;
            float top = Mathf.Max(0f, Screen.height - safe.yMax) * toLayout;
            float bottom = Mathf.Max(0f, safe.yMin) * toLayout;
            foreach (var screen in layoutRoot.Children())
            {
                if (!screen.ClassListContains("screen")) continue;
                screen.style.left = left;
                screen.style.right = right;
                screen.style.top = top;
                screen.style.bottom = bottom;
            }
        }
    }
}
