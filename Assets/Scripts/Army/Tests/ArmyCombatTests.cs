#if UNITY_EDITOR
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
    public sealed class ArmyCombatTests
    {
        private sealed class Activity : IProductionActivity { public bool Active; public bool ProductionActive => Active; }
        private readonly List<GameObject> objects = new List<GameObject>();
        private static readonly Vector3 Origin = new Vector3(1000, 0, 1000);
        private GameObject Actor(string path, Vector3 offset = default)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Army/" + path + ".prefab");
            Assert.That(prefab, Is.Not.Null, path);
            var go = Object.Instantiate(prefab, Origin + offset, Quaternion.identity);
            objects.Add(go);
            return go;
        }
        [TearDown] public void Cleanup()
        {
            foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
            objects.Clear();
        }
        [Test] public void BunkerRoundDamagesAndSlowsOnceWithoutFriendlyFire()
        {
            var tower = Actor("Towers/Bunker_L1").GetComponent<TowerRuntime>();
            var enemy = Actor("Enemies/Infantry", Vector3.forward * 3).GetComponent<EnemyRuntime>();
            var shot = Actor("Projectiles/BunkerRound").GetComponent<ArmyRound>();
            shot.Launch(tower, enemy);
            Assert.That(shot.TryHit(tower.GetComponent<Collider>()), Is.False);
            float before = enemy.CurrentHealth;
            Assert.That(shot.TryHit(enemy.GetComponent<Collider>()), Is.True);
            Assert.That(enemy.CurrentHealth, Is.LessThan(before));
            Assert.That(enemy.Effects.SpeedMultiplier, Is.LessThan(1));
            float after = enemy.CurrentHealth;
            Assert.That(shot.TryHit(enemy.GetComponent<Collider>()), Is.False);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(after));
        }
        [Test] public void ArtillerySplashHitsNearbyGroundEnemiesOnce()
        {
            var tower = Actor("Towers/Artillery_L1").GetComponent<TowerRuntime>();
            var first = Actor("Enemies/Infantry", Vector3.forward * 4).GetComponent<EnemyRuntime>();
            var second = Actor("Enemies/Infantry", new Vector3(2, 0, 4)).GetComponent<EnemyRuntime>();
            var distant = Actor("Enemies/Infantry", Vector3.forward * 20).GetComponent<EnemyRuntime>();
            Physics.SyncTransforms();
            var shot = Actor("Projectiles/ArtilleryShell").GetComponent<ArmyShell>();
            shot.Launch(tower, first);
            shot.TryHit(first.GetComponent<Collider>());
            Assert.That(first.CurrentHealth, Is.EqualTo(55).Within(.01f));
            Assert.That(second.CurrentHealth, Is.EqualTo(55).Within(.01f));
            Assert.That(distant.CurrentHealth, Is.EqualTo(100));
            Assert.That(tower.CurrentHealth, Is.EqualTo(tower.Health.MaxHealth));
        }
        [Test] public void EnemyRoundDamagesArmyTowerButCannotHitAnEnemy()
        {
            var tower = Actor("Towers/Bunker_L1").GetComponent<TowerRuntime>();
            var enemy = Actor("Enemies/Infantry", Vector3.forward * 3).GetComponent<EnemyRuntime>();
            var shot = Actor("Projectiles/EnemyRound").GetComponent<GroundEnemyRound>();
            shot.Launch(enemy, tower);
            Assert.That(shot.TryHit(enemy.GetComponent<Collider>()), Is.False);
            float before = tower.CurrentHealth;
            Assert.That(shot.TryHit(tower.GetComponent<Collider>()), Is.True);
            Assert.That(tower.CurrentHealth, Is.LessThan(before));
        }
        [Test] public void LevelTwoArtilleryAppliesRealDamageOverTimeAfterImpact()
        {
            var tower = Actor("Towers/Artillery_L2").GetComponent<TowerRuntime>();
            var enemy = Actor("Enemies/ArmoredVehicle", Vector3.forward * 4).GetComponent<EnemyRuntime>();
            var shot = Actor("Projectiles/ArtilleryShell").GetComponent<ArmyShell>();
            shot.Launch(tower, enemy); shot.TryHit(enemy.GetComponent<Collider>());
            float afterImpact = enemy.CurrentHealth;
            Assert.That(enemy.Effects.PoisonRemaining, Is.GreaterThan(0));
            enemy.Effects.Advance(1.1f);
            Assert.That(enemy.CurrentHealth, Is.LessThan(afterImpact));
        }
        [TestCase("Artillery")]
        [TestCase("SupplyDepot")]
        public void FieldStationAlsoRepairsOtherNeighborRoles(string role)
        {
            var station = Actor("Towers/FieldStation_L1").GetComponent<ArmyFieldStation>();
            var target = Actor("Towers/" + role + "_L1", Vector3.forward * 3).GetComponent<TowerRuntime>();
            target.Health.TakeDamage(new DamageInfo(100)); Physics.SyncTransforms();
            station.Bind(new Activity { Active = true }); float before = target.CurrentHealth;
            station.Advance(2);
            Assert.That(target.CurrentHealth, Is.GreaterThan(before));
            Assert.That(station.MedicalSupplies, Is.LessThan(40));
        }
        [Test] public void DepotAlsoExchangesStockForArtilleryCooldown()
        {
            var depot = Actor("Towers/SupplyDepot_L1").GetComponent<ArmySupplyDepot>();
            var target = Actor("Towers/Artillery_L1", Vector3.forward * 3).GetComponent<TowerRuntime>();
            depot.Bind(new PlayerResources(), new Activity { Active = true }); target.FireCooldown = 2; Physics.SyncTransforms();
            depot.Advance(.1f);
            Assert.That(target.FireCooldown, Is.LessThan(2)); Assert.That(depot.SupplyAmount, Is.LessThan(20));
        }
        [Test] public void FieldStationSpendsSuppliesToHealNeighborAndPausesWithGame()
        {
            var station = Actor("Towers/FieldStation_L1").GetComponent<ArmyFieldStation>();
            var tower = Actor("Towers/Bunker_L1", Vector3.forward * 3).GetComponent<TowerRuntime>();
            tower.Health.TakeDamage(new DamageInfo(100));
            Physics.SyncTransforms();
            var activity = new Activity(); station.Bind(activity);
            float before = tower.CurrentHealth;
            station.Advance(2);
            Assert.That(tower.CurrentHealth, Is.EqualTo(before));
            activity.Active = true;
            station.Advance(2);
            Assert.That(tower.CurrentHealth, Is.GreaterThan(before));
            Assert.That(station.MedicalSupplies, Is.LessThan(40));
        }
        [Test] public void DepotProducesOnlyDuringWaveAndTransfersStockToWeapons()
        {
            var depot = Actor("Towers/SupplyDepot_L1").GetComponent<ArmySupplyDepot>();
            var tower = Actor("Towers/Bunker_L1", Vector3.forward * 3).GetComponent<TowerRuntime>();
            var money = new PlayerResources(); var activity = new Activity(); depot.Bind(money, activity);
            Physics.SyncTransforms();
            depot.Advance(10);
            Assert.That(money.Money, Is.Zero);
            activity.Active = true; tower.FireCooldown = 2;
            depot.Advance(8);
            Assert.That(money.Money, Is.EqualTo(20));
            Assert.That(tower.FireCooldown, Is.LessThan(2));
            Assert.That(depot.SupplyAmount, Is.EqualTo(23));
        }
        [UnityTest] public IEnumerator GroundEnemiesActuallyReturnFireAtDefenses()
        {
            var tower = Actor("Towers/Bunker_L1", Vector3.right * 3).GetComponent<TowerRuntime>();
            tower.GetComponent<ArmyWeapon>().Bind(new Activity(), null);
            var enemy = Actor("Enemies/Infantry").GetComponent<GroundEnemy>();
            var baseObject = new GameObject("Test base"); objects.Add(baseObject);
            var objective = baseObject.AddComponent<CenterBase>();
            enemy.FollowPath(new[] { Origin, Origin + Vector3.forward * 100 }, objective);
            enemy.GetComponent<GroundEnemyAttack>().Bind(new Activity { Active = true }, enemy.transform);
            float before = tower.CurrentHealth;
            float deadline = Time.realtimeSinceStartup + 3;
            while (tower.CurrentHealth == before && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(tower.CurrentHealth, Is.LessThan(before));
        }
    }
}
#endif
