using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Wayfarer.Battle;

namespace Wayfarer.Editor
{
    /// Wayfarer > Build Unit Models: an Animator controller per model (the states of UnitAnims,
    /// filled with the model's own clips) and the UnitModels asset that maps unit kinds to models.
    /// KayKit characters have clips named like the states; animals (Quaternius) get theirs through
    /// a clip map. Safe to run again.
    public static class UnitModelsSetup
    {
        public const string AssetPath = "Assets/Wayfarer/Animation/UnitModels.asset";
        const string ControllerFolder = "Assets/Wayfarer/Animation";
        const string Models = KayKitImport.Folder + "Adventurers/";

        // unit kind -> KayKit model and the props it holds
        static readonly (string kind, string model, string[] props)[] Cast =
        {
            ("knight", "Knight", new[] { "1H_Sword", "Badge_Shield" }),               // Гарт
            ("rogue", "Rogue", new[] { "Knife", "Knife_Offhand" }),                    // Рен
            ("mage", "Mage", new[] { "2H_Staff" }),                                    // Каел
            ("monk", "RogueHooded", new string[0]),                                    // Елі: never strikes
            ("brigand", "Barbarian", new[] { "1H_Axe", "Barbarian_Round_Shield" }),
            // people of the world map (entities.json npc kinds); "villager" stands in for unknown kinds
            ("shepherd", "RogueHooded", new string[0]),
            ("woodcutter", "Barbarian", new[] { "1H_Axe" }),
            ("beekeeper", "Barbarian", new[] { "Mug" }),
            ("frog catcher", "Rogue", new string[0]),
            ("villager", "RogueHooded", new string[0]),
            ("scholar", "Mage", new[] { "Spellbook_open" }),
            ("farmer", "Barbarian", new string[0]),
            ("hunter", "Rogue", new[] { "1H_Crossbow" }),
            ("treasure hunter", "RogueHooded", new[] { "Knife" }),
        };

        static UnitModels.Swatch S(int index, float r, float g, float b, string note) => new(index, new Color(r, g, b), note);

        // what the people wear and carry on the world map (UnitModels.Entry.accessories); filled into an empty list only
        static readonly (string kind, string[] things)[] Accessories =
        {
            ("shepherd", new[] { "crook" }),
            ("beekeeper", new[] { "veil hat" }),
            ("farmer", new[] { "straw hat", "pitchfork" }),
            ("frog catcher", new[] { "net" }),
            ("hunter", new[] { "quiver" }),
            ("treasure hunter", new[] { "lantern" }),
            ("villager", new[] { "basket" }),
        };

        // the people's own looks: recoloured palette strips (which strip is which part was read from
        // the models' UVs) and parts taken off. Filled only into an empty entry, so tweaks survive a rebuild.
        static readonly (string kind, UnitModels.Swatch[] swatches, string[] hide)[] Looks =
        {
            ("shepherd", new[]
            {
                S(9, 0.55f, 0.40f, 0.26f, "капюшон и плащ"),
                S(8, 0.78f, 0.70f, 0.55f, "туника и рукава"),
                S(15, 0.36f, 0.26f, 0.18f, "штаны"),
            }, new string[0]),
            ("woodcutter", new[]
            {
                S(8, 0.62f, 0.22f, 0.18f, "рубаха"),
                S(9, 0.52f, 0.18f, 0.15f, "рубаха, тень"),
                S(15, 0.40f, 0.30f, 0.22f, "штаны"),
            }, new string[0]),
            ("beekeeper", new[]
            {
                S(8, 0.86f, 0.68f, 0.25f, "рубаха"),
                S(9, 0.78f, 0.60f, 0.20f, "рубаха, тень"),
                S(1, 0.55f, 0.38f, 0.22f, "волосы"),
            }, new[] { "Barbarian_Hat", "Barbarian_Cape" }),
            ("frog catcher", new[]
            {
                S(8, 0.42f, 0.48f, 0.25f, "куртка"),
                S(9, 0.50f, 0.56f, 0.30f, "куртка и плащ"),
                S(1, 0.65f, 0.30f, 0.15f, "волосы"),
            }, new string[0]),
            ("villager", new[]
            {
                S(9, 0.35f, 0.42f, 0.55f, "капюшон и плащ"),
                S(8, 0.30f, 0.36f, 0.46f, "туника"),
            }, new string[0]),
            ("scholar", new[]                       // a reader in a plain robe, no wizard's hat
            {
                S(8, 0.46f, 0.41f, 0.35f, "мантия"),
                S(9, 0.40f, 0.35f, 0.30f, "мантия, тень"),
                S(10, 0.20f, 0.26f, 0.42f, "плащ"),
                S(15, 0.30f, 0.27f, 0.24f, "низ мантии"),
            }, new[] { "Mage_Hat" }),
            ("farmer", new[]
            {
                S(8, 0.46f, 0.56f, 0.30f, "рубаха"),
                S(9, 0.40f, 0.49f, 0.26f, "рубаха, тень"),
                S(15, 0.45f, 0.33f, 0.22f, "штаны"),
                S(1, 0.78f, 0.62f, 0.32f, "волосы"),
            }, new[] { "Barbarian_Hat", "Barbarian_Cape" }),
            ("hunter", new[]
            {
                S(8, 0.34f, 0.38f, 0.22f, "куртка"),
                S(9, 0.42f, 0.32f, 0.20f, "куртка и плащ"),
                S(15, 0.30f, 0.24f, 0.18f, "штаны"),
            }, new string[0]),
            ("treasure hunter", new[]
            {
                S(9, 0.50f, 0.18f, 0.15f, "капюшон и плащ"),
                S(8, 0.26f, 0.23f, 0.21f, "туника"),
                S(15, 0.22f, 0.20f, 0.18f, "штаны"),
            }, new string[0]),
        };

        // ---------- TRYING: Quaternius people (Universal Base Characters + Modular Outfits, Humanoid) ----------
        // New kinds next to the KayKit ones, so nothing changes until a kind is switched over (World >
        // Hero Kind, for the hero). Hair and brows are separate models, put onto the body's skeleton.
        const string Outfits = QuaterniusImport.Folder + "ModularOutfitsFantasy/Exports/FBX (Unity)/Outfits/";
        const string Hair = QuaterniusImport.Folder + "UniversalBaseCharacters/Hairstyles/Rigged to Head Bone/FBX (Unity)/";
        static readonly string[] Library =
        {
            QuaterniusImport.Folder + "UniversalAnimationLibrary/UAL1_Standard.fbx",
            QuaterniusImport.Folder + "UniversalAnimationLibrary2/UAL2_Standard.fbx",
        };

        static Color Hue(float r, float g, float b) => new(r, g, b, 1f);
        static readonly Color NoHue = new(0f, 0f, 0f, 0f);

        // kind -> outfit, hair (and beard, brows), size, colour variant of the outfit (0 = its own), hair colour.
        // The "new" kinds are only for trying; the world's people (KayKit kinds) are switched over.
        static readonly (string kind, string model, string[] hair, float scale, int variant, Color hairColor)[] Humans =
        {
            ("new rogue", "Female_Ranger", new[] { "Hair_Long", "Superhero_Female_FullBody" }, 0.8f, 0, NoHue),                     // Рен
            ("new knight", "Male_Ranger", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.9f, 0, NoHue),     // Гарт, крупнее
            ("new villager", "Male_Peasant", new[] { "Hair_SimpleParted", "Superhero_Male_FullBody" }, 0.8f, 0, NoHue),
            ("new villager f", "Female_Peasant", new[] { "Hair_Buns", "Superhero_Female_FullBody" }, 0.8f, 0, NoHue),
            // the party (weapons in hand: Arms)
            ("knight", "Male_Ranger", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.92f, 3, Hue(0.42f, 0.24f, 0.14f)),   // Гарт: the biggest
            ("rogue", "Female_Ranger", new[] { "Hair_Long", "Superhero_Female_FullBody" }, 0.8f, 0, Hue(0.55f, 0.22f, 0.1f)),                // Рен
            ("mage", "Male_Peasant", new[] { "Hair_Long", "Superhero_Male_FullBody" }, 0.82f, 2, Hue(0.16f, 0.14f, 0.14f)),                // Каел
            ("monk", "Female_Peasant", new[] { "Hair_Buns", "Superhero_Female_FullBody" }, 0.78f, 0, Hue(0.85f, 0.75f, 0.55f)),            // Елі
            // enemies of enemies.md that are people
            ("brigand", "Male_Peasant", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.84f, 2, Hue(0.2f, 0.17f, 0.15f)),
            ("cutthroat", "Male_Peasant", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.84f, 2, Hue(0.2f, 0.17f, 0.15f)),
            ("bowman", "Female_Ranger", new[] { "Hair_Buns", "Superhero_Female_FullBody" }, 0.8f, 3, Hue(0.25f, 0.18f, 0.12f)),
            ("watchman", "Male_Ranger", new[] { "Hair_SimpleParted", "Superhero_Male_FullBody" }, 0.86f, 0, Hue(0.45f, 0.35f, 0.25f)),
            // people of the world map
            ("shepherd", "Male_Peasant", new[] { "Hair_SimpleParted", "Hair_Beard", "Superhero_Male_FullBody" }, 0.8f, 0, Hue(0.62f, 0.6f, 0.56f)),   // сивий
            ("woodcutter", "Male_Peasant", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.84f, 2, Hue(0.35f, 0.2f, 0.12f)),
            ("beekeeper", "Female_Peasant", new[] { "Hair_Buns", "Superhero_Female_FullBody" }, 0.78f, 0, Hue(0.75f, 0.55f, 0.3f)),
            ("frog catcher", "Female_Peasant", new[] { "Hair_Long", "Superhero_Female_FullBody" }, 0.76f, 2, Hue(0.55f, 0.25f, 0.12f)),
            ("villager", "Female_Peasant", new[] { "Hair_Long", "Superhero_Female_FullBody" }, 0.78f, 0, NoHue),
            ("scholar", "Male_Peasant", new[] { "Hair_SimpleParted", "Superhero_Male_FullBody" }, 0.8f, 2, Hue(0.25f, 0.22f, 0.2f)),
            ("farmer", "Male_Peasant", new[] { "Hair_Buzzed", "Superhero_Male_FullBody" }, 0.82f, 0, Hue(0.72f, 0.58f, 0.35f)),
            ("hunter", "Male_Ranger", new[] { "Hair_Buzzed", "Hair_Beard", "Superhero_Male_FullBody" }, 0.82f, 0, Hue(0.3f, 0.22f, 0.16f)),
            ("treasure hunter", "Female_Ranger", new[] { "Hair_Buns", "Superhero_Female_FullBody" }, 0.78f, 3, Hue(0.2f, 0.16f, 0.14f)),
        };

        // things in the hands (Fantasy Props MegaKit): the model, how it is held, where it is gripped
        // (in its own units, read off the models), which way is along the fist and which forward
        static readonly Dictionary<string, (HeldWay way, Vector3 grip, Vector3 along, Vector3 front)> Things = new()
        {
            ["Sword_Bronze"] = (HeldWay.Grip, new Vector3(0f, -0.1f, 0f), Vector3.up, Vector3.right),
            ["Axe_Bronze"] = (HeldWay.Grip, new Vector3(0f, -0.25f, 0f), Vector3.up, Vector3.right),   // the blade sticks out to +x (in Unity)
            ["Pickaxe_Bronze"] = (HeldWay.Grip, new Vector3(0f, -0.32f, 0f), Vector3.up, Vector3.right),
            ["Shield_Wooden"] = (HeldWay.Forearm, Vector3.zero, Vector3.forward, Vector3.up),          // its face looks to +z
            ["Book_7"] = (HeldWay.Palm, new Vector3(0f, -0.034f, 0f), Vector3.up, Vector3.forward),
        };

        // who holds what: (thing, hand, size); filled only into an empty list, so Inspector tweaks survive.
        // The free kit has no bow and no staff: the bowman and the monk stay empty-handed for now.
        static readonly (string kind, (string thing, HeldHand hand, float scale)[] held)[] Arms =
        {
            ("knight", new[] { ("Sword_Bronze", HeldHand.Right, 0.85f), ("Shield_Wooden", HeldHand.Left, 0.9f) }),   // Гарт
            ("rogue", new[] { ("Sword_Bronze", HeldHand.Right, 0.55f) }),                                               // Рен: a short blade
            ("mage", new[] { ("Book_7", HeldHand.Left, 0.8f) }),                                                        // Каел
            ("brigand", new[] { ("Axe_Bronze", HeldHand.Right, 1f) }),
            ("cutthroat", new[] { ("Sword_Bronze", HeldHand.Right, 0.55f) }),
            ("watchman", new[] { ("Sword_Bronze", HeldHand.Right, 0.8f), ("Shield_Wooden", HeldHand.Left, 0.85f) }),
            ("woodcutter", new[] { ("Axe_Bronze", HeldHand.Right, 1f) }),
            ("scholar", new[] { ("Book_7", HeldHand.Left, 0.8f) }),
            ("treasure hunter", new[] { ("Pickaxe_Bronze", HeldHand.Right, 0.8f) }),
        };

        // the village's things (WorldView's festival): by these names the world finds them
        static readonly string[] VillageThings =
        {
            "Barrel", "Barrel_Apples", "Crate_Wooden", "FarmCrate_Apple", "FarmCrate_Carrot", "Bucket_Wooden_1", "Pot_1",
            "Bench", "Table_Large", "Mug", "Stall_Empty", "Stall_Cart_Empty", "Banner_1", "Banner_2", "Lantern_Wall",
            "CandleStick_Stand", "Cauldron",
        };

        static Held[] HeldOf(string kind)
        {
            int i = System.Array.FindIndex(Arms, a => a.kind == kind);
            if (i < 0) return new Held[0];
            var list = new List<Held>();
            foreach (var (thing, hand, scale) in Arms[i].held)
            {
                var path = QuaterniusImport.Props + "FBX/" + thing + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} goes without it"); continue; }
                var t = Things[thing];
                list.Add(new Held(go, hand, t.way, scale, t.grip, t.along, t.front));
            }
            return list.ToArray();
        }

        const string Bodies = QuaterniusImport.Folder + "UniversalBaseCharacters/Base Characters/Unity/";   // lend their heads
        const string OutfitTextures = QuaterniusImport.Folder + "ModularOutfitsFantasy/Textures/";

        /// Which Universal Animation Library clip plays each UnitAnims state (the first found wins).
        static string HumanClip(string state) => state switch
        {
            UnitAnims.Idle => "Idle_Loop",
            UnitAnims.Walk => "Walk_Loop",
            UnitAnims.Run => "Sprint_Loop|Jog_Fwd_Loop",   // a real run (the jog bobs up and down)
            UnitAnims.Guarding => "Idle_Shield_Loop|Sword_Idle",
            UnitAnims.Sitting => "Sitting_Idle_Loop",
            UnitAnims.SitDown => "Sitting_Enter",
            UnitAnims.StandUp => "Sitting_Exit",
            UnitAnims.Hit => "Hit_Chest",
            UnitAnims.BlockHit => "Shield_OneShot|Hit_Head",
            UnitAnims.Block => "Sword_Block|Shield_OneShot",
            UnitAnims.Death => "Death01|Death",
            UnitAnims.Chop => "Sword_Attack",
            UnitAnims.Slice => "Sword_Regular_A|Sword_Attack",
            UnitAnims.Stab => "Sword_Regular_B|Sword_Attack",
            UnitAnims.DualStab => "Sword_Regular_C|Punch_Cross",
            UnitAnims.Shoot => "Pistol_Shoot|OverhandThrow",
            UnitAnims.SpellShoot or UnitAnims.SpellLong => "Spell_Simple_Shoot",
            UnitAnims.SpellRaise => "Spell_Simple_Enter|Spell_Simple_Shoot",
            UnitAnims.Cheer => "Interact",
            UnitAnims.Interact => "Interact|PickUp_Table",
            UnitAnims.Dodge => "Roll",
            _ => "Idle_Loop",
        };

        const string Animals = QuaterniusImport.Folder + "UltimateAnimatedAnimals/";

        // animal kinds: model, size on the board, a natural coat (by material name).
        // A model with a folder ("FarmAnimals/Pig") lies elsewhere under Quaternius: the farm pack, its FBX
        // re-exported from the pack's .blend with every clip (the pack's own FBX have only Idle and Jump);
        // (Small birds are no unit models: Poly by Google pieces in the village kit, View/Critter.cs.)
        // (lengths are in battle cells next to the KayKit heroes; the world map scales them down with its people)
        static readonly (string kind, string model, float length, UnitModels.Tint[] coat)[] Beasts =
        {
            ("spider", "PolyPizza/Spider/Spider", 0.4f, new UnitModels.Tint[0]),   // a big cave spider (Poly Pizza, Quaternius, CC0); its own colours
            ("wolf", "Wolf", 1.45f, new[]   // about waist-high to the KayKit heroes
            {
                new UnitModels.Tint("Main", new Color(0.5f, 0.46f, 0.41f)),        // grey-brown back
                new UnitModels.Tint("Main_Light", new Color(0.84f, 0.79f, 0.7f)),  // cream belly and muzzle
                new UnitModels.Tint("Nose", new Color(0.1f, 0.09f, 0.09f)),
            }),
            ("fox", "Fox", 0.85f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.84f, 0.42f, 0.16f)),        // red coat
                new UnitModels.Tint("Main_Light", new Color(0.95f, 0.92f, 0.86f)),  // white chest and tail tip
                new UnitModels.Tint("Black", new Color(0.13f, 0.11f, 0.1f)),       // dark legs and ear tips
            }),
            ("deer", "Deer", 1.5f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.62f, 0.42f, 0.25f)),
                new UnitModels.Tint("Main_Dark", new Color(0.43f, 0.29f, 0.18f)),
                new UnitModels.Tint("Main_Light", new Color(0.9f, 0.85f, 0.75f)),
                new UnitModels.Tint("Muzzle", new Color(0.2f, 0.15f, 0.12f)),
            }),
            ("stag", "Stag", 1.7f, new UnitModels.Tint[0]),          // its own colours (unnamed materials)
            ("cow", "Cow", 1.7f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.56f, 0.36f, 0.22f)),        // brown with white patches
                new UnitModels.Tint("Main_Light", new Color(0.92f, 0.89f, 0.82f)),
                new UnitModels.Tint("Muzzle", new Color(0.84f, 0.64f, 0.58f)),
                new UnitModels.Tint("Horns", new Color(0.86f, 0.81f, 0.7f)),
                new UnitModels.Tint("Hooves", new Color(0.2f, 0.18f, 0.16f)),
            }),
            ("bull", "Bull", 1.8f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.24f, 0.19f, 0.16f)),
                new UnitModels.Tint("Main_Light", new Color(0.44f, 0.34f, 0.27f)),
                new UnitModels.Tint("Muzzle", new Color(0.3f, 0.25f, 0.23f)),
                new UnitModels.Tint("Horns", new Color(0.86f, 0.81f, 0.7f)),
                new UnitModels.Tint("Hooves", new Color(0.18f, 0.16f, 0.14f)),
            }),
            ("horse", "Horse", 1.9f, new[]                          // bay
            {
                new UnitModels.Tint("Main", new Color(0.46f, 0.27f, 0.15f)),
                new UnitModels.Tint("Main_Dark", new Color(0.3f, 0.18f, 0.1f)),
                new UnitModels.Tint("Main_Light", new Color(0.56f, 0.35f, 0.2f)),
                new UnitModels.Tint("Hair", new Color(0.1f, 0.08f, 0.07f)),             // black mane and tail
                new UnitModels.Tint("Muzzle", new Color(0.25f, 0.18f, 0.14f)),
                new UnitModels.Tint("Hooves", new Color(0.2f, 0.18f, 0.16f)),
            }),
            ("white horse", "Horse_White", 1.9f, new UnitModels.Tint[0]),
            ("donkey", "Donkey", 1.4f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.5f, 0.47f, 0.44f)),
                new UnitModels.Tint("Main_Dark", new Color(0.31f, 0.29f, 0.27f)),
                new UnitModels.Tint("Main_Light", new Color(0.82f, 0.8f, 0.76f)),
                new UnitModels.Tint("Hair", new Color(0.2f, 0.18f, 0.17f)),
                new UnitModels.Tint("Muzzle", new Color(0.86f, 0.84f, 0.8f)),
            }),
            ("alpaca", "Alpaca", 1.3f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.88f, 0.82f, 0.7f)),
                new UnitModels.Tint("Main_Dark", new Color(0.6f, 0.5f, 0.38f)),
                new UnitModels.Tint("Main_Light", new Color(0.95f, 0.92f, 0.85f)),
                new UnitModels.Tint("Muzzle", new Color(0.5f, 0.4f, 0.32f)),
            }),
            ("husky", "Husky", 1.05f, new UnitModels.Tint[0]),
            ("shiba", "ShibaInu", 0.85f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.85f, 0.55f, 0.28f)),
                new UnitModels.Tint("Main_Light", new Color(0.96f, 0.92f, 0.85f)),
                new UnitModels.Tint("Black", new Color(0.13f, 0.11f, 0.1f)),
            }),
            ("pig", "FarmAnimals/Pig", 1.0f, new[]                    // a farmyard pig, not a toy-pink one
            {
                new UnitModels.Tint("Material.003", new Color(0.72f, 0.55f, 0.49f)),   // dusty pink-brown hide
                new UnitModels.Tint("Material", new Color(0.24f, 0.18f, 0.15f)),       // hooves, eyes
            }),
            ("sheep", "FarmAnimals/Sheep", 1.0f, new UnitModels.Tint[0]),
        };

        /// Which clip of a four-legged animal plays each UnitAnims state: every blow is its attack,
        /// sitting and listening is idling with the head low, a guard is just standing alert.
        /// Names differ a little across the packs: '|' separates the candidates, the first found wins
        /// (the farm pack has only Idle, Walk, Run, Jump and Death: the rest falls back to those;
        /// the chicken bites as Bite_Front).
        static string AnimalClip(string state) => state switch
        {
            UnitAnims.Idle => "Idle",
            UnitAnims.Walk => "Walk",
            UnitAnims.Run => "Gallop|Run|Walk",
            UnitAnims.Guarding or UnitAnims.Block or UnitAnims.StandUp or UnitAnims.Cheer => "Idle_2|Idle",
            UnitAnims.Sitting or UnitAnims.SitDown => "Idle_2_HeadLow|Idle_Headlow|Idle",
            UnitAnims.Hit => "Idle_HitReact_Left|HitRecieve|Idle",
            UnitAnims.BlockHit => "Idle_HitReact_Right|Idle_HitReact_Left|HitRecieve|Idle",
            UnitAnims.Death => "Death01|Death",
            UnitAnims.Interact => "Eating|Idle_Eating|Idle",
            UnitAnims.Dodge => "Gallop_Jump|Jump|Jump_Start",
            _ => "Attack|Attack_Headbutt|Headbutt|Bite_Front|Jump|Jump_Start",
        };

        [MenuItem("Wayfarer/Build Unit Models")]
        public static UnitModels Build()
        {
            Directory.CreateDirectory(ControllerFolder);
            var asset = AssetDatabase.LoadAssetAtPath<UnitModels>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UnitModels>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            var controllers = new Dictionary<string, AnimatorController>();
            foreach (var (kind, model, props) in Cast)
            {
                var path = Models + model + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} stays a primitive"); continue; }
                if (!controllers.TryGetValue(model, out var controller))
                    controllers[model] = controller = BuildController(model, path);
                var entry = asset.entries.Find(e => e.kind == kind);
                if (entry == null) asset.entries.Add(entry = new UnitModels.Entry { kind = kind });
                entry.model = go;
                entry.controller = controller;
                entry.props = props;
                int carry = System.Array.FindIndex(Accessories, a => a.kind == kind);
                if (carry >= 0 && entry.accessories.Length == 0) entry.accessories = Accessories[carry].things;
                int look = System.Array.FindIndex(Looks, l => l.kind == kind);
                if (look >= 0 && entry.swatches.Length == 0 && entry.hide.Length == 0)
                {
                    entry.swatches = Looks[look].swatches;
                    entry.hide = Looks[look].hide;
                }
            }
            foreach (var (kind, model, length, coat) in Beasts)
            {
                var path = (model.Contains('/') ? QuaterniusImport.Folder : Animals) + model + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} stays a primitive"); continue; }
                if (!controllers.TryGetValue(model, out var controller))
                    controllers[model] = controller = BuildController(Path.GetFileName(model), path, AnimalClip);
                var entry = asset.entries.Find(e => e.kind == kind);
                if (entry == null) asset.entries.Add(entry = new UnitModels.Entry { kind = kind });
                entry.model = go;
                entry.controller = controller;
                entry.props = new string[0];
                if (entry.fitLength <= 0f) entry.fitLength = length;   // tweaks in the Inspector survive a rebuild
                if (entry.colors.Length == 0)
                {
                    entry.colors = coat;
                    entry.colorVariation = 0.12f;
                }
            }
            AnimatorController humanController = null;
            foreach (var (kind, model, hair, scale, variant, hairColor) in Humans)
            {
                var path = Outfits + model + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} is skipped"); continue; }
                humanController ??= BuildController("Quaternius People", Library, HumanClip);
                var entry = asset.entries.Find(e => e.kind == kind);
                if (entry == null) asset.entries.Add(entry = new UnitModels.Entry { kind = kind });
                bool switching = entry.controller != humanController;   // a KayKit person until now: its KayKit looks go
                entry.model = go;
                entry.controller = humanController;
                entry.props = new string[0];
                entry.yaw = 180f;   // Quaternius people face the other way than KayKit
                if (switching || !entry.attachments.Any(x => x != null && x.name.Contains("FullBody")))   // (heads came later)
                {
                    entry.scale = scale;
                    entry.height = 1.9f * scale;
                    entry.swatches = new UnitModels.Swatch[0];
                    entry.hide = new string[0];
                    entry.colors = new UnitModels.Tint[0];
                    entry.attachments = hair.Select(h => AssetDatabase.LoadAssetAtPath<GameObject>((h.Contains("FullBody") ? Bodies : Hair) + h + ".fbx")).Where(h => h != null).ToArray();
                    entry.hairColor = hairColor;
                    var outfit = model.Contains("Peasant") ? "Peasant" : "Ranger";
                    entry.outfit = variant == 0 ? new Texture2D[0] : new[]
                    {
                        AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutfitTextures}{outfit}/T_{outfit}_{variant}_BaseColor.png"),
                    }.Where(t => t != null).ToArray();
                }
                if (entry.held == null || entry.held.Length == 0) entry.held = HeldOf(kind);
            }

            asset.nature = BuildNature();
            foreach (var name in VillageThings)   // added when missing; the rest of the list is left alone
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(QuaterniusImport.Props + "FBX/" + name + ".fbx");
                if (go == null) Debug.LogWarning($"[Wayfarer] {name} not found in the props kit");
                else if (!asset.village.Contains(go)) asset.village.Add(go);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Wayfarer] {AssetPath}: {asset.entries.Count} kinds with models");
            return asset;
        }

        const string NaturePath = "Assets/Wayfarer/Look/NatureKit.asset";

        // prop kind -> models of the Stylized Nature MegaKit, height in cells, its spread, how many in a heap
        static readonly (Wayfarer.View.PropKind kind, string[] models, float height, float spread, int cluster)[] NatureSets =
        {
            (Wayfarer.View.PropKind.Tree, new[] { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" }, 3.4f, 0.25f, 1),
            (Wayfarer.View.PropKind.Pine, new[] { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" }, 3.8f, 0.25f, 1),
            (Wayfarer.View.PropKind.DeadTree, new[] { "DeadTree_1", "DeadTree_2", "DeadTree_3", "DeadTree_4", "DeadTree_5" }, 2.8f, 0.25f, 1),
            (Wayfarer.View.PropKind.Bush, new[] { "Bush_Common", "Bush_Common", "Bush_Common_Flowers", "Fern_1", "Plant_1_Big" }, 0.7f, 0.3f, 1),
            (Wayfarer.View.PropKind.Rock, new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" }, 0.8f, 0.4f, 1),
            (Wayfarer.View.PropKind.Rubble, new[] { "Pebble_Round_1", "Pebble_Round_2", "Pebble_Round_3", "Pebble_Square_1", "Pebble_Square_2" }, 0.2f, 0.4f, 3),
            (Wayfarer.View.PropKind.Boulder, new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" }, 0.9f, 0.15f, 1),
            (Wayfarer.View.PropKind.Grass, new[] { "Grass_Common_Short", "Grass_Common_Tall", "Grass_Wispy_Short", "Grass_Wispy_Tall" }, 0.35f, 0.35f, 1),
            (Wayfarer.View.PropKind.Flowers, new[] { "Flower_3_Group", "Flower_4_Group", "Clover_1", "Clover_2" }, 0.3f, 0.3f, 1),
            (Wayfarer.View.PropKind.Mushrooms, new[] { "Mushroom_Common", "Mushroom_Common", "Mushroom_Laetiporus" }, 0.18f, 0.3f, 2),
            (Wayfarer.View.PropKind.SwampTree, new[] { "TwistedTree_1", "TwistedTree_2", "TwistedTree_3", "TwistedTree_4", "TwistedTree_5" }, 2.6f, 0.3f, 1),
            // the oak wood's oaks: the common trees, taller, much broader, their leaves darker
            (Wayfarer.View.PropKind.Oak, new[] { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" }, 4.4f, 0.15f, 1),
        };

        /// The nature kit: made once, then only empty sets are filled (Inspector edits stay).
        static Wayfarer.View.NatureKit BuildNature()
        {
            var kit = AssetDatabase.LoadAssetAtPath<Wayfarer.View.NatureKit>(NaturePath);
            if (kit == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(NaturePath));
                kit = ScriptableObject.CreateInstance<Wayfarer.View.NatureKit>();
                AssetDatabase.CreateAsset(kit, NaturePath);
            }
            foreach (var (kind, names, height, spread, cluster) in NatureSets)
            {
                var set = kit.sets.Find(s => s.kind == kind);
                if (set != null && set.models.Length > 0 && set.models.All(m => m != null)) continue;
                var models = names.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(QuaterniusImport.Nature + "FBX/" + n + ".fbx"))
                                  .Where(m => m != null).ToArray();
                if (models.Length == 0) { Debug.LogWarning($"[Wayfarer] no nature models for {kind}"); continue; }
                if (set == null)
                {
                    kit.sets.Add(set = new Wayfarer.View.NatureKit.Set { kind = kind, height = height, sizeVariation = spread, cluster = cluster });
                    if (kind == Wayfarer.View.PropKind.Oak) { set.widen = 2.1f; set.tint = new Color(0.78f, 0.86f, 0.72f); }
                }
                set.models = models;
            }
            EditorUtility.SetDirty(kit);
            DressNature();
            return kit;
        }

        const string NatureMaterials = "Assets/Wayfarer/Look/Nature/";

        // the kit's materials (by their names in the models) -> texture, normal map, cut out, colour
        static readonly (string name, string texture, string normal, bool cutout, Color tint)[] NatureLooks =
        {
            ("Bark_NormalTree", "Bark_NormalTree", "Bark_NormalTree_Normal", false, new Color(0.85f, 0.8f, 0.76f)),
            ("Bark_DeadTree", "Bark_DeadTree", "Bark_DeadTree_Normal", false, new Color(0.8f, 0.78f, 0.74f)),
            ("Bark_TwistedTree", "Bark_TwistedTree", "Bark_TwistedTree_Normal", false, Color.white),
            ("Leaves_NormalTree", "Leaves_NormalTree_C", null, true, new Color(0.78f, 0.84f, 0.72f)),
            ("Leaves_Pine", "Leaf_Pine_C", null, true, new Color(0.8f, 0.85f, 0.78f)),
            ("Leaves_TwistedTree", "Leaves_NormalTree_C", null, true, new Color(0.72f, 0.8f, 0.66f)),   // the free kit's are red
            ("Leaves", "Leaves", null, true, new Color(0.8f, 0.85f, 0.75f)),
            ("Flowers", "Flowers", null, true, Color.white),
            ("Grass", "Grass", null, true, new Color(0.8f, 0.85f, 0.75f)),
            ("Rocks", "Rocks_Diffuse", null, false, Color.white),
            ("PathRocks", "PathRocks_Diffuse", null, false, Color.white),
            ("Mushrooms", "Mushrooms", null, false, Color.white),
        };

        /// Our own materials for the nature kit (made once: colours tuned in them stay), put in place
        /// of the models' own (whose textures Unity does not reliably find).
        static void DressNature()
        {
            Directory.CreateDirectory(NatureMaterials);
            var mats = new Dictionary<string, Material>();
            Texture2D Tex(string n) => n == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(QuaterniusImport.Nature + "Textures/" + n + ".png");
            foreach (var (name, texture, normal, cutout, tint) in NatureLooks)
            {
                var path = NatureMaterials + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
                    m.SetTexture("_BaseMap", Tex(texture));
                    m.SetColor("_BaseColor", tint);
                    m.SetFloat("_Smoothness", 0.05f);
                    var bump = Tex(normal);
                    if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                    if (cutout)
                    {
                        m.SetFloat("_AlphaClip", 1f);
                        m.SetFloat("_Cutoff", 0.5f);
                        m.EnableKeyword("_ALPHATEST_ON");
                        m.SetFloat("_Cull", 0f);   // both sides of a leaf card
                        m.doubleSidedGI = true;
                        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    }
                    AssetDatabase.CreateAsset(m, path);
                }
                mats[name] = m;
            }
            mats["Material"] = mats["Leaves_NormalTree"];   // the bush's second, nameless material

            foreach (var file in Directory.GetFiles(QuaterniusImport.Nature + "FBX", "*.fbx"))
            {
                var path = file.Replace('\\', '/');
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;
                var bytes = File.ReadAllBytes(path);
                bool changed = false;
                foreach (var (name, mat) in mats)
                {
                    // a binary FBX names a material as "<name>, 0, 1, Material"
                    var key = System.Text.Encoding.ASCII.GetBytes(name + "\0\u0001Material");
                    if (!Contains(bytes, key)) continue;
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                    if (importer.GetExternalObjectMap().TryGetValue(id, out var had) && had == mat) continue;
                    importer.AddRemap(id, mat);
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }
        }

        static bool Contains(byte[] data, byte[] key)
        {
            for (int i = 0; i + key.Length <= data.Length; i++)
            {
                int k = 0;
                while (k < key.Length && data[i + k] == key[k]) k++;
                if (k == key.Length) return true;
            }
            return false;
        }

        /// clipFor: the clip that plays a UnitAnims state (null = the clip named like the state).
        static AnimatorController BuildController(string model, string fbxPath, System.Func<string, string> clipFor = null)
            => BuildController(model, new[] { fbxPath }, clipFor);

        /// The clips may come from several files (the first file with a name wins).
        static AnimatorController BuildController(string model, string[] fbxPaths, System.Func<string, string> clipFor = null)
        {
            clipFor ??= s => s;
            Dictionary<string, AnimationClip> Clips() => fbxPaths.SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                .Where(c => !c.name.StartsWith("__preview__"))
                .GroupBy(c => QuaterniusImport.Short(c.name)).ToDictionary(g => g.Key, g => g.First());   // "Armature|Walk" -> "Walk"
            var clips = Clips();
            if (!clips.TryGetValue(clipFor(UnitAnims.Idle), out var idleClip) || !idleClip.isLooping)
            {
                foreach (var p in fbxPaths) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);   // the import postprocessors set the loops
                clips = Clips();
            }

            // Built aside and kept only if it differs from the one there: a rebuild makes new
            // internal ids every time, which would show up in git as a change to every controller.
            var path = $"{ControllerFolder}/{model}.controller";
            var fresh = $"{ControllerFolder}/{model}.new.controller";
            AssetDatabase.DeleteAsset(fresh);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(fresh);
            controller.AddParameter(UnitAnims.RestParam, AnimatorControllerParameterType.Int);
            var sm = controller.layers[0].stateMachine;

            AnimatorState State(string name)
            {
                AnimationClip clip = null;
                foreach (var candidate in clipFor(name).Split('|'))
                    if (clips.TryGetValue(candidate, out clip)) break;
                if (clip == null) { Debug.LogWarning($"[Wayfarer] {model}: no clip {clipFor(name)} for {name}"); return null; }
                var s = sm.AddState(name);
                s.motion = clip;
                s.writeDefaultValues = true;
                return s;
            }

            var rest = new Dictionary<int, AnimatorState>();
            foreach (var name in UnitAnims.Resting)
            {
                var s = State(name);
                if (name == UnitAnims.Idle) { sm.defaultState = s; rest[UnitAnims.RestIdle] = s; }
                if (name == UnitAnims.Guarding) rest[UnitAnims.RestGuard] = s;
                if (name == UnitAnims.Sitting) rest[UnitAnims.RestSit] = s;
            }
            foreach (var name in UnitAnims.OneShot)
            {
                var s = State(name);
                if (s == null) continue;
                foreach (var (value, to) in rest)
                {
                    var t = s.AddTransition(to);
                    t.hasExitTime = true;
                    t.exitTime = 0.85f;
                    t.duration = 0.15f;
                    t.AddCondition(AnimatorConditionMode.Equals, value, UnitAnims.RestParam);
                }
            }
            foreach (var name in UnitAnims.Final) State(name);
            State(UnitAnims.Run);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return KeepIfSame(controller, fresh, path);
        }

        /// The controller at `path` if it is the same as the one just built at `fresh` (which is
        /// then deleted); otherwise the new one takes its place.
        static AnimatorController KeepIfSame(AnimatorController built, string fresh, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (old != null && Describe(old) == Describe(built))
            {
                AssetDatabase.DeleteAsset(fresh);
                return old;
            }
            AssetDatabase.DeleteAsset(path);
            var error = AssetDatabase.MoveAsset(fresh, path);
            if (!string.IsNullOrEmpty(error)) Debug.LogError($"[Wayfarer] {path}: {error}");
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }

        /// What a built controller does, in words: parameters, states with their clips, transitions.
        static string Describe(AnimatorController c)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in c.parameters) sb.Append($"param {p.name} {p.type}\n");
            foreach (var layer in c.layers)
            {
                var sm = layer.stateMachine;
                sb.Append($"layer {layer.name} default {(sm.defaultState != null ? sm.defaultState.name : "-")}\n");
                foreach (var child in sm.states.OrderBy(x => x.state.name, System.StringComparer.Ordinal))
                {
                    var st = child.state;
                    var clip = st.motion != null ? GlobalObjectId.GetGlobalObjectIdSlow(st.motion).ToString() : "-";
                    sb.Append($"state {st.name} {clip} {st.writeDefaultValues} {st.speed}\n");
                    foreach (var t in st.transitions)
                    {
                        sb.Append($"  to {(t.destinationState != null ? t.destinationState.name : "-")} {t.hasExitTime} {t.exitTime} {t.duration}");
                        foreach (var k in t.conditions) sb.Append($" [{k.parameter} {k.mode} {k.threshold}]");
                        sb.Append('\n');
                    }
                }
            }
            return sb.ToString();
        }
    }
}
