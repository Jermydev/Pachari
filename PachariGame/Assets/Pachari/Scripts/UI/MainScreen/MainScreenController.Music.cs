using System;
using System.Collections.Generic;
using Pachari.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The music window behind the three dots, and the small line that names a song when it starts. The music itself is in MusicPlayer.</summary>
    public partial class MainScreenController
    {
        private VisualElement musicWindow, songLine;
        private Slider musicPlace;
        private SliderTip musicPlaceTip;
        private Label musicTitle, musicMood, musicTime, songLineText;
        private MusicGlyph musicPlaySign, musicShuffleSign;
        private Button musicShuffle;
        private readonly List<(Song song, VisualElement row)> musicRows = new();
        private IVisualElementScheduledItem songLineHide;
        private bool IsMusicOpen => musicWindow != null;

        private void SetupMusic(VisualElement root)
        {
            var settings = root.Q<Button>("sound-button");
            if (settings != null && root.Q<Button>("header-music") == null)
            {
                var button = new Button { name = "header-music", text = "Music", tooltip = "See which song plays, pick another and switch off songs you don't like" };
                button.AddToClassList("button");
                button.AddToClassList("header-new-button");
                settings.parent.Insert(settings.parent.IndexOf(settings), button);
                button.clicked += ShowMusic;
            }
            songLine?.RemoveFromHierarchy();
            songLine = new VisualElement { name = "song-line", pickingMode = PickingMode.Ignore };
            songLine.AddToClassList("song-line");
            songLine.Add(new MusicGlyph(MusicGlyph.Sign.Note));
            songLineText = new Label { pickingMode = PickingMode.Ignore };
            songLineText.AddToClassList("song-line__text");
            songLine.Add(songLineText);
            mainScreen.Add(songLine);
            songLineHide = songLine.schedule.Execute(() => songLine.RemoveFromClassList("song-line--shown"));
            songLineHide.Pause();
        }

        private void StopMusicWindow()
        {
            MusicPlayer.SongChanged -= OnSongChanged;
            MusicPlayer.InFight = false;
            CloseMusic();
        }

        // A raid, a dungeon or the tower: the music asks for an epic song. Called every frame, so it only compares.
        private void TickMusic() => MusicPlayer.InFight = currentSession != null &&
            (currentSession.Raids.IsFighting || currentSession.Tower.IsRunning || combat != null && combat.IsActive && combat.DungeonWave > 0);

        private void OnSongChanged(Song song, bool began)
        {
            RefreshMusic();
            if (song == null || !began || !MusicChoices.Announce || currentSession == null || IsMusicOpen || MusicPlayer.Muted || Pachari.Game.GameSettings.MasterMuted) return;
            // With the skill list folded it stands beside it; on the fight page the Defence line is there, so it says nothing.
            bool folded = uiRoot?.Q(className: "skill-list--collapsed") != null;
            if (folded && IsFightPage) return;
            songLine.EnableInClassList("song-line--beside", folded);
            songLineText.text = $"Now playing: {song.Title}";
            songLine.AddToClassList("song-line--shown");
            songLineHide.ExecuteLater(4500);
        }

        private void CloseMusic()
        {
            musicWindow?.RemoveFromHierarchy();
            musicWindow = null;
            musicRows.Clear();
        }

        private void ShowMusic()
        {
            if (uiRoot == null) return;
            CloseMusic();
            songLine?.RemoveFromClassList("song-line--shown");
            var shade = musicWindow = RecordElement(uiRoot, new VisualElement { name = "music-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseMusic(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("music-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Music", "title");
            RecordButton(header, "Close", CloseMusic).name = "music-close";

            var now = Part(panel, "music-now");
            musicTitle = Text(now, "music-now__title");
            musicMood = Text(now, "music-now__mood");
            // The time bar: click anywhere on it or drag, and the song goes on from there.
            musicPlace = new Slider(0f, 1f) { name = "music-place", tooltip = "Click or drag to go to another part of the song" };
            musicPlace.AddToClassList("music-now__bar");
            now.Add(musicPlace);
            Song heldSong = null;
            musicPlace.RegisterCallback<PointerDownEvent>(_ => heldSong = MusicPlayer.NowPlaying, TrickleDown.TrickleDown);
            musicPlaceTip = SliderTip.On(musicPlace, at => Clock(at * MusicPlayer.Position.length), at =>
            {
                if (heldSong == null || heldSong == MusicPlayer.NowPlaying) MusicPlayer.Seek(at * MusicPlayer.Position.length); // else another song began meanwhile
                heldSong = null;
                RefreshMusicTime();
            });
            musicTime = Text(now, "music-now__time");

            var buttons = Part(now, "music-buttons");
            (musicShuffle, musicShuffleSign) = SignButton(buttons, "music-shuffle", MusicGlyph.Sign.Shuffle, "", () => { MusicChoices.Shuffle = !MusicChoices.Shuffle; RefreshMusic(); });
            SignButton(buttons, "music-back", MusicGlyph.Sign.Back, "Back", () => { MusicPlayer.PreviousSong(); RefreshMusic(); });
            (_, musicPlaySign) = SignButton(buttons, "music-play", MusicGlyph.Sign.Pause, "Play or pause", ToggleMusicPlaying);
            SignButton(buttons, "music-next", MusicGlyph.Sign.Next, "Next", () => { MusicPlayer.NextSong(); RefreshMusic(); });

            var loud = Part(panel, "music-volume");
            Text(loud, "music-volume__name").text = "Volume";
            var slider = new Slider(0f, 1f) { name = "music-window-volume", value = MusicPlayer.Volume };
            slider.AddToClassList("music-volume__slider");
            slider.RegisterValueChangedCallback(e => { if (musicVolume != null) musicVolume.value = e.newValue; else MusicPlayer.Volume = e.newValue; });
            loud.Add(slider);
            SliderTip.On(slider, SliderTip.Percent);

            RecordLabel(panel, "Click a song to play it. Switch it off and it never comes by itself again.", "note").AddToClassList("music-note");
            var list = (ScrollView)RecordElement(panel, new ScrollView(ScrollViewMode.Vertical) { name = "music-list" }, "list");
            list.AddToClassList("music-list");
            foreach (var song in SongBook.Present) list.Add(SongRow(song));
            // The list is longer than the window: it opens at the song that plays.
            list.contentContainer.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                foreach (var (song, row) in musicRows) if (song == MusicPlayer.NowPlaying) list.ScrollTo(row);
            });

            var announce = new Toggle("Show the name when a song starts") { name = "music-announce", value = MusicChoices.Announce };
            announce.AddToClassList("settings-panel__toggle");
            announce.AddToClassList("music-announce");
            announce.RegisterValueChangedCallback(e => MusicChoices.Announce = e.newValue);
            panel.Add(announce);

            RefreshMusic();
            panel.schedule.Execute(RefreshMusicTime).Every(250);

            static VisualElement Part(VisualElement parent, string style)
            {
                var part = new VisualElement();
                part.AddToClassList(style);
                parent.Add(part);
                return part;
            }
            static Label Text(VisualElement parent, string style)
            {
                var label = new Label { enableRichText = false };
                label.AddToClassList(style);
                parent.Add(label);
                return label;
            }
        }

        private static (Button, MusicGlyph) SignButton(VisualElement parent, string name, MusicGlyph.Sign sign, string tooltip, Action action)
        {
            var button = new Button(action) { name = name, tooltip = tooltip };
            button.AddToClassList("button");
            button.AddToClassList("music-button");
            var glyph = new MusicGlyph(sign);
            button.Add(glyph);
            parent.Add(button);
            return (button, glyph);
        }

        private VisualElement SongRow(Song song)
        {
            var row = new VisualElement();
            row.AddToClassList("records-row");
            row.AddToClassList("music-row");
            var play = new Button(() => { MusicPlayer.PlaySong(song); RefreshMusic(); }) { name = "song-" + song.Id, tooltip = "Play this song now" };
            play.AddToClassList("music-row__play");
            row.Add(play);
            var sign = new MusicGlyph(MusicGlyph.Sign.Note);
            sign.AddToClassList("music-row__sign");
            play.Add(sign);
            var title = new Label(song.Title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("music-row__title");
            play.Add(title);
            var mood = new Label(song.Place switch { SongPlace.Camp => "Camp", SongPlace.Title => "Title screen", _ => song.MoodName }) { pickingMode = PickingMode.Ignore };
            mood.AddToClassList("music-row__mood");
            play.Add(mood);
            var onOff = new Button { name = "never-" + song.Id };
            onOff.AddToClassList("button");
            onOff.AddToClassList("sound-panel__toggle");
            onOff.AddToClassList("music-row__switch");
            onOff.clicked += () => { MusicChoices.SetMayPlay(song, !MusicChoices.MayPlay(song)); Show(); RefreshMusic(); };
            row.Add(onOff);
            Show();
            musicRows.Add((song, row));
            return row;

            void Show()
            {
                bool may = MusicChoices.MayPlay(song);
                onOff.text = may ? "On" : "Never play";
                onOff.tooltip = may ? "Click: never play this song" : "Click: let this song play again";
                onOff.EnableInClassList("sound-panel__toggle--off", !may);
                row.EnableInClassList("records-muted", !may);
            }
        }

        // The middle button: play also turns the music back on when it is switched off in the settings.
        private void ToggleMusicPlaying()
        {
            if (IsMusicHeard) MusicPlayer.SetPaused(true);
            else
            {
                MusicPlayer.SetPaused(false);
                MusicPlayer.Muted = false;
                Pachari.Game.GameSettings.MasterMuted = false;
                if (MusicPlayer.Volume <= 0f && musicVolume != null) musicVolume.value = MusicPlayer.DefaultVolume;
            }
            RefreshMusic();
        }

        private static bool IsMusicHeard => !MusicPlayer.Paused && !MusicPlayer.Muted && !Pachari.Game.GameSettings.MasterMuted && MusicPlayer.Volume > 0f;

        private void RefreshMusic()
        {
            if (!IsMusicOpen) return;
            var song = MusicPlayer.NowPlaying;
            musicTitle.text = song?.Title ?? "No music";
            musicMood.text = song == null ? "Every song is switched off. Click one in the list to hear it."
                : song.Place == SongPlace.Camp ? "The song of the camp fire" : song.Place == SongPlace.Title ? "The song of the title screen" : song.MoodName;
            musicPlaySign.Shown = IsMusicHeard ? MusicGlyph.Sign.Pause : MusicGlyph.Sign.Play;
            bool shuffle = MusicChoices.Shuffle;
            musicShuffle.tooltip = shuffle ? "Shuffle is on: songs come in a mixed order" : "Shuffle is off: songs come in the order of the list";
            musicShuffle.EnableInClassList("music-button--off", !shuffle);
            foreach (var (listed, row) in musicRows) row.EnableInClassList("music-row--now", listed == song);
            RefreshMusicTime();
        }

        private void RefreshMusicTime()
        {
            if (!IsMusicOpen) return;
            var (at, length) = MusicPlayer.Position;
            if (!musicPlaceTip.IsHeld) musicPlace.SetValueWithoutNotify(length > 0 ? Mathf.Clamp01(at / length) : 0f);
            musicPlace.SetEnabled(length > 0);
            musicTime.text = length > 0 ? $"{Clock(at)} / {Clock(length)}" : "";
            var sign = IsMusicHeard ? MusicGlyph.Sign.Pause : MusicGlyph.Sign.Play;
            if (musicPlaySign.Shown != sign) musicPlaySign.Shown = sign;
        }

        private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    }
}
