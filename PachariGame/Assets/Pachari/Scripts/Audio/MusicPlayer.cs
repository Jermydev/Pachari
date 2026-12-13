using System;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// Crossfades between the title, camp and gameplay themes. The gameplay loop
    /// continues across skill and menu changes within the same profile.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        public const string ClipResource = "Music/cave_theme";
        public const string TitleClipResource = "Music/title_theme";
        public const string GameplayClipResource = "Music/lantern_road";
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
            MutedChanged = null;
            VolumeChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var camp = Resources.Load<AudioClip>(ClipResource);
            var title = Resources.Load<AudioClip>(TitleClipResource);
            var gameplay = Resources.Load<AudioClip>(GameplayClipResource);
            if (camp == null) Debug.LogWarning($"Music clip Resources/{ClipResource} not found: run Art/Music/build_music.py.");
            if (title == null) Debug.LogWarning($"Music clip Resources/{TitleClipResource} not found: run Art/Music/build_title_theme.py.");
            if (gameplay == null) Debug.LogWarning($"Music clip Resources/{GameplayClipResource} missing.");
            if (camp == null && title == null && gameplay == null) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            var player = go.AddComponent<MusicPlayer>();
            player.Play(camp);
            player.title.SetClip(title);
            player.gameplay.SetClip(gameplay);
        }

        /// <summary>One looping theme with its own fade.</summary>
        private sealed class Track
        {
            public AudioSource Source;
            public bool Started;    // played at least once, so a later visit resumes rather than restarts
            public bool Restart;    // start from the top next time (the title theme opens with its build-up)

            public void SetClip(AudioClip clip)
            {
                Source.Stop();
                Source.clip = clip;
                Source.volume = 0f; // always fades in
                Started = false;
            }
        }

        private Track camp, title, gameplay;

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
            gameplay = new Track { Source = CreateSource() };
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

        private void Update()
        {
            // A script reload during Play Mode (editor only) drops the tracks but keeps their sources.
            if (camp == null && !RebuildTracks()) return;
            bool snap = snapToVolume;
            snapToVolume = false;
            bool audible = !Muted && !GameSettings.MasterMuted;
            float level = Gain(Volume) * GameSettings.MasterVolume;
            UpdateTrack(camp, audible && AtCamp ? level : 0f, level, snap, fadeSeconds);
            UpdateTrack(title, audible && AtTitle && !AtCamp ? level : 0f, level, snap, titleFadeSeconds);
            UpdateTrack(gameplay, audible && InSession && !AtTitle && !AtCamp ? level : 0f, level, snap, fadeSeconds);
        }

        private bool RebuildTracks()
        {
            var sources = GetComponents<AudioSource>();
            if (sources.Length < 2) return false;
            camp = new Track { Source = sources[0], Started = sources[0].time > 0f };
            title = new Track { Source = sources[1], Restart = true };
            gameplay = new Track { Source = sources.Length >= 3 ? sources[2] : CreateSource() };
            if (gameplay.Source.clip == null) gameplay.SetClip(Resources.Load<AudioClip>(GameplayClipResource));
            gameplay.Started = gameplay.Source.time > 0f;
            return true;
        }

        private void UpdateTrack(Track track, float target, float level, bool snap, float fadeIn)
        {
            var s = track.Source;
            if (s.clip == null) return;
            if (target > 0f && !s.isPlaying)
            {
                // First visit starts at the top; the camp theme later carries on where it paused.
                if (track.Started && !track.Restart) s.UnPause();
                else { s.Play(); track.Started = true; }
            }

            if (snap && target > 0f)
            {
                s.volume = target;     // the slider moved: follow it at once
                return;
            }

            if (!Mathf.Approximately(s.volume, target))
            {
                // Fades take the same time whatever the volume setting: in slowly, out quickly.
                float seconds = target > s.volume ? fadeIn : fadeOutSeconds;
                float step = seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f;
                s.volume = Mathf.MoveTowards(s.volume, target, step * Mathf.Max(level, 0.01f));
            }

            // Silent and meant to stay that way: stop decoding the stream until needed again.
            if (target <= 0f && s.volume <= 0f && s.isPlaying)
            {
                if (track.Restart) s.Stop();
                else s.Pause();
            }
        }
    }
}
