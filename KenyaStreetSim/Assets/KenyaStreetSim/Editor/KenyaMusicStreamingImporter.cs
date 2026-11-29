using UnityEditor;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Ensures all full-length real cabin songs in Resources/Audio/Music/ import as Streaming Vorbis
    /// so loading 13+ full-length real songs uses minimal RAM and starts Play Mode instantaneously.
    /// </summary>
    public class KenyaMusicStreamingImporter : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.Contains("Resources/Audio/Music/")) return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.72f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
        }
    }
}
