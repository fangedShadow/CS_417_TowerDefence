#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerDefence.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Tests
{
    public sealed class GroundEnemyTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private CenterBase objective;

        [SetUp]
        public void Setup()
        {
            var go = new GameObject("Test base");
            objects.Add(go);
            objective = go.AddComponent<CenterBase>();
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
            objects.Clear();
        }

        private GroundEnemy Prefab(string name = "Infantry") => AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Prefabs/Army/Enemies/" + name + ".prefab").GetComponent<GroundEnemy>();
        private GroundEnemy Enemy(string name = "Infantry")
        {
            var enemy = Object.Instantiate(Prefab(name));
            objects.Add(enemy.gameObject);
            return enemy;
        }

        [Test]
        public void PrefabsHaveDifferentRolesAndUseSharedCombat()
        {
            var infantry = Enemy();
            var runner = Enemy("Runner");
            var armor = Enemy("ArmoredVehicle");
            Assert.That(runner.Runtime.MovementSpeed, Is.GreaterThan(infantry.Runtime.MovementSpeed));
            Assert.That(armor.Runtime.CurrentHealth, Is.GreaterThan(infantry.Runtime.CurrentHealth));
            foreach (var enemy in new[] { infantry, runner, armor })
            {
                Assert.That(enemy.Runtime.Domain, Is.EqualTo(TargetDomain.Ground));
                Assert.That(enemy.Runtime.Stats.Faction, Is.EqualTo(Faction.Army));
                Assert.That(enemy.GetComponent<Collider>(), Is.Not.Null);
                Assert.That(enemy.GetComponentInChildren<GroundEnemyHealthBar>(), Is.Not.Null);
            }
            float before = armor.Runtime.CurrentHealth;
            armor.Runtime.TakeDamage(new DamageInfo(100));
            Assert.That(before - armor.Runtime.CurrentHealth, Is.InRange(1, 99));
        }

        [Test]
        public void MovementFollowsBendsAndSnapshotsTheRoute()
        {
            var enemy = Enemy();
            var points = new[] { Vector3.zero, Vector3.right * 2, new Vector3(2, 0, 20) };
            enemy.FollowPath(points, objective);
            points[1] = Vector3.left * 100;
            enemy.Advance(3 / enemy.Runtime.MovementSpeed);
            Assert.That(Vector3.Distance(enemy.transform.position, new Vector3(2, 0, 1)), Is.LessThan(.001f));
            Assert.That(enemy.DistanceTravelled, Is.EqualTo(3).Within(.001f));
        }

        [Test]
        public void SlowChangesMovementAndExpires()
        {
            var enemy = Enemy();
            enemy.FollowPath(new[] { Vector3.zero, Vector3.forward * 100 }, objective);
            float speed = enemy.Runtime.MovementSpeed;
            enemy.Runtime.Effects.ApplySlow(enemy, .5f, 1);
            enemy.Advance(1);
            Assert.That(enemy.DistanceTravelled, Is.EqualTo(speed * .5f).Within(.001f));
            enemy.Runtime.Effects.Advance(1);
            Assert.That(enemy.Runtime.MovementSpeed, Is.EqualTo(speed).Within(.001f));
        }

        private GroundEnemySpawner Spawner(PlayerResources resources)
        {
            var go = new GameObject("Test spawner");
            objects.Add(go);
            var spawner = go.AddComponent<GroundEnemySpawner>();
            spawner.EnemyPrefabs = new[] { Prefab() };
            spawner.Objective = objective;
            var end = new GameObject("End");
            end.transform.SetParent(go.transform);
            end.transform.position = Vector3.forward * 100;
            spawner.Waypoints = new[] { go.transform, end.transform };
            spawner.SpawnInterval = 2;
            spawner.BindRewards(resources);
            return spawner;
        }

        [Test]
        public void TimerSpawnsOnlyRequestedCountAndRejectsConcurrentWaves()
        {
            var spawner = Spawner(new PlayerResources());
            Assert.That(spawner.BeginWave(0, 2), Is.True);
            Assert.That(spawner.BeginWave(0, 2), Is.False);
            spawner.Advance(.1f);
            Assert.That(spawner.ActiveCount, Is.EqualTo(1));
            spawner.Advance(1);
            Assert.That(spawner.ActiveCount, Is.EqualTo(1));
            spawner.GetComponentInChildren<GroundEnemy>().Advance(1);
            spawner.Advance(1);
            Assert.That(spawner.ActiveCount, Is.EqualTo(2));
            spawner.Advance(100);
            Assert.That(spawner.ActiveCount, Is.EqualTo(2));
            Assert.That(spawner.PendingCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator KillRewardsOnceAndCompletesWaveOnce()
        {
            var resources = new PlayerResources();
            var spawner = Spawner(resources);
            int completions = 0;
            spawner.WaveCompleted += () => completions++;
            spawner.BeginWave(0, 1);
            spawner.Advance(.1f);
            var enemy = spawner.GetComponentInChildren<GroundEnemy>();
            int reward = enemy.Runtime.MoneyReward;
            enemy.Runtime.TakeDamage(new DamageInfo(10000));
            enemy.Runtime.TakeDamage(new DamageInfo(10000));
            Assert.That(resources.Money, Is.EqualTo(reward));
            Assert.That(completions, Is.EqualTo(1));
            yield return null;
            Assert.That(spawner.ActiveCount, Is.Zero);
            Assert.That(completions, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LeakDamagesBaseOnceAndNeverRewards()
        {
            var resources = new PlayerResources();
            var spawner = Spawner(resources);
            spawner.BeginWave(0, 1);
            spawner.Advance(.1f);
            var enemy = spawner.GetComponentInChildren<GroundEnemy>();
            float before = objective.Health.CurrentHealth;
            enemy.Advance(100);
            float after = objective.Health.CurrentHealth;
            enemy.Advance(100);
            Assert.That(after, Is.LessThan(before));
            Assert.That(objective.Health.CurrentHealth, Is.EqualTo(after));
            Assert.That(resources.Money, Is.Zero);
            Assert.That(resources.Exp, Is.Zero);
            yield return null;
            Assert.That(spawner.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ClearingDoesNotAwardKillRewardsOrCompleteAWave()
        {
            var resources = new PlayerResources();
            var spawner = Spawner(resources);
            int completions = 0;
            spawner.WaveCompleted += () => completions++;
            spawner.BeginWave(0, 3);
            spawner.Advance(.1f);
            spawner.StopAndClear();
            yield return null;
            Assert.That(spawner.ActiveCount, Is.Zero);
            Assert.That(spawner.PendingCount, Is.Zero);
            Assert.That(resources.Money, Is.Zero);
            Assert.That(completions, Is.Zero);
        }

        [Test]
        public void InvalidRoutesAndMissingObjectiveDoNotSpawn()
        {
            var enemy = Enemy();
            Assert.Throws<ArgumentException>(() => enemy.FollowPath(new[] { Vector3.zero }, objective));
            var spawner = Spawner(new PlayerResources());
            spawner.Waypoints[1] = null;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
            spawner.Objective = null;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
            Assert.That(spawner.PendingCount, Is.Zero);
        }

        [Test]
        public void FatalLeakCancelsWaveInsteadOfCompletingIt()
        {
            var spawner = Spawner(new PlayerResources());
            int completions = 0;
            spawner.WaveCompleted += () => completions++;
            objective.Health.Initialize(1);
            Assert.That(spawner.BeginWave(0, 1), Is.True);
            spawner.Advance(.1f);
            spawner.GetComponentInChildren<GroundEnemy>().Advance(100);
            Assert.That(objective.Health.IsAlive, Is.False);
            Assert.That(completions, Is.Zero);
            Assert.That(spawner.Running, Is.False);
        }

        [Test]
        public void BlockedEntranceWaitsForSlowedEnemyToMove()
        {
            var spawner = Spawner(new PlayerResources());
            Assert.That(spawner.BeginWave(0, 2), Is.True);
            spawner.Advance(.1f);
            var first = spawner.GetComponentInChildren<GroundEnemy>();
            first.Runtime.Effects.ApplySlow(first, 1, 100);
            first.Advance(2);
            spawner.Advance(2);
            Assert.That(spawner.ActiveCount, Is.EqualTo(1));
            Assert.That(spawner.PendingCount, Is.EqualTo(1));
            first.Runtime.Effects.Clear();
            first.Advance(2);
            spawner.Advance(.1f);
            Assert.That(spawner.ActiveCount, Is.EqualTo(2));
        }

        [Test]
        public void DisabledSpawnerAndInvalidTimingCannotStartWave()
        {
            var spawner = Spawner(new PlayerResources());
            spawner.enabled = false;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
            spawner.enabled = true;
            spawner.SpawnInterval = float.NaN;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
            spawner.SpawnInterval = 0;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
        }

        [Test]
        public void DegenerateLaneCannotImmediatelyDamageBase()
        {
            var spawner = Spawner(new PlayerResources());
            spawner.Waypoints[1].position = spawner.Waypoints[0].position;
            Assert.That(spawner.BeginWave(0, 1), Is.False);
            Assert.That(spawner.Running, Is.False);
        }
    }
}
#endif
