using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The trophies of the camp: the button beside the fire and the window to choose what stands at each place. The rules are
    /// in Trophies, the drawing at the fire in CampProps.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement trophyBody;
        private int trophyPlace;
        private Vector2 trophyScroll;
        private bool IsTrophiesOpen => IsFightWindowOpen && trophyBody?.panel != null;

        private void SetupTrophies(VisualElement root)
        {
            root.Q("camp-trophies")?.RemoveFromHierarchy();
            if ((root.Q("camp-requests") ?? root.Q("camp-party")) is { parent: not null } above)
            {
                var banner = new Button(ShowTrophies) { name = "camp-trophies", tooltip = "Choose what you show at your camp" };
                banner.AddToClassList("camp-party");
                banner.AddToClassList("camp-requests");
                banner.Add(Picture(RaidView.TrophyPicture("mirejaw"), "camp-requests__picture"));
                banner.Add(Words("Trophies", "camp-party__text"));
                foreach (var part in banner.Children()) part.pickingMode = PickingMode.Ignore;
                above.parent.Insert(above.parent.IndexOf(above) + 1, banner);
            }
            if (camp != null) (camp.Props.TrophyClicked, camp.Props.PetClicked) = (ShowTrophies, id => { if (id == 0) OpenBoardTab(BoardTab.Companions); else ShowFriend(id); }); // a friend's stands on the page of that friend
        }

        private void BindTrophies(GameSession session)
        {
            (trophyPlace, trophyScroll) = (0, Vector2.zero);
            session.Trophies.Changed += OnTrophiesChanged;
            session.Trophies.Earned += OnTrophiesEarned;
            session.Companions.Changed += RefreshCamp; // one of them sits at the fire
        }

        private void UnbindTrophies()
        {
            currentSession.Trophies.Changed -= OnTrophiesChanged;
            currentSession.Trophies.Earned -= OnTrophiesEarned;
            currentSession.Companions.Changed -= RefreshCamp;
        }

        private void OnTrophiesChanged()
        {
            RefreshCamp();
            if (IsTrophiesOpen) DrawTrophies();
        }

        private void OnTrophiesEarned(IReadOnlyList<Trophy> trophies)
        {
            string names = string.Join(", ", trophies.Select(t => t.Name)), title = trophies.Count == 1 ? "New trophy" : $"{trophies.Count} new trophies";
            notifications.AddEvent($"{title} for your camp: {names}", DateTime.Now);
            ShowContentToast(PictureOf(trophies[0].Picture, database), title, $"{names}. You can put {(trophies.Count == 1 ? "it" : "them")} up at your camp.", ShowTrophies);
            if (IsTrophiesOpen) DrawTrophies();
        }

        /// <summary>What stands at the fire: the player's own trophies, or in a friend's camp those of that friend.</summary>
        private string TrophiesAtTheFire => campLink is { Players: { Count: > 0 } } ? campLink.HostTrophies : currentSession?.Trophies.Shown;

        private void ShowTrophies()
        {
            if (uiRoot == null || currentSession == null) return;
            OpenFightWindow("trophy-window", "Trophies at your camp", "trophies").Add(trophyBody = Div("journal"));
            var trophies = currentSession.Trophies;
            trophyPlace = Enumerable.Range(0, Trophies.Places.Count).FirstOrDefault(i => trophies.At(i) == null);
            DrawTrophies();
        }

        private void DrawTrophies()
        {
            string focused = (trophyBody.panel?.focusController.focusedElement as VisualElement)?.name;
            trophyBody.Clear();
            var trophies = currentSession.Trophies;
            bool visiting = campLink is { Players: { Count: > 0 } } && !Online.OnlineServices.Lobby.IsHost;
            trophyBody.Add(Words(visiting ? "You are at a friend's camp now, so you see their trophies there. Yours stand at your own camp."
                : "Pick a place, then a trophy for it. Friends who sit at your fire see them, too.", "journal__text"));
            var places = Div("trophies__places");
            for (int i = 0; i < Trophies.Places.Count; i++) places.Add(PlaceCard(i));
            trophyBody.Add(places);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "trophy-list" };
            scroll.AddToClassList("sets__pieces");
            var earned = trophies.Catalog.All.Where(trophies.IsEarned).ToList();
            var missing = trophies.Catalog.All.Except(earned).ToList();
            scroll.Add(Words($"Your trophies: {earned.Count}", "trophies__heading"));
            if (earned.Count == 0) scroll.Add(Words("None yet. The first dungeon boss you beat gives you one.", "journal__text", "trophies__none"));
            AddTiles(earned, true);
            if (missing.Count > 0) scroll.Add(Words($"Still to earn: {missing.Count}", "trophies__heading"));
            AddTiles(missing, false);
            trophyBody.Add(scroll);
            KeepScroll(scroll, trophyScroll, at => trophyScroll = at);
            if (!string.IsNullOrEmpty(focused)) (trophyBody.Q<Button>(focused) is { enabledSelf: true } same ? same : trophyBody.Q<Button>("trophy-place-" + trophyPlace))?.Focus();

            void AddTiles(List<Trophy> list, bool have)
            {
                var grid = Div("sets__grid");
                foreach (var trophy in list) grid.Add(TrophyTile(trophy, have));
                scroll.Add(grid);
            }
        }

        private VisualElement PlaceCard(int place)
        {
            var trophies = currentSession.Trophies;
            var shown = trophies.At(place);
            var card = Div("trophies__place");
            var pick = new Button(() => { trophyPlace = place; DrawTrophies(); }) { name = "trophy-place-" + place, tooltip = "Choose what stands here" };
            pick.AddToClassList("records-row");
            pick.AddToClassList("trophies__pick");
            pick.EnableInClassList("stories__story--shown", trophyPlace == place);
            pick.Add(ContractImage(shown != null ? PictureOf(shown.Picture, database) : CampProps.StandPicture(place), "trophies__picture"));
            var words = Div("secrets__words");
            words.Add(Words(Trophies.Places[place], "stories__count"));
            words.Add(Words(shown?.Name ?? "Empty", "secrets__name"));
            pick.Add(words);
            card.Add(pick);
            var down = SmallButton("Take down", () => { trophies.TakeDown(place); trophyPlace = place; SoundEffects.PlayCue(Cue.Unequip); DrawTrophies(); });
            down.name = "trophy-down-" + place;
            down.SetEnabled(shown != null);
            card.Add(down);
            return card;
        }

        private VisualElement TrophyTile(Trophy trophy, bool earned)
        {
            var trophies = currentSession.Trophies;
            int at = trophies.PlaceOf(trophy);
            var tile = new Button(() => { if (trophies.Put(trophyPlace, trophy)) SoundEffects.PlayCue(Cue.Equip); }) { name = "trophy-" + trophy.Id };
            tile.tooltip = earned ? $"{trophy.How}{(trophy.Told.Length > 0 ? "\n" + trophy.Told : "")}\nClick to put it on the {Trophies.Places[trophyPlace].ToLowerInvariant()}" : trophy.How;
            tile.AddToClassList("records-row");
            tile.AddToClassList("sets__piece");
            tile.AddToClassList("trophies__tile");
            tile.EnableInClassList("sets__piece--missing", !earned);
            tile.EnableInClassList("trophies__tile--up", at >= 0);
            var picture = ContractImage(PictureOf(trophy.Picture, database), "trophies__picture");
            if (!earned) picture.tintColor = CompanionArt.SilhouetteTint;
            tile.Add(picture);
            var words = Div("secrets__words");
            words.Add(Words(trophy.Name, "secrets__name"));
            words.Add(Words(at >= 0 ? $"On show: {Trophies.Places[at].ToLowerInvariant()}" : trophy.How, "secrets__text"));
            tile.Add(words);
            return tile;
        }
    }
}
