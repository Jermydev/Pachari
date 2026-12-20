using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// The quiet sound of the place the player looks at: wind in the leaves, drips in the mine, the fire at the camp.
    /// It lies under the music, fades into the next place's sound over two seconds, and is silent on the title screen.
    /// The screen says where the player is (MainScreenController.PlaceSounds). Streamed from disk, and while it is
    /// switched off or at 0 nothing is loaded or played at all.
    /// </summary>
    public sealed class PlaceSounds : MonoBehaviour
    {
        public const float DefaultVolume = 0.35f;
        public const float FadeSeconds = 2f;
        /// <summary>A page must stay open this long before its sound begins, so leafing through pages stays calm.</summary>
        public const float SettleSeconds = 0.5f;
        private const string VolumeKey = "pachari.ambience.volume", MutedKey = "pachari.ambience.muted";

        public static PlaceSounds Instance { get; private set; }

        /// <summary>Where the player is now. Set by the screen; nothing is heard outside a profile.</summary>
        public static SoundPlace Place { get; set; }

        private static float? volume;
        private static bool? muted;

        /// <summary>The slider, 0 to 1, heard as <see cref="MusicPlayer.Gain"/>. Kept in PlayerPrefs.</summary>
        public static float Volume
        {
            get => volume ??= Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            set { volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volume.Value); }
        }

        public static bool Muted
        {
            get => muted ??= PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                if (value == Muted) return;
                muted = value;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
            }
        }

        // Static state survives entering Play Mode when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Place = SoundPlace.None;
            volume = null;
            muted = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("Place Sounds");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaceSounds>();
        }

        private sealed class Deck
        {
            public AudioSource Source;
            public SoundPlace Place;
            public float Level;     // 0 to 1, how far it has faded in
        }

        // One plays, one fades out, and one more for somebody who walks on before that is done.
        private readonly Deck[] decks = new Deck[3];
        private SoundPlace settled, seen;
        private float seenFor;

        /// <summary>What is heard (or fading in) now.</summary>
        public SoundPlace Playing => settled;
        /// <summary>How many sounds are running, for the tests.</summary>
        public int Running { get { int n = 0; foreach (var deck in decks) if (deck?.Source.clip != null) n++; return n; } }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            for (int i = 0; i < decks.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 32;
                source.volume = 0f;
                decks[i] = new Deck { Source = source };
            }
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }

        private void Update()
        {
            if (decks[0] == null) return; // a script reload during Play Mode (editor only)
            Step(Time.unscaledDeltaTime);
        }

        internal void Step(float seconds)
        {
            bool audible = MusicPlayer.InSession && !MusicPlayer.AtTitle && !Muted && !GameSettings.MasterMuted && Volume > 0f;
            var wanted = audible ? Place : SoundPlace.None;
            if (wanted != seen) { seen = wanted; seenFor = 0f; }
            else seenFor += seconds;
            // Silence is never made to wait; a new place is.
            if (wanted == SoundPlace.None || seenFor >= SettleSeconds) settled = wanted;

            if (settled != SoundPlace.None && Find(settled) == null && Free() is { } free) Begin(free, settled);
            float loud = MusicPlayer.Gain(Volume) * GameSettings.MasterVolume * MusicPlayer.DipNow;
            foreach (var deck in decks)
            {
                if (deck.Place == SoundPlace.None) continue;
                deck.Level = Mathf.MoveTowards(deck.Level, deck.Place == settled ? 1f : 0f, seconds / FadeSeconds);
                if (deck.Level <= 0f && deck.Place != settled) { Release(deck); continue; }
                deck.Source.volume = loud * Shape(deck.Level);
                if (!deck.Source.isPlaying) deck.Source.Play(); // stopped by Unity when the sound goes to another device
            }
        }

        /// <summary>Two sounds that cross like this stay equally loud together.</summary>
        public static float Shape(float level) => Mathf.Sin(Mathf.Clamp01(level) * Mathf.PI * .5f);

        private Deck Find(SoundPlace place)
        {
            foreach (var deck in decks) if (deck.Place == place) return deck;
            return null;
        }

        // Never takes one that can still be heard: cutting it off would click.
        private Deck Free() => Find(SoundPlace.None);

        private static void Begin(Deck deck, SoundPlace place)
        {
            var clip = Resources.Load<AudioClip>(SoundPlaces.ClipOf(place));
            if (clip == null) return;
            deck.Place = place;
            deck.Level = 0f;
            deck.Source.clip = clip;
            deck.Source.volume = 0f;
            deck.Source.Play();
            deck.Source.time = UnityEngine.Random.Range(0f, clip.length * .95f); // not the same bird at every visit
        }

        private static void Release(Deck deck)
        {
            deck.Source.Stop();
            var clip = deck.Source.clip;
            deck.Source.clip = null;
            deck.Place = SoundPlace.None;
            if (clip != null) Resources.UnloadAsset(clip);
        }
    }
}
