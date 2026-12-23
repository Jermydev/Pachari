using System.Collections.Generic;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A night at the fire or a page about somebody (see <see cref="FireNights"/>): a glowing sign on the Quest Board and a dot on its button while one waits, and the
    /// scene itself in the window of the acts, darker and with the light of the fire. It opens by itself only for a player who is at the
    /// board when it comes.
    /// </summary>
    public partial class MainScreenController
    {
        private const long FireComesAfter = 900; // milliseconds: the reward is seen first
        private const long FlickerEvery = 300;

        private Button fireSign;
        private Label fireSignTitle, fireSignHint;

        private void SetUpFireSign(VisualElement root)
        {
            fireSign = root.Q<Button>("quest-fire");
            if (fireSign == null || fireSign.childCount > 0) return;
            fireSign.Add(FireGlow("fire-sign__glow"));
            fireSign.Add(ContractImage(campIcon, "fire-sign__picture"));
            fireSign.Add(fireSignTitle = Words("", "fire-sign__title"));
            fireSign.Add(fireSignHint = Words("", "fire-sign__hint"));
            fireSign.clicked += OpenFireSign;
        }

        private void RefreshFireSign()
        {
            if (fireSign == null || currentSession == null) return;
            var scene = boardTab == BoardTab.Story ? currentSession.Fire.Waiting : null;
            if (scene != null)
            {
                fireSignTitle.text = $"{scene.Kind}: {scene.Title}";
                fireSignHint.text = scene.IsNight ? "Sit down with them" : "Read it";
            }
            // When every page has been read, the last act: it begins with this click and not before.
            bool act = scene == null && boardTab == BoardTab.Story && currentSession.Quests is { LastActWaits: true, ActNews: 0 };
            if (act) (fireSignTitle.text, fireSignHint.text) = (QuestJournal.LastActName, "Begin the last act");
            SetDisplay(fireSign, scene != null || act);
        }

        private void OpenFireSign()
        {
            if (currentSession?.Fire.Waiting is { } scene) ReadFire(scene);
            else BeginLastAct();
        }

        // Where quests are taken and handed in: the board, or a visit to somebody in the town. The last quest there may be paid already, so the people count.
        private bool IsAtQuestBoard => questView?.style.display == DisplayStyle.Flex || town?.Visible == true && IsVisiting;

        private void OnFireCame(FireScene scene)
        {
            RefreshQuestNavigation();
            RefreshFireSign();
            if (!IsAtQuestBoard) return;
            var session = currentSession;
            uiRoot.schedule.Execute(() =>
            {
                if (currentSession == session && IsAtQuestBoard && session.Fire.Waiting == scene && !IsPetGiftOpen && !MustPetGiftWait) ReadFire(scene);
            }).StartingIn(FireComesAfter);
        }

        /// <summary>A page of the story, and in the same go those that follow directly on it and were not read yet.</summary>
        private void ReadFire(FireScene scene)
        {
            if (scene == null || IsActEndingOpen) return;
            var story = new List<ActLeaf>();
            for (var page = scene; page != null; page = currentSession.Fire.Following(page))
                if (page == scene || !currentSession.Fire.IsBehind(page)) story.Add(FireLeaf(page));
            Read(story);
        }

        private ActLeaf FireLeaf(FireScene scene) => new()
        {
            Close = scene.IsNight ? "Back to the fire" : "Close",
            Draw = button => DrawFire(scene, button),
            Turned = () => currentSession?.Fire.Saw(scene),
        };

        private void DrawFire(FireScene scene, string button)
        {
            var texts = OpenActWindow(scene.Kind.ToUpperInvariant(), scene.Title, null, button);
            actEnding.AddToClassList("fire-night");
            var card = actEnding.Q(className: "act-ending__card");
            card.AddToClassList("fire-night__card");
            if (scene.IsNight) card.Insert(0, FireGlow("fire-night__glow"));
            if (scene.Portraits.Count > 0) texts.parent.Insert(0, FireFaces(scene, "fire-night__faces"));
            AddStoryPage(texts, scene.Title, scene.Text, currentSession.Fire.WasSeen(scene), text => BookText.Page(text, "act-ending__text", currentSession.ProfileName));
            ChangeFaceOnTheWay(scene.Title, texts);
        }

        /// <summary>Those who sit at the fire that night, with their names.</summary>
        private static VisualElement FireFaces(FireScene scene, string style)
        {
            var faces = Div(style);
            foreach (string portrait in scene.Portraits)
            {
                string name = FaceName(portrait);
                var face = Div("fire-face");
                face.name = "face-" + name.ToLowerInvariant();
                face.Add(PersonFace(new PersonPage { Name = name, Portrait = portrait }, "fire-face__picture"));
                face.Add(Words(name, "story-face__name"));
                faces.Add(face);
            }
            return faces;
        }

        /// <summary>"veyra_before" is a picture of Veyra.</summary>
        internal static string FaceName(string portrait)
        {
            string name = portrait.Split('_')[0];
            return name.Length == 0 ? "?" : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        private static VisualElement FireGlow(string style)
        {
            var glow = Div("fire-glow", style);
            glow.pickingMode = PickingMode.Ignore;
            glow.style.backgroundImage = CombatPanel.Glow();
            glow.schedule.Execute(() => { if (GameSettings.ScreenEffects) glow.style.opacity = Random.Range(.7f, 1f); }).Every(FlickerEvery);
            return glow;
        }

        /// <summary>
        /// The pages of the act on show that the player has come to: those that an older save had gone past count as read when they stand on the screen.
        /// A page that still waits at the Quest Board goes on waiting there.
        /// </summary>
        private void ReadPagesInView(ScrollView scroll)
        {
            if (currentSession?.Fire is not { } fire) return;
            var view = scroll.contentViewport.worldBound;
            foreach (var element in scroll.Query(className: "fire-page").ToList())
                if (fire.Find(element.name) is { } page && fire.IsBehind(page) && element.worldBound.height > 0 && element.worldBound.yMin < view.yMax && element.worldBound.yMax > view.yMin) fire.Saw(page);
        }

        /// <summary>The scene in its place in the main story of the journal.</summary>
        private void AddFire(VisualElement sheet, FireScene scene)
        {
            var night = Div("fire-page");
            night.name = scene.Id;
            night.Add(Words($"{scene.Kind}: {scene.Title}", "stories__number", "fire-page__title"));
            if (scene.Portraits.Count > 0) night.Add(FireFaces(scene, "fire-page__faces"));
            night.Add(BookText.Page(scene.Text, "stories__text", currentSession.ProfileName));
            sheet.Add(night);
        }
    }
}
