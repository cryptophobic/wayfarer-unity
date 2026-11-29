using System.Linq;
using UnityEditor;

namespace Wayfarer.Editor
{
    /// Import settings for the Quaternius animals (Assets/ThirdParty/Quaternius): idling, walking,
    /// running and grazing loop, every other clip plays once. Clips are named "AnimalArmature|Walk";
    /// only the part after '|' counts. Bump the version to reimport after a change.
    sealed class QuaterniusImport : AssetPostprocessor
    {
        public const string Folder = "Assets/ThirdParty/Quaternius/";
        static readonly string[] Looping =
            { "Idle", "Idle_2", "Idle_2_HeadLow", "Idle_Headlow", "Walk", "Gallop", "Eating" };

        public override uint GetVersion() => 1;

        public static string Short(string clip) => clip.Substring(clip.LastIndexOf('|') + 1);

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips) c.loopTime = Looping.Contains(Short(c.name));
            importer.clipAnimations = clips;
        }
    }
}
