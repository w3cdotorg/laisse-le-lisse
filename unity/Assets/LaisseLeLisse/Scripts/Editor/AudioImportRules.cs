using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>Import settings by folder (plan 17): the beds' waves are kept in memory, the long loops stream, the
    /// one-shots decompress on load and are mono, the hand's sounds stay uncompressed.</summary>
    public sealed class AudioImportRules : AssetPostprocessor
    {
        /// <summary>Bump on every rule change, so that Unity reimports what the old rules touched.</summary>
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            string path = assetPath;
            if (!path.StartsWith(SoundBankBuilder.Folder + "/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            string rel = path.Substring(SoundBankBuilder.Folder.Length + 1);
            if (rel.StartsWith("Beds/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.forceToMono = false;
                if (System.IO.Path.GetFileName(path).Contains("-wave-"))
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.preloadAudioData = true;
                }
                else
                {
                    s.loadType = AudioClipLoadType.Streaming;
                    s.preloadAudioData = false;
                }
            }
            else if (rel.StartsWith("Events/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.8f;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.preloadAudioData = true;
                imp.forceToMono = true;
            }
            else if (rel.StartsWith("Hand/"))
            {
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.preloadAudioData = true;
                imp.forceToMono = true;
            }
            else return;
            imp.defaultSampleSettings = s;
        }
    }
}
