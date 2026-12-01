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
        public ArmyLoot LootPrefab;

        private readonly List<GroundEnemy> active = new List<GroundEnemy>();
        private IPlayerResources rewards;
        private GroundEnemy selected;
        private Vector3[] route;
        private int pending;
        private float cooldown;
        private bool waveOpen;
        private CenterBase waveObjective;
        private CombatHealth waveHealth;
        private float waveSpawnInterval;
        public int ActiveCount => active.Count;
        public int PendingCount => pending;
        public bool Running => waveOpen;
        public event Action WaveCompleted;
        public event Action<GroundEnemy> Spawned;

        public void BindRewards(IPlayerResources resources) => rewards = resources;

        public bool BeginWave(int enemyIndex, int count)
        {
            if (!isActiveAndEnabled || waveOpen || active.Count != 0 || count <= 0 ||
                !float.IsFinite(SpawnInterval) || SpawnInterval < .1f || Objective == null || !Objective.Health.IsAlive ||
                EnemyPrefabs == null || enemyIndex < 0 || enemyIndex >= EnemyPrefabs.Length ||
                EnemyPrefabs[enemyIndex] == null || Waypoints == null || Waypoints.Length < 2) return false;
            var candidate = EnemyPrefabs[enemyIndex];
            if (!candidate.enabled || !candidate.gameObject.activeSelf || candidate.Runtime.Stats == null ||
                candidate.Runtime.Domain != TargetDomain.Ground) return false;
            var points = new Vector3[Waypoints.Length];
            float length = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (Waypoints[i] == null) return false;
                points[i] = Waypoints[i].position;
                if (!float.IsFinite(points[i].x) || !float.IsFinite(points[i].y) || !float.IsFinite(points[i].z)) return false;
                if (i > 0) length += Vector3.Distance(points[i - 1], points[i]);
            }
            if (length < .001f) return false;
            route = points;
            selected = candidate;
            waveObjective = Objective;
            waveHealth = waveObjective.Health;
            waveHealth.Died += StopAndClear;
            waveSpawnInterval = SpawnInterval;
            pending = count;
            cooldown = 0;
            waveOpen = true;
            return true;
        }

        private void Update() => Advance(Time.deltaTime);
        public void Advance(float deltaTime)
        {
            if (!isActiveAndEnabled || !waveOpen || deltaTime <= 0 || !float.IsFinite(deltaTime)) return;
            if (waveObjective == null || waveHealth == null || !waveHealth.IsAlive || selected == null) { StopAndClear(); return; }
            if (pending == 0) return;
            cooldown -= deltaTime;
            if (cooldown > 0 || !EntranceClear()) return;
            // At most one spawn per frame avoids a burst of overlapping enemies after a hitch.
            Vector3 heading = Vector3.zero;
            for (int i = 1; i < route.Length && heading.sqrMagnitude < .0001f; i++)
                heading = Vector3.ProjectOnPlane(route[i] - route[0], Vector3.up);
            var rotation = heading.sqrMagnitude > .0001f ? Quaternion.LookRotation(heading) : Quaternion.identity;
            var enemy = Instantiate(selected, route[0], rotation);
            enemy.transform.SetParent(transform, true);
            enemy.FollowPath(route, waveObjective);
            active.Add(enemy);
            enemy.Killed += OnKilled;
            enemy.ReachedBase += OnRemoved;
            enemy.Removed += OnRemoved;
            pending--;
            cooldown = waveSpawnInterval;
            Spawned?.Invoke(enemy);
        }

        private bool EntranceClear()
        {
            float radius = selected.FootprintRadius;
            foreach (var enemy in active)
            {
                if (enemy == null || !enemy.Runtime.IsAlive) continue;
                Vector3 gap = Vector3.ProjectOnPlane(enemy.transform.position - route[0], Vector3.up);
                float separation = radius + enemy.FootprintRadius + .2f;
                if (gap.sqrMagnitude < separation * separation) return false;
            }
            return true;
        }

        private void OnKilled(GroundEnemy enemy)
        {
            if (!active.Contains(enemy)) return;
            if (waveHealth != null && waveHealth.IsAlive)
            {
                if (LootPrefab != null)
                {
                    var loot = Instantiate(LootPrefab, enemy.transform.position + Vector3.up * .6f, Quaternion.identity, transform);
                    loot.Bind(rewards, enemy.Runtime.MoneyReward, enemy.Runtime.ExpReward);
                }
                else
                {
                    rewards?.AddMoney(enemy.Runtime.MoneyReward);
                    rewards?.AddExp(enemy.Runtime.ExpReward);
                }
            }
            OnRemoved(enemy);
        }

        private void OnRemoved(GroundEnemy enemy)
        {
            if (!active.Remove(enemy)) return;
            Unsubscribe(enemy);
            if (waveOpen && pending == 0 && active.Count == 0)
            {
                if (waveHealth == null || !waveHealth.IsAlive) { StopAndClear(); return; }
                waveOpen = false;
                DetachObjective();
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
            DetachObjective();
            foreach (var enemy in active)
            {
                if (enemy == null) continue;
                Unsubscribe(enemy);
                Destroy(enemy.gameObject);
            }
            active.Clear();
        }

        private void DetachObjective()
        {
            if (waveHealth != null) waveHealth.Died -= StopAndClear;
            waveHealth = null;
            waveObjective = null;
        }
        private void OnDisable() => StopAndClear();
    }
}
