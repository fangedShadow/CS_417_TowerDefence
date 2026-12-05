using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Shared wave progression for the Sky faction: builds each wave's roster, spawns aircraft
    // on a timer along the flight routes, scales difficulty and reports when a wave is cleared.
    public sealed class AirWaveDirector : MonoBehaviour
    {
        [Tooltip("Seconds between spawns on wave 1. Shrinks as waves progress.")]
        public float BaseSpawnInterval = 1.6f;
        public float MinimumSpawnInterval = .45f;

        public int CurrentWave { get; private set; }
        public bool Running { get; private set; }
        public int RemainingToSpawn => queue.Count;
        public int Alive => AirEnemy.Active.Count;
        public event Action<int> WaveCleared;
        public event Action<AirEnemy> Spawned;

        private AirGame game;
        private readonly List<AirEnemyKind> queue = new List<AirEnemyKind>();
        private float spawnTimer;
        private int routeCursor;

        private void Awake() => game = GetComponent<AirGame>();

        public static List<AirEnemyKind> Roster(int wave, int bossEvery)
        {
            var roster = new List<AirEnemyKind>();
            void Add(AirEnemyKind kind, int count) { for (int i = 0; i < count; i++) roster.Add(kind); }
            Add(AirEnemyKind.ScoutDrone, 4 + wave);
            if (wave >= 2) Add(AirEnemyKind.StrikeFighter, 1 + wave / 2);
            if (wave >= 4) Add(AirEnemyKind.AttackHelicopter, (wave - 2) / 2);
            if (wave >= 6) Add(AirEnemyKind.HeavyBomber, (wave - 3) / 3);
            // Interleave so heavier aircraft are escorted instead of arriving in one clump.
            var mixed = new List<AirEnemyKind>();
            var light = roster.FindAll(k => k == AirEnemyKind.ScoutDrone);
            var heavy = roster.FindAll(k => k != AirEnemyKind.ScoutDrone);
            int li = 0, hi = 0;
            while (li < light.Count || hi < heavy.Count)
            {
                if (li < light.Count) mixed.Add(light[li++]);
                if (li < light.Count) mixed.Add(light[li++]);
                if (hi < heavy.Count) mixed.Add(heavy[hi++]);
            }
            // Boss waves end with Sky Fortresses (one at wave 10, two at wave 20, ...).
            if (bossEvery > 0 && wave % bossEvery == 0)
                for (int i = 0; i < wave / bossEvery; i++) mixed.Add(AirEnemyKind.SkyFortress);
            return mixed;
        }

        public static string Describe(int wave, int bossEvery)
        {
            var counts = new Dictionary<AirEnemyKind, int>();
            foreach (var kind in Roster(wave, bossEvery)) counts[kind] = counts.TryGetValue(kind, out int n) ? n + 1 : 1;
            var text = new StringBuilder();
            foreach (var pair in counts)
            {
                if (text.Length > 0) text.Append(", ");
                text.Append(pair.Value).Append(' ').Append(Pretty(pair.Key));
            }
            return text.ToString();
        }

        public static string Pretty(AirEnemyKind kind)
        {
            switch (kind)
            {
                case AirEnemyKind.ScoutDrone: return "Scout Drone";
                case AirEnemyKind.StrikeFighter: return "Strike Fighter";
                case AirEnemyKind.AttackHelicopter: return "Attack Helicopter";
                case AirEnemyKind.HeavyBomber: return "Heavy Bomber";
                default: return "Sky Fortress";
            }
        }

        public void Begin(int wave)
        {
            CurrentWave = wave;
            queue.Clear();
            queue.AddRange(Roster(wave, game.Config.BossEvery));
            spawnTimer = .5f;
            Running = true;
        }

        public void Stop()
        {
            Running = false;
            queue.Clear();
        }

        private float SpawnInterval => Mathf.Max(MinimumSpawnInterval, BaseSpawnInterval - .05f * (CurrentWave - 1));

        // Early waves use one approach, then more directions open up.
        private int OpenRoutes(int total) => CurrentWave <= 2 ? Mathf.Min(1, total) : CurrentWave <= 5 ? Mathf.Min(3, total) : total;

        private void Update()
        {
            if (!Running || game.State != AirGameState.WaveActive) return;
            if (queue.Count > 0)
            {
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0)
                {
                    var kind = queue[0];
                    queue.RemoveAt(0);
                    SpawnEnemy(kind);
                    spawnTimer = kind == AirEnemyKind.SkyFortress ? SpawnInterval * 3 : SpawnInterval;
                }
            }
            else if (AirEnemy.Active.Count == 0)
            {
                Running = false;
                WaveCleared?.Invoke(CurrentWave);
            }
        }

        private void SpawnEnemy(AirEnemyKind kind)
        {
            var prefab = game.Config.EnemyPrefab(kind);
            var routes = game.Grid.Routes;
            if (prefab == null || routes.Length == 0)
            {
                Debug.LogWarning("[Air Force] Missing enemy prefab or flight routes for " + kind);
                return;
            }
            int open = OpenRoutes(routes.Length);
            var route = routes[routeCursor++ % open];
            if (!route.Built) return;
            var instance = Instantiate(prefab, route.transform.position, Quaternion.identity, game.EnemyRoot);
            var enemy = instance.GetComponent<AirEnemy>();
            if (enemy == null) { Destroy(instance); return; }

            // Difficulty curve: tougher, slightly faster and better-paid aircraft each wave.
            int w = CurrentWave - 1;
            float health = 1 + .12f * w + (game.Endless ? .2f * Mathf.Max(0, CurrentWave - game.Config.CampaignWaves) : 0);
            float damage = 1 + .05f * w;
            enemy.Runtime.ApplyDifficulty(health, damage, .5f * w, 1 + .012f * w, 1 + .02f * w, 1 + .03f * w);
            enemy.DamageScale = damage;
            float lateral = kind == AirEnemyKind.SkyFortress ? 0 : UnityEngine.Random.Range(-1.2f, 1.2f);
            enemy.Launch(route, lateral, 0);
            Spawned?.Invoke(enemy);
        }
    }
}
