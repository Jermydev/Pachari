using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>The moments a raid boss can have a sound of its own for.</summary>
    public enum BossSound { Arrive, Move, Fall }

    /// <summary>
    /// Action sounds (Art/Sfx/build_sounds.py): a pickaxe on stone when a mining action completes,
    /// an axe in a trunk for woodcutting, and so on. Each skill has a few takes, played in a
    /// shuffled order with a little pitch drift so repeated actions don't sound mechanical.
    /// Starts itself after the first scene loads. Mute and volume are remembered between sessions.
    /// </summary>
    public class SoundEffects : MonoBehaviour
    {
        public const string ClipFolder = "Sfx";
        public const float DefaultVolume = 0.6f;
        private const string MutedKey = "pachari.sfx.muted";
        private const string VolumeKey = "pachari.sfx.volume";
        private const string UiMutedKey = "pachari.sfx.ui.muted";
        private const string UiVolumeKey = "pachari.sfx.ui.volume";
        private const int Voices = 4;                  // overlapping sounds before the oldest is cut
        private const float SameSkillGap = 0.08f;      // seconds: a burst of completions plays once

        private readonly Dictionary<string, AudioClip[]> takes = new();
        private readonly Dictionary<string, int> lastTake = new();
        private readonly Dictionary<string, float> lastPlayed = new();
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly float[] voiceGains = new float[Voices];
        private readonly bool[] voiceIsUi = new bool[Voices];
        private int nextVoice;
        private readonly List<AudioClip> madeClips = new();
        private readonly CueLimiter cueLimiter = new(), hoverLimiter = new();

        public static SoundEffects Instance { get; private set; }

        /// <summary>Raised when effects are muted or unmuted (true = muted).</summary>
        public static event Action<bool> MutedChanged;

        /// <summary>Raised when the effects volume setting changes (0-1).</summary>
        public static event Action<float> VolumeChanged;

        /// <summary>Whether the player has turned action sounds off. Saved in PlayerPrefs.</summary>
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

        /// <summary>Effects volume, 0-1, as shown on the slider (heard as <see cref="MusicPlayer.Gain"/>).</summary>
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

        public static bool UiMuted
        {
            get => PlayerPrefs.GetInt(UiMutedKey, 0) == 1;
            set
            {
                if (value == UiMuted) return;
                PlayerPrefs.SetInt(UiMutedKey, value ? 1 : 0);
            }
        }

        public static float UiVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(UiVolumeKey, 0.5f));
            set => PlayerPrefs.SetFloat(UiVolumeKey, Mathf.Clamp01(value));
        }

        /// <summary>The clip name's skill: "mining_2" -> "mining".</summary>
        public static string SkillOf(string clipName)
        {
            int cut = clipName.LastIndexOf('_');
            return cut > 0 ? clipName.Substring(0, cut) : clipName;
        }

        /// <summary>Plays the completion sound for a skill, if it has one and sound is on.</summary>
        public static void PlayAction(string skillId)
        {
            if (Instance != null && !string.IsNullOrEmpty(skillId)) Instance.Play(skillId, Volume, Muted || GameSettings.MasterMuted);
        }

        /// <summary>
        /// Plays one of the small placeholder cues, using the UI sounds volume and mute.
        /// False if it was held back because another one just played.
        /// </summary>
        public static bool PlayCue(Cue cue)
        {
            if (Instance == null || !Instance.cueLimiter.TryPlay(Time.unscaledTime, PlaceholderCues.IsImportant(cue))) return false;
            Instance.Play(Instance.ReadyCue(cue), UiVolume, UiMuted || GameSettings.MasterMuted);
            return true;
        }

        /// <summary>The clip name of a boss's own sound, without its take: "cue_galeshriek_move".</summary>
        public static string BossKey(string bossId, BossSound sound) => "cue_" + bossId + "_" + sound.ToString().ToLowerInvariant();

        /// <summary>
        /// A boss with a voice of its own (Art/Sfx/build_boss_sounds.py) is heard, in one of its versions by chance; it uses the UI sounds volume like the
        /// other sounds of a fight. For a boss without one a move is the common blow on the ground, and the rest is silent.
        /// </summary>
        public static void PlayBoss(string bossId, BossSound sound)
        {
            if (Instance == null) return;
            string key = BossKey(bossId, sound);
            if (!Instance.takes.ContainsKey(key)) { if (sound == BossSound.Move) PlayCue(Cue.BossMove); return; }
            // Arriving and falling are rare, so they are always heard; a move keeps to the limit of all fight sounds.
            if (Instance.cueLimiter.TryPlay(Time.unscaledTime, sound != BossSound.Move)) Instance.Play(key, UiVolume, UiMuted || GameSettings.MasterMuted, sound == BossSound.Fall);
        }

        /// <summary>The very soft tick of the mouse moving onto a button. Gives way to every other sound.</summary>
        public static void PlayHover()
        {
            if (Instance == null || !GameSettings.HoverSounds || Instance.voices[Instance.nextVoice].isPlaying) return;
            if (Instance.hoverLimiter.TryPlay(Time.unscaledTime)) Instance.Play(Instance.ReadyCue(Cue.Hover), UiVolume, UiMuted || GameSettings.MasterMuted);
        }

        /// <summary>The fanfare of level 99 (Resources/Moments, Art/Sfx/build_fanfare.py): a few seconds, with its own voice.</summary>
        public const string MomentFolder = "Moments/", Level99 = "level99";
        private AudioSource momentVoice;
        private float momentGain;

        /// <summary>Plays a fanfare with the effects volume while the music and the place's sound step back. Its own voice, so nothing cuts it off.</summary>
        public static void PlayMoment(string name)
        {
            if (Instance == null || Muted || GameSettings.MasterMuted) return;
            var clip = Resources.Load<AudioClip>(MomentFolder + name);
            float gain = MusicPlayer.Gain(Volume);
            if (clip == null || gain <= 0f) return;
            var voice = Instance.momentVoice;
            if (voice == null)
            {
                voice = Instance.momentVoice = Instance.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.priority = 16;
            }
            voice.clip = clip;
            Instance.momentGain = gain;
            Instance.momentEnding = false;
            voice.volume = gain * GameSettings.MasterVolume;
            voice.Play();
            MusicPlayer.Dip(clip.length - 1f);
        }

        /// <summary>The player closed the moment: the fanfare fades out in half a second.</summary>
        public static void EndMoment() { if (Instance != null) Instance.momentEnding = true; }
        private bool momentEnding;

        private void UpdateMoment()
        {
            if (momentVoice == null || !momentVoice.isPlaying) { momentEnding = false; return; }
            if (momentEnding) momentGain = Mathf.MoveTowards(momentGain, 0f, Time.unscaledDeltaTime * 2f * MusicPlayer.Gain(Volume));
            momentVoice.mute = Muted || GameSettings.MasterMuted;
            momentVoice.volume = momentGain * GameSettings.MasterVolume;
            if (momentEnding && momentGain <= 0f) momentVoice.Stop();
        }

        internal const string WoodClick = "cue_wood";

        /// <summary>An ordinary button: a soft knock on wood (cue_wood_1 to _3 in Resources/Sfx).</summary>
        public static void PlayUi()
        {
            if (Instance != null) Instance.Play(WoodClick, UiVolume, UiMuted || GameSettings.MasterMuted);
        }

        // Static state survives entering Play Mode when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            MutedChanged = null;
            VolumeChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("Sound Effects");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundEffects>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            var grouped = new Dictionary<string, List<AudioClip>>();
            foreach (var clip in Resources.LoadAll<AudioClip>(ClipFolder))
            {
                string skill = SkillOf(clip.name);
                if (!grouped.TryGetValue(skill, out var list)) grouped[skill] = list = new List<AudioClip>();
                list.Add(clip);
            }
            foreach (var pair in grouped)
            {
                pair.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                takes[pair.Key] = pair.Value.ToArray();
            }
            // Grass being parted is just right for planting. Recorded and already in the game.
            string plant = PlaceholderCues.KeyOf(Cue.Plant);
            if (!takes.ContainsKey(plant) && takes.TryGetValue("herbalism", out var rustle)) takes[plant] = rustle;
            if (takes.Count == 0) Debug.LogWarning($"No action sounds in Resources/{ClipFolder}: run Art/Sfx/build_sounds.py.");

            for (int i = 0; i < Voices; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 64;
                voices[i] = source;
            }
            // The UI-only scene has no camera listener; without one nothing is heard.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        }

        // The made-up cues, unless a recorded clip with the same name was added. Each is made the first time it is
        // needed, so starting the game doesn't wait for sounds that may never play.
        private string ReadyCue(Cue cue)
        {
            string key = PlaceholderCues.KeyOf(cue);
            if (takes.ContainsKey(key)) return key;
            var clips = new AudioClip[PlaceholderCues.Takes];
            for (int i = 0; i < clips.Length; i++) clips[i] = PlaceholderCues.Build(cue, i);
            madeClips.AddRange(clips);
            takes[key] = clips;
            return key;
        }

        private void OnDestroy()
        {
            foreach (var clip in madeClips) Destroy(clip); // made in code, so nothing else frees them
            madeClips.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            UpdateMoment();
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = voices[i];
                if (voice == null || !voice.isPlaying) continue; // Play sets both when a sound starts
                voice.mute = GameSettings.MasterMuted || (voiceIsUi[i] ? UiMuted : Muted);
                voice.volume = voiceGains[i] * GameSettings.MasterVolume;
            }
        }

        /// <summary>By chance, but never the take that played last (-1: none yet), so the same one is not heard twice in a row.</summary>
        internal static int NextTake(int count, int previous)
        {
            int take = UnityEngine.Random.Range(0, count);
            return count > 1 && take == previous ? (take + 1 + UnityEngine.Random.Range(0, count - 1)) % count : take;
        }

        /// <param name="inTune">No drift of the pitch: the jingle when a boss falls has the same notes every time.</param>
        private void Play(string skillId, float categoryVolume, bool categoryMuted, bool inTune = false)
        {
            if (categoryMuted || !takes.TryGetValue(skillId, out var clips) || clips.Length == 0) return;
            float gain = MusicPlayer.Gain(categoryVolume);
            if (gain <= 0f) return;

            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(skillId, out float last) && now - last < SameSkillGap) return;
            lastPlayed[skillId] = now;

            int take = NextTake(clips.Length, lastTake.TryGetValue(skillId, out int previous) ? previous : -1);
            lastTake[skillId] = take;

            var voice = voices[nextVoice];
            int index = nextVoice;
            nextVoice = (nextVoice + 1) % Voices;
            voice.Stop();
            voice.clip = clips[take];
            voice.pitch = inTune ? 1f : UnityEngine.Random.Range(0.95f, 1.05f);
            voiceGains[index] = gain * UnityEngine.Random.Range(0.88f, 1f);
            voiceIsUi[index] = skillId.StartsWith("cue_");
            voice.mute = GameSettings.MasterMuted || categoryMuted;
            voice.volume = voiceGains[index] * GameSettings.MasterVolume;
            voice.Play();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
        }

        private void OnApplicationQuit() => PlayerPrefs.Save();
    }
}
