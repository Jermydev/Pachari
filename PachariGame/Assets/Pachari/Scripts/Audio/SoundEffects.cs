using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// Action sounds (Art/Sfx/build_sfx.py): a pickaxe on stone when a mining action completes,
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
        private readonly Dictionary<string, float> hitOffsets = new();
        private readonly Dictionary<string, int> lastTake = new();
        private readonly Dictionary<string, float> lastPlayed = new();
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly float[] voiceGains = new float[Voices];
        private readonly bool[] voiceIsUi = new bool[Voices];
        private int nextVoice;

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

        public static void PlayUi()
        {
            if (Instance != null) Instance.Play("ui", UiVolume, UiMuted || GameSettings.MasterMuted);
        }

        /// <summary>Whether a skill has any completion sound.</summary>
        public bool HasSound(string skillId) => takes.ContainsKey(skillId);

        /// <summary>
        /// Seconds from the start of a skill's completion sound to its loudest moment (the chop,
        /// the clink, the twang), averaged over its takes. The worker's impact pose lands here.
        /// </summary>
        public static float HitOffset(string skillId) =>
            Instance != null && skillId != null && Instance.hitOffsets.TryGetValue(skillId, out float t) ? t : 0f;

        private static float PeakTime(AudioClip clip)
        {
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad || clip.channels <= 0) return 0f;
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return 0f;
            float peak = 0f;
            int at = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float a = Math.Abs(data[i]);
                if (a > peak) { peak = a; at = i; }
            }
            return at / (float)(clip.frequency * clip.channels);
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
                float sum = 0f;
                foreach (var clip in pair.Value) sum += PeakTime(clip);
                hitOffsets[pair.Key] = sum / pair.Value.Count;
            }
            if (takes.Count == 0) Debug.LogWarning($"No action sounds in Resources/{ClipFolder}: run Art/Sfx/build_sfx.py.");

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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = voices[i];
                if (voice == null) continue;
                voice.mute = GameSettings.MasterMuted || (voiceIsUi[i] ? UiMuted : Muted);
                voice.volume = voiceGains[i] * GameSettings.MasterVolume;
            }
        }

        private void Play(string skillId, float categoryVolume, bool categoryMuted)
        {
            if (categoryMuted || !takes.TryGetValue(skillId, out var clips) || clips.Length == 0) return;
            float gain = MusicPlayer.Gain(categoryVolume);
            if (gain <= 0f) return;

            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(skillId, out float last) && now - last < SameSkillGap) return;
            lastPlayed[skillId] = now;

            // A different take from last time, so the same one never plays twice in a row.
            int take = UnityEngine.Random.Range(0, clips.Length);
            if (clips.Length > 1 && lastTake.TryGetValue(skillId, out int previous) && take == previous)
                take = (take + 1 + UnityEngine.Random.Range(0, clips.Length - 1)) % clips.Length;
            lastTake[skillId] = take;

            var voice = voices[nextVoice];
            int index = nextVoice;
            nextVoice = (nextVoice + 1) % Voices;
            voice.Stop();
            voice.clip = clips[take];
            voice.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            voiceGains[index] = gain * UnityEngine.Random.Range(0.88f, 1f);
            voiceIsUi[index] = skillId == "ui";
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
