using System;
using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    // A lane spawner, not a global wave manager. No automatic spawning or faction unlocks.
    public sealed class GroundEnemySpawner : MonoBehaviour
    {
        public GroundEnemy[] EnemyPrefabs = Array.Empty<GroundEnemy>();
        public Transform[] Waypoints = Array.Empty<Transform>();
        public CenterBase Objective;
        [Min(.1f)] public float SpawnInterval = 2;

        private readonly List<GroundEnemy> active = new List<GroundEnemy>();
        private IPlayerResources rewards;
        private GroundEnemy selected;
        private Vector3[] route;
        private int pending;
        private float cooldown;
        private bool waveOpen;
        public int ActiveCount => active.Count;
        public int PendingCount => pending;
        public bool Running => waveOpen;
        public event Action WaveCompleted;

        public void BindRewards(IPlayerResources resources) => rewards = resources;

        public bool BeginWave(int enemyIndex, int count)
        {
            if (waveOpen || active.Count != 0 || count <= 0 || Objective == null || !Objective.Health.IsAlive ||
                enemyIndex < 0 || enemyIndex >= EnemyPrefabs.Length || EnemyPrefabs[enemyIndex] == null ||
                Waypoints.Length < 2) return false;
            var points = new Vector3[Waypoints.Length];
            for (int i = 0; i < points.Length; i++)
            {
                if (Waypoints[i] == null) return false;
                points[i] = Waypoints[i].position;
                if (!float.IsFinite(points[i].x) || !float.IsFinite(points[i].y) || !float.IsFinite(points[i].z)) return false;
            }
            route = points;
            selected = EnemyPrefabs[enemyIndex];
            pending = count;
            cooldown = 0;
            waveOpen = true;
            return true;
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (!waveOpen || deltaTime <= 0 || !float.IsFinite(deltaTime)) return;
            if (Objective == null || !Objective.Health.IsAlive) { StopAndClear(); return; }
            if (pending == 0) return;
            cooldown -= deltaTime;
            if (cooldown > 0) return;
            // At most one spawn per frame avoids a burst of overlapping enemies after a hitch.
            var enemy = Instantiate(selected, route[0], Quaternion.identity, transform);
            enemy.FollowPath(route, Objective);
            active.Add(enemy);
            enemy.Killed += OnKilled;
            enemy.ReachedBase += OnRemoved;
            enemy.Removed += OnRemoved;
            pending--;
            cooldown = Mathf.Max(.1f, SpawnInterval);
        }

        private void OnKilled(GroundEnemy enemy)
        {
            if (!active.Contains(enemy)) return;
            if (Objective != null && Objective.Health.IsAlive)
            {
                rewards?.AddMoney(enemy.Runtime.MoneyReward);
                rewards?.AddExp(enemy.Runtime.ExpReward);
            }
            OnRemoved(enemy);
        }

        private void OnRemoved(GroundEnemy enemy)
        {
            if (!active.Remove(enemy)) return;
            Unsubscribe(enemy);
            if (waveOpen && pending == 0 && active.Count == 0)
            {
                waveOpen = false;
                WaveCompleted?.Invoke();
            }
        }

        private void Unsubscribe(GroundEnemy enemy)
        {
            enemy.Killed -= OnKilled;
            enemy.ReachedBase -= OnRemoved;
            enemy.Removed -= OnRemoved;
        }

        public void StopAndClear()
        {
            waveOpen = false;
            pending = 0;
            foreach (var enemy in active)
            {
                if (enemy == null) continue;
                Unsubscribe(enemy);
                Destroy(enemy.gameObject);
            }
            active.Clear();
        }
        private void OnDisable() => StopAndClear();
    }
}
