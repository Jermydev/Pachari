using System;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// Crossfades between the title theme, the camp theme and the songs that play in turn (MusicPlayer.Songs.cs), which go
    /// on across skill and menu changes within the same profile. The list of songs is in SongBook.
    /// </summary>
    public partial class MusicPlayer : MonoBehaviour
    {
        public const string ClipResource = "Music/cave_theme";
        public const string TitleClipResource = "Music/title_theme";
        public const float DefaultVolume = 0.5f;
        private const string MutedKey = "pachari.music.muted";
        private const string VolumeKey = "pachari.music.volume";

        [Tooltip("Seconds to fade in on arriving at camp or unmuting.")]
        [SerializeField, Min(0f)] private float fadeSeconds = 3f;

        [Tooltip("Seconds to fade the title theme in on the title screen.")]
        [SerializeField, Min(0f)] private float titleFadeSeconds = 0.8f;

        [Tooltip("Seconds to fade out on leaving camp or muting.")]
        [SerializeField, Min(0f)] private float fadeOutSeconds = 1f;

        private bool snapToVolume; // the slider moved: follow it at once rather than fading

        public static MusicPlayer Instance { get; private set; }

        /// <summary>Raised when music is muted or unmuted (true = muted).</summary>
        public static event Action<bool> MutedChanged;

        /// <summary>Raised when the volume setting changes (0-1).</summary>
        public static event Action<float> VolumeChanged;

        /// <summary>Whether the player has turned the music off. Saved in PlayerPrefs.</summary>
        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                if (value == Muted) return;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                MutedChanged?.Invoke(value);
            }
        }

        /// <summary>
        /// Volume setting, 0-1, as shown on the slider. Saved in PlayerPrefs (written to disk when
        /// the game closes, not on every slider step).
        /// </summary>
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, Volume)) return;
                PlayerPrefs.SetFloat(VolumeKey, value);
                VolumeChanged?.Invoke(value);
            }
        }

        /// <summary>
        /// Loudness heard for a slider setting. Cubed, because hearing is roughly logarithmic: a
        /// straight (or squared) mapping is already loud a little way up the slider, leaving no
        /// room for quiet background levels. A quarter of the way up is about -36 dB.
        /// </summary>
        public static float Gain(float volumeSetting) => volumeSetting * volumeSetting * volumeSetting;

        /// <summary>
        /// Whether the camp screen is showing. Its theme fades out (and
        /// pauses) when the player leaves, and picks up where it left off when they come back.
        /// </summary>
        public static bool AtCamp { get; set; }

        /// <summary>
        /// Whether the title (profile select) screen is showing. Its own upbeat theme plays
        /// there, from the top each time, and crossfades with the camp theme.
        /// </summary>
        public static bool AtTitle { get; set; }
        public static bool InSession { get; set; }

        // Static state survives entering Play Mode when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            AtCamp = false;
            AtTitle = false;
            InSession = false;
            InFight = false;
            Paused = false;
            NowPlaying = null;
            dipUntil = 0f;
            SongChanged = null;
            MutedChanged = null;
            VolumeChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var camp = Resources.Load<AudioClip>(ClipResource);
            var title = Resources.Load<AudioClip>(TitleClipResource);
            if (camp == null) Debug.LogWarning($"Music clip Resources/{ClipResource} not found: run Art/Music/build_music.py.");
            if (title == null) Debug.LogWarning($"Music clip Resources/{TitleClipResource} not found: run Art/Music/build_title_theme.py.");
            if (SongBook.Present.Count == 0) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            var player = go.AddComponent<MusicPlayer>();
            player.Play(camp);
            player.title.SetClip(title);
        }

        /// <summary>One looping theme with its own fade.</summary>
        private sealed class Track
        {
            public AudioSource Source;
            public bool Started;    // played at least once, so a later visit resumes rather than restarts
            public bool Restart;    // start from the top next time (the title theme opens with its build-up)
            public float SeekTo = -1f; // the place in the song the player picked, until it is there; -1 for none
            public bool ComesBack;  // it was turned down for that jump and is on its way up again

            public void SetClip(AudioClip clip)
            {
                Source.Stop();
                Source.clip = clip;
                Source.volume = 0f; // always fades in
                Started = false;
                (SeekTo, ComesBack) = (-1f, false);
            }
        }

        private Track camp, title;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            camp = new Track { Source = CreateSource() };
            title = new Track { Source = CreateSource(), Restart = true };
            SetUpDecks();
            // The UI-only scene has no camera listener; without one nothing is heard.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            VolumeChanged += OnVolumeChanged;
        }

        private AudioSource CreateSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;   // plain stereo, not positioned in the world
            s.priority = 0;        // never dropped for other sounds
            s.volume = 0f;
            return s;
        }

        private void OnDestroy()
        {
            VolumeChanged -= OnVolumeChanged;
            if (Instance == this) Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
        }

        private void OnApplicationQuit() => PlayerPrefs.Save();

        /// <summary>Sets the camp theme; it starts (fading in) once the player is at camp.</summary>
        public void Play(AudioClip clip) => camp.SetClip(clip);

        private void OnVolumeChanged(float _) => snapToVolume = true;

        /// <summary>Holds the music down for a moment, so a great sound is heard. It comes back by itself.</summary>
        public static void Dip(float seconds) => dipUntil = Mathf.Max(dipUntil, Time.unscaledTime + seconds);
        private const float DipLevel = .3f, DipDownSeconds = .12f, DipUpSeconds = 1.5f;
        private static float dipUntil;
        private float dip = 1f;

        private void Update()
        {
            // A script reload during Play Mode (editor only) drops the tracks but keeps their sources.
            if (camp == null && !RebuildTracks()) return;
            if (HoldBehind()) return;
            bool snap = snapToVolume;
            snapToVolume = false;
            bool audible = !Muted && !GameSettings.MasterMuted && !Paused;
            bool low = Time.unscaledTime < dipUntil;
            float was = dip;
            dip = Mathf.MoveTowards(dip, low ? DipLevel : 1f, Time.unscaledDeltaTime * (1f - DipLevel) / (low ? DipDownSeconds : DipUpSeconds));
            if (dip != was) ScaleAll(dip / was);
            float level = Gain(Volume) * GameSettings.MasterVolume * dip;
            var place = picked == null ? OwnPlace() : null;
            UpdateTrack(camp, audible && place?.Place == SongPlace.Camp ? level : 0f, level, snap, fadeSeconds);
            UpdateTrack(title, audible && place?.Place == SongPlace.Title ? level : 0f, level, snap, titleFadeSeconds);
            UpdateSongs(audible, level, snap);
        }

        // The dip is on top of every fade that runs, so a fade is neither stopped nor started by it.
        private void ScaleAll(float by)
        {
            foreach (var source in GetComponents<AudioSource>()) source.volume *= by;
        }

        private bool RebuildTracks()
        {
            var sources = GetComponents<AudioSource>();
            if (sources.Length < 2) return false;
            camp = new Track { Source = sources[0], Started = sources[0].time > 0f };
            title = new Track { Source = sources[1], Restart = true };
            for (int i = 2; i < sources.Length; i++) Destroy(sources[i]);
            SetUpDecks();
            onDeck = picked = beforeFight = null;
            return true;
        }

        private const float SeekDownSeconds = .06f, SeekUpSeconds = .15f;

        private void UpdateTrack(Track track, float target, float level, bool snap, float fadeIn)
        {
            var s = track.Source;
            if (s.clip == null) return;
            if (target > 0f && !s.isPlaying)
            {
                // First visit starts at the top; the camp theme later carries on where it paused.
                if (track.Started && !track.Restart) s.UnPause();
                // Other headphones, or none: Windows changed where the sound goes, and Unity stopped everything. A song goes on to the next one.
                if (!track.Started || track.Restart || s.loop && !s.isPlaying) { s.Play(); track.Started = true; }
            }

            // To another place in the song: down for a moment, so that nothing clicks, then there and up again. A held song goes there when it goes on.
            if (track.SeekTo >= 0f && target > 0f && s.isPlaying)
            {
                if (s.volume > 0f) { s.volume = Mathf.MoveTowards(s.volume, 0f, Time.unscaledDeltaTime / SeekDownSeconds * Mathf.Max(level, .01f)); return; }
                s.time = Mathf.Min(track.SeekTo, Mathf.Max(0f, s.clip.length - 1f));
                (track.SeekTo, track.ComesBack) = (-1f, true);
                return;
            }

            if (snap && target > 0f)
            {
                s.volume = target;     // the slider moved: follow it at once
                return;
            }

            if (!Mathf.Approximately(s.volume, target))
            {
                // Fades take the same time whatever the volume setting: in slowly, out quickly.
                float seconds = target <= s.volume ? fadeOutSeconds : track.ComesBack ? SeekUpSeconds : fadeIn;
                float step = seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f;
                s.volume = Mathf.MoveTowards(s.volume, target, step * Mathf.Max(level, 0.01f));
            }

            if (s.volume >= target) track.ComesBack = false;

            // Silent and meant to stay that way: stop decoding the stream until needed again.
            if (target <= 0f && s.volume <= 0f && s.isPlaying)
            {
                if (track.Restart) s.Stop();
                else s.Pause();
            }
        }
    }
}
