using System;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// The songs that play in turn while the game runs, and everything the music window can do: pause, next, back and
    /// picking a song. The title and the camp keep their own themes, unless the player picked something else.
    /// </summary>
    public partial class MusicPlayer
    {
        [Tooltip("Seconds in which the next song fades in.")]
        [SerializeField, Min(0f)] private float songFadeSeconds = 2f;

        // After a fight the epic song goes on for a moment: the next fight may start at once.
        private const float CalmAfterSeconds = 8f;
        // "Back" in the first seconds goes to the song before, later it starts the song again.
        private const float BackRestartsAfter = 5f;

        /// <summary>The player is in a raid, a dungeon or the tower: epic songs first.</summary>
        public static bool InFight { get; set; }

        /// <summary>Music held by the pause button. Not kept: the next start of the game plays again.</summary>
        public static bool Paused { get; private set; }

        /// <summary>The song that plays now (or is held), or null.</summary>
        public static Song NowPlaying { get; private set; }

        /// <summary>Another song plays. The second value is true when it just began, false when a place's theme went on.</summary>
        public static event Action<Song, bool> SongChanged;

        private readonly SongQueue queue = new(() => SongBook.Present, MusicChoices.MayPlay);
        // Two sources, so one song can fade out while the next fades in. "deck" is the one that plays.
        private Track[] decks;
        private int deck;
        private Song onDeck, picked, beforeFight;
        private float beforeFightAt, calmFor;
        private bool began, seenPlaying, heard, fightSong;
        private bool pickedOff; // the picked song was switched off already: the player wants to hear it this once

        private Track Deck => decks[deck];

        // ---- What the window can do ----

        public static void SetPaused(bool paused) => Paused = paused;

        /// <summary>Plays this song now, wherever the player is.</summary>
        public static void PlaySong(Song song) => Instance?.Pick(song, true);

        public static void NextSong()
        {
            if (Instance == null) return;
            Instance.Pick(Instance.queue.Next(InFight, MusicChoices.Shuffle), false);
        }

        public static void PreviousSong()
        {
            if (Instance == null) return;
            if (Instance.Playing != null && Position.at > BackRestartsAfter) { Seek(0f); return; }
            var song = Instance.queue.Previous();
            if (song != null) Instance.Pick(song, false);
            else Seek(0f);
        }

        /// <summary>The song goes on from this second. While it is held it stays there and goes on from it later.</summary>
        public static void Seek(float seconds)
        {
            if (Instance?.Playing is { } track && track.Source.clip != null) track.SeekTo = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, track.Source.clip.length - 1f));
        }

        /// <summary>Where the song is, in seconds, and how long it lasts.</summary>
        public static (float at, float length) Position
        {
            get
            {
                var track = Instance?.Playing;
                return track == null || track.Source.clip == null ? (0f, 0f) : (track.SeekTo >= 0f ? track.SeekTo : track.Source.time, track.Source.clip.length);
            }
        }

        // ---- Inside ----

        private Track Playing => NowPlaying == null || decks == null ? null : OwnPlace() is { } place && place == NowPlaying && picked == null
            ? place.Place == SongPlace.Camp ? camp : title : Deck;

        private void Pick(Song song, bool remember)
        {
            if (song == null || decks == null) return;
            if (remember) queue.Play(song);
            picked = song;
            pickedOff = !MusicChoices.MayPlay(song);
            beforeFight = null; fightSong = false;
            Begin(song, 0f);
            Paused = false;
            if (Muted) Muted = false; // pressing play on a song means: I want to hear it
        }

        /// <summary>The theme of the place the player is at, or null (no theme there, or it is switched off).</summary>
        private static Song OwnPlace()
        {
            var place = AtCamp ? SongPlace.Camp : AtTitle ? SongPlace.Title : SongPlace.Anywhere;
            if (place == SongPlace.Anywhere) return null;
            foreach (var song in SongBook.Present) if (song.Place == place && MusicChoices.MayPlay(song)) return song;
            return null;
        }

        private void Begin(Song song, float at)
        {
            if (Deck.Source.clip != null) deck = 1 - deck;   // the other one fades out
            onDeck = song;
            Deck.SetClip(SongBook.Clip(song));
            Deck.Source.loop = false;
            startAt = at;
            began = true;
            seenPlaying = heard = false;
        }
        private float startAt;
        private bool ranOut;

        private void SetUpDecks()
        {
            decks = new[] { new Track { Source = CreateSource() }, new Track { Source = CreateSource() } };
            foreach (var d in decks) d.Source.loop = false;
        }

        // Every frame: which song should be heard, has one ended, did a fight begin or end.
        private void UpdateSongs(bool audible, float level, bool snap)
        {
            if (pickedOff && MusicChoices.MayPlay(picked)) pickedOff = false;
            if (picked != null && !pickedOff && !MusicChoices.MayPlay(picked) && onDeck == picked && !began) picked = null; // switched off while it played
            var place = picked == null ? OwnPlace() : null;
            bool turn = place == null && (picked != null || InSession || AtTitle);
            if (turn)
            {
                // It ended: while it was heard, or just as it faded out for a visit to the camp.
                if (!Deck.Source.isPlaying && (seenPlaying && Deck.Source.volume > 0f || heard && ranOut)) { onDeck = picked = null; fightSong = false; }
                if (onDeck == null && OwnPlace() is { } theme) { place = theme; turn = false; } // a picked song ended by the fire: its own theme goes on
            }
            if (turn)
            {
                if (onDeck != null && picked == null && !MusicChoices.MayPlay(onDeck)) onDeck = null;
                FollowFight();
                if (onDeck == null)
                {
                    var next = queue.Next(InFight, MusicChoices.Shuffle);
                    if (next != null) Begin(next, 0f);
                }
            }

            bool on = turn && audible && onDeck != null;
            // The last two seconds fade, for the songs that were written as a loop and would stop short.
            float end = onDeck != null && Deck.Source.isPlaying ? Mathf.Clamp((Deck.Source.clip.length - Deck.Source.time) / 2f, .02f, 1f) : 1f;
            UpdateTrack(Deck, on ? level * end : 0f, level, snap, songFadeSeconds);
            if (on && Deck.Source.isPlaying)
            {
                if (startAt > 0f) { Deck.Source.time = Mathf.Min(startAt, Mathf.Max(0f, Deck.Source.clip.length - 1f)); startAt = 0f; }
                seenPlaying = heard = true;
            }
            else if (!on) seenPlaying = false;
            ranOut = on && heard && !Deck.Source.isPlaying; // asked to go on, and it does not

            var other = decks[1 - deck];
            UpdateTrack(other, 0f, level, snap, songFadeSeconds);
            if (other.Source.clip != null && !other.Source.isPlaying) other.SetClip(null); // faded out: let go of its file

            var now = place ?? (turn ? onDeck : null);
            if (now == NowPlaying && !(began && turn)) return;
            bool isNew = began && turn;
            if (turn) began = false;
            NowPlaying = now;
            SongChanged?.Invoke(now, isNew);
        }

        private void FollowFight()
        {
            calmFor = InFight ? 0f : calmFor + Time.unscaledDeltaTime;
            if (picked != null || onDeck == null) return;
            if (InFight && onDeck.Mood != SongMood.Epic)
            {
                if (!queue.Candidates(true).Exists(s => s.Mood == SongMood.Epic)) return;
                var calm = onDeck;
                float at = Deck.Source.time;
                Begin(queue.Next(true, MusicChoices.Shuffle), 0f);
                beforeFight = calm; beforeFightAt = at; fightSong = true;
            }
            else if (fightSong && calmFor > CalmAfterSeconds)
            {
                // The song from before the fight goes on where it was.
                fightSong = false;
                if (beforeFight != null && MusicChoices.MayPlay(beforeFight)) { queue.Play(beforeFight); Begin(beforeFight, beforeFightAt); began = false; NowPlaying = beforeFight; SongChanged?.Invoke(beforeFight, false); }
                else onDeck = null;
                beforeFight = null;
            }
        }
    }
}
