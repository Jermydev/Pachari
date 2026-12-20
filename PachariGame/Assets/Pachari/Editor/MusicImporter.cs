using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Import settings for the game's audio:
    /// - Music (Resources/Music) is streamed from disk as Vorbis, so a long track never sits
    ///   decoded in memory and loading it doesn't stall the game.
    /// - The sounds of the places (Resources/Ambience) and the fanfare (Resources/Moments) are streamed too; noise
    ///   needs few bits, so they are packed tighter.
    /// - Action sounds (Resources/Sfx) are short, so they are decoded once when loaded and kept
    ///   ready, letting them play the instant an action completes.
    /// </summary>
    public class MusicImporter : AssetPostprocessor
    {
        private const string MusicFolder = "Assets/Pachari/Resources/Music/";
        private const string SfxFolder = "Assets/Pachari/Resources/Sfx/";
        private const string PlaceFolder = "Assets/Pachari/Resources/Ambience/", MomentFolder = "Assets/Pachari/Resources/Moments/";

        private void OnPreprocessAudio()
        {
            bool place = assetPath.StartsWith(PlaceFolder);
            bool music = place || assetPath.StartsWith(MusicFolder) || assetPath.StartsWith(MomentFolder);
            bool sfx = assetPath.StartsWith(SfxFolder);
            if (!music && !sfx) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = sfx;
            importer.loadInBackground = music;
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = place ? 0.3f : music ? 0.6f : 0.5f;
            settings.preloadAudioData = sfx;
            importer.defaultSampleSettings = settings;
        }
    }
}
