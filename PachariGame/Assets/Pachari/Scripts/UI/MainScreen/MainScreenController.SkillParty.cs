using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The party for level 99 in a skill: fireworks in the skill's color, a fanfare and a card with the player's name that
    /// can be saved as a picture. Never during a fight or over another window: it waits, also until the next start of the
    /// game (see MaxedSkills). A click anywhere beside the buttons closes it.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement skillParty, skillPartyCard;
        private Fireworks skillPartyFireworks;
        private FireLitFigure skillPartyFigure;
        private Image skillPartyIcon;
        private Label skillPartySkill, skillPartyTitle, skillPartyName, skillPartyWhen, skillPartyNote;
        private Button skillPartySave;
        private MaxedSkill skillPartyShown;
        private MaxedSkills boundMaxed;
        private float skillPartyBegan; // long ago for a card that is only looked at again

        private static readonly Dictionary<string, Color> SkillColours = new()
        {
            ["woodcutting"] = new(.56f, .82f, .36f), ["mining"] = new(.46f, .60f, .86f), ["fishing"] = new(.36f, .76f, .96f), ["herbalism"] = new(.66f, .92f, .48f),
            ["farming"] = new(.98f, .82f, .36f), ["hunting"] = new(.90f, .62f, .36f), ["smithing"] = new(1f, .56f, .24f), ["woodworking"] = new(.88f, .68f, .42f),
            ["cooking"] = new(1f, .66f, .42f), ["alchemy"] = new(.74f, .52f, 1f), ["leatherworking"] = new(.84f, .56f, .38f), ["weaving"] = new(.96f, .60f, .78f),
            ["runecarving"] = new(.40f, .84f, .80f),
            ["melee"] = new(1f, .44f, .38f), ["ranged"] = new(.48f, .88f, .56f), ["magic"] = new(.48f, .66f, 1f), ["defence"] = new(.72f, .80f, .88f),
        };

        internal static Color ColourOfSkill(string skillId) => skillId != null && SkillColours.TryGetValue(skillId, out var colour) ? colour : new Color(1f, .84f, .46f);

        private bool IsSkillPartyOpen => skillPartyShown != null;

        private void SetupSkillParty(VisualElement root)
        {
            skillParty?.RemoveFromHierarchy();
            skillPartyShown = null;
            skillParty = Div("modal", "skill-party");
            skillParty.name = "skill-party";
            skillPartyFireworks = new Fireworks();
            skillParty.Add(skillPartyFireworks);
            var column = Div("skill-party__column");
            skillPartyCard = Div("modal__panel", "skill-party__card");
            skillPartyCard.Add(Words($"LEVEL {XpTable.MaxLevel}", "skill-party__level"));
            var pictures = Div("skill-party__pictures");
            skillPartyIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            skillPartyIcon.AddToClassList("skill-party__icon");
            skillPartyFigure = new FireLitFigure();
            skillPartyFigure.AddToClassList("skill-party__figure");
            pictures.Add(skillPartyFigure);
            pictures.Add(skillPartyIcon);
            skillPartyCard.Add(pictures);
            skillPartyCard.Add(skillPartySkill = Words("", "modal__title", "skill-party__skill"));
            skillPartyCard.Add(skillPartyTitle = Words("", "skill-party__title"));
            skillPartyCard.Add(skillPartyName = Words("", "skill-party__name"));
            skillPartyName.enableRichText = false;
            skillPartyCard.Add(skillPartyWhen = Words("", "skill-party__when"));
            skillPartyCard.Add(Words("PACHARI", "skill-party__game")); // a saved picture is shown to people who don't know the game
            column.Add(skillPartyCard);
            // Under the card and not on it, so they are not in the saved picture.
            var buttons = Div("skill-party__buttons");
            skillPartySave = new Button(SaveSkillPartyPicture) { text = "Save picture", name = "skill-party-save", tooltip = "Saves this card in your Pictures, in the folder Pachari" };
            var close = new Button(CloseSkillParty) { text = "Wonderful!", name = "skill-party-close" };
            foreach (var button in new[] { skillPartySave, close }) { button.AddToClassList("button"); button.AddToClassList("skill-party__button"); buttons.Add(button); }
            close.AddToClassList("button--primary");
            column.Add(buttons);
            column.Add(skillPartyNote = Words("", "skill-party__note"));
            skillParty.Add(column);
            skillParty.RegisterCallback<ClickEvent>(e => { if (e.target is not Button) CloseSkillParty(); });
            SetDisplay(skillParty, false);
            root.Add(skillParty);
            skillParty.schedule.Execute(ShowNextSkillParty).Every(500);
        }

        private void BindSkillParty(GameSession session)
        {
            if (boundMaxed != null) boundMaxed.Reached -= OnSkillMaxed;
            boundMaxed = session?.Maxed;
            if (boundMaxed != null) boundMaxed.Reached += OnSkillMaxed;
            CloseSkillParty();
        }

        // Told at once; the party itself comes when there is peace for it.
        private void OnSkillMaxed(MaxedSkill made)
        {
            var skill = database?.Get(made.skill);
            if (skill == null) return;
            notifications.AddEvent($"Level {XpTable.MaxLevel} {CombatManager.InSkill(skill)}!", DateTime.Now);
            if (IsFightingNow) ShowContentToast(skill.Icon, $"Level {XpTable.MaxLevel} {CombatManager.InSkill(skill)}!", "The party starts when your fight is over.", null);
        }

        private bool IsFightingNow => combat != null && combat.IsActive || currentSession != null && (currentSession.Raids.IsFighting || currentSession.Tower.IsRunning);

        /// <summary>A friend asks to trade or calls for a party: that goes first, they are waiting for an answer.</summary>
        private bool SomeoneCalls => tradeLink != null && tradeLink.Stage == TradeStage.Asked || partyCalls.Current != null && partyCalls.IsNew;

        // The same moments in which a help window would be in the way.
        private bool MustSkillPartyWait => IsFightingNow || SomeoneCalls || GameSettings.InBackground || GameSettings.SmallWindow || !IsShown(mainScreen) || IsHelpOpen || IsHelpUnwelcome("")
            || IsTyping(shortcutKeys?.focusController?.focusedElement as VisualElement); // it takes the keys: Enter in the chat would close it unseen

        private void ShowNextSkillParty()
        {
            if (IsSkillPartyOpen && (SomeoneCalls || IsFightingNow))
            {
                // It never covers a call or a fight. Cut short, it comes again afterwards.
                if (Time.unscaledTime - skillPartyBegan < Fireworks.Seconds) skillPartyShown.celebrated = false;
                CloseSkillParty();
                return;
            }
            if (currentSession?.Maxed.Waiting is not { } next || MustSkillPartyWait) return;
            next.celebrated = true;
            ShowSkillParty(next, true);
        }

        /// <param name="first">The real party; otherwise only the card, to look at it again.</param>
        private void ShowSkillParty(MaxedSkill made, bool first)
        {
            var skill = database?.Get(made.skill);
            if (skill == null || skillParty == null) return;
            HideEquipmentTooltip();
            hoverBox?.Hide();
            skillPartyShown = made;
            skillPartyBegan = first ? Time.unscaledTime : float.NegativeInfinity;
            var colour = ColourOfSkill(skill.Id);
            skillPartyIcon.image = skill.Icon;
            skillPartySkill.text = skill.DisplayName;
            skillPartySkill.style.color = Color.Lerp(colour, Color.white, .35f);
            skillPartyTitle.text = currentSession.Titles.Catalog?.Find("skill." + skill.Id)?.Name ?? "";
            skillPartyName.text = currentSession.ProfileName;
            skillPartyWhen.text = SkillPartyWhen(made);
            skillPartyCard.style.borderTopColor = skillPartyCard.style.borderBottomColor = skillPartyCard.style.borderLeftColor = skillPartyCard.style.borderRightColor = colour;
            SetNote("");
            DrawSkillPartyFigure();
            SetDisplay(skillParty, true);
            skillParty.BringToFront();
            skillParty.Q<Button>("skill-party-close").Focus(); // Enter and the controller's button close it too
            bool lively = GameSettings.ScreenEffects;
            skillPartyCard.EnableInClassList("skill-party__card--in", !lively);
            if (lively) skillParty.schedule.Execute(() => skillPartyCard.AddToClassList("skill-party__card--in")).StartingIn(60);
            if (!first) return;
            if (lively) skillPartyFireworks.Begin(colour, made.skill.Length + (int)(made.utcTicks % 1000));
            SoundEffects.PlayMoment(SoundEffects.Level99);
        }

        /// <summary>"December 20, 2026, after 412 hours of work".</summary>
        internal static string SkillPartyWhen(MaxedSkill made)
        {
            string day = made.Utc.ToLocalTime().ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
            double hours = made.seconds / 3600;
            return hours < 1 ? day : $"{day}, after {Math.Round(hours):N0} {(Math.Round(hours) == 1 ? "hour" : "hours")} of work";
        }

        // The player as they sit at the camp fire, with their outfit.
        private void DrawSkillPartyFigure()
        {
            string style = LocalCampStyle;
            int character = Pachari.UI.CampView.CharacterFor(style, LocalCampLevel(style));
            var sprite = Resources.Load<Texture2D>($"Pachari/CampSeats/near_{character}");
            if (sprite == null) return;
            if (skillPartyFigure.userData as Texture2D != sprite)
            {
                skillPartyFigure.SetSprite(sprite, new Vector2(60, 10), true);
                skillPartyFigure.userData = sprite;
            }
            skillPartyFigure.SetLook(Wardrobe.LookText(currentSession.Wardrobe.OutfitId, currentSession.Wardrobe.DyeId), Color.white, character, false);
            skillPartyFigure.ApplyLight(.5f);
        }

        private void CloseSkillParty()
        {
            if (skillPartyShown == null) return;
            skillPartyShown = null;
            skillPartyFireworks.End();
            SetDisplay(skillParty, false);
            SoundEffects.EndMoment();
        }

        private void SetNote(string text)
        {
            skillPartyNote.text = text;
            skillPartySave.SetEnabled(true);
        }

        private void SaveSkillPartyPicture()
        {
            if (skillPartyShown == null) return;
            skillPartySave.SetEnabled(false);
            StartCoroutine(TakeSkillPartyPicture($"{currentSession.ProfileName} {skillPartySkill.text} {XpTable.MaxLevel}"));
        }

        // What the player sees of the card is what they get: the finished frame, cut to the card.
        private IEnumerator TakeSkillPartyPicture(string name)
        {
            yield return new WaitForEndOfFrame();
            var screen = ScreenCapture.CaptureScreenshotAsTexture();
            string file = null;
            if (screen != null)
            {
                var area = PixelsOf(skillPartyCard.worldBound, uiRoot.worldBound, screen.width, screen.height);
                if (area.width > 0 && area.height > 0)
                {
                    var card = new Texture2D(area.width, area.height, TextureFormat.RGB24, false);
                    card.SetPixels(screen.GetPixels(area.x, area.y, area.width, area.height));
                    file = PictureFolder.Save(name, card.EncodeToPNG());
                    Destroy(card);
                }
                Destroy(screen);
            }
            if (skillPartyShown == null) yield break;
            SetNote(file != null ? "Saved in your Pictures, in the folder Pachari." : "The picture could not be saved.");
            if (file != null) PictureFolder.Open();
        }

        /// <summary>Where a part of the screen is in a screenshot, whose rows count from the bottom.</summary>
        internal static RectInt PixelsOf(Rect part, Rect whole, int width, int height)
        {
            if (whole.width <= 0 || whole.height <= 0) return default;
            float across = width / whole.width, down = height / whole.height;
            int x = Mathf.Clamp(Mathf.RoundToInt((part.x - whole.x) * across), 0, width), right = Mathf.Clamp(Mathf.RoundToInt((part.xMax - whole.x) * across), 0, width);
            int top = Mathf.Clamp(Mathf.RoundToInt((part.y - whole.y) * down), 0, height), bottom = Mathf.Clamp(Mathf.RoundToInt((part.yMax - whole.y) * down), 0, height);
            return new RectInt(x, height - bottom, right - x, bottom - top);
        }

        /// <summary>The line at the top of the welcome back window.</summary>
        private void AddMaxedSkills(VisualElement details, OfflineReport report)
        {
            foreach (string id in report.MaxedSkills)
                if (database?.Get(id) is { } skill)
                {
                    var line = Div("welcome-maxed");
                    var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("welcome-maxed__icon");
                    line.Add(icon);
                    line.Add(Words($"You reached level {XpTable.MaxLevel} {CombatManager.InSkill(skill)} while you were away!", "welcome-maxed__text"));
                    details.Add(line);
                }
        }
    }
}
