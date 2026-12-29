using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Rare moments: the find is shown large over a glow for a few seconds, on whatever page the player is, one after the
    /// other. It takes no clicks and needs none. What can be looked at afterwards then waits in the corner as a note.
    /// Ordinary actions never come here.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class RareMoment
        {
            public Texture2D Picture;
            public Color Tint = Color.white;
            /// <summary>The small line on top, the name, and one line of text.</summary>
            public string Above, Title, Text;
            public Cue Sound;
            public float Seconds = 3.5f;
            /// <summary>A rarity's colour, or null for plain gold.</summary>
            public string Look;
            /// <summary>What was won with it, under the text.</summary>
            public Texture2D GiftPicture;
            /// <summary>Asked when the moment is drawn: by then it is known whether the bank had room.</summary>
            public Func<string> Gift;
            /// <summary>The page the note in the corner opens. Null: no note.</summary>
            public Action Open;
            public bool Rang;
        }

        private const int MostMomentsWaiting = 4;
        private const float MomentLeavesSeconds = .3f;

        private readonly List<RareMoment> momentsWaiting = new();
        private RareMoment momentShown;
        private float momentEndsAt;
        private VisualElement momentLayer, momentCard;

        private void SetupRareMoments()
        {
            momentLayer?.RemoveFromHierarchy();
            momentLayer = Div("rare-moments");
            momentLayer.name = "rare-moments";
            momentLayer.pickingMode = PickingMode.Ignore;
            mainScreen?.Add(momentLayer);
        }

        private void ForgetRareMoments()
        {
            momentsWaiting.Clear();
            momentShown = null;
            momentLayer?.Clear();
        }

        /// <param name="first">Shown before what the same blow also turned up.</param>
        private void TellRareMoment(RareMoment moment, bool first = false)
        {
            // Nothing is on the screen or in the way of the sound: it rings at once, also when a window hides the picture.
            if (momentShown == null && momentsWaiting.Count == 0) RingMoment(moment);
            momentsWaiting.Insert(first ? 0 : momentsWaiting.Count, moment);
            if (momentsWaiting.Count <= MostMomentsWaiting) return;
            int oldest = first ? 1 : 0;
            NoteMoment(momentsWaiting[oldest]);
            momentsWaiting.RemoveAt(oldest);
        }

        private static void RingMoment(RareMoment moment)
        {
            if (!moment.Rang) SoundEffects.PlayCue(moment.Sound);
            moment.Rang = true;
        }

        private void NoteMoment(RareMoment moment)
        {
            // Found twice in a row: the note comes after the last time.
            if (moment.Open != null && momentsWaiting.All(m => m == moment || m.Title != moment.Title || m.Text != moment.Text)) ShowGoldNote(moment.Picture, moment.Title, moment.Text, moment.Open);
        }

        private void ShowGoldNote(Texture2D picture, string title, string text, Action open)
        {
            ShowContentToast(picture, title, text, open)?.AddToClassList("content-toast--gold");
        }

        // Called from Update.
        private void TickRareMoments()
        {
            float now = Time.unscaledTime;
            if (momentShown != null)
            {
                if (now < momentEndsAt) return;
                if (momentCard.ClassListContains("rare-moment--in")) { momentCard.RemoveFromClassList("rare-moment--in"); return; }
                if (now < momentEndsAt + MomentLeavesSeconds) return;
                NoteMoment(momentShown);
                momentShown = null;
                momentLayer.Clear();
            }
            if (momentsWaiting.Count == 0 || momentLayer == null || currentSession == null || IsWindowOpen()) return;
            momentShown = momentsWaiting[0];
            momentsWaiting.RemoveAt(0);
            RingMoment(momentShown);
            momentEndsAt = now + momentShown.Seconds;
            DrawMoment(momentShown);
        }

        private void DrawMoment(RareMoment moment)
        {
            momentLayer.Clear();
            DropNotesOf(moment.Title, moment.Text); // it is told large now, and its note comes back afterwards
            momentCard = Div("rare-moment");
            if (moment.Look != null) momentCard.AddToClassList(moment.Look);
            momentCard.EnableInClassList("rare-moment--won", moment.Gift != null);
            // In a fight it is smaller, and it hangs between the two sides: every health bar stays free.
            momentCard.EnableInClassList("rare-moment--fight", WatchesFight);
            momentCard.pickingMode = PickingMode.Ignore;
            var stage = Div("rare-moment__stage");
            var glow = Div("rare-moment__glow");
            glow.style.backgroundImage = CombatPanel.Glow();
            stage.Add(glow);
            var picture = new Image { image = moment.Picture, scaleMode = ScaleMode.ScaleToFit, tintColor = moment.Tint, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("rare-moment__picture");
            if (moment.Tint == Color.white) GearPicture.Show(picture, moment.Picture);
            stage.Add(picture);
            momentCard.Add(stage);
            var words = Div("rare-moment__words");
            words.Add(Words(moment.Above.ToUpperInvariant(), "rare-moment__above"));
            words.Add(Words(moment.Title, "rare-moment__title"));
            if (!string.IsNullOrEmpty(moment.Text)) words.Add(Words(moment.Text, "rare-moment__text"));
            if (moment.Gift != null)
            {
                var gift = Div("rare-moment__gift");
                gift.Add(ContractImage(moment.GiftPicture, "rare-moment__gift-picture"));
                gift.Add(Words(moment.Gift(), "rare-moment__gift-text"));
                words.Add(gift);
            }
            momentCard.Add(words);
            foreach (var part in momentCard.Query<VisualElement>().ToList()) part.pickingMode = PickingMode.Ignore;
            momentLayer.Add(momentCard);
            momentLayer.BringToFront();
            var card = momentCard;
            if (!GameSettings.ScreenEffects) { card.AddToClassList("rare-moment--still"); card.AddToClassList("rare-moment--in"); return; }
            card.schedule.Execute(() => card.AddToClassList("rare-moment--in")).StartingIn(30);
            glow.schedule.Execute(() => glow.AddToClassList("rare-moment__glow--calm")).StartingIn(450);
        }

        // ---- What counts as a rare moment ----

        /// <summary>A geode, a hollow log or a trophy fish that the running work turned up. False: it is told like any other item.</summary>
        private bool TellWorkFind(string itemId, long newCount)
        {
            if (!GameSettings.ItemNotifications || runner?.Current == null || database?.FindItem(itemId) is not { } item || !RareMomentWords.IsFromWork(runner, itemId)) return false;
            if (RareMomentWords.AboveWorkFind(item) is not { } above) return false;
            notifications.AddItem(itemId, item.DisplayName, 1, DateTime.Now);
            TellRareMoment(new RareMoment
            {
                Picture = ItemImage(item), Above = above, Title = item.DisplayName, Text = $"{newCount:N0} in your bank",
                Sound = Cue.RareDrop, Seconds = GearFinds.WorkFindOf(itemId) != null ? 2.4f : 3.5f,
            });
            return true;
        }

        /// <summary>A dungeon's map: large where the fights are, a small note anywhere else. Both say what is open now, or what is still missing.</summary>
        private void OnMapFound(string dungeonId, string name)
        {
            if (currentSession == null) return;
            name = ItemCatalog.DungeonInText(name);
            string gate = combat.Gate(dungeonId), text = gate.Length == 0 ? "The way in is open now." : $"Still to do: {gate}";
            var picture = JournalPicture("map_piece");
            notifications.AddEvent($"You found the map of {name}. {text}", DateTime.Now);
            void Open() { ShowFightingPage(); combatPanel?.ShowDungeon(dungeonId); }
            if (!IsFightPage && !phoneLayout) { SoundEffects.PlayCue(Cue.RareDrop); ShowGoldNote(picture, $"The map of {name}", text, Open); return; }
            TellRareMoment(new RareMoment { Picture = picture, Above = "A map", Title = $"The map of {name}", Text = text, Sound = Cue.RareDrop, Seconds = 4.5f, Open = Open });
        }

        private void TellBossFell(DungeonDefinition dungeon)
        {
            if (currentSession == null || RareMomentWords.LastBoss(dungeon) is not { } boss) return;
            var chest = dungeon.Chest;
            TellRareMoment(new RareMoment
            {
                Picture = boss.Picture, Above = "Dungeon cleared", Title = $"{boss.DisplayName} is beaten", Text = dungeon.DisplayName, Look = "rare-moment--boss",
                GiftPicture = chest != null ? ItemImage(chest) : null,
                Gift = chest == null ? null : () => RareMomentWords.ChestLine(chest, currentSession.Combat.PendingLoot.Any(l => l.item == chest)),
                Sound = Cue.QuestDone, Seconds = 5f, Open = chest == null ? null : () => { if (currentSession.Inventory.Count(chest.Id) > 0) ShowBankItem(chest.Id); else ShowFightingPage(); },
            }, first: true);
        }
    }
}
