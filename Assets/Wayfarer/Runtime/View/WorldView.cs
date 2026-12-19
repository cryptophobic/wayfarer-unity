using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Loads a world (manifest + documents) and builds it in 3D: chunked terrain meshes plus simple markers for
    /// doors, items, NPCs, spawn and goal. Placeholder art on purpose: the point is to prove the
    /// data path (JSON -> WorldData -> scene) and the coordinate mapping.
    public sealed partial class WorldView : MonoBehaviour
    {
        public enum Coloring { Materials, Regions }

        [Tooltip("The world's manifest.json.")]
        [SerializeField] TextAsset manifest;
        [Tooltip("Documents the manifest names, matched by file name. Filled from the manifest's folder in the Editor.")]
        [SerializeField] List<TextAsset> documents = new();
        [Tooltip("URP Lit (or compatible) material; its base map is replaced by the colour atlas.")]
        [SerializeField] Material baseMaterial;
        [SerializeField] Coloring coloring = Coloring.Materials;
        [SerializeField, Range(8, 64)] int chunkSize = 32;
        [Tooltip("Small per-tile variation in blocker height and ground shade.")]
        [SerializeField] bool variation = true;
        [Tooltip("Fake rolling ground to test elevation until the generator exports real heights.")]
        [SerializeField] bool demoElevation;
        [SerializeField] float demoElevationAmplitude = 3f;
        [SerializeField] List<TileStyle> styles = TileStyle.Defaults();
        [Tooltip("Подписи регионов (номер, название, биом) в окнах Scene/Game. Видны только в редакторе.")]
        [SerializeField] bool regionLabels = true;

        // Simple models instead of boxes (PropMesher). Changes show at once in Play (not saved after Play).
        [Header("Модели вместо кубиков")]
        [Tooltip("Деревья, камни, заборы, дома, башня и вода моделями. Выключи — вернутся кубики.")]
        [SerializeField] bool plantModels = true;

        [Tooltip("Деревья, кусты и камни — модели Quaternius, как в бою (снять — нарисованные кодом, цвета ниже).")]
        [SerializeField] bool natureModels = true;
        [Tooltip("Размер деревьев, кустов и камней-моделей на карте (как размер жителей: мир мельче боя).")]
        [Range(0.2f, 1.5f)] [SerializeField] float natureScale = 0.65f;

        [Header("Деревья и кусты")]
        [Tooltip("Цвет земли под деревьями.")]
        [SerializeField] Color forestFloor = new(0.25f, 0.40f, 0.20f);
        [Tooltip("Листва лиственных деревьев.")]
        [SerializeField] Color treeLeaves = new(0.33f, 0.62f, 0.25f);
        [Tooltip("Хвоя елей.")]
        [SerializeField] Color pineNeedles = new(0.16f, 0.40f, 0.26f);
        [Tooltip("Листва кустов.")]
        [SerializeField] Color bushLeaves = new(0.40f, 0.64f, 0.28f);
        [Tooltip("Стволы.")]
        [SerializeField] Color trunk = new(0.42f, 0.29f, 0.18f);
        [Tooltip("Сухие деревья.")]
        [SerializeField] Color deadWood = new(0.50f, 0.44f, 0.36f);
        [Tooltip("Насколько соседние деревья отличаются оттенком.")]
        [Range(0f, 0.3f)] [SerializeField] float plantVariation = 0.12f;

        [Header("Камни")]
        [Tooltip("Цвет валунов и щебня.")]
        [SerializeField] Color rockColor = new(0.56f, 0.55f, 0.52f);
        [Tooltip("Мох на камнях.")]
        [SerializeField] Color mossColor = new(0.38f, 0.52f, 0.26f);
        [Tooltip("Земля под камнями.")]
        [SerializeField] Color rockGround = new(0.47f, 0.44f, 0.38f);

        [Header("Вода")]
        [Tooltip("Цвет поверхности воды; A — прозрачность (меньше — прозрачнее).")]
        [SerializeField] Color waterColor = new(0.22f, 0.52f, 0.72f, 0.6f);
        [Tooltip("Насколько вода блестит на солнце (0 — матовая, 1 — зеркало).")]
        [Range(0f, 1f)] [SerializeField] float waterShine = 0.9f;
        [Tooltip("Дно у берега (мелко).")]
        [SerializeField] Color shallowBed = new(0.55f, 0.62f, 0.45f);
        [Tooltip("Дно на глубине.")]
        [SerializeField] Color deepBed = new(0.10f, 0.22f, 0.30f);
        [Tooltip("Край воды плавный и круглый, а не по клеткам (на сколько клеток размыт берег).")]
        [Range(0f, 2f)] [SerializeField] float waterRounding = 1f;

        [Header("Болото")]
        [Tooltip("Вода в болоте: мутная, тёмная; A — насколько не видно дна.")]
        [SerializeField] Color swampWater = new(0.21f, 0.25f, 0.13f, 0.86f);
        [Tooltip("Ряска — зелёные пятна на болотной воде.")]
        [SerializeField] Color duckweedColor = new(0.30f, 0.38f, 0.15f, 0.95f);
        [Tooltip("Сколько ряски: 0 — нет, 1 — почти вся вода.")]
        [Range(0f, 1f)] [SerializeField] float duckweedCover = 0.2f;
        [Tooltip("Дно болота у берега и в глубине.")]
        [SerializeField] Color swampShallowBed = new(0.32f, 0.29f, 0.18f);
        [SerializeField] Color swampDeepBed = new(0.12f, 0.12f, 0.07f);
        [Tooltip("Берег болота (вместо песчаного пляжа) — грязь.")]
        [SerializeField] Color swampBank = new(0.33f, 0.29f, 0.19f);

        [Header("Постройки")]
        [Tooltip("Дома из набора Medieval Village (стены, окна, черепица) вместо простых коробок.")]
        [SerializeField] bool kitHouses = true;
        [Tooltip("Стены домов.")]
        [SerializeField] Color houseWall = new(0.90f, 0.84f, 0.70f);
        [Tooltip("Крыши домов.")]
        [SerializeField] Color houseRoof = new(0.72f, 0.30f, 0.20f);
        [Tooltip("Каменные стены и трубы.")]
        [SerializeField] Color stoneWall = new(0.66f, 0.62f, 0.56f);
        [Tooltip("Заборы.")]
        [SerializeField] Color fenceWood = new(0.55f, 0.40f, 0.25f);
        [Tooltip("Камень башни.")]
        [SerializeField] Color towerStone = new(0.55f, 0.52f, 0.60f);
        [Tooltip("Крыша башни.")]
        [SerializeField] Color towerRoof = new(0.28f, 0.25f, 0.55f);
        [Tooltip("Звезда на шпиле.")]
        [SerializeField] Color starColor = new(1f, 0.82f, 0.30f);
        [Tooltip("Окна (тёмные проёмы).")]
        [SerializeField] Color windowColor = new(0.16f, 0.18f, 0.26f);

        // Heights made up in Unity (Relief): the generator exports none and the rules ignore them.
        [Header("Плавные границы")]
        [Tooltip("Дорога, песок, цветы и трава переходят друг в друга скруглённо, а не квадратами (только картинка: ходят по-прежнему по клеткам).")]
        [SerializeField] bool smoothGround = true;
        [Tooltip("Насколько дорога «тянется» к соседним клеткам: больше — шире и связнее на диагоналях.")]
        [Range(0f, 0.3f)] [SerializeField] float roadPull = 0.06f;
        [Tooltip("Неровность границы: 0 — гладкие дуги, больше — рваный, «рукотворный» край.")]
        [Range(0f, 0.8f)] [SerializeField] float borderRagged = 0.35f;
        [Tooltip("Ширина мягкого перехода между видами земли (0 — резкий край).")]
        [Range(0f, 0.3f)] [SerializeField] float borderSoftEdge = 0.04f;
        [Tooltip("Насколько оттенки соседних клеток (склоны, трава) перетекают друг в друга: 0 — каждая клетка своим цветом, 1 — сплошь размыто.")]
        [Range(0f, 1f)] [SerializeField] float shadeBlend = 0.4f;
        [Tooltip("Склоны освещены плавно, без граней-«квадратов».")]
        [SerializeField] bool smoothSlopes = true;
        [Tooltip("Насколько плавно освещены склоны: 0 — грани, 1 — гладко (крутые склоны гор всегда сохраняют часть граней).")]
        [Range(0f, 1f)] [SerializeField] float groundSmoothing = 1f;
        [Tooltip("То же для каменной земли (склоны гор): 0 — угловатые грани, 1 — гладко.")]
        [Range(0f, 1f)] [SerializeField] float rockSmoothing = 0.1f;
        [Tooltip("Насколько скруглены границы: 0.3 — почти квадраты, 0.6 — плавные изгибы, 0.8 — мягкие пятна (узкие полоски могут пропадать).")]
        [Range(0.3f, 0.8f)] [SerializeField] float groundSoftness = 0.6f;
        [Tooltip("Берег не ступенькой, а пологим спуском в воду: линия воды идёт наискосок через углы клеток.")]
        [SerializeField] bool smoothShore = true;
        [Tooltip("Дно озера плавно темнеет от мелководья к глубине, без пятен по клеткам.")]
        [SerializeField] bool smoothBed = true;
        [Tooltip("Насколько край берега уходит под воду: больше — вода заходит дальше на крайние клетки и срезает углы сильнее.")]
        [Range(0.08f, 0.4f)] [SerializeField] float shoreDip = 0.15f;
        [Tooltip("Тростник у кромки воды: доля клеток берега с пучком.")]
        [Range(0f, 1f)] [SerializeField] float shoreReeds = 0.35f;
        [Tooltip("Камушки на песке у воды: доля клеток берега.")]
        [Range(0f, 1f)] [SerializeField] float shorePebbles = 0.25f;
        [Tooltip("Камушки по краю дороги: доля клеток дороги у травы.")]
        [Range(0f, 1f)] [SerializeField] float roadPebbles = 0.15f;

        [Header("Рельеф")]
        [Tooltip("Горы и склоны. Выключи — мир станет плоским.")]
        [SerializeField] bool relief = true;
        [Tooltip("Высота горы с башней.")]
        [Range(0f, 15f)] [SerializeField] float mountainHeight = 7f;
        [Tooltip("Ширина склона: сколько клеток от вершины до подножия.")]
        [Range(4f, 60f)] [SerializeField] float slopeWidth = 18f;
        [Tooltip("Форма склона: 1 — ровный, 2 — крутой у вершины и пологий у подножия.")]
        [Range(0.6f, 3f)] [SerializeField] float slopeShape = 1.8f;
        [Tooltip("Неровность склона: 0 — гора как конус, больше — где-то склон шире, где-то уже.")]
        [Range(0f, 0.8f)] [SerializeField] float slopeRoughness = 0.35f;
        [Tooltip("Бугры на вершине.")]
        [Range(0f, 2f)] [SerializeField] float plateauBumps = 0.4f;
        [Tooltip("Лёгкие холмы по всему миру (0 — равнина).")]
        [Range(0f, 3f)] [SerializeField] float groundNoise = 0f;
        [Tooltip("Долины у воды: на сколько клеток земля плавно опускается к озеру или реке.")]
        [Range(0f, 12f)] [SerializeField] float valleyWidth = 5f;
        [Tooltip("Горы из каменных гряд: на сколько поднимается земля с каждой клеткой вглубь гряды (0 — плоские камни).")]
        [Range(0f, 3f)] [SerializeField] float ridgeStep = 1.1f;
        [Tooltip("Наибольшая высота каменных гор.")]
        [Range(0f, 15f)] [SerializeField] float ridgeMax = 6f;
        [Tooltip("Неровность вершин: 0 — гряда ровная, больше — одни пики выше, другие ниже.")]
        [Range(0f, 1f)] [SerializeField] float ridgeJag = 0.5f;
        [Tooltip("Какая часть валунов остаётся на самих горах (0 — голая скала). Подножие гряд всегда в валунах.")]
        [Range(0f, 1f)] [SerializeField] float summitBoulders = 0f;
        // a new name on purpose: the scene may still hold an older value under the old names
        [Tooltip("Высота, выше которой на каменных горах лежит снег (16 — снега нет). Выше плато с башней (7), чтобы её не засыпало.")]
        [Range(0f, 16f)] [SerializeField] float snowHeight = 8.5f;
        [Tooltip("Цвет снега.")]
        [SerializeField] Color snowColor = new(0.93f, 0.95f, 0.98f);

        [Header("Руины")]
        [Tooltip("Каменные стены в руинах — обрушенные, разной высоты. Выключи — будут целые.")]
        [SerializeField] bool ruinWalls = true;

        [Header("Туман войны")]
        [Tooltip("Неоткрытые регионы под туманом; открытые, к которым нет прохода отсюда, — лёгкой заглушкой; рядом — полностью. Только когда есть герой.")]
        [SerializeField] bool fogOfWar = true;
        [Tooltip("Цвет тумана над неоткрытыми регионами.")]
        [SerializeField] Color fogColor = new(0.17f, 0.19f, 0.24f);
        [Tooltip("Сколько деревьев и камней остаётся в заглушке далёкого региона (дома — все).")]
        [Range(0f, 0.6f)] [SerializeField] float stubDensity = 0.16f;

        [Header("Исследование")]
        [Tooltip("Герой на карте: ходить WASD / стрелками / стиком, Shift — бег. Камера следует за ним.")]
        [SerializeField] bool explore = true;
        [Tooltip("Кем ходить: вид из UnitModels (rogue — Рен, knight — Гарт, mage — Каел, monk — Елі).")]
        [SerializeField] string heroKind = "rogue";
        [Tooltip("Скорость шага героя, клеток в секунду.")]
        [Range(1f, 5f)] [SerializeField] float heroWalkSpeed = 2.4f;
        [Tooltip("Скорость бега героя (Shift или правый курок), клеток в секунду.")]
        [Range(2f, 10f)] [SerializeField] float heroRunSpeed = 5.5f;
        [Tooltip("Насколько быстрее играет анимация шага (1 — как в модели). Подбирай, чтобы ноги не скользили.")]
        [Range(0.5f, 2.5f)] [SerializeField] float heroWalkAnim = 1f;
        [Tooltip("Насколько быстрее играет анимация бега (1 — как в модели). Подбирай, чтобы ноги не скользили.")]
        [Range(0.5f, 2.5f)] [SerializeField] float heroRunAnim = 1.4f;

        public float HeroWalkSpeed => heroWalkSpeed;
        public float HeroRunSpeed => heroRunSpeed;
        public float HeroRunAnim => heroRunAnim;
        public float HeroWalkAnim => heroWalkAnim;

        [Header("Жители")]
        [Tooltip("Какие модели у жителей (пастух, дроворуб...): тот же список, что у бойцов. Пусто — капсулы.")]
        [SerializeField] Battle.UnitModels people;
        [Tooltip("Размер жителей.")]
        [Range(0.2f, 2.5f)] [SerializeField] float peopleScale = 0.65f;

        [Header("Край мира")]
        [Tooltip("Земля, леса и холмы вокруг карты до горизонта (только декорация, ходить туда нельзя).")]
        [SerializeField] bool outskirts = true;
        [Tooltip("Ширина полосы земли вокруг карты, в клетках.")]
        [Range(30, 200)] [SerializeField] int outskirtsWidth = 120;
        [Tooltip("Высота холмов к горизонту.")]
        [Range(0f, 15f)] [SerializeField] float outskirtsHills = 6f;
        [Tooltip("Сколько там леса (0 — одни поля, 1 — сплошной лес).")]
        [Range(0f, 1f)] [SerializeField] float outskirtsForest = 0.45f;

        [Header("Препятствия")]
        [Tooltip("Размер препятствий на проходах (тролль, завал, ворота...).")]
        [Range(0.3f, 2f)] [SerializeField] float obstacleScale = 0.9f;

        [Header("Предметы")]
        [Tooltip("Размер предметов (ключ, ведро, яблоко...).")]
        [Range(0.3f, 3f)] [SerializeField] float itemScale = 1.2f;
        [Tooltip("Золотистое кольцо под предметом, чтобы его было видно издалека.")]
        [SerializeField] bool itemGlow = true;

        [Header("Места находки")]
        [Tooltip("Размер заглушки места (лодка, сарай, дупло...: пока ящик с подписью).")]
        [Range(0.3f, 3f)] [SerializeField] float spotScale = 1.4f;

        public enum StartPlace { КакВФайлеМира, Деревня, Луг, Лес, Озеро, Холмы, Болото, Башня, Руины }

        [Header("Старт (для работы над игрой)")]
        [Tooltip("Где герой стоит, когда нажимаешь Play. «Как в файле мира» — у начала пути, как в настоящей игре; " +
                 "остальное — сразу в выбранном месте (минуя двери и препятствия, только чтобы посмотреть).")]
        [SerializeField] StartPlace startIn = StartPlace.КакВФайлеМира;
        [Tooltip("Какое по счёту из таких мест (болот на карте может быть несколько): 1 — первое; больше, чем есть, — по кругу.")]
        [Min(1)] [SerializeField] int startNumber = 1;
        [Tooltip("Только в редакторе: карта (клавиша M) показывает весь мир с названиями мест и людьми, " +
                 "а клик по карте переносит героя туда (минуя двери, только чтобы посмотреть).")]
        [SerializeField] bool mapTravel = true;
        public bool MapTravel => mapTravel && Application.isEditor;

        [Header("Звери")]
        [Tooltip("Коровы и кони на лугах и у деревни, олени и лисы в лесу, собаки у пастухов.")]
        [SerializeField] bool animals = true;
        [Tooltip("Сколько зверей: 1 — как задумано, 0 — нет, 2 — вдвое больше.")]
        [Range(0f, 3f)] [SerializeField] float animalCount = 1f;
        [Tooltip("Овец на пастбище за воротами деревни (с пастухом и собакой); 0 — без пастбища")]
        [Range(0, 20)] [SerializeField] int sheepCount = 8;
        [Tooltip("Свиней в лесу за воротами деревни (со свинопасом и собакой); 0 — не пасти")]
        [Range(0, 20)] [SerializeField] int pigCount = 6;
        [Tooltip("Коровы деревни в общем стаде с быком и пастухом на другом лугу за воротами.")]
        [Range(0, 20)] [SerializeField] int cowCount = 7;
        [Tooltip("Собак, что бегают по улицам деревни (только для глаза); 0 — без них")]
        [Range(0, 6)] [SerializeField] int streetDogs = 2;
        [Tooltip("Размер зверей (как у жителей, чтобы пропорции совпадали).")]
        [Range(0.2f, 2.5f)] [SerializeField] float animalScale = 0.65f;

        [Header("Склоны")]
        [Tooltip("Трава на крутых склонах.")]
        [SerializeField] Color slopeGrass = new(0.30f, 0.43f, 0.21f);
        [Tooltip("Глина в оврагах на самых крутых местах.")]
        [SerializeField] Color clayColor = new(0.70f, 0.46f, 0.31f);
        [Tooltip("Сколько глины на обрывах (0 — только трава).")]
        [Range(0f, 1f)] [SerializeField] float clayAmount = 0.35f;
        [Tooltip("С какой крутизны земля начинает зарастать травой склона (перепад высоты на клетку).")]
        [Range(0.1f, 2f)] [SerializeField] float steepFrom = 0.45f;
        [Tooltip("С какой крутизны склон полностью травяной / глиняный.")]
        [Range(0.2f, 3f)] [SerializeField] float steepTo = 1.2f;

        [Header("Крепостная стена")]
        [Tooltip("Стена с башнями по краю плато вокруг Зоряной вежи.")]
        [SerializeField] bool fortress = true;
        [Tooltip("Высота стены над плато.")]
        [Range(0.5f, 3f)] [SerializeField] float fortressHeight = 1.3f;
        [Tooltip("Камень стены.")]
        [SerializeField] Color fortressStone = new(0.64f, 0.62f, 0.64f);
        [Tooltip("Крыши башен.")]
        [SerializeField] Color fortressRoof = new(0.46f, 0.26f, 0.20f);
        [Tooltip("Как часто ставить башни на прямых участках (0 — только на углах и у ворот).")]
        [Range(0f, 0.3f)] [SerializeField] float towerChance = 0.08f;

        public WorldData World { get; private set; }
        /// Ground heights at tile corners after the relief (null while flat); see Relief.Corners.
        float[] corners;
        /// How much each tile was raised by the rock mountains (boulders lie only where it is low).
        float[] ridge;
        public event Action<WorldData> Built;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        readonly List<UnityEngine.Object> owned = new();   // runtime meshes, materials, textures
        Transform root;
        bool dirty;

        void Start()
        {
            if (manifest != null) Load(manifest.text, ReadDocument);
        }

        string ReadDocument(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var doc = documents.Find(d => d != null && d.name == name);
            return doc != null ? doc.text : null;
        }

        void OnValidate()
        {
#if UNITY_EDITOR
            CollectDocuments();
            if (people == null)   // the same asset the battle uses, so a new scene needs no wiring
                people = UnityEditor.AssetDatabase.LoadAssetAtPath<Battle.UnitModels>("Assets/Wayfarer/Animation/UnitModels.asset");
            // the moods of places sit next to the world, saved with the scene so they can be tuned
            if (!Application.isPlaying && GetComponent<MoodLook>() == null)
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this != null && GetComponent<MoodLook>() == null) UnityEditor.Undo.AddComponent<MoodLook>(gameObject);
                };
#endif
            if (Application.isPlaying && World != null) dirty = true;   // rebuild on the next Update
        }

#if UNITY_EDITOR
        /// Every JSON next to the manifest, so a re-export with new documents needs no wiring.
        void CollectDocuments()
        {
            if (manifest == null) return;
            static string Dir(string assetPath) => Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            var folder = Dir(UnityEditor.AssetDatabase.GetAssetPath(manifest));
            var found = new List<TextAsset>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:TextAsset", new[] { folder }))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (Dir(path) != folder || path.EndsWith("/manifest.json")) continue;
                found.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path));
            }
            if (!found.SequenceEqual(documents)) documents = found;
        }
#endif

        void Update()
        {
            if (!dirty) return;
            dirty = false;
            FillElevation();
            Rebuild();
        }

        void OnDestroy() => Clear();

        void OnEnable() => Lang.Changed += Relabel;
        void OnDisable() => Lang.Changed -= Relabel;

        /// A find-spot's name in the game's language (the English export has only the key: "hollow_tree").
        static string SpotName(Spot s)
        {
            var name = Lang.Pick(s.NameUk, s.Name.Replace('_', ' '), s.NameRu);
            return string.IsNullOrEmpty(name) ? s.Name : name;
        }

        /// The language changed: the spots' names anew.
        void Relabel()
        {
            if (World == null) return;
            for (int i = 0; i < spotLabels.Count && i < World.Spots.Count; i++)
                if (spotLabels[i] != null) spotLabels[i].text = SpotName(World.Spots[i]);
        }

        public void Load(string manifestJson, Func<string, string> read)
        {
            World = WorldLoader.Load(manifestJson, read);
            springs = null; PropMesher.Fallen.Clear();   // the sealed springs of this world, found again (WorldRuins.cs)
            FillElevation();
            Rebuild();
        }

        void FillElevation()
        {
            int water = World.MaterialId("water");
            if (ridge == null || ridge.Length != World.Tiles.Length) ridge = new float[World.Tiles.Length];
            Array.Clear(ridge, 0, ridge.Length);
            if (demoElevation) FillDemoElevation(World, demoElevationAmplitude);
            else if (relief)
                Relief.Fill(World, new ReliefSettings
                {
                    MountainHeight = mountainHeight, SlopeWidth = slopeWidth, SlopeShape = slopeShape,
                    Roughness = slopeRoughness, PlateauBumps = plateauBumps, GroundNoise = groundNoise,
                    ValleyWidth = valleyWidth, RidgeStep = ridgeStep, RidgeMax = ridgeMax, RidgeJag = ridgeJag,
                }, water, World.MaterialId("rock"), ridge);
            else Array.Clear(World.Elevation, 0, World.Elevation.Length);
            corners = demoElevation || relief ? Relief.Corners(World, water) : null;
            shore = null;
            if (corners != null && smoothShore && water >= 0) DipShore(water);
        }

        bool[] shore;          // land tiles that dip into the water at a corner (the water surface covers them too)
        float[] shoreLevel;    // ... and the level of the water next to them

        /// A shore that slopes into the water instead of a step: every corner where land meets water
        /// sinks below the water's surface, so the waterline runs across the tiles' corners (a
        /// chamfered, rounder coast) and the bank is a little beach. Docks (boards) stay as they are.
        void DipShore(int water)
        {
            var w = World;
            int boards = w.MaterialId("boards"), cw = w.Width + 1;
            shore = new bool[w.Width * w.Height];
            shoreLevel = new float[w.Width * w.Height];
            var dip = new bool[corners.Length];
            for (int cy = 0; cy <= w.Height; cy++)
            for (int cx = 0; cx <= w.Width; cx++)
            {
                bool wet = false, dry = false, dock = false;
                for (int j = 0; j < 4; j++)
                {
                    int x = cx - 1 + (j & 1), y = cy - 1 + (j >> 1);
                    if (!w.InBounds(x, y)) continue;
                    int m = w.Tiles[w.Index(x, y)];
                    if (m == water) wet = true;
                    else if (m == boards) dock = true;
                    else dry = true;
                }
                if (wet && dry && !dock) dip[cy * cw + cx] = true;
            }
            // the bed as one smooth surface (no steps to see through the water): a corner amid water
            // sinks by the depth of the water around it, a corner on the shore by shoreDip
            var depth = WaterDepth(w, water);
            for (int cy = 0; cy <= w.Height; cy++)
            for (int cx = 0; cx <= w.Width; cx++)
            {
                int i = cy * cw + cx;
                if (dip[i]) { corners[i] -= shoreDip; continue; }
                float sum = 0f;
                int n = 0, wet = 0;
                for (int j = 0; j < 4; j++)
                {
                    int x = cx - 1 + (j & 1), y = cy - 1 + (j >> 1);
                    if (!w.InBounds(x, y)) continue;
                    n++;
                    if (w.Tiles[w.Index(x, y)] != water) continue;
                    wet++;
                    sum += 0.16f + 0.09f * depth[w.Index(x, y)];
                }
                if (wet > 0 && wet == n) corners[i] -= Mathf.Max(shoreDip, sum / wet);
            }
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int t = w.Index(x, y);
                if (w.Tiles[t] == water) continue;
                if (!(dip[y * cw + x] || dip[y * cw + x + 1] || dip[(y + 1) * cw + x] || dip[(y + 1) * cw + x + 1])) continue;
                shore[t] = true;
                float level = float.MaxValue;   // the lowest water next to it
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (w.InBounds(x + dx, y + dy) && w.Tiles[w.Index(x + dx, y + dy)] == water)
                        level = Mathf.Min(level, w.ElevationAt(x + dx, y + dy));
                shoreLevel[t] = level == float.MaxValue ? w.ElevationAt(x, y) : level;
            }
        }

        /// Ground height at a point in tile coordinates (y down).
        float Surface(float tx, float ty) => Relief.Surface(World, corners, tx, ty);

        // for the Explorer
        public Battle.UnitModels People => people;
        public float PeopleScale => peopleScale;
        public string HeroKind => heroKind;

        /// Where feet stand at a world position (the relief and the tile's own surface).
        public float GroundAt(Vector3 world) => Footing(world.x, World.Height - world.z);

        TileStyle[] styles_;   // of the world being shown

        /// Where feet stand at a point: the ground plus how far the tile's own surface is raised or
        /// sunk (mud a little below, reeds and boards a little above).
        float Footing(float tx, float ty)
        {
            int x = Mathf.Clamp((int)tx, 0, World.Width - 1), y = Mathf.Clamp((int)ty, 0, World.Height - 1);
            int m = World.Tiles[World.Index(x, y)];
            float h = styles_ != null ? BogLevel(m, x, y, styles_[m].height) : 0f;
            return Surface(tx, ty) + (World.IsWalkable(x, y) && Mathf.Abs(h) < 0.3f ? h : 0f);
        }

        /// Move a model up or down so its lowest point (in the pose it stands in now) touches `ground`:
        /// a model's own origin is not always at its feet.
        static void StandOn(Transform model, float ground)
        {
            float low = float.MaxValue;
            var baked = new Mesh();
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer s)
                {
                    s.BakeMesh(baked, true);
                    var toWorld = BakedToWorld(s);
                    foreach (var v in baked.vertices) low = Mathf.Min(low, toWorld.MultiplyPoint3x4(v).y);
                }
                else low = Mathf.Min(low, r.bounds.min.y);
            }
            Destroy(baked);
            if (low < float.MaxValue) model.position += Vector3.up * (ground - low);
        }

        /// The lowest corner of a tile: things with a flat base stand there and do not float on a slope.
        float TileLow(int x, int y) => Mathf.Min(Mathf.Min(Surface(x, y), Surface(x + 0.999f, y)),
                                                 Mathf.Min(Surface(x, y + 0.999f), Surface(x + 0.999f, y + 0.999f)));

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            if (World == null) return;
            Clear();
            root = new GameObject("Generated").transform;
            root.SetParent(transform, false);

            var styleOf = ResolveStyles(World);
            styles_ = styleOf;
            MakeRegionViews();
            BuildTerrain(styleOf);
            BuildMarkers(styleOf);
            SortMarkersIntoRegions();
            Built?.Invoke(World);
            if (explore)
            {
                if (!TryGetComponent<Explorer>(out var explorer)) explorer = gameObject.AddComponent<Explorer>();
                explorer.OnWorldBuilt(this);
            }
        }

        void Clear()
        {
            swampTiles = null;
            foreach (var g in graphs) if (g.IsValid()) g.Destroy();
            graphs.Clear();
            foreach (var o in owned) if (o != null) Destroy(o);
            owned.Clear();
            looked.Clear();
            Herds.Clear();
            anvilFace = null;
            willows.Clear();
            sheaves.Clear();
            footless.Clear();   // their meshes go at the frame's end, after a rebuild would have taken them again
            cloths.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
        }

        // ---------- terrain ----------

        // a laid-out village's ground, when the scene's style list does not name it
        static readonly Dictionary<string, Color> VillageStyles = new()
        {
            ["garden"] = new Color(0.30f, 0.22f, 0.15f), ["field"] = new Color(0.38f, 0.32f, 0.21f),
            ["well"] = new Color(0.36f, 0.42f, 0.22f), ["haystack"] = new Color(0.40f, 0.42f, 0.22f),
            ["barn"] = new Color(0.45f, 0.36f, 0.24f), ["byre"] = new Color(0.45f, 0.36f, 0.24f),
            ["shed"] = new Color(0.45f, 0.36f, 0.24f), ["smithy"] = new Color(0.40f, 0.34f, 0.26f),
            ["prop"] = new Color(0.45f, 0.37f, 0.25f), ["hayfield"] = new Color(0.50f, 0.50f, 0.28f),
        };

        // the six lands' ground and blockers and the dungeons' (worldgen/terrain.py MATERIALS), when the scene's
        // style list does not name them: a colour and a height to start from
        static readonly Dictionary<string, (Color color, float height)> LandStyles = new()
        {
            ["tall grass"] = (new Color(0.31f, 0.48f, 0.18f), 0.1f),
            ["dry grass"] = (new Color(0.61f, 0.58f, 0.31f), 0f),
            ["barren"] = (new Color(0.54f, 0.48f, 0.37f), 0f),
            ["peat"] = (new Color(0.24f, 0.19f, 0.14f), -0.05f),
            ["ash"] = (new Color(0.36f, 0.35f, 0.35f), 0f),
            ["gravel"] = (new Color(0.56f, 0.53f, 0.49f), 0f),
            ["scree"] = (new Color(0.48f, 0.47f, 0.44f), 0.05f),
            ["heather"] = (new Color(0.48f, 0.36f, 0.54f), 0.1f),
            ["fern"] = (new Color(0.24f, 0.48f, 0.21f), 0.15f),
            ["moss"] = (new Color(0.34f, 0.50f, 0.29f), 0f),
            ["fruit tree"] = (new Color(0.31f, 0.54f, 0.21f), 1.2f),
            ["burnt tree"] = (new Color(0.17f, 0.15f, 0.13f), 1.2f),
            ["stump"] = (new Color(0.42f, 0.31f, 0.20f), 0.3f),
            ["cliff"] = (new Color(0.37f, 0.35f, 0.37f), 2.4f),
            ["cut stone"] = (new Color(0.66f, 0.64f, 0.61f), 0.8f),
            ["palisade"] = (new Color(0.54f, 0.38f, 0.22f), 1.6f),
            ["tent"] = (new Color(0.83f, 0.80f, 0.69f), 1.2f),
            ["wreck"] = (new Color(0.36f, 0.27f, 0.18f), 0.5f),
            ["grave"] = (new Color(0.49f, 0.45f, 0.41f), 0.4f),
            ["standing stone"] = (new Color(0.54f, 0.54f, 0.56f), 1.8f),
            ["spring"] = (new Color(0.31f, 0.62f, 0.76f), 0.2f),
            ["cave floor"] = (new Color(0.41f, 0.36f, 0.35f), 0f),
            ["cave wall"] = (new Color(0.20f, 0.18f, 0.22f), 1.6f),
            ["cave mouth"] = (new Color(0.08f, 0.07f, 0.09f), 1.6f),
            ["hatch"] = (new Color(0.45f, 0.31f, 0.16f), 0.1f),
            ["ladder"] = (new Color(0.69f, 0.47f, 0.22f), 1.6f),
            ["dungeon floor"] = (new Color(0.49f, 0.47f, 0.50f), 0f),
            ["dungeon wall"] = (new Color(0.33f, 0.31f, 0.38f), 1.8f),
            ["cellar door"] = (new Color(0.45f, 0.31f, 0.16f), 1.0f),
            ["stairs down"] = (new Color(0.23f, 0.22f, 0.25f), 0.1f),
            ["mine entrance"] = (new Color(0.11f, 0.10f, 0.12f), 1.8f),
        };

        TileStyle[] ResolveStyles(WorldData w)
        {
            var byName = new Dictionary<string, TileStyle>();
            foreach (var s in styles) byName[s.material] = s;
            var result = new TileStyle[w.Materials.Length];
            foreach (var m in w.Materials)
            {
                if (!byName.TryGetValue(m.Name, out var s) && VillageStyles.TryGetValue(m.Name, out var c))
                    s = new TileStyle(m.Name, c, 0f);
                if (s == null && LandStyles.TryGetValue(m.Name, out var land))
                    s = new TileStyle(m.Name, land.color, land.height);
                if (s == null)
                {
                    Debug.LogWarning($"[Wayfarer] no TileStyle for material '{m.Name}', drawing magenta", this);
                    s = new TileStyle(m.Name, Color.magenta, m.Walkable ? 0f : 1f);
                }
                result[m.Id] = s;
            }
            return result;
        }

        void BuildTerrain(TileStyle[] styleOf)
        {
            var w = World;
            var model = ModelKinds(w);
            int water = w.MaterialId("water");
            bool waterModel = plantModels && water >= 0;
            var depth = waterModel ? WaterDepth(w, water) : null;
            Color StyleColor(string name, Color fallback)
            {
                int id = w.MaterialId(name);
                return id >= 0 ? styleOf[id].color : fallback;
            }
            var grass = StyleColor("grass", forestFloor);
            var dirt = StyleColor("dirt", rockGround);
            var floor = StyleColor("floor", rockGround);
            var rim = FortressRim(w);

            // a tile's height above the ground surface (the surface itself comes from the corners)
            float Offset(int x, int y)
            {
                int m = w.Tiles[w.Index(x, y)];
                if (model[m] != PropKind.None)                                  // the model stands on the ground
                    return 0f;
                if (waterModel && m == water)   // deeper away from the shore; a smooth shore has it in the corners
                    return shore != null ? 0f : -0.16f - 0.09f * depth[w.Index(x, y)];
                float h = BogLevel(m, x, y, styleOf[m].height);
                if (variation && h > 0.3f) h *= 0.85f + 0.3f * Hash01(x, y);
                return h;
            }

            int sandId = w.MaterialId("sand");
            var beach = StyleColor("sand", new Color(0.86f, 0.8f, 0.55f));
            // land that dips into the water is a strip of sand, whatever it was (no grass under the water)
            bool Beach(int x, int y) => shore != null && sandId >= 0 && shore[w.Index(x, y)];
            int propId = w.MaterialId("prop"), boardsId = w.MaterialId("boards");
            Color32 Col(int x, int y)
            {
                Color c;
                int m = w.Tiles[w.Index(x, y)];
                if (m == propId && propId >= 0)   // under a bench or a cow: the ground round it
                    for (int r = 1, found = 0; r <= 3 && found == 0; r++)
                    for (int dy = -r; dy <= r && found == 0; dy++)
                    for (int dx = -r; dx <= r && found == 0; dx++)
                    {
                        if (!w.InBounds(x + dx, y + dy)) continue;
                        int n = w.Tiles[w.Index(x + dx, y + dy)];
                        if (n != propId && model[n] == PropKind.None && w.Materials[n].Walkable) { m = n; found = 1; }
                    }
                if (model[m] != PropKind.None && model[m] is not (PropKind.House or PropKind.Tower or PropKind.StoneWall or PropKind.Fence)
                    && BogGroundNear(x, y, model) is var bogGround && bogGround >= 0)
                    m = bogGround;   // at the bog's edge: its own ground under the model, no square of green
                if (Beach(x, y) && coloring == Coloring.Materials && model[m] == PropKind.None)
                {
                    c = (NearBog(x, y) ? swampBank : beach) * (variation ? 0.96f + 0.06f * Hash01(y, x) : 1f);
                    c.a = 1f;
                    return c;
                }
                if (coloring == Coloring.Regions)
                {
                    int r = w.RegionAt(x, y);
                    c = r == WorldData.Wall ? new Color(0.25f, 0.25f, 0.28f) : RegionColor(r);
                    if (!w.MaterialAt(x, y).Walkable) c *= 0.6f;
                }
                else if (waterModel && m == water)
                    c = Swampy(x, y) ? Color.Lerp(swampShallowBed, swampDeepBed, depth[w.Index(x, y)] / 4f)
                                     : Color.Lerp(shallowBed, deepBed, depth[w.Index(x, y)] / 4f);
                else c = model[m] switch   // the ground under a model
                {
                    PropKind.None => styleOf[m].color,
                    PropKind.Rock or PropKind.Rubble => rockGround,
                    PropKind.Fence => grass,
                    PropKind.House or PropKind.Barn or PropKind.Byre or PropKind.Shed or PropKind.Smithy => dirt,
                    PropKind.Well or PropKind.Haystack => grass,
                    PropKind.Tower or PropKind.StoneWall => floor,
                    _ => Swampy(x, y) ? swampBank : forestFloor,   // under a dead tree in the bog: its mud, no green square
                };
                if (coloring == Coloring.Materials && w.Materials[m].Name == "mud" && Swampy(x, y)) c = BogGround(c, x, y);
                if (rim[w.Index(x, y)]) c = floor;
                if (coloring == Coloring.Materials) c = Parched(c, x, y);   // round a sealed spring (WorldRuins.cs)
                if (m == boardsId && plantModels) c = Swampy(x, y) ? swampBank * 0.7f : dirt * 0.6f;   // in the gaps between the planks (BuildBoardwalk)
                if (coloring == Coloring.Materials && !(waterModel && m == water))
                {
                    bool rocky = model[m] is PropKind.Rock or PropKind.Rubble;
                    c = SlopeColor(c, x, y, rocky);
                    if (rocky) c = SnowColor(c, x, y);
                }
                // soft patches of lighter and darker ground (smooth noise: no tile-sized squares of a shade)
                if (variation) c *= 0.94f + 0.12f * Mathf.PerlinNoise(x * 0.11f + 31.7f, y * 0.11f + 7.3f);
                c.a = 1f;
                return c;
            }

            var atlas = new ColorAtlas();
            TerrainMesher.smoothSlopes = smoothSlopes;
            TerrainMesher.slopeSmoothing = groundSmoothing;
            TerrainMesher.rockSmoothing = rockSmoothing;
            TerrainMesher.stony = (x, y) => model[w.Tiles[w.Index(x, y)]] is PropKind.Rock or PropKind.Rubble;
            var mat = Own(MakeMaterial(Color.white));
            // rounded borders between kinds of ground: a painted texture instead of a colour per tile
            Texture2D groundTex = null;
            Func<Vector3, Vector2> topUV = null;
            if (smoothGround && coloring == Coloring.Materials)
            {
                int dirtId = w.MaterialId("dirt");
                groundTex = Own(GroundPainter.Paint(w, Col, Offset, m => m == dirtId ? roadPull : 0f, borderRagged, groundSoftness, w.Seed,
                                                    (x, y) => Beach(x, y) && model[w.Tiles[w.Index(x, y)]] == PropKind.None ? sandId : w.Tiles[w.Index(x, y)],
                                                    m => smoothBed && m == water,   // the lake bed shades from shallow to deep
                                                    borderSoftEdge, shadeBlend));
                topUV = p => new Vector2(p.x / w.Width, p.z / w.Height);
            }
            // the shore and the lake bed: four triangles a tile, lit smooth (no facets on the beach)
            bool Soft(int x, int y) => shore != null && (shore[w.Index(x, y)] || waterModel && w.Tiles[w.Index(x, y)] == water);
            var terrain = new GameObject("Terrain").transform;
            terrain.SetParent(root, false);
            void Add(Mesh mesh, Transform parent, Material m)
            {
                Own(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            if (views == null)
                foreach (var (mesh, rect) in TerrainMesher.Build(w, chunkSize, corners, Offset, Col, atlas, topUV, Soft)) Add(mesh, terrain, mat);
            else
            {
                // every region its own ground, and a cloak of fog over the same relief to hide it
                var fogAtlas = new ColorAtlas();
                var fogMat = Own(MakeMaterial(Color.white));
                Color32 FogCol(int x, int y)
                {
                    var c = fogColor * (0.94f + 0.12f * Mathf.Floor(Hash01(x / 3, y / 3) * 3f) / 2f);
                    c.a = 1f;
                    return c;
                }
                for (int r = 0; r < views.Length; r++)
                {
                    var tiles = regionTiles[r];
                    if (tiles.Count == 0) continue;
                    var ground = TerrainMesher.BuildTiles(w, tiles, corners, Offset, Col, atlas, topUV, Soft);
                    ground.name = $"Ground {r}";
                    Add(ground, views[r].Ground.transform, mat);
                    var cloak = TerrainMesher.BuildTiles(w, tiles, corners, (x, y) => Mathf.Max(0f, Offset(x, y)) + 0.45f, FogCol, fogAtlas);
                    cloak.name = $"Fog {r}";
                    Add(cloak, views[r].Fog.transform, fogMat);
                }
                fogMat.SetTexture(BaseMapId, Own(fogAtlas.ToTexture()));
            }
            mat.SetTexture(BaseMapId, groundTex != null ? groundTex : Own(atlas.ToTexture()));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            BuildModels(model, rim);
            BuildGroundCover(model, rim);
            BuildGardens();
            BuildHayfield();
            // BuildFestival(model);   // the fair and the fir: back when the village is finished
            BuildFortress(rim);
            if (outskirts && coloring == Coloring.Materials) BuildOutskirts(grass);
            Debug.Log($"[Wayfarer] world models in {clock.ElapsedMilliseconds} ms, {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers");
            if (waterModel) BuildWater(water);
            if (plantModels && coloring == Coloring.Materials) BuildSwamp(water);
            if (plantModels) BuildOakwood();
        }

        /// Fields, forests and hills around the map up to the haze (Outskirts), with their trees.
        void BuildOutskirts(Color grass)
        {
            var trees = new List<PropMesher.Placement>();
            var atlas = new ColorAtlas();
            var ground = Own(Outskirts.Build(World, Surface, new OutskirtsSettings
            {
                Width = outskirtsWidth, HillHeight = outskirtsHills, Forest = outskirtsForest,
                Grass = grass, ForestFloor = forestFloor, Rock = rockGround,
            }, atlas, trees));
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
            var parent = new GameObject("Outskirts").transform;
            parent.SetParent(root, false);
            var go = new GameObject("Ground");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ground;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (trees.Count == 0 || !plantModels) return;
            var kit = Kit;
            if (kit != null)
            {
                var forest = Holder(parent, "Trees");
                foreach (var p in trees) kit.Place(p.Kind, p.Position, p.Seed, forest, natureScale);
                trees.RemoveAll(p => kit.Has(p.Kind));
                if (trees.Count == 0) return;
            }
            var treeAtlas = new ColorAtlas();
            var treeMat = Own(MakeMaterial(Color.white));
            var palette = Palette();
            var none = new List<PropMesher.Building>();
            for (int i = 0; i < trees.Count; i += 2000)   // a few meshes rather than one huge one
            {
                var mesh = Own(PropMesher.Build(trees.GetRange(i, Mathf.Min(2000, trees.Count - i)), none, palette, treeAtlas));
                mesh.name = $"Outskirts trees {i / 2000}";
                var t = new GameObject(mesh.name);
                t.transform.SetParent(parent, false);
                t.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.AddComponent<MeshRenderer>().sharedMaterial = treeMat;
            }
            treeMat.SetTexture(BaseMapId, Own(treeAtlas.ToTexture()));
        }

        /// Small things that break the straight edges: reeds at the waterline and pebbles on the
        /// beach (on the shore tiles of a smooth shore), pebbles along the sides of a road.
        void AddEdges(WorldData w, PropKind[] model, bool[] rim, Action<int, int, PropMesher.Placement> add)
        {
            int water = w.MaterialId("water"), dirt = w.MaterialId("dirt");
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int t = w.Index(x, y), m = w.Tiles[t];
                if (model[m] != PropKind.None || rim[t]) continue;
                int seed = t * 53 + w.Seed + 17;
                if (shore != null && shore[t])
                {
                    // towards the water: the mean of the wet neighbours' directions
                    var toWater = Vector2.zero;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (w.InBounds(x + dx, y + dy) && w.Tiles[w.Index(x + dx, y + dy)] == water) toWater += new Vector2(dx, dy);
                    if (toWater != Vector2.zero) toWater.Normalize();
                    if (Hash01(x * 3 + 11, y * 5 + 2) < shoreReeds)
                    {
                        // at the waterline, a little into the water
                        float rx = x + 0.5f + toWater.x * 0.42f + (Hash01(x, y + 9) - 0.5f) * 0.3f;
                        float ry = y + 0.5f + toWater.y * 0.42f + (Hash01(y, x + 9) - 0.5f) * 0.3f;
                        add(x, y, new PropMesher.Placement(PropKind.Reeds, w.ToWorld(rx, ry, Surface(rx, ry) - 0.03f), seed));
                    }
                    if (Hash01(x * 7 + 1, y * 3 + 13) < shorePebbles)
                    {
                        float px = x + 0.5f - toWater.x * 0.2f, py = y + 0.5f - toWater.y * 0.2f;   // on the dry side
                        add(x, y, new PropMesher.Placement(PropKind.Pebbles, w.ToWorld(px, py, Surface(px, py) - 0.02f), seed + 1));
                    }
                }
                else if (m == dirt && roadPebbles > 0f)
                {
                    // a road tile with grass beside it: a few stones on that side
                    for (int d = 0; d < 4; d++)
                    {
                        int dx = d == 0 ? 1 : d == 1 ? -1 : 0, dy = d == 2 ? 1 : d == 3 ? -1 : 0;
                        if (!w.InBounds(x + dx, y + dy)) continue;
                        int n = w.Tiles[w.Index(x + dx, y + dy)];
                        if (n == dirt || n == water || model[n] != PropKind.None) continue;
                        if (Hash01(x * 13 + d * 7, y * 11 + d) >= roadPebbles) continue;
                        float px = x + 0.5f + dx * 0.42f + (Hash01(x + d, y) - 0.5f) * 0.5f * (dx == 0 ? 1 : 0);
                        float py = y + 0.5f + dy * 0.42f + (Hash01(y + d, x) - 0.5f) * 0.5f * (dy == 0 ? 1 : 0);
                        add(x, y, new PropMesher.Placement(PropKind.Pebbles, w.ToWorld(px, py, Surface(px, py) - 0.02f), seed + 2 + d));
                    }
                }
            }
        }

        /// Model kind per material id; all None when models are off.
        PropKind[] ModelKinds(WorldData w)
        {
            var kinds = new PropKind[w.Materials.Length];
            if (plantModels)
                foreach (var m in w.Materials) kinds[m.Id] = PropMesher.For(m.Name);
            return kinds;
        }

        /// Which fence tiles run rails to which (PropMesher.FenceLinks bits, by tile index), so a fence
        /// is one line: to its neighbours side by side; across a corner when nothing side by side does;
        /// and over a region border's step (two tiles) from an end that still has nowhere to go. A run
        /// never crosses a tile one can walk on (a path, a gate): only fence or other blockers.
        static Dictionary<int, int> FenceRuns(WorldData w, Func<int, int, PropKind> kindAt, List<Vector2Int> woodpiles)
        {
            var links = new Dictionary<int, int>();
            var degree = new Dictionary<int, int>();
            bool Fence(int x, int y) => kindAt(x, y) == PropKind.Fence;
            void Link(int x, int y, int bit)
            {
                var o = PropMesher.FenceLinks[bit];
                int a = w.Index(x, y), b = w.Index(x + o.x, y + o.y);
                links[a] = (links.TryGetValue(a, out var l) ? l : 0) | (1 << bit);
                degree[a] = (degree.TryGetValue(a, out var da) ? da : 0) + 1;
                degree[b] = (degree.TryGetValue(b, out var db) ? db : 0) + 1;
            }
            void Unlink(int x, int y, int bit)
            {
                if (!Linked(x, y, bit)) return;
                var o = PropMesher.FenceLinks[bit];
                links[w.Index(x, y)] &= ~(1 << bit);
                degree[w.Index(x, y)]--;
                degree[w.Index(x + o.x, y + o.y)]--;
            }
            bool Linked(int x, int y, int bit) => links.TryGetValue(w.Index(x, y), out var l) && (l & (1 << bit)) != 0;
            int Degree(int x, int y) => degree.TryGetValue(w.Index(x, y), out var d) ? d : 0;
            // the run never goes through the middle of a tile one walks on: at a quarter, half and three
            // quarters of the way, the point is in a blocked tile or on the edge of one (a border's step
            // runs along the edge between its bush and the yard's grass)
            bool Blocked(int x, int y, Vector2Int o)
            {
                foreach (float f in new[] { 0.25f, 0.5f, 0.75f })
                {
                    float px = x + 0.5f + o.x * f, py = y + 0.5f + o.y * f;
                    bool onX = Mathf.Abs(px - Mathf.Round(px)) < 0.01f, onY = Mathf.Abs(py - Mathf.Round(py)) < 0.01f;
                    int x0 = onX ? Mathf.RoundToInt(px) - 1 : Mathf.FloorToInt(px), x1 = onX ? x0 + 1 : x0;
                    int y0 = onY ? Mathf.RoundToInt(py) - 1 : Mathf.FloorToInt(py), y1 = onY ? y0 + 1 : y0;
                    bool any = false;
                    for (int ty = y0; ty <= y1 && !any; ty++)
                    for (int tx = x0; tx <= x1 && !any; tx++)
                        any = w.InBounds(tx, ty) && !w.IsWalkable(tx, ty);
                    if (!any) return false;
                }
                return true;
            }
            var tiles = new List<Vector2Int>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
                if (Fence(x, y)) tiles.Add(new(x, y));
            // side by side, then across corners where neither tile beside the corner is fence
            foreach (var t in tiles)
            {
                if (Fence(t.x + 1, t.y)) Link(t.x, t.y, 0);
                if (Fence(t.x, t.y + 1)) Link(t.x, t.y, 1);
            }
            foreach (var t in tiles)
            {
                if (Fence(t.x + 1, t.y + 1) && !Fence(t.x + 1, t.y) && !Fence(t.x, t.y + 1) && Blocked(t.x, t.y, new(1, 1))) Link(t.x, t.y, 2);
                if (Fence(t.x - 1, t.y + 1) && !Fence(t.x - 1, t.y) && !Fence(t.x, t.y + 1) && Blocked(t.x, t.y, new(-1, 1))) Link(t.x, t.y, 3);
            }
            // a square of four fence tiles (where the border steps) would close into a little pen: it is
            // a woodpile against the fence instead, the fence running up to it from either side
            var piled = new HashSet<int>();
            foreach (var t in tiles)
            {
                int x = t.x, y = t.y;
                if (!Fence(x + 1, y) || !Fence(x, y + 1) || !Fence(x + 1, y + 1)) continue;
                var square = new[] { new Vector2Int(x, y), new(x + 1, y), new(x, y + 1), new(x + 1, y + 1) };
                if (square.Any(q => piled.Contains(w.Index(q.x, q.y)))) continue;
                Unlink(x, y, 0); Unlink(x, y, 1); Unlink(x + 1, y, 1); Unlink(x, y + 1, 0);
                foreach (var q in square) piled.Add(w.Index(q.x, q.y));
                woodpiles.Add(new(x, y));
            }
            // loose ends: the nearest loose end two tiles off (either way), over blockers only
            foreach (var t in tiles)
            {
                if (Degree(t.x, t.y) >= 2 || piled.Contains(w.Index(t.x, t.y))) continue;
                int best = -1; Vector2Int from = default; float bestD = float.MaxValue;
                for (int bit = 4; bit < PropMesher.FenceLinks.Length; bit++)
                    foreach (int sign in new[] { 1, -1 })
                    {
                        var o = PropMesher.FenceLinks[bit] * sign;
                        var u = t + o;
                        if (!Fence(u.x, u.y) || Degree(u.x, u.y) >= 2 || piled.Contains(w.Index(u.x, u.y))) continue;
                        var start = sign > 0 ? t : u;   // the run is kept on its "forward" end
                        if (Linked(start.x, start.y, bit) || !Blocked(start.x, start.y, PropMesher.FenceLinks[bit])) continue;
                        float d = o.sqrMagnitude;
                        if (d < bestD) { bestD = d; best = bit; from = start; }
                    }
                if (best >= 0) Link(from.x, from.y, best);
            }
            // a run to or from a woodpile stops at its side (PropMesher: ShortEnd, NoPost)
            foreach (var i in links.Keys.ToList())
                for (int bit = 0; bit < PropMesher.FenceLinks.Length; bit++)
                    if ((links[i] & (1 << bit)) != 0)
                    {
                        var o = PropMesher.FenceLinks[bit];
                        if (piled.Contains(i + o.y * w.Width + o.x)) links[i] |= PropMesher.ShortEnd << bit;
                    }
            foreach (var i in piled) links[i] = (links.TryGetValue(i, out var l) ? l : 0) | PropMesher.NoPost;
            return links;
        }

        void BuildModels(PropKind[] model, bool[] rim)
        {
            var w = World;
            var palette = Palette();
            PropKind KindAt(int x, int y) => w.InBounds(x, y) ? model[w.Tiles[w.Index(x, y)]] : PropKind.None;

            var ruins = new HashSet<int>();
            foreach (var r in w.Regions) if (r.Biome == "ruins") ruins.Add(r.Id);
            // a wall tile belongs to the ruins if a ruins region is within two tiles (walls between regions have none)
            bool NearRuins(int x, int y)
            {
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (w.InBounds(x + dx, y + dy) && ruins.Contains(w.RegionAt(x + dx, y + dy))) return true;
                return false;
            }

            var woodpiles = new List<Vector2Int>();   // their first tile; a woodpile stands over two by two
            var fence = FenceRuns(w, KindAt, woodpiles);
            var buildings = FindBuildings(w, model);
            var atlas = new ColorAtlas();
            var village = kitHouses ? VillageKit.Load() : null;
            FindBarns(w, buildings, village != null);
            // models go in groups: by chunk, or by region under the fog of war (with a sparse stub as well)
            int cols = (w.Width + chunkSize - 1) / chunkSize;
            int Key(int x, int y) => views != null ? tileGroup[w.Index(x, y)] : y / chunkSize * cols + x / chunkSize;
            var groups = new SortedDictionary<int, (List<PropMesher.Placement> props, List<PropMesher.Building> buildings)>();
            (List<PropMesher.Placement> props, List<PropMesher.Building> buildings) Group(int key)
            {
                if (!groups.TryGetValue(key, out var g)) groups[key] = g = (new(), new());
                return g;
            }
            {
                for (int y = 0; y < w.Height; y++)
                for (int x = 0; x < w.Width; x++)
                {
                    var kind = KindAt(x, y);
                    if (kind == PropKind.None || PropMesher.IsBuilding(kind) || rim[w.Index(x, y)]) continue;
                    int seed = w.Index(x, y) * 31 + w.Seed;
                    int links = 0;
                    float jx = 0f, jy = 0f;
                    if (kind == PropKind.StoneWall && ruinWalls && NearRuins(x, y))
                    {
                        // standing height wanders along the wall (noise), with a random gap now and then
                        int courses = Mathf.FloorToInt(Mathf.PerlinNoise(x * 0.23f + 5.3f, y * 0.23f + 1.7f) * 5.5f) - 1;
                        if (Hash01(x * 7 + 3, y * 3 + 7) < 0.15f) courses -= 2;
                        links = 1 | (Mathf.Clamp(courses, 0, 4) << 1);
                    }
                    else if (kind == PropKind.Fence)
                    {
                        fence.TryGetValue(w.Index(x, y), out links);
                        if (woodpiles.Contains(new Vector2Int(x, y)))
                            Group(Key(x, y)).props.Add(new(kind, w.ToWorld(x + 1f, y + 1f, Mathf.Min(TileLow(x, y), TileLow(x + 1, y + 1))),
                                                         seed, PropMesher.Woodpile));
                    }
                    else if (kind != PropKind.StoneWall)
                    {
                        // well off the tile centre, so a forest does not look planted in rows
                        (jx, jy) = Jitter(x, y);
                        if (kind == PropKind.Rock)
                        {
                            for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if ((dx != 0 || dy != 0) && KindAt(x + dx, y + dy) == PropKind.Rock) links++;
                            // boulders lie at the foot of a mountain: neither the tile nor its neighbours have risen
                            // much (else a small mountain gets a crown of them just below its top); higher up only
                            // `summitBoulders` of them
                            float rise = 0f;
                            for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if (w.InBounds(x + dx, y + dy)) rise = Mathf.Max(rise, ridge[w.Index(x + dx, y + dy)]);
                            bool foot = rise < 1.2f;
                            if (!foot && Hash01(x * 5 + 1, y * 7 + 4) >= summitBoulders) continue;
                        }
                    }
                    float tx = x + 0.5f + jx, ty = y + 0.5f + jy;
                    // walls and fences stand on the tile's lowest corner, plants and stones sink a little into a slope
                    float ground = kind is PropKind.StoneWall or PropKind.Fence ? TileLow(x, y) : Surface(tx, ty) - 0.05f;
                    Group(Key(x, y)).props.Add(new(kind, w.ToWorld(tx, ty, ground), seed, links));
                }
                AddEdges(w, model, rim, (x, y, p) => Group(Key(x, y)).props.Add(p));
                foreach (var b in buildings)   // a building goes with the tile of its first corner
                {
                    var t = w.ToTile(new Vector3(b.Min.x + 0.01f, 0f, b.Max.y - 0.01f));
                    Group(Key(Mathf.Clamp(t.x, 0, w.Width - 1), Mathf.Clamp(t.y, 0, w.Height - 1))).buildings.Add(b);
                }
            }
            if (groups.Count == 0) return;

            var mat = Own(MakeMaterial(Color.white));
            var parent = new GameObject("Models").transform;
            parent.SetParent(root, false);
            void Add(Mesh mesh, Transform where)
            {
                Own(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(where, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var kit = Kit;
            foreach (var (key, g) in groups)
            {
                bool region = views != null && key >= 0;
                if (kit != null)
                {
                    var where = region ? views[key].Full.transform : Holder(parent, $"Nature {key}");
                    var grown = g.props.FindAll(p => kit.Has(p.Kind));
                    g.props.RemoveAll(p => kit.Has(p.Kind));
                    foreach (var p in grown) kit.Place(p.Kind, p.Position, p.Seed, where, natureScale);
                    if (region)   // the stub's few, as models too
                        foreach (var p in grown)
                            if (p.Kind != PropKind.Rubble && Hash01(p.Seed % 9973, p.Seed / 9973 % 9973) < stubDensity)
                                kit.Place(p.Kind, p.Position, p.Seed, views[key].Stub.transform, natureScale);
                }
                // houses from the village kit where it is in the project: the mesh keeps only their foundations
                var full = palette;
                full.KitHouses = village != null;
                var mesh = PropMesher.Build(g.props, g.buildings, full, atlas);
                mesh.name = region ? $"Models {key}" : $"Models {key}";
                Add(mesh, region ? views[key].Full.transform : parent);
                if (village != null)
                    foreach (var b in g.buildings)
                        if (PropMesher.HasRoof(b.Kind))
                        {
                            bool barn = barns.TryGetValue(b.Seed, out var yard);
                            var style = barn ? KitHouse.Style.Barn : b.Kind switch
                            {
                                PropKind.Barn => KitHouse.Style.Barn,
                                PropKind.Byre => KitHouse.Style.Byre,
                                PropKind.Shed => KitHouse.Style.Shed,
                                PropKind.Smithy => KitHouse.Style.Smithy,
                                _ => KitHouse.Style.House,
                            };
                            KitHouse.Build(village, b, region ? views[key].Full.transform : parent, 0.06f,
                                           style, barn ? yard : Front(w, b));
                        }
                if (!region) continue;
                // the stub: every building, and a few of the trees and stones, enough to read the place
                var few = g.props.FindAll(p => p.Kind is not (PropKind.Fence or PropKind.Rubble or PropKind.Pebbles or PropKind.Reeds) &&
                                               Hash01(p.Seed % 9973, p.Seed / 9973 % 9973) < stubDensity);
                var stub = PropMesher.Build(few, g.buildings, palette, atlas);
                stub.name = $"Stub {key}";
                Add(stub, views[key].Stub.transform);
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
        }

        /// The nature kit (Quaternius trees, bushes, rocks), when the models are on.
        NatureKit Kit => natureModels && plantModels && people != null ? people.nature : null;

        static Transform Holder(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        PropPalette Palette() => new()
        {
            Leaves = treeLeaves, Needles = pineNeedles, BushLeaves = bushLeaves,
            Trunk = trunk, DeadWood = deadWood, Variation = plantVariation,
            Rock = rockColor, Moss = mossColor, Wall = stoneWall, FenceWood = fenceWood,
            HouseWall = houseWall, Roof = houseRoof, TowerStone = towerStone, TowerRoof = towerRoof,
            Star = starColor, Opening = windowColor, FortressStone = fortressStone, FortressRoof = fortressRoof,
        };

        // ---------- slopes ----------

        /// Steep ground is overgrown with grass, the steepest with clay showing in ravines (as on the
        /// banks under an old fortress); gentle ground keeps its own colour.
        Color SlopeColor(Color c, int x, int y, bool rocky = false)
        {
            if (corners == null) return c;
            float a = Surface(x, y), b = Surface(x + 0.999f, y), d = Surface(x, y + 0.999f), e = Surface(x + 0.999f, y + 0.999f);
            float drop = Mathf.Max(Mathf.Max(a, b), Mathf.Max(d, e)) - Mathf.Min(Mathf.Min(a, b), Mathf.Min(d, e));
            float k = Mathf.Clamp01((drop - steepFrom) / Mathf.Max(0.01f, steepTo - steepFrom));
            if (k <= 0f) return c;
            k = Mathf.Ceil(k * 4f) / 4f;   // a few steps, so the colour atlas does not fill up
            if (rocky)   // a mountain's steep face is bare rock, a little darker and greyer than its foot
                return Color.Lerp(c, Color.Lerp(rockColor, rockGround, 0.5f) * 0.92f, k);
            bool clay = k >= 1f && Mathf.PerlinNoise(x * 0.17f + 3.1f, y * 0.17f + 8.7f) > 1f - clayAmount * 0.6f;
            return Color.Lerp(c, clay ? clayColor : slopeGrass, k);
        }

        /// Snow on the mountains above the snow line: the edge wanders (noise), and the steepest
        /// faces hold less of it, so the rock shows through on the cliffs.
        Color SnowColor(Color c, int x, int y)
        {
            if (corners == null || snowHeight >= 15f) return c;
            if (ridge[World.Index(x, y)] < 0.5f) return c;   // only on the rock mountains themselves, never the plateau's rocks
            float a = Surface(x, y), b = Surface(x + 0.999f, y), d = Surface(x, y + 0.999f), e = Surface(x + 0.999f, y + 0.999f);
            float mean = (a + b + d + e) / 4f;
            float drop = Mathf.Max(Mathf.Max(a, b), Mathf.Max(d, e)) - Mathf.Min(Mathf.Min(a, b), Mathf.Min(d, e));
            float h = mean + (Mathf.PerlinNoise(x * 0.3f + 9.1f, y * 0.3f + 2.3f) - 0.5f) * 1.2f;
            float k = Mathf.SmoothStep(0f, 1f, (h - snowHeight + 0.3f) / 0.6f);
            k *= 1f - 0.45f * Mathf.Clamp01((drop - 1f) / 1.5f);
            if (k <= 0.05f) return c;
            k = Mathf.Ceil(k * 3f) / 3f;   // a few steps, for the colour atlas
            return Color.Lerp(c, snowColor, k);
        }

        // ---------- the fortress wall ----------

        /// Tiles of the wall belt around the tower region that touch it: non-walkable, between regions.
        bool[] FortressRim(WorldData w)
        {
            var rim = new bool[w.Tiles.Length];
            if (!fortress || !plantModels) return rim;
            var tower = new HashSet<int>();
            foreach (var r in w.Regions) if (r.Biome == "tower") tower.Add(r.Id);
            if (tower.Count == 0) return rim;
            bool InTower(int x, int y) => w.InBounds(x, y) && tower.Contains(w.RegionAt(x, y));
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
                if (w.RegionAt(x, y) == WorldData.Wall && !w.MaterialAt(x, y).Walkable
                    && (InTower(x + 1, y) || InTower(x - 1, y) || InTower(x, y + 1) || InTower(x, y - 1)))
                    rim[w.Index(x, y)] = true;
            return rim;
        }

        void BuildFortress(bool[] rim)
        {
            var w = World;
            bool Rim(int x, int y) => w.InBounds(x, y) && rim[w.Index(x, y)];
            float High(int x, int y) => Mathf.Max(Mathf.Max(Surface(x, y), Surface(x + 0.999f, y)),
                                                  Mathf.Max(Surface(x, y + 0.999f), Surface(x + 0.999f, y + 0.999f)));
            // a diagonal link only where the corner is not already turned by two straight ones
            bool Linked(int x, int y, int dx, int dy) =>
                Rim(x + dx, y + dy) && (dx == 0 || dy == 0 || (!Rim(x + dx, y) && !Rim(x, y + dy)));
            var all = new[] { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
            var forward = new[] { (1, 0), (1, 1), (0, 1), (-1, 1) };   // each link once
            int door = w.MaterialId("door");
            bool NearGate(int x, int y)
            {
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (w.InBounds(x + dx, y + dy) && w.Tiles[w.Index(x + dx, y + dy)] == door) return true;
                return false;
            }

            var pieces = new List<PropMesher.WallPiece>();
            var towers = new List<Vector2Int>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (!Rim(x, y)) continue;
                int seed = w.Index(x, y) * 17 + w.Seed;
                var a = w.ToWorld(x + 0.5f, y + 0.5f, TileLow(x, y));
                int degree = 0;
                foreach (var (dx, dy) in all) if (Linked(x, y, dx, dy)) degree++;
                foreach (var (dx, dy) in forward)
                {
                    if (!Linked(x, y, dx, dy)) continue;
                    var b = w.ToWorld(x + dx + 0.5f, y + dy + 0.5f, TileLow(x + dx, y + dy));
                    float bottom = Mathf.Min(TileLow(x, y), TileLow(x + dx, y + dy)) - 0.3f;
                    float top = Mathf.Max(High(x, y), High(x + dx, y + dy)) + fortressHeight;
                    pieces.Add(new(PropMesher.WallPiece.Part.Segment, a, b, bottom, top, seed + dx * 3 + dy));
                }
                float ownTop = High(x, y) + fortressHeight;
                bool tower = degree != 2 || NearGate(x, y) || Hash01(x * 3 + 1, y * 5 + 2) < towerChance;
                if (tower && towers.Exists(t => Mathf.Abs(t.x - x) + Mathf.Abs(t.y - y) < 4) && !NearGate(x, y)) tower = false;
                if (tower) towers.Add(new(x, y));
                pieces.Add(new(tower ? PropMesher.WallPiece.Part.Tower : PropMesher.WallPiece.Part.Pillar,
                               a, a, TileLow(x, y) - 0.3f, ownTop, seed));
            }
            if (pieces.Count == 0) return;

            var atlas = new ColorAtlas();
            var mesh = Own(PropMesher.BuildFortress(pieces, Palette(), atlas));
            mesh.name = "Fortress";
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
            var go = new GameObject("Fortress");
            go.transform.SetParent(root, false);   // always in sight, over the fog too: the goal
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// Houses and towers: each connected group of their tiles is one building over its bounding box.
        List<PropMesher.Building> FindBuildings(WorldData w, PropKind[] model)
        {
            var result = new List<PropMesher.Building>();
            var seen = new bool[w.Tiles.Length];
            int towerDoor = w.MaterialId("tower door");
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                var kind = model[w.Tiles[w.Index(x, y)]];
                if (!PropMesher.IsBuilding(kind) || seen[w.Index(x, y)]) continue;
                int minX = x, maxX = x, minY = y, maxY = y;
                var door = new Vector2Int(-1, -1);
                var queue = new Queue<Vector2Int>();
                queue.Enqueue(new(x, y));
                seen[w.Index(x, y)] = true;
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    {
                        var n = p + d;
                        if (!w.InBounds(n.x, n.y)) continue;
                        int i = w.Index(n.x, n.y);
                        if (w.Tiles[i] == towerDoor) door = n;
                        if (seen[i] || model[w.Tiles[i]] != kind) continue;
                        seen[i] = true;
                        queue.Enqueue(n);
                    }
                }
                // on a slope the building stands on a foundation from its lowest to its highest corner
                float low = float.MaxValue, high = float.MinValue;
                for (int ty = minY; ty <= maxY + 1; ty++)
                for (int tx = minX; tx <= maxX + 1; tx++)
                {
                    float g = Surface(tx, ty);
                    low = Mathf.Min(low, g); high = Mathf.Max(high, g);
                }
                var min = w.ToWorld(minX, maxY + 1);   // tile y grows down, world z up
                var max = w.ToWorld(maxX + 1, minY);
                var doorDir = Vector3.zero;
                if (door.x >= 0)
                {
                    doorDir = w.ToWorld(door.x + 0.5f, door.y + 0.5f) - w.ToWorld((minX + maxX + 1) / 2f, (minY + maxY + 1) / 2f);
                    doorDir.y = 0f;
                }
                result.Add(new(kind, new Vector2(min.x, min.z), new Vector2(max.x, max.z), low, high - low, doorDir, w.Index(x, y) + w.Seed));
            }
            return result;
        }

        /// Where a building's front looks, as the world file says (entities "buildings": a laid-out
        /// village's, or one placed by hand), as a point (world x, z) out before it; null when the
        /// file does not say (an old world's house keeps facing south).
        static Vector2? Front(WorldData w, PropMesher.Building b)
        {
            var corner = w.ToTile(new Vector3(b.Min.x + 0.01f, 0f, b.Max.y - 0.01f));   // its north-west tile
            foreach (var e in w.Buildings)
                if (corner.x >= e.x && corner.x < e.x + e.w && corner.y >= e.y && corner.y < e.y + e.h)
                {
                    var look = Compass(e.facing);
                    return (b.Min + b.Max) / 2f + new Vector2(look.x, look.z) * 100f;
                }
            return null;
        }

        /// Steps from each water tile to the nearest shore (1 next to land, up to 4); 0 off water.
        static int[] WaterDepth(WorldData w, int water)
        {
            var depth = new int[w.Tiles.Length];
            var queue = new Queue<Vector2Int>();
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (w.Tiles[w.Index(x, y)] != water) continue;
                foreach (var d in dirs)
                {
                    int nx = x + d.x, ny = y + d.y;
                    if (w.InBounds(nx, ny) && w.Tiles[w.Index(nx, ny)] != water)
                    {
                        depth[w.Index(x, y)] = 1;
                        queue.Enqueue(new(x, y));
                        break;
                    }
                }
            }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                int next = depth[w.Index(p.x, p.y)] + 1;
                if (next > 4) continue;
                foreach (var d in dirs)
                {
                    var n = p + d;
                    if (!w.InBounds(n.x, n.y)) continue;
                    int i = w.Index(n.x, n.y);
                    if (w.Tiles[i] != water || depth[i] != 0) continue;
                    depth[i] = next;
                    queue.Enqueue(n);
                }
            }
            for (int i = 0; i < depth.Length; i++)
                if (w.Tiles[i] == water && depth[i] == 0) depth[i] = 4;   // far from any shore
            return depth;
        }

        /// One see-through, shiny surface over all the water tiles, a little below the shore.
        void BuildWater(int water)
        {
            var w = World;
            // one surface, or one per region under the fog of war
            var parts = new SortedDictionary<int, (List<Vector3> verts, List<int> tris)>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                bool isShore = shore != null && shore[w.Index(x, y)];
                if (w.Tiles[w.Index(x, y)] != water && !isShore) continue;   // the shore's slope goes under the surface too
                int key = views != null ? tileGroup[w.Index(x, y)] : -1;
                if (!parts.TryGetValue(key, out var part)) parts[key] = part = (new List<Vector3>(), new List<int>());
                float h = (isShore ? shoreLevel[w.Index(x, y)] : w.ElevationAt(x, y)) - 0.07f;
                int i = part.verts.Count;
                part.verts.Add(w.ToWorld(x, y + 1, h)); part.verts.Add(w.ToWorld(x, y, h));
                part.verts.Add(w.ToWorld(x + 1, y, h)); part.verts.Add(w.ToWorld(x + 1, y + 1, h));
                part.tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });   // clockwise seen from above
            }
            if (parts.Count == 0) return;
            var waterMat = Own(MakeWaterMaterial());
            waterMat.SetColor(BaseColorId, Color.white);   // the colour, the see-through and the duckweed are in the mask
            waterMat.SetTexture(BaseMapId, Own(WaterMask(water)));
            foreach (var (key, part) in parts)
            {
                var mesh = Own(new Mesh { name = $"Water {key}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
                mesh.SetVertices(part.verts);
                mesh.SetTriangles(part.tris, 0);
                var uv = new Vector2[part.verts.Count];
                for (int k = 0; k < uv.Length; k++) uv[k] = new Vector2(part.verts[k].x / w.Width, part.verts[k].z / w.Height);
                mesh.uv = uv;
                var normals = new Vector3[part.verts.Count];
                Array.Fill(normals, Vector3.up);
                mesh.normals = normals;
                mesh.RecalculateBounds();

                var go = new GameObject(mesh.name);
                go.transform.SetParent(views != null && key >= 0 ? views[key].Ground.transform : root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = waterMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        Material MakeWaterMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader not found");
            var m = new Material(shader) { name = "Water" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor(BaseColorId, waterColor);
            m.SetFloat(SmoothnessId, waterShine);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        // ---------- markers ----------

        void BuildMarkers(TileStyle[] styleOf)
        {
            var w = World;
            var markers = new GameObject("Markers").transform;
            markers.SetParent(root, false);
            doorMarkers.Clear();

            obstacleAtlas = null;   // a rebuild starts over (the old material and mesh went with Clear)
            accessoryAtlas = null;
            var npcMat = Own(MakeMaterial(new Color(0.2f, 0.6f, 0.95f)));

            float Ground(Vector2Int t) => Footing(t.x + 1, t.y + 1);   // centre of a 2x2 object

            foreach (var d in w.Doors)
            {
                var c = w.ToWorld(d.Tile.x + 1, d.Tile.y + 1, Ground(d.Tile));
                var label = $"Door {d.Id} {d.Kind} {d.A}-{d.B}" + (d.HasObstacle ? $" [{d.Obstacle}]" : "");
                // the wall runs along x when the passage goes north-south
                bool horizontalWall = w.IsWalkable(d.Tile.x, d.Tile.y - 1) || w.IsWalkable(d.Tile.x + 1, d.Tile.y - 1);
                var g = new GameObject(label).transform;
                g.SetParent(markers, false);
                g.position = c;
                doorMarkers[d.Id] = g.gameObject;
                // an open passage needs no marker (the path shows it); a shortcut is a gate barred
                // from the other side until opened there (no ring: it is not a puzzle)
                if (d.HasObstacle) BuildObstacle(d, g, c, horizontalWall);
                else if (d.Kind == "shortcut") BuildObstacle(d, g, c, horizontalWall, "bolted gate", ring: false);
            }
            if (obstacleAtlas != null) obstacleMat.SetTexture(BaseMapId, Own(obstacleAtlas.ToTexture()));
            BuildItems(markers);
            BuildSpots(markers);
            npcBodies = new Transform[w.Npcs.Count];
            for (int ni = 0; ni < w.Npcs.Count; ni++)
            {
                var n = w.Npcs[ni];
                var at = w.ToWorld(n.Tile.x + 1, n.Tile.y + 1, Ground(n.Tile));
                var entry = FolkEntry(n.Kind, out var style, out int nth) ?? (people != null ? people.For(n.Kind) ?? people.For("villager") : null);
                if (entry == null)   // no model for this kind: the old capsule
                {
                    Primitive(PrimitiveType.Capsule, $"NPC {n.Name} ({n.Kind})", markers, at + Vector3.up, new Vector3(0.8f, 1f, 0.8f), npcMat);
                    continue;
                }
                var person = Instantiate(entry.model, markers, false).transform;
                person.name = $"NPC {n.Name} ({n.Kind})";
                Battle.UnitModels.Dress(person, entry, n.Tile.x * 31 + n.Tile.y);
                person.SetPositionAndRotation(at, Quaternion.Euler(0f, Hash01(n.Tile.x, n.Tile.y) * 360f, 0f) * person.localRotation);
                person.localScale *= peopleScale;
                Battle.UnitModels.KeepProps(person, entry.props);
                if (!person.TryGetComponent<Animator>(out var animator)) animator = person.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = entry.controller;   // starts in Idle
                animator.applyRootMotion = false;
                animator.Rebind();                                         // a Humanoid takes its pose only once bound
                animator.Update(Hash01(n.Tile.y, n.Tile.x) * 2f);        // not everyone breathes in step
                Accessorize(person, entry, n.Kind);                       // in the pose, so things sit right
                if (style != null)
                {
                    if (style.work == "rake")   // toward the nearest field, the stray straw before her
                    {
                        var to = NearestField(n.Tile, 14) is { } f ? Vector3.ProjectOnPlane(w.ToWorld(f.x + 0.5f, f.y + 0.5f) - at, Vector3.up).normalized : -person.forward;
                        person.rotation = Quaternion.FromToRotation(-person.forward, to) * person.rotation;
                        StrayStraw(markers, at + to * 1.15f, n.Tile.x * 31 + n.Tile.y);
                    }
                    DressFolk(person, style, nth, -person.forward);   // (these models look along -z)
                    if (style.work != "") PutToWork(person, style.work, -person.forward, n.Tile.x * 31 + n.Tile.y);
                }
                npcBodies[ni] = person;
                if (n.Kind == "herb witch") HerbWays(person, animator, n, at, Quaternion.Euler(0f, entry.yaw, 0f));   // out for herbs
            }
            if (accessoryAtlas != null) accessoryMat.SetTexture(BaseMapId, Own(accessoryAtlas.ToTexture()));
            if (animals) BuildAnimals(markers);
            BuildVillageLife(markers);
            BuildLakeLife(markers);   // boats, birds and plants on the lakes (WorldLakes.cs)
            BuildPoppies();
            if (accessoryAtlas != null) accessoryMat.SetTexture(BaseMapId, Own(accessoryAtlas.ToTexture()));   // again: the villagers' and boatmen's things brought colours of their own
            RuinWebs(markers);   // cobwebs in the old walls' corners (WorldRuinsFolk.cs)
            if (animals) RuinSpiders(markers);   // spiders by the webs (WorldRuinsFolk.cs)
            RuinFloor(markers);   // the ruins' old paving (WorldRuinsFolk.cs)
            // no discs at the start and the goal: the hero's feet went through them, and the tower needs no sign
        }

        Transform[] npcBodies;   // the people as they stand now (the herb witch walks about)

        /// Where the n-th person is now: her model if she has one (she may have walked off), else her place.
        public Vector3 NpcAt(int i)
        {
            if (npcBodies != null && i < npcBodies.Length && npcBodies[i] != null) return npcBodies[i].position;
            var t = World.Npcs[i].Tile;
            return World.ToWorld(t.x + 1, t.y + 1);
        }

        // ---------- the fog of war ----------

        /// A piece of the map shown as one: a region's inside, or a stretch of wall (or a door)
        /// between regions. Its ground (with water), every model ("full"), a sparse set of them
        /// ("stub"), and the fog that hides it. A wall piece is seen whenever any region it touches is.
        sealed class RegionView
        {
            public GameObject Ground, Full, Stub, Fog;
            public int[] Regions;    // the regions it belongs to (one for an inside, two or more for a wall)
        }

        RegionView[] views;          // null: no fog, the world is built as one
        int[] tileGroup;             // the view a tile belongs to
        List<Vector2Int>[] regionTiles;   // tiles per view
        readonly HashSet<int> clearedDoors = new();

        bool FogOn => fogOfWar && explore && World != null && World.Rules != null && coloring == Coloring.Materials;

        void MakeRegionViews()
        {
            views = null;
            clearedDoors.Clear();
            if (!FogOn) return;
            var w = World;
            // a cell belongs with the regions it touches: its own, or for a wall cell (doors are wall
            // cells too) the regions of the cells around it, looking further out if none are next to it
            var keys = new Dictionary<string, int>();
            var members = new List<int[]>();
            var cellGroup = new int[w.CellWidth * w.CellHeight];
            var near = new SortedSet<int>();
            for (int cy = 0; cy < w.CellHeight; cy++)
            for (int cx = 0; cx < w.CellWidth; cx++)
            {
                near.Clear();
                int own = w.CellRegion[cy * w.CellWidth + cx];
                if (own != WorldData.Wall) near.Add(own);
                for (int d = 1; d <= 3 && near.Count == 0; d++)
                    for (int dy = -d; dy <= d; dy++)
                    for (int dx = -d; dx <= d; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= w.CellWidth || ny >= w.CellHeight) continue;
                        int r = w.CellRegion[ny * w.CellWidth + nx];
                        if (r != WorldData.Wall) near.Add(r);
                    }
                if (near.Count == 0) { cellGroup[cy * w.CellWidth + cx] = -1; continue; }
                var key = string.Join(",", near);
                if (!keys.TryGetValue(key, out int g))
                {
                    keys[key] = g = members.Count;
                    members.Add(near.ToArray());
                }
                cellGroup[cy * w.CellWidth + cx] = g;
            }

            views = new RegionView[members.Count];
            regionTiles = new List<Vector2Int>[members.Count];
            for (int g = 0; g < members.Count; g++)
            {
                var go = new GameObject(members[g].Length == 1 ? $"Region {members[g][0]}" : $"Wall {string.Join("-", members[g])}").transform;
                go.SetParent(root, false);
                GameObject Part(string name)
                {
                    var p = new GameObject(name);
                    p.transform.SetParent(go, false);
                    return p;
                }
                views[g] = new RegionView { Ground = Part("Ground"), Full = Part("Full"), Stub = Part("Stub"), Fog = Part("Fog"),
                                            Regions = members[g] };
                regionTiles[g] = new List<Vector2Int>();
            }
            tileGroup = new int[w.Tiles.Length];
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int g = cellGroup[(y / w.CellSize) * w.CellWidth + x / w.CellSize];
                tileGroup[w.Index(x, y)] = g;
                if (g >= 0) regionTiles[g].Add(new Vector2Int(x, y));
            }
        }

        /// People, animals, items, spots, doors and the spawn and goal discs go with the piece of
        /// the map they stand on.
        void SortMarkersIntoRegions()
        {
            if (views == null) return;
            var markers = root.Find("Markers");
            if (markers == null) return;
            var children = new List<Transform>();
            foreach (Transform c in markers) children.Add(c);
            foreach (var c in children)
            {
                var t = World.ToTile(c.position);
                if (!World.InBounds(t.x, t.y)) continue;
                int g = tileGroup[World.Index(t.x, t.y)];
                if (g >= 0) c.SetParent(views[g].Full.transform, true);
            }
        }

        /// What to show of every region: 0 fog (not explored), 1 a stub (explored, no passage from
        /// here), 2 everything (here or next door). A wall shows as the most open region it touches,
        /// so you always see the border and its passages. No fog: everything.
        public void ApplyFog(Func<int, int> stateOf)
        {
            if (views == null) return;
            foreach (var v in views)
            {
                int s = 0;
                foreach (var r in v.Regions) s = Mathf.Max(s, stateOf(r));
                v.Ground.SetActive(s > 0);
                v.Full.SetActive(s == 2);
                v.Stub.SetActive(s == 1);
                v.Fog.SetActive(s == 0);
            }
        }

        // ---------- obstacles ----------

        ColorAtlas obstacleAtlas;
        Material obstacleMat, obstacleRingMat;
        Mesh obstacleRing;

        /// The obstacle blocking a passage: a rough model across the passage (the greedy guard is a
        /// KayKit knight) and a red-orange ring under it, to stand out on the map.
        readonly Dictionary<int, GameObject> doorMarkers = new();   // door id -> its obstacle or gate
        readonly List<TMPro.TextMeshPro> spotLabels = new();         // by spot index

        /// The game cleared a door: its obstacle or gate goes, in a puff of dust.
        public void ClearDoor(int id)
        {
            clearedDoors.Add(id);
            if (!doorMarkers.TryGetValue(id, out var g) || g == null || !g.activeSelf) return;
            Battle.BattleFx.Smoke(root, g.transform.position + Vector3.up * 0.4f, 1f);
            g.SetActive(false);
        }

        /// For work on the world (Explorer, the O key's neighbour P): what bars the passages hidden or back.
        public void ShowBars(bool on)
        {
            foreach (var (id, g) in doorMarkers)
                if (g != null && !clearedDoors.Contains(id)) g.SetActive(on);
        }

        /// The field tile nearest to `t` within `far` tiles.
        Vector2Int? NearestField(Vector2Int t, int far)
        {
            Vector2Int? best = null;
            float least = float.MaxValue;
            for (int dy = -far; dy <= far; dy++)
            for (int dx = -far; dx <= far; dx++)
            {
                float d = dx * dx + dy * dy;
                if (d >= least || !World.InBounds(t.x + dx, t.y + dy) || World.MaterialAt(t.x + dx, t.y + dy).Name != "field") continue;
                least = d;
                best = new Vector2Int(t.x + dx, t.y + dy);
            }
            return best;
        }

        /// A spot was searched: its name fades.
        public void MarkSearched(int spot)
        {
            if (spot < 0 || spot >= spotLabels.Count || spotLabels[spot] == null) return;
            spotLabels[spot].color = new Color(0.6f, 0.6f, 0.62f, 0.7f);
            spotLabels[spot].fontSize *= 0.85f;
        }

        void BuildObstacle(Door d, Transform parent, Vector3 at, bool wallAlongX, string model = null, bool ring = true)
        {
            model ??= d.Obstacle;
            if (obstacleAtlas == null)
            {
                obstacleAtlas = new ColorAtlas();
                obstacleMat = Own(MakeMaterial(Color.white));
                obstacleRing = Own(Battle.BattleFx.Ring(1.05f, 1.25f));
                obstacleRingMat = Own(Battle.BattleView.MakeTransparent(new Color(1f, 0.35f, 0.12f, 0.6f)));
            }
            var across = Quaternion.Euler(0f, wallAlongX ? 0f : 90f, 0f);   // models are built across x
            var go = new GameObject($"Obstacle {model}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, across);
            go.transform.localScale = Vector3.one * obstacleScale;

            var guard = model == "greedy guard" && people != null ? people.For("knight") : null;
            if (guard != null && guard.controller != null)
            {
                var knight = Instantiate(guard.model, go.transform, false).transform;
                knight.name = "Guard";
                Battle.UnitModels.Dress(knight, guard, d.Id);
                Battle.UnitModels.KeepProps(knight, guard.props);
                knight.localScale *= peopleScale / obstacleScale * 1.1f;
                knight.localRotation = Quaternion.Euler(0f, 180f, 0f) * knight.localRotation;   // facing the road
                if (!knight.TryGetComponent<Animator>(out var animator)) animator = knight.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = guard.controller;
                animator.applyRootMotion = false;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = Own(PropMesher.BuildObstacle(model, d.Id * 31 + World.Seed, obstacleAtlas));
                go.AddComponent<MeshRenderer>().sharedMaterial = obstacleMat;   // its atlas texture is set once all are built
            }

            if (!ring) return;
            var marker = new GameObject("Ring");
            marker.transform.SetParent(go.transform, false);
            marker.transform.localPosition = Vector3.up * 0.03f;
            marker.AddComponent<MeshFilter>().sharedMesh = obstacleRing;
            var mr = marker.AddComponent<MeshRenderer>();
            mr.sharedMaterial = obstacleRingMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- accessories ----------

        ColorAtlas accessoryAtlas;
        Material accessoryMat;

        /// Hats on heads, staffs and nets in the right hand, a basket or a lantern in the left, a
        /// quiver on the back: placed by the person's pose and parts in the world, then attached to
        /// the bone, so they move with it whatever way the bones are turned inside the model.
        /// `kind`: who the person is when not the entry's own kind (the herb witch in a villager's looks
        /// carries herbs, not apples).
        void Accessorize(Transform person, Battle.UnitModels.Entry entry, string kind = null)
        {
            if (entry.accessories == null || entry.accessories.Length == 0) return;
            if (accessoryAtlas == null)
            {
                accessoryAtlas = new ColorAtlas();
                accessoryMat = Own(MakeMaterial(Color.white));
            }
            // measure the posed meshes (a skinned renderer's bounds lag behind its pose)
            var renderers = person.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Renderer Part(string suffix)
            {
                foreach (var r in renderers) if (r.name.EndsWith(suffix)) return r;
                return null;
            }
            float low = float.MaxValue, high = float.MinValue;
            foreach (var r in renderers)
                foreach (var v in Posed(r)) { low = Mathf.Min(low, v.y); high = Mathf.Max(high, v.y); }
            // the person's height: from the model's settings (the posed meshes measured too tall);
            // only a model sized by fitLength has no such number
            float height = entry.fitLength > 0f ? high - low : entry.height / Mathf.Max(0.01f, entry.scale) * person.lossyScale.y;
            Renderer head = null;
            foreach (var r in renderers) if (r.name.Contains("Head")) head = r;
            var bones = person.GetComponentsInChildren<Transform>();
            Transform NearestHand(Vector3 p)   // the hand bone closest to a point, to follow the arm
            {
                Transform best = person;
                float d = float.MaxValue;
                foreach (var t in bones)
                    if (t.name.StartsWith("hand") && !t.name.Contains("IK") && (t.position - p).sqrMagnitude < d)
                    {
                        d = (t.position - p).sqrMagnitude;
                        best = t;
                    }
                return best;
            }
            Transform Bone(string name)
            {
                foreach (var t in bones) if (t.name == name) return t;
                // Quaternius (Humanoid) people name their bones otherwise
                var other = name switch { "head" => "Head", "chest" => "spine_03", _ => null };
                if (other != null) foreach (var t in bones) if (t.name == other) return t;
                return person;
            }
            /// The fist: the middle of the lowest part of an arm's mesh in the current pose.
            Vector3? Fist(string arm)
            {
                var r = Part(arm);
                if (r == null)   // no arm of its own (Quaternius): the hand bone
                {
                    var hand = Bone(arm == "ArmRight" ? "hand_r" : "hand_l");
                    return hand != person ? hand.position : null;
                }
                var vs = Posed(r);
                float min = float.MaxValue, max = float.MinValue;
                foreach (var v in vs) { min = Mathf.Min(min, v.y); max = Mathf.Max(max, v.y); }
                var sum = Vector3.zero;
                int n = 0;
                foreach (var v in vs) if (v.y < min + (max - min) * 0.2f) { sum += v; n++; }
                return n > 0 ? sum / n : null;
            }
            var facing = Quaternion.LookRotation(person.forward, Vector3.up);

            foreach (var worn in entry.accessories)
            {
                var thing = worn == "basket" && kind == "herb witch" ? "herb basket" : worn;
                Transform bone;
                Vector3 at;
                var turn = facing;
                Mesh mesh;
                switch (thing)
                {
                    case "straw hat":
                    case "veil hat":
                        bone = Bone("head");
                        if (head == null && bone == person) continue;
                        // no head of its own (Quaternius): a head-sized box above the head bone
                        var hb = head != null ? PosedBounds(head)
                                              : new Bounds(bone.position + Vector3.up * height * 0.06f, Vector3.one * height * 0.13f);
                        mesh = PropMesher.BuildAccessory(thing, Mathf.Max(hb.size.x, hb.size.z), accessoryAtlas);
                        at = new Vector3(hb.center.x, hb.max.y - hb.size.y * 0.3f, hb.center.z);
                        break;
                    case "crook":
                    case "staff":
                    case "pitchfork":
                    case "net":
                    {
                        // upright through the right fist, gripped a little below its middle
                        var fist = Fist("ArmRight");
                        if (fist == null) continue;
                        bone = NearestHand(fist.Value);
                        mesh = PropMesher.BuildAccessory(thing, height, accessoryAtlas);
                        at = fist.Value - Vector3.up * height * 0.4f;
                        break;
                    }
                    case "basket":
                    case "herb basket":
                    case "lantern":
                    {
                        // hanging from the left fist by its handle
                        var fist = Fist("ArmLeft");
                        if (fist == null) continue;
                        bone = NearestHand(fist.Value);
                        mesh = thing == "lantern" ? PropMesher.BuildItem("lantern", 0, accessoryAtlas)
                                                  : PropMesher.BuildAccessory(thing, height, accessoryAtlas,
                                                                              Mathf.RoundToInt(person.position.x * 7f + person.position.z * 13f));   // what is in a basket: by whose it is
                        at = fist.Value - Vector3.up * height * (thing == "lantern" ? 0.27f : 0.2f);
                        if (thing != "lantern")   // out from the hip, the way the hand is from the body: not into the leg
                        {
                            var outward = Vector3.ProjectOnPlane(fist.Value - person.position, Vector3.up);
                            outward = Vector3.ProjectOnPlane(outward, person.forward);
                            if (outward.sqrMagnitude > 1e-6f) at += outward.normalized * height * 0.04f;
                        }
                        break;
                    }
                    case "quiver":
                        bone = Bone("chest");
                        mesh = PropMesher.BuildAccessory(thing, height, accessoryAtlas);
                        at = bone.position - person.forward * height * 0.13f - Vector3.up * height * 0.12f;
                        turn = facing * Quaternion.Euler(0f, 0f, 25f);
                        break;
                    default:
                        continue;
                }
                if (mesh == null) continue;
                var go = new GameObject(thing);
                go.transform.SetPositionAndRotation(at, turn);
                if (thing == "lantern") go.transform.localScale = Vector3.one * height * 0.28f / 0.33f;   // the item model is 0.33 tall
                go.AddComponent<MeshFilter>().sharedMesh = Own(mesh);
                go.AddComponent<MeshRenderer>().sharedMaterial = accessoryMat;
                bool inHand = thing is "crook" or "staff" or "pitchfork" or "net" or "basket" or "herb basket" or "lantern";
                if (inHand && Part(thing is "basket" or "herb basket" or "lantern" ? "ArmLeft" : "ArmRight") == null && bone != person)
                {
                    // a Humanoid person's hand bone would lay a stick flat: follow the hand, stay upright
                    go.transform.SetParent(person, true);
                    go.AddComponent<FollowUpright>().Follow(bone, person);
                }
                else go.transform.SetParent(bone, true);   // keeps where it was put, then follows the bone
            }
        }

        /// From a mesh baked with BakeMesh(mesh, true) to the world. That bake applies the renderer's
        /// own scale but not its parents' (the person's size), so the parents' scale is put back here;
        /// measured: without it heads and fists came out 1 / 0.36 times too big.
        static Matrix4x4 BakedToWorld(SkinnedMeshRenderer s)
        {
            var parent = s.transform.parent != null ? s.transform.parent.lossyScale : Vector3.one;
            return Matrix4x4.TRS(s.transform.position, s.transform.rotation, parent);
        }

        /// A renderer's vertices in the world as it is posed now (a skinned mesh is baked first).
        static Vector3[] Posed(Renderer r)
        {
            if (r is SkinnedMeshRenderer s)
            {
                var baked = new Mesh();
                s.BakeMesh(baked, true);
                var toWorld = BakedToWorld(s);
                var vs = baked.vertices;
                for (int i = 0; i < vs.Length; i++) vs[i] = toWorld.MultiplyPoint3x4(vs[i]);
                Destroy(baked);
                return vs;
            }
            if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && f.sharedMesh.isReadable)
            {
                var vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i++) vs[i] = r.transform.TransformPoint(vs[i]);
                return vs;
            }
            var b = r.bounds;
            return new[] { b.min, b.max };
        }

        static Bounds PosedBounds(Renderer r)
        {
            var vs = Posed(r);
            var b = new Bounds(vs[0], Vector3.zero);
            foreach (var v in vs) b.Encapsulate(v);
            return b;
        }

        // ---------- find-spots ----------

        readonly Dictionary<int, Vector2> barns = new();       // a house's seed -> the barn spot (world x, z) it is the barn of
        readonly HashSet<Vector2Int> barnSpots = new();          // barn spots that have their barn

        /// A barn spot next to a village house makes that house the barn, its doors toward the spot
        /// (a world whose villages have barns of their own puts the spot by one already).
        void FindBarns(WorldData w, List<PropMesher.Building> buildings, bool kit)
        {
            barns.Clear();
            barnSpots.Clear();
            if (!kit || w.MaterialId("barn") >= 0) return;
            foreach (var s in w.Spots)
            {
                if (s.Name != "barn") continue;
                var at = w.ToWorld(s.Tile.x + 1, s.Tile.y + 1);
                var spot = new Vector2(at.x, at.z);
                int best = -1;
                float bestD = 2.5f;   // tiles from the spot's middle to the house's wall
                for (int i = 0; i < buildings.Count; i++)
                {
                    var b = buildings[i];
                    if (b.Kind != PropKind.House || barns.ContainsKey(b.Seed)) continue;
                    float dx = Mathf.Max(b.Min.x - spot.x, 0f, spot.x - b.Max.x), dz = Mathf.Max(b.Min.y - spot.y, 0f, spot.y - b.Max.y);
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) continue;
                barns[buildings[best].Seed] = spot;
                barnSpots.Add(s.Tile);
            }
        }

        readonly List<Transform> labels = new();   // turned to the camera every frame

        /// Find-spots (a boat, a shed...): a placeholder crate with the spot's name over it, until
        /// they get models of their own. What is hidden in one is not shown.
        void BuildSpots(Transform parent)
        {
            var w = World;
            labels.Clear();
            spotLabels.Clear();
            if (w.Spots.Count == 0) return;
            var atlas = new ColorAtlas();
            var mat = Own(MakeMaterial(Color.white));
            var crate = Own(PropMesher.BuildItem("crate", 0, atlas));   // an unknown item name gives the crate
            foreach (var s in w.Spots)
            {
                float tx = s.Tile.x + 1, ty = s.Tile.y + 1;
                var go = new GameObject($"Spot {s.Name}");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(w.ToWorld(tx, ty, Footing(tx, ty)),
                                                    Quaternion.Euler(0f, 360f * Hash01(s.Tile.y, s.Tile.x), 0f));
                float top = 0.45f * spotScale;   // the label goes over this
                bool sign = false;               // the name is on a sign: no label in the air
                // in a garden or a field already: no garden of its own round it
                string under = w.MaterialAt(s.Tile.x, s.Tile.y).Name;
                var own = s.Name == "barn" ? null : PropMesher.BuildSpot(s.Name, s.Tile.x * 31 + s.Tile.y, atlas,
                                                                         garden: under is not ("garden" or "field"));
                var village = barnSpots.Contains(s.Tile) ? VillageKit.Load() : null;
                var kit = VillageKit.Load();
                var dress = kit?.SpotFor(s.Name);
                if (dress != null && (string.IsNullOrEmpty(dress.model) || kit.Get(dress.model) != null))
                {
                    // a piece of its own, square to the map (none: the spot is by a thing of the world file,
                    // the coop, and shows only its name); its flock about it
                    go.transform.rotation = Quaternion.identity;
                    if (!string.IsNullOrEmpty(dress.model))
                    {
                        var look = Compass("nesw"[(int)(Hash01(s.Tile.x, s.Tile.y) * 4f) % 4].ToString());
                        var piece = Thing(kit, dress.model, go.transform, go.transform.position, look, 2, 2);
                        top = Bounds(piece).max.y - go.transform.position.y;
                    }
                    Flock(parent, dress.flock, dress.flockCount, s.Tile, new System.Random(s.Tile.x * 131 + s.Tile.y));
                }
                else if (own != null)
                {
                    go.AddComponent<MeshFilter>().sharedMesh = Own(own);
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    top = own.bounds.max.y;
                    // a garden lies square to the map, a little askew
                    go.transform.rotation = Quaternion.Euler(0f, 90f * Mathf.Floor(Hash01(s.Tile.x, s.Tile.y) * 4f) + (Hash01(s.Tile.y, s.Tile.x) - 0.5f) * 10f, 0f);
                }
                else if (s.Name == "inn" && w.Buildings.Exists(b => b.use == "inn")) sign = true;   // the inn's own sign says it (InnSign)
                else if (NestSpot(s.Name, s.Tile, go.transform, ref top)) { }   // a bird's nest up in the nearest tree (WorldWoodland.cs)
                else if (WildSpot(s.Name, s.Tile, go.transform, ref top)) { }   // a log, a stump, a sunken cart (WorldSwamp.cs)
                else if (RuinSpot(s.Name, s.Tile, go.transform, ref top)) { }   // an altar, a crypt, a dry well (WorldRuins.cs)
                else if (village != null && village.Get("Prop_Crate") is GameObject kitCrate)
                {
                    // by the barn's doors: a couple of crates, one on the other now and then
                    var rng = new System.Random(s.Tile.x * 7 + s.Tile.y);
                    for (int i = 0; i < 2; i++)
                    {
                        var c = Instantiate(kitCrate, go.transform, false);
                        float k = i == 0 ? 0.42f : 0.32f;
                        bool stacked = i == 1 && rng.NextDouble() < 0.4;
                        c.transform.localPosition = stacked ? new Vector3(0f, 0.42f, 0f) : new Vector3(i * 0.5f, 0f, i * 0.15f);
                        c.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 40f - 20f, 0f);
                        c.transform.localScale = Vector3.one * k;
                        if (stacked) top = 0.74f;
                    }
                }
                else
                {
                    go.transform.localScale = Vector3.one * spotScale;
                    go.AddComponent<MeshFilter>().sharedMesh = crate;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }

                var label = new GameObject("Label", typeof(RectTransform));
                label.transform.SetParent(parent, false);
                label.transform.position = go.transform.position + Vector3.up * (top + 0.25f);
                var tmp = label.AddComponent<TMPro.TextMeshPro>();
                tmp.text = SpotName(s);
                tmp.richText = false;
                tmp.fontSize = 2.2f;
                tmp.alignment = TMPro.TextAlignmentOptions.Bottom;
                tmp.rectTransform.sizeDelta = new Vector2(6f, 1f);
                tmp.rectTransform.pivot = new Vector2(0.5f, 0f);
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.color = new Color(1f, 0.96f, 0.85f);
                tmp.outlineWidth = 0.25f;
                tmp.outlineColor = new Color32(40, 28, 16, 255);
                tmp.enabled = !sign;
                labels.Add(label.transform);
                spotLabels.Add(tmp);
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
        }

        /// `count` beasts on free walkable tiles a few tiles round a spot's cell. `kind`: a beast of
        /// the unit models, or kit birds "Hen,Rooster" (the first is the many, each other one comes once).
        void Flock(Transform parent, string kind, int count, Vector2Int cell, System.Random rng)
        {
            if (string.IsNullOrEmpty(kind) || count <= 0) return;
            var w = World;
            var kit = VillageKit.Load();
            var birds = kind.Split(',');
            if (kit != null && kit.Get(birds[0].Trim()) != null)
            {
                for (int i = 0, attempt = 0; i < count && attempt < count * 20; attempt++)
                {
                    var t = new Vector2Int(cell.x + rng.Next(-3, 5), cell.y + rng.Next(-3, 5));
                    bool onCell = t.x >= cell.x && t.x < cell.x + 2 && t.y >= cell.y && t.y < cell.y + 2;
                    if (onCell || !OnFoot(t.x, t.y) || AgainstSomething(t, cell)) continue;
                    string name = (i > 0 && i < birds.Length ? birds[i] : birds[0]).Trim();
                    Bird(parent, kit, name, w.ToWorld(t.x + 0.5f, t.y + 0.5f), false, t.x * 7 + t.y * 131 + i, rng);
                    i++;
                }
                return;
            }
            if (people == null) return;
            var taken = new HashSet<Vector2Int>();
            for (int i = 0, attempt = 0; i < count && attempt < count * 20; attempt++)
            {
                var t = new Vector2Int(cell.x + rng.Next(-3, 5), cell.y + rng.Next(-3, 5));
                bool onCell = t.x >= cell.x && t.x < cell.x + 2 && t.y >= cell.y && t.y < cell.y + 2;
                if (onCell || !w.InBounds(t.x, t.y) || !w.IsWalkable(t.x, t.y) || !taken.Add(t)) continue;
                PlaceAnimal(parent, kind, t.x, t.y, rng,
                            new Vector2(t.x + 0.25f + 0.5f * (float)rng.NextDouble(), t.y + 0.25f + 0.5f * (float)rng.NextDouble()));
                i++;
            }
        }

        /// True if a tile touches anything one can't walk through (a privy, a wall, a stack) other
        /// than the coop round the tile `own` (its middle): hens keep a step off such things.
        bool AgainstSomething(Vector2Int t, Vector2Int own)
        {
            var w = World;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = t.x + dx, y = t.y + dy;
                if (Mathf.Abs(x - own.x) <= 1 && Mathf.Abs(y - own.y) <= 1) continue;   // the coop round its middle
                if (w.InBounds(x, y) && !w.IsWalkable(x, y)) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var l in labels) if (l != null) l.rotation = cam.transform.rotation;
        }

        // ---------- items ----------

        /// The quest items lying about: a small model of each (PropMesher.BuildItem) with a faint
        /// golden ring under it, so they can be found from afar.
        void BuildItems(Transform parent)
        {
            var w = World;
            if (w.Items.Count == 0) return;
            var atlas = new ColorAtlas();
            var mat = Own(MakeMaterial(Color.white));
            var ring = itemGlow ? Own(Battle.BattleFx.Ring(0.32f, 0.4f)) : null;
            var ringMat = itemGlow ? Own(Battle.BattleView.MakeTransparent(new Color(1f, 0.85f, 0.35f, 0.45f))) : null;
            foreach (var it in w.Items)
            {
                if (!string.IsNullOrEmpty(it.Spot)) continue;   // hidden in a find-spot: found by searching it
                float tx = it.Tile.x + 1, ty = it.Tile.y + 1;
                var at = w.ToWorld(tx, ty, Footing(tx, ty));
                var go = new GameObject($"Item {it.Name}");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 360f * Hash01(it.Tile.x, it.Tile.y), 0f));
                go.transform.localScale = Vector3.one * itemScale;
                go.AddComponent<MeshFilter>().sharedMesh = Own(PropMesher.BuildItem(it.Name, w.Index(it.Tile.x, it.Tile.y), atlas));
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (ring == null) continue;
                var r = new GameObject("Glint");
                r.transform.SetParent(go.transform, false);
                r.transform.localPosition = Vector3.up * 0.02f;
                r.AddComponent<MeshFilter>().sharedMesh = ring;
                var mr = r.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ringMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
        }

        // ---------- animals ----------

        // who lives where: how many per region of a biome, and the mix of kinds (weights)
        static readonly (string biome, int count, (string kind, float weight)[] mix)[] Fauna =
        {
            ("meadow", 3, new[] { ("deer", 0.7f), ("stag", 0.3f) }),   // cattle only with their herdsman; horses on the meadow by the village (below)
            ("village", 3, new[] { ("donkey", 0.3f), ("horse", 0.3f), ("husky", 0.2f), ("shiba", 0.2f) }),
            ("forest", 3, new[] { ("deer", 0.45f), ("stag", 0.25f), ("fox", 0.3f) }),
            ("hills", 2, new[] { ("stag", 0.6f), ("fox", 0.4f) }),
            ("lake", 1, new[] { ("deer", 0.6f), ("fox", 0.4f) }),
            ("swamp", 1, new[] { ("fox", 1f) }),
        };

        /// Where the herds graze: no wolves or robbers are put near (DemoEncounters).
        public readonly List<Vector2Int> Herds = new();

        readonly List<UnityEngine.Playables.PlayableGraph> graphs = new();   // one per animal's looping clip

        /// Animals standing about, grazing or idling (one looping clip each, out of step). Grazers of a
        /// region keep together like a herd; a shepherd has a dog at the heel.
        void BuildAnimals(Transform parent)
        {
            var w = World;
            if (people == null || animalCount <= 0f) return;
            var used = new HashSet<int>();
            foreach (var n in w.Npcs) used.Add(w.Index(n.Tile.x, n.Tile.y));
            int water = w.MaterialId("water"), door = w.MaterialId("door"), boards = w.MaterialId("boards");
            bool Free(int x, int y, int region)
            {
                if (!w.InBounds(x, y) || !w.IsWalkable(x, y) || used.Contains(w.Index(x, y))) return false;
                if (region >= 0 && w.RegionAt(x, y) != region) return false;
                int m = w.Tiles[w.Index(x, y)];
                if (m == water || m == door || m == boards) return false;
                float a = Surface(x, y), b = Surface(x + 1, y + 1);
                return Mathf.Abs(a - b) < 0.6f;   // not on a steep slope
            }

            bool laidOut = w.MaterialId("barn") >= 0;   // its village has its own beasts, in their yards
            foreach (var region in w.Regions)
            {
                if (laidOut && region.Biome == "village") continue;
                if (region.Biome == "swamp") { SwampBeasts(parent, region, Free); continue; }
                int f = Array.FindIndex(Fauna, e => e.biome == region.Biome);
                if (f < 0) continue;
                var (_, count, mix) = Fauna[f];
                // wild deer keep away from people and their beasts: by the village its horses graze
                if (region.Biome == "meadow" && w.Doors.Exists(d => d.A >= 0 && d.B >= 0 && (d.A == region.Id && w.Regions[d.B].Biome == "village" || d.B == region.Id && w.Regions[d.A].Biome == "village")))
                    mix = new[] { ("horse", 0.6f), ("white horse", 0.4f) };
                var rng = new System.Random(w.Seed * 7349 + region.Id * 104729);
                int n = Mathf.RoundToInt(count * animalCount);
                Vector2Int herd = new(-1, -1);
                for (int i = 0; i < n; i++)
                {
                    // the first stands anywhere in the region, the rest within a few tiles of it
                    for (int attempt = 0; attempt < 40; attempt++)
                    {
                        int x, y;
                        if (herd.x < 0 || attempt > 30)
                        {
                            x = region.Center.x + rng.Next(-14, 15);
                            y = region.Center.y + rng.Next(-14, 15);
                        }
                        else
                        {
                            x = herd.x + rng.Next(-4, 5);
                            y = herd.y + rng.Next(-4, 5);
                        }
                        if (!Free(x, y, region.Id)) continue;
                        if (herd.x < 0) herd = new(x, y);
                        used.Add(w.Index(x, y));
                        var beast = Pick(mix, rng);
                        PlaceAnimal(parent, beast, x, y, rng, roam: 3f, roamSpeed: beast is "horse" or "white horse" ? 0.6f : 0.5f);
                        break;
                    }
                }
            }

            if (laidOut)
            {
                Pasture(parent, Free, "meadow", "sheep", sheepCount, 5, roam: 1.6f, apart: 2.2f);
                Pasture(parent, Free, "forest", "pig", pigCount, 5, herdsman: "swineherd", roam: 4.5f, apart: 2.5f);   // swine fattened on acorns in the oak wood, wandering wide
                // the village's cows with the bull, out all day with their own herdsman on another meadow
                Pasture(parent, Free, "meadow", "cow", cowCount + 1, 7, skip: 1, herdsman: "cowherd", leader: "bull", roam: 1.2f, apart: 4.8f);
            }

            foreach (var npc in w.Npcs)   // a shepherd's dog
            {
                if (npc.Kind != "shepherd") continue;
                var rng = new System.Random(npc.Tile.x * 31 + npc.Tile.y);
                int flock = 0;   // and his sheep about him (a shepherd alone with a dog was a riddle)
                var grazing = new List<Vector2Int> { npc.Tile };
                for (int attempt = 0; attempt < 300 && flock < 7; attempt++)
                {
                    int x = npc.Tile.x + rng.Next(-7, 9), y = npc.Tile.y + rng.Next(-7, 9);
                    if (!Free(x, y, w.RegionAt(npc.Tile.x, npc.Tile.y)) || grazing.Exists(g => (g - new Vector2Int(x, y)).sqrMagnitude < 5)) continue;
                    grazing.Add(new(x, y));
                    used.Add(w.Index(x, y));
                    PlaceAnimal(parent, "sheep", x, y, rng, roam: 1.6f, roamSpeed: 0.4f);
                    flock++;
                }
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    int x = npc.Tile.x + rng.Next(-2, 4), y = npc.Tile.y + rng.Next(-2, 4);
                    if (!Free(x, y, -1)) continue;
                    used.Add(w.Index(x, y));
                    PlaceAnimal(parent, rng.Next(2) == 0 ? "husky" : "shiba", x, y, rng, roam: 2f, roamSpeed: 1f);
                    break;
                }
            }
        }

        /// A laid-out village's herd out of its gates: in the next region of this biome, just past the
        /// gate, the beasts round a herdsman with his dog (all only for the eye, like the rest of the
        /// fauna: they block nothing).
        /// `skip`: how many of the gates into that kind of land to pass over (each herd its own
        /// pasture); none left: the first, the herd farther in. `herdsman`: who keeps it (the kit's
        /// person for that role); `leader`: one beast of another kind among them (the bull).
        void Pasture(Transform parent, Func<int, int, int, bool> free, string biome, string beast, int count, int spread,
                     int skip = 0, string herdsman = "shepherd", string leader = null, float roam = 0f, float apart = 1.5f)
        {
            var w = World;
            if (count <= 0) return;
            int gates = 0;
            foreach (var d in w.Doors)
            {
                int ga = d.A, gb = d.B;
                if (ga >= 0 && gb >= 0 && ga < w.Regions.Count && gb < w.Regions.Count &&
                    (w.Regions[ga].Biome == "village" && w.Regions[gb].Biome == biome || w.Regions[gb].Biome == "village" && w.Regions[ga].Biome == biome)) gates++;
            }
            int depth = 10;
            if (skip >= gates) { skip = 0; depth = 22; }   // the same pasture as another herd: farther in
            foreach (var d in w.Doors)
            {
                int a = d.A, b = d.B;
                if (a < 0 || b < 0 || a >= w.Regions.Count || b >= w.Regions.Count) continue;
                int meadow = w.Regions[a].Biome == "village" && w.Regions[b].Biome == biome ? b
                           : w.Regions[b].Biome == "village" && w.Regions[a].Biome == biome ? a : -1;
                if (meadow < 0) continue;
                if (skip-- > 0) continue;
                // walk out from the gate into the meadow: the flock grazes some ten tiles in
                var dist = new Dictionary<Vector2Int, int>();
                var q = new Queue<Vector2Int>();
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++) { var t = d.Tile + new Vector2Int(dx, dy); dist[t] = 0; q.Enqueue(t); }
                Vector2Int centre = new(-1, -1);
                List<Vector2Int> places = null;
                // where the whole herd has room: the first such place from the gate in, else the
                // roomiest (it once stood against the rocks, and only two of the cows went in)
                List<Vector2Int> Room(Vector2Int c)
                {
                    var r = new System.Random(w.Seed * 31 + c.x * 7 + c.y);
                    var at = new List<Vector2Int> { c };
                    for (int attempt = 0; attempt < 500 && at.Count <= count; attempt++)
                    {
                        var t = new Vector2Int(c.x + r.Next(-spread, spread + 1), c.y + r.Next(-spread, spread + 1));
                        if (free(t.x, t.y, meadow) && w.MaterialAt(t.x, t.y).Name != "dirt" && at.TrueForAll(o => (o - t).sqrMagnitude >= apart * apart)) at.Add(t);
                    }
                    at.RemoveAt(0);
                    return at;
                }
                int tried = 0;
                while (q.Count > 0 && (places == null || places.Count < count) && tried < 400)
                {
                    var t = q.Dequeue();
                    foreach (var o in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                    {
                        var n = t + o;
                        if (dist.ContainsKey(n) || !w.InBounds(n.x, n.y) || !w.IsWalkable(n.x, n.y)) continue;
                        if (w.RegionAt(n.x, n.y) != meadow && w.MaterialAt(n.x, n.y).Name != "door") continue;
                        dist[n] = dist[t] + 1;
                        q.Enqueue(n);
                        if (dist[n] < depth || !free(n.x, n.y, meadow) || tried > 0 && dist[n] % 3 != 0) continue;
                        tried++;
                        var room = Room(n);
                        if (places != null && room.Count <= places.Count) continue;
                        centre = n;
                        places = room;
                        if (places.Count >= count) break;
                    }
                }
                if (centre.x < 0) continue;
                if (places.Count < count) Debug.LogWarning($"[Wayfarer] herd: room for {places.Count} of {count} ({beast})");
                Herds.Add(centre);
                var rng = new System.Random(w.Seed * 31 + centre.x * 7 + centre.y);
                var at = w.ToWorld(centre.x + 0.5f, centre.y + 0.5f, Footing(centre.x + 0.5f, centre.y + 0.5f));
                var keeper = VillageKit.Load()?.PersonFor(herdsman) ?? "shepherd";
                var shepherd = Villager(parent, keeper, $"Herdsman ({beast})", at, Compass("nesw"[rng.Next(4)].ToString()), centre.x * 13 + centre.y, herdsman);
                Roamer.Body(shepherd);   // the beasts walk round him
                // each beast far enough from the others (and the herdsman) that, wandering its
                // little way, it never walks into another
                var stand = new List<Vector2Int> { centre };
                bool Clear(int x, int y, float gap)
                {
                    foreach (var o in stand)
                        if ((o - new Vector2Int(x, y)).sqrMagnitude < gap * gap) return false;
                    return true;
                }
                for (int i = 0; i < places.Count; i++)
                {
                    PlaceAnimal(parent, i == 0 && leader != null ? leader : beast, places[i].x, places[i].y, rng, roam: roam, roamSpeed: 0.4f);
                    stand.Add(places[i]);
                }
                for (int attempt = 0; attempt < 40; attempt++)   // the dog keeps by the herdsman, running about
                {
                    int x = centre.x + rng.Next(-3, 4), y = centre.y + rng.Next(-3, 4);
                    if (!free(x, y, meadow) || !Clear(x, y, Mathf.Min(apart, 2.5f))) continue;
                    PlaceAnimal(parent, rng.Next(2) == 0 ? "husky" : "shiba", x, y, rng, roam: roam > 0f ? 1.5f : 0f, roamSpeed: 1f);
                    break;
                }
                return;   // one pasture
            }
        }

        static string Pick((string kind, float weight)[] mix, System.Random rng)
        {
            float total = 0f;
            foreach (var m in mix) total += m.weight;
            float r = (float)rng.NextDouble() * total;
            foreach (var m in mix)
                if ((r -= m.weight) <= 0f) return m.kind;
            return mix[mix.Length - 1].kind;
        }

        /// `at` (tile coordinates) and `yaw` default to the tile's middle and any way at all.
        /// roam > 0: it walks about now and then, within that many metres (Roamer), at roamSpeed.
        /// `rest`: the clip it stands in (none: grazing or idling, drawn). Returns the beast, if made.
        Transform PlaceAnimal(Transform parent, string kind, int x, int y, System.Random rng, Vector2? at = null, float? yaw = null,
                              float roam = 0f, float roamSpeed = 0.5f, string rest = null)
        {
            var w = World;
            var entry = people.For(kind);
            if (entry == null || entry.controller == null) return null;   // not built yet (Wayfarer > Build Unit Models)
            var a = Instantiate(entry.model, parent, false).transform;
            a.name = $"Animal {kind}";
            Battle.UnitModels.Dress(a, entry, x * 7919 + y);
            float tx = at?.x ?? x + 0.5f, ty = at?.y ?? y + 0.5f;
            float turn = yaw ?? (float)rng.NextDouble() * 360f;
            a.SetPositionAndRotation(w.ToWorld(tx, ty, Footing(tx, ty)), Quaternion.Euler(0f, turn, 0f) * a.localRotation);
            a.localScale *= animalScale;

            // grazing most of the time, else standing about
            float r = (float)rng.NextDouble();
            string want = rest ?? (r < 0.55f ? "Eating" : r < 0.85f ? "Idle" : "Idle_2");
            AnimationClip clip = null;
            foreach (var c in entry.controller.animationClips)
            {
                var name = Battle.UnitModels.ClipName(c.name);
                if (name == want || want == "Eating" && name == "Idle_Eating") { clip = c; break; }
                if (name == "Idle" && clip == null) clip = c;
            }
            if (clip == null) return a;
            if (!a.TryGetComponent<Animator>(out var animator)) animator = a.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            AnimationClip walk = null;
            if (roam > 0f)
                foreach (var name in new[] { "Walk", "WalkSlow", "Walking_A" })
                {
                    walk = Array.Find(entry.controller.animationClips, c => Battle.UnitModels.ClipName(c.name) == name);
                    if (walk != null) break;
                }
            float pace = walk != null ? WalkPace(kind, a, walk) : 0f;   // before the graph takes over its pose
            var graph = UnityEngine.Playables.PlayableGraph.Create($"Animal {kind}");
            var play = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
            play.SetTime(rng.NextDouble() * clip.length);   // out of step with the rest of the herd
            var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "Animation", animator);
            UnityEngine.Animations.AnimationMixerPlayable mixer = default;
            if (walk != null)
            {
                // the resting clip and the walk on a mixer, for a Roamer to blend between
                mixer = UnityEngine.Animations.AnimationMixerPlayable.Create(graph, 2);
                graph.Connect(play, 0, mixer, 0);
                var stride = UnityEngine.Animations.AnimationClipPlayable.Create(graph, walk);
                // a walk too slow to see it go anywhere (the pig's): played faster, the beast going as fast
                const float slowest = 0.3f;
                if (pace > 0.05f && pace < slowest) { stride.SetSpeed(slowest / pace); pace = slowest; }
                graph.Connect(stride, 0, mixer, 1);
                mixer.SetInputWeight(0, 1f);
                mixer.SetInputWeight(1, 0f);
                output.SetSourcePlayable(mixer);
            }
            else output.SetSourcePlayable(play);
            graph.Evaluate();                      // into the pose it will stand in, before measuring its feet
            StandOn(a, Footing(tx, ty) - 0.02f);
            graph.Play();
            graphs.Add(graph);
            if (walk != null)
            {
                var own = TileOf(a.position);
                var roamer = a.gameObject.AddComponent<Roamer>();
                roamer.range = roam;
                roamer.speed = pace > 0.05f ? pace : roamSpeed;   // as fast as its feet go, else they slide
                roamer.may = p => { var t = TileOf(p); return t == own || OnFoot(t.x, t.y); };
                roamer.height = GroundAt;
                roamer.Begin(mixer, turn, x * 7919 + y);
            }
            return a;
        }

        readonly Dictionary<string, float> paces = new();

        /// How fast a beast's walk clip carries it (metres a second, at its size): the clip walks on
        /// the spot, so its feet, while down on the ground, move back as fast as the beast should go.
        /// 0 when that can't be read off it.
        float WalkPace(string kind, Transform a, AnimationClip walk)
        {
            if (paces.TryGetValue(kind, out var known)) return known;
            var leaves = new List<Transform>();
            foreach (var t in a.GetComponentsInChildren<Transform>())
                if (t.childCount == 0 && t.GetComponent<Renderer>() == null) leaves.Add(t);
            const int n = 60;
            float step = walk.length / n;
            var at = new Vector3[leaves.Count, n];
            for (int i = 0; i < n; i++)
            {
                walk.SampleAnimation(a.gameObject, i * step);
                for (int j = 0; j < leaves.Count; j++) at[j, i] = leaves[j].position - a.position;
            }
            float low = float.MaxValue, high = float.MinValue;
            var lows = new float[leaves.Count];
            for (int j = 0; j < leaves.Count; j++)
            {
                lows[j] = float.MaxValue;
                for (int i = 0; i < n; i++) { lows[j] = Mathf.Min(lows[j], at[j, i].y); high = Mathf.Max(high, at[j, i].y); }
                low = Mathf.Min(low, lows[j]);
            }
            float tall = Mathf.Max(0.1f, high - low);
            var speeds = new List<float>();
            for (int j = 0; j < leaves.Count; j++)
            {
                if (lows[j] > low + tall * 0.06f) continue;   // not a foot: a tail, an ear
                float sum = 0f; int count = 0;
                for (int i = 0; i < n; i++)
                {
                    var p = at[j, i]; var q = at[j, (i + 1) % n];
                    if (p.y > lows[j] + tall * 0.02f || q.y > lows[j] + tall * 0.02f) continue;   // in the air
                    var d = q - p; d.y = 0f;
                    sum += d.magnitude / step; count++;
                }
                if (count >= 3) speeds.Add(sum / count);
            }
            speeds.Sort();
            float pace = speeds.Count > 0 ? speeds[speeds.Count / 2] : 0f;
            paces[kind] = pace;
            return pace;
        }

        static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());   // markers are visual only for now
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.identity);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ---------- helpers ----------

        /// An item's model on its own, for a menu picture (the caller destroys it; its mesh,
        /// texture and material go with the world).
        public GameObject ItemModel(string name)
        {
            var atlas = new ColorAtlas();
            var go = new GameObject($"Item {name}");
            go.AddComponent<MeshFilter>().sharedMesh = Own(PropMesher.BuildItem(name, 0, atlas));
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// A hero's model standing still, for a portrait (null if the models aren't built).
        /// Whether a kind's model is a Quaternius person (a small head on a tall body: framed higher).
        public bool GrownUp(string kind) => people != null && people.For(kind) is { } e && e.attachments.Length > 0;

        public GameObject PersonModel(string kind)
        {
            var entry = people != null ? people.For(kind) : null;
            if (entry == null) return null;
            var model = Instantiate(entry.model);
            Battle.UnitModels.Dress(model.transform, entry, 1);
            Battle.UnitModels.KeepProps(model.transform, entry.props);
            model.transform.rotation = Quaternion.Euler(0f, entry.yaw, 0f);
            if (entry.controller != null)   // the idle pose, not the bind pose
            {
                if (!model.TryGetComponent(out Animator a)) a = model.AddComponent<Animator>();
                a.runtimeAnimatorController = entry.controller;
                a.Rebind();   // a Humanoid takes its pose only once bound
                a.Update(0f);
            }
            return model;
        }

        Material MakeMaterial(Color color)
        {
            Material m;
            if (baseMaterial != null) m = new Material(baseMaterial);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader not found; assign Base Material");
                m = new Material(shader);
            }
            m.SetTexture(BaseMapId, null);
            m.SetColor(BaseColorId, color);
            m.SetFloat(SmoothnessId, 0.1f);
            return m;
        }

        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }

        static Color RegionColor(int r)
        {
            float hue = (r * 0.618034f) % 1f;   // golden ratio spreads neighbouring ids apart
            return Color.HSVToRGB(hue, 0.55f, 0.85f);
        }

        /// How far off its tile's middle a tree or a stone stands (tiles): anywhere within the tile,
        /// so a wood never reads as planted in rows.
        static (float, float) Jitter(int x, int y) => ((Hash01(x, y) - 0.5f) * 0.8f, (Hash01(y + 7, x + 3) - 0.5f) * 0.8f);

        static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// Stand-in for real heights: smooth noise, terraced to 0.5 per 2x2 cell.
        public static void FillDemoElevation(WorldData w, float amplitude)
        {
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                float cx = x / w.CellSize, cy = y / w.CellSize;
                float n = Mathf.PerlinNoise(cx * 0.06f + 11.3f, cy * 0.06f + 7.1f);
                w.Elevation[w.Index(x, y)] = Mathf.Round(n * amplitude * 2f) / 2f;
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if (World == null || !regionLabels) return;
            var style = new GUIStyle { normal = { textColor = Color.white }, fontStyle = FontStyle.Bold };
            foreach (var r in World.Regions)
                UnityEditor.Handles.Label(World.ToWorld(r.Center.x, r.Center.y, 3f), $"{r.Id} {r.NameUk}\n{r.Biome}", style);
        }
#endif
    }
}
