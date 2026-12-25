using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Audio
{
    public enum SongMood { Cozy, Tavern, Epic, Lofi }

    /// <summary>Where a song has its own place. Songs without one play in turn while the game runs.</summary>
    public enum SongPlace { Anywhere, Title, Camp }

    public sealed class Song
    {
        /// <summary>The file in Resources/Music, without its ending. Also the name under which the player's choices are kept.</summary>
        public string Id { get; }
        public string Title { get; }
        public SongMood Mood { get; }
        public SongPlace Place { get; }
        public string Resource => "Music/" + Id;

        internal Song(string id, string title, SongMood mood, SongPlace place = SongPlace.Anywhere)
        { Id = id; Title = title; Mood = mood; Place = place; }

        public string MoodName => Mood switch
        {
            SongMood.Cozy => "Cozy", SongMood.Tavern => "Tavern", SongMood.Epic => "Epic", _ => "Lo-fi",
        };
    }

    /// <summary>
    /// Every song in the game. To add one, put the file in Resources/Music and write a line here. A song whose file is
    /// missing is left out without an error.
    /// </summary>
    public static class SongBook
    {
        public static readonly IReadOnlyList<Song> All = new[]
        {
            new Song("title_theme", "Pachari", SongMood.Epic, SongPlace.Title),
            new Song("cave_theme", "Deep Hollow", SongMood.Cozy, SongPlace.Camp),
            new Song("lantern_road", "Lantern Road", SongMood.Cozy),
            new Song("hearthlight", "Hearthlight", SongMood.Cozy),
            new Song("mossy_path", "Mossy Path", SongMood.Cozy),
            new Song("river_at_dusk", "River at Dusk", SongMood.Cozy),
            new Song("shutters_open", "Shutters Open", SongMood.Cozy),
            new Song("last_log", "Last Log on the Fire", SongMood.Cozy),
            new Song("snow_on_the_sill", "Snow on the Sill", SongMood.Cozy),
            new Song("the_long_table", "The Long Table", SongMood.Cozy),
            new Song("fern_and_footpath", "Fern and Footpath", SongMood.Cozy),
            new Song("pocketful_of_pebbles", "Pocketful of Pebbles", SongMood.Cozy),
            new Song("three_mugs", "Three Mugs Deep", SongMood.Tavern),
            new Song("market_day", "Market Day", SongMood.Tavern),
            new Song("oathbreaker", "Oathbreaker", SongMood.Epic),
            new Song("the_last_gate", "The Last Gate", SongMood.Epic),
            new Song("rain_on_canvas", "Rain on Canvas", SongMood.Lofi),
            new Song("slow_kettle", "Slow Kettle", SongMood.Lofi),
            new Song("coal_and_copper", "Coal and Copper", SongMood.Lofi),
            new Song("window_seat", "Window Seat", SongMood.Lofi),
            new Song("paper_boats", "Paper Boats", SongMood.Lofi),
            new Song("flour_on_the_floor", "Flour on the Floor", SongMood.Lofi),
        };

        private static List<Song> present;

        /// <summary>The songs whose file is there. Looked up once; the files are streamed, so this loads no music into memory.</summary>
        public static IReadOnlyList<Song> Present => present ??= All.Where(s => Clip(s) != null).ToList();

        public static Song Find(string id) => All.FirstOrDefault(s => s.Id == id);

        public static AudioClip Clip(Song song) => song == null ? null : Resources.Load<AudioClip>(song.Resource);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => present = null;
    }

    /// <summary>The player's own choices for the music, kept on this computer.</summary>
    public static class MusicChoices
    {
        private const string NeverKey = "pachari.music.never", ShuffleKey = "pachari.music.shuffle", AnnounceKey = "pachari.music.announce";
        private static HashSet<string> never;

        /// <summary>Raised when a song is switched on or off, or shuffle changes.</summary>
        public static event Action Changed;

        private static HashSet<string> Never => never ??= new HashSet<string>(
            PlayerPrefs.GetString(NeverKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

        public static bool MayPlay(Song song) => song != null && !Never.Contains(song.Id);

        public static void SetMayPlay(Song song, bool may)
        {
            if (song == null || MayPlay(song) == may) return;
            if (may) Never.Remove(song.Id); else Never.Add(song.Id);
            PlayerPrefs.SetString(NeverKey, string.Join(",", Never.OrderBy(id => id, StringComparer.Ordinal)));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool Shuffle
        {
            get => PlayerPrefs.GetInt(ShuffleKey, 1) == 1;
            set
            {
                if (value == Shuffle) return;
                PlayerPrefs.SetInt(ShuffleKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>The small "Now playing" line when another song starts.</summary>
        public static bool Announce
        {
            get => PlayerPrefs.GetInt(AnnounceKey, 1) == 1;
            set { PlayerPrefs.SetInt(AnnounceKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Reads the choices again (after they were changed from outside, as tests do).</summary>
        internal static void Reread() => never = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { never = null; Changed = null; }
    }

    /// <summary>
    /// Which song comes next. Plain rules without any sound in them, so they can be tested: songs switched off never come,
    /// a fight takes the epic ones when there are any, shuffle does not repeat a song while there are others it has not
    /// played for longer, and back goes to the songs that really played.
    /// </summary>
    public sealed class SongQueue
    {
        private readonly Func<IEnumerable<Song>> songs;
        private readonly Func<Song, bool> mayPlay;
        private readonly System.Random random;
        private readonly List<Song> played = new();   // oldest first, the current one last
        private const int Remember = 50;

        public SongQueue(Func<IEnumerable<Song>> songs, Func<Song, bool> mayPlay, System.Random random = null)
        { this.songs = songs; this.mayPlay = mayPlay; this.random = random ?? new System.Random(); }

        public Song Current => played.Count > 0 ? played[^1] : null;

        /// <summary>The songs that may come now. In a fight the epic ones; otherwise the others, or all when only epic ones are left on.</summary>
        public List<Song> Candidates(bool fight)
        {
            var all = songs().Where(s => s.Place == SongPlace.Anywhere && mayPlay(s)).ToList();
            var fitting = all.Where(s => s.Mood == SongMood.Epic == fight).ToList();
            return fitting.Count > 0 ? fitting : all;
        }

        /// <summary>Moves on to the next song. Null when every song is switched off.</summary>
        public Song Next(bool fight, bool shuffle)
        {
            var from = Candidates(fight);
            if (from.Count == 0) return null;
            Song next;
            if (shuffle)
            {
                // Of the songs heard longest ago (or never) take one by chance: the half that rested longest.
                var rested = from.OrderBy(LastPlayed).ToList();
                int never = rested.Count(s => LastPlayed(s) < 0);
                int choice = never > 0 ? never : Math.Max(1, rested.Count / 2);
                next = rested[random.Next(choice)];
            }
            else
            {
                var order = songs().ToList();
                int at = order.IndexOf(Current);
                next = from.FirstOrDefault(s => order.IndexOf(s) > at) ?? from[0];
            }
            Play(next);
            return next;
        }

        /// <summary>Back to the song before. Null when there is none.</summary>
        public Song Previous()
        {
            for (int i = played.Count - 2; i >= 0; i--)
            {
                if (!mayPlay(played[i])) continue;
                var song = played[i];
                played.RemoveRange(i + 1, played.Count - i - 1);
                return song;
            }
            return null;
        }

        /// <summary>This song plays now, chosen by the player or by the rules above.</summary>
        public void Play(Song song)
        {
            if (song == null) return;
            played.Add(song);
            if (played.Count > Remember) played.RemoveAt(0);
        }

        private int LastPlayed(Song song) => played.LastIndexOf(song);
    }
}
