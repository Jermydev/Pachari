using Pachari.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Fingers instead of a mouse, on the phone layout. A tap does what a click does. A finger that rests on something shows what
    /// the mouse would show there (an item's card, a skill's card, a line of help) until it is lifted, and then the button under
    /// it is not pressed. The phone's back button closes the topmost window, and at the end leads out of the game.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>Shows the cards that open under a finger. Without it they stay unseen, or every tap would make one flash.</summary>
        private const string PhoneHoldClass = "phone--hold";
        /// <summary>Seconds a finger rests before it means "tell me about this".</summary>
        internal const float PhoneHoldAfter = 0.35f;
        /// <summary>Millimeters a resting finger may roll. More is the start of scrolling.</summary>
        private const float PhoneHoldSlack = 2f;
        private const float PhoneLeaveWindow = 2.5f;

        private VisualElement phoneTouchRoot;
        private bool phoneDown, phoneHeld, phoneMoved, phoneSwallow;
        private Vector2 phoneDownAt;
        private float phoneDownSince, phoneBackAt = float.NegativeInfinity;

        private void SetUpPhoneTouch(VisualElement root)
        {
            if (phoneTouchRoot == root) return;
            phoneTouchRoot = root;
            // Cards and rows are clicked, buttons are let go of: a button that holds the finger is asked itself (HoldPhone).
            root.RegisterCallback<ChangeEvent<string>>(e => { if (phoneLayout && e.target is TextElement words) SayForPhone(words); });
            root.RegisterCallback<ClickEvent>(e => { if (phoneSwallow) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
        }

        // "Tap" for "Click" (PhoneWords). What a player types into a box stays as it is.
        private static void SayForPhone(TextElement words)
        {
            if (words.ClassListContains("unity-text-element--inner-input-field-component")) return;
            string now = words.text, said = PhoneWords.For(now);
            if (said != now) ((INotifyValueChanged<string>)words).SetValueWithoutNotify(said);
        }

        // Called in every frame, on computers as well: there it only asks one bool.
        private void TickPhoneTouch()
        {
            if (!phoneLayout) { if (phoneHeld) EndPhoneHold(); return; }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) PhoneBack();

            bool down = PhoneFinger(out var at);
            if (down && !phoneDown) (phoneDownAt, phoneDownSince, phoneMoved, phoneSwallow) = (at, Time.unscaledTime, false, false);
            if (down && !phoneMoved) phoneMoved = !phoneHeld && (at - phoneDownAt).magnitude > PhoneHoldSlack * PhonePixelsPerMillimeter;
            if (down && !phoneHeld && !phoneMoved && Time.unscaledTime - phoneDownSince >= PhoneHoldAfter) HoldPhone(at);
            if (!down && phoneDown && phoneHeld) EndPhoneHold();
            phoneDown = down;
        }

        private static float PhonePixelsPerMillimeter => (Screen.dpi > 0f ? Screen.dpi : 160f) / 25.4f;

        // The first finger, in pixels from the lower left corner. In the editor's preview the mouse is the finger.
        private static bool PhoneFinger(out Vector2 at)
        {
            at = default;
            if (Touchscreen.current?.primaryTouch is { } touch && touch.press.isPressed) { at = touch.position.ReadValue(); return true; }
#if UNITY_EDITOR
            if (Mouse.current is { } mouse && mouse.leftButton.isPressed) { at = mouse.position.ReadValue(); return true; }
#endif
            return false;
        }

        private void HoldPhone(Vector2 pixels)
        {
            var panel = phoneTouchRoot?.panel;
            if (panel == null || Screen.width <= 0) return;
            phoneMoved = true; // asked once for each touch
            var size = phoneTouchRoot.layout.size;
            var at = new Vector2(pixels.x / Screen.width * size.x, (1f - pixels.y / Screen.height) * size.y);
            // A picture that moves with the finger, such as a slider, explains nothing.
            if (!IsItemOrSkillBoxOpen() && hoverBox?.ShowAt(at) != true) return;
            phoneHeld = phoneSwallow = true;
            phoneTouchRoot.AddToClassList(PhoneHoldClass);
            foreach (int id in new[] { PointerId.touchPointerIdBase, PointerId.mousePointerId })
                if (panel.GetCapturingElement(id) is VisualElement holder)
                    holder.RegisterCallbackOnce<PointerUpEvent>(LetGoUnpressed, TrickleDown.TrickleDown);
        }

        // The button is let go of without having been pressed.
        private static void LetGoUnpressed(PointerUpEvent e)
        {
            e.StopImmediatePropagation();
            (e.currentTarget as VisualElement)?.ReleasePointer(e.pointerId);
        }

        private void EndPhoneHold()
        {
            phoneHeld = false;
            phoneTouchRoot?.RemoveFromClassList(PhoneHoldClass);
            hoverBox?.Hide();
            HideEquipmentTooltip();
            // The click of this finger comes in the same frame or the next.
            phoneTouchRoot?.schedule.Execute(() => { if (!phoneHeld) phoneSwallow = false; }).StartingIn(100);
        }

        /// <summary>The phone's back button or gesture: the topmost menu or window goes, one at a time. With nothing open, twice leads out.</summary>
        private void PhoneBack()
        {
            if (IsPhoneMenuOpen) { SetPhoneMenuOpen(false); return; }
            if (currentSession != null && CloseOnPhone()) return;
            if (currentSession == null) { PhoneHost.GoToBackground(); return; }
            if (Time.unscaledTime - phoneBackAt < PhoneLeaveWindow) { phoneBackAt = float.NegativeInfinity; PhoneHost.GoToBackground(); return; }
            phoneBackAt = Time.unscaledTime;
            ShowNotice("Press back again to leave. Your work goes on while you are away.", listed: false);
        }

        // As Escape and a controller's B do it (Shortcuts, Pad), but never by opening something. False when nothing was open.
        private bool CloseOnPhone()
        {
            bool menu = IsSoundPanelOpen || IsNotificationsOpen || IsCompletionOpen || IsDebugSkillsOpen || IsGoalsOpen || IsMoreMenuOpen;
            if (!menu && pad.PressTop(b => b.text == "Back")) return true;
            if (IsFishingMenuOpen) { CloseFishingMenu(); return true; }
            bool closesTop = IsHelpOpen || IsItemInfoOpen || IsShown(gearMoment) || IsSkillPartyOpen || IsPetGiftOpen || IsActEndingOpen || IsShown(welcomeModal);
            if ((!IsShortcutBlocked() || closesTop) && CloseTopWindow()) return true;
            if (!IsWindowOpen() && bank?.CloseItem() == true) return true;
            return pad.PressTop(UiFeel.IsWindowClose) || IsWindowOpen(); // a window that wants an answer stays
        }
    }
}
