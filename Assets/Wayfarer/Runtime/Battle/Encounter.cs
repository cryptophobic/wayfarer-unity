using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Wayfarer.Battle
{
    /// From the world into a battle and back: the world asks for one (who fights whom, where),
    /// the Battle scene is loaded on top of it (the world is only switched off, so coming back is
    /// instant), BattleView plays it live with Python, and Finish hands the winner back.
    public static class Encounter
    {
        public const string BattleScene = "Battle";

        public sealed class Request
        {
            public string[] Heroes, Enemies;
            public string Biome = "";
            public int Seed;
            public MapBoard Map;         // fought right there on the world's map; null: in the battle's own arena
            public Action<int> Done;     // the winning side: 0 the party, 1 the enemies
        }

        /// A patch of the world's map as a battle board: cells of `Cell` metres from `Origin` (the
        /// north-west corner of cell 0 0, world x z), x east, y south, standing on the world's ground.
        /// Occupied cells (something stands on a tile of theirs) only keep the units off them for
        /// now; each side gathers round its point.
        public sealed class MapBoard
        {
            public int Width, Height;
            public float Cell = 2f;
            public Vector2 Origin;
            public Func<Vector3, float> Ground;
            public readonly List<Vector2Int> Occupied = new();
            public Vector2Int Heroes, Enemies;

            /// A point of the board (x, y in cells, fractions too) on the ground.
            public Vector3 At(float x, float y)
            {
                var p = new Vector3(Origin.x + x * Cell, 0f, Origin.y - y * Cell);
                p.y = Ground != null ? Ground(p) : 0f;
                return p;
            }

            /// Where a world point is on the board, in cells (fractions too).
            public Vector2 CellsOf(Vector3 world) => new((world.x - Origin.x) / Cell, (Origin.y - world.z) / Cell);

            /// The board's ground as world x z.
            public Rect Area => new(Origin.x, Origin.y - Height * Cell, Width * Cell, Height * Cell);
        }

        /// TEMPORARY, for trying every hero: who went into the last battle (the party picker's
        /// starting marks next time); null until the first pick.
        public static string[] LastParty;

        /// The battle being fought, for BattleView; null when the Battle scene is played on its own.
        public static Request Pending { get; private set; }

        public static void Begin(Request r)
        {
            Pending = r;
            var load = SceneManager.LoadSceneAsync(BattleScene, LoadSceneMode.Additive);
            if (load == null) { Debug.LogError($"[Wayfarer] scene {BattleScene} is not in Build Settings"); Pending = null; r.Done?.Invoke(-1); return; }
            // its light and fog; on the map the world's stay
            if (r.Map == null) load.completed += _ => SceneManager.SetActiveScene(SceneManager.GetSceneByName(BattleScene));
        }

        /// The battle is over: the Battle scene goes, and only once it is gone does the world's
        /// caller hear who won (so the world's EventSystem, camera and light never meet the battle's).
        public static void Finish(int winner)
        {
            var r = Pending;
            Pending = null;
            var battle = SceneManager.GetSceneByName(BattleScene);
            var unload = battle.isLoaded ? SceneManager.UnloadSceneAsync(battle) : null;
            if (unload == null) r?.Done?.Invoke(winner);
            else unload.completed += _ => r?.Done?.Invoke(winner);
        }
    }
}
