using System;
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
            public Action<int> Done;     // the winning side: 0 the party, 1 the enemies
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
            load.completed += _ => SceneManager.SetActiveScene(SceneManager.GetSceneByName(BattleScene));   // its light and fog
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
