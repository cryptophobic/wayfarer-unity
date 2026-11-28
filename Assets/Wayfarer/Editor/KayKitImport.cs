using System.Linq;
using UnityEditor;

namespace Wayfarer.Editor
{
    /// Import settings for the KayKit characters (Assets/ThirdParty/KayKit): the animations a unit
    /// rests in loop, every other one plays once. Bump the version to reimport after a change.
    sealed class KayKitImport : AssetPostprocessor
    {
        public const string Folder = "Assets/ThirdParty/KayKit/";
        public static readonly string[] Looping =
            { "Idle", "Walking_A", "Running_A", "Blocking", "Sit_Floor_Idle", "Spellcasting", "2H_Melee_Idle", "Unarmed_Idle" };

        public override uint GetVersion() => 1;

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips) c.loopTime = Looping.Contains(c.name);
            importer.clipAnimations = clips;
        }
    }
}
