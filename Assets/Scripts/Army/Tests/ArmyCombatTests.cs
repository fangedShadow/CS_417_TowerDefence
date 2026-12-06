#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerDefence.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using System;
using System.Linq;
using TowerDefence.Battlefield;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Reflection;
using TowerDefence.AirForce;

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
        public void MovementFollowsSnapshotRouteAndExpiresSlow()
        {
            var enemy = Enemy();
            var points = new[] { Vector3.zero, Vector3.right * 2, new Vector3(2, 0, 20) };
            enemy.FollowPath(points, objective);
            points[1] = Vector3.left * 100;
            enemy.Advance(3 / enemy.Runtime.MovementSpeed);
            Assert.That(Vector3.Distance(enemy.transform.position, new Vector3(2, 0, 1)), Is.LessThan(.001f));
            Assert.That(enemy.DistanceTravelled, Is.EqualTo(3).Within(.001f));
            enemy.FollowPath(new[] { Vector3.zero, Vector3.forward * 100 }, objective);
            float speed=enemy.Runtime.MovementSpeed;
            enemy.Runtime.Effects.ApplySlow(enemy,.5f,1);enemy.Advance(1);
            Assert.That(enemy.DistanceTravelled,Is.EqualTo(speed*.5f).Within(.001f));
            enemy.Runtime.Effects.Advance(1);Assert.That(enemy.Runtime.MovementSpeed,Is.EqualTo(speed).Within(.001f));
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
        public void InvalidRoutesObjectivesAndTimingCannotSpawn()
        {
            Assert.Throws<ArgumentException>(()=>Enemy().FollowPath(new[]{Vector3.zero},objective));
            var spawner=Spawner(new PlayerResources());var end=spawner.Waypoints[1];
            spawner.Waypoints[1]=null;Assert.That(spawner.BeginWave(0,1),Is.False);spawner.Waypoints[1]=end;
            spawner.Objective=null;Assert.That(spawner.BeginWave(0,1),Is.False);spawner.Objective=objective;
            spawner.enabled=false;Assert.That(spawner.BeginWave(0,1),Is.False);spawner.enabled=true;
            foreach(float interval in new[]{float.NaN,0}){spawner.SpawnInterval=interval;Assert.That(spawner.BeginWave(0,1),Is.False);}
            spawner.SpawnInterval=2;end.position=spawner.Waypoints[0].position;
            Assert.That(spawner.BeginWave(0,1),Is.False);Assert.That(spawner.Running,Is.False);Assert.That(spawner.PendingCount,Is.Zero);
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

    }

    public class ArmyWreckTests
    {
        private sealed class ActiveCombat:IProductionActivity {public bool ProductionActive=>true;}
        private Scene scene;
        private ArmyDefenseGame game;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArmyDefenseAssetsPath,new LoadSceneParameters(LoadSceneMode.Additive));
            scene=SceneManager.GetSceneByPath(ArmyDefenseAssetsPath);
            game=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            game.Tutorial.enabled=false;game.Tutorial.Hide();
            game.Session.Resources.AddMoney(10000);game.Session.Resources.AddExp(100);game.Session.Resources.AddUpgradePoints(20);
            yield return null;
        }
        const string ArmyDefenseAssetsPath="Assets/Scenes/Army/ArmyDefense.unity";
        [UnityTearDown] public IEnumerator Cleanup() {if(scene.IsValid()&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);}
        static void Kill(PlacedStructure tower)=>tower.Runtime.Health.TakeDamage(new DamageInfo(1000000));

        [UnityTest] public IEnumerator AllEightPrefabsPersistRepairResumeAndCanBeClearedWithoutRefund()
        {
            var activity=new ActiveCombat();
            for(int role=0;role<4;role++) for(int level=0;level<2;level++)
            {
                if(level==1)Assert.That(game.UpgradeBlueprint(role,out var upgradeReason),Is.True,upgradeReason);
                Assert.That(game.Build(role,0,out var reason),Is.True,reason);
                var placed=game.Construction.Selected; var tower=placed.Runtime;
                var cell=placed.Cell;
                Kill(placed);yield return null;
                Assert.That(placed!=null&&tower!=null,Is.True);
                Assert.That(placed.RecoverableWreck,Is.True);
                Assert.That(cell.Structure,Is.SameAs(placed));Assert.That(cell.Occupied,Is.True);
                Assert.That(tower.CanReceiveBuff,Is.False);
                var model=tower.transform.Find("LowPolyModel").GetComponentInChildren<MeshRenderer>();
                var tint=new MaterialPropertyBlock();model.GetPropertyBlock(tint);
                Assert.That(Vector4.Distance(tint.GetColor("_BaseColor"),new Color(.19f,.17f,.15f)),Is.LessThan(.001f));
                Physics.SyncTransforms();
                Assert.That(ArmyTargeting.Towers(tower.transform.position,5).Contains(tower),Is.False);
                var weapon=tower.GetComponent<ArmyWeapon>();
                EnemyRuntime enemy=null;
                if(weapon!=null)
                {
                    enemy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Army/Enemies/Infantry.prefab"),tower.transform.position+Vector3.forward*3,Quaternion.identity,game.ProjectileRoot).GetComponent<EnemyRuntime>();
                    weapon.Bind(activity,game.ProjectileRoot);
                    Assert.That(weapon.TryFire(enemy),Is.False);
                }
                var depot=tower.GetComponent<ArmySupplyDepot>();
                int money=game.Session.Resources.Money;
                if(depot!=null) {depot.Bind(game.Session.Resources,activity);depot.Advance(20);Assert.That(game.Session.Resources.Money,Is.EqualTo(money));}
                Assert.That(game.Repair(out reason),Is.True,reason);
                Assert.That(game.Session.Resources.Money,Is.EqualTo(money-tower.Stats.RepairCost));
                Assert.That(tower.CurrentHealth,Is.EqualTo(tower.Health.MaxHealth));
                Assert.That(placed.Alive&&tower.CanReceiveBuff,Is.True);
                model.GetPropertyBlock(tint);Assert.That(tint.GetColor("_BaseColor"),Is.EqualTo(Color.clear),"Repair restores the original model appearance.");
                if(weapon!=null) {weapon.Bind(activity,game.ProjectileRoot);Assert.That(weapon.TryFire(enemy),Is.True);Object.Destroy(enemy.gameObject);}
                if(depot!=null) {depot.Bind(game.Session.Resources,activity);money=game.Session.Resources.Money;depot.Advance(20);Assert.That(game.Session.Resources.Money,Is.GreaterThan(money));}
                Kill(placed);yield return null;
                Assert.That(placed.RecoverableWreck,Is.True,"A repaired tower must survive subsequent deaths as another wreck.");
                money=game.Session.Resources.Money;
                var workflow=game.GetComponent<ArmyWorkflow>();workflow.RequestSell();Assert.That(workflow.SalePending,Is.True);
                Assert.That(workflow.ConfirmSale(),Is.True);
                Assert.That(cell.Occupied,Is.False);
                Assert.That(game.Session.Resources.Money,Is.EqualTo(money));
                yield return null;
                Assert.That(placed==null,Is.True);
            }
        }
        [UnityTest] public IEnumerator FieldStationHealsSurvivorsButDoesNotReviveWrecks()
        {
            Assert.That(game.Build(2,0,out _),Is.True);
            var station=game.Construction.Selected.Runtime.GetComponent<ArmyFieldStation>();
            int nearby=Enumerable.Range(1,game.BuildPads.Length-1).OrderBy(i=>Vector3.Distance(station.transform.position,game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i])))).First();
            Assert.That(game.Build(1,nearby,out _),Is.True);var target=game.Construction.Selected;
            Assert.That(Vector3.Distance(station.transform.position,target.Runtime.transform.position),Is.LessThan(station.GetComponent<TowerRuntime>().SupportRange));
            station.Bind(new ActiveCombat());Physics.SyncTransforms();
            target.Runtime.Health.TakeDamage(new DamageInfo(50));float health=target.Runtime.CurrentHealth;
            station.Advance(2);Assert.That(target.Runtime.CurrentHealth,Is.GreaterThan(health));
            Kill(target);yield return null;
            station.Advance(2);Assert.That(target.Runtime.CurrentHealth,Is.Zero);
            Assert.That(target.RecoverableWreck,Is.True);
        }
    }

    public sealed class ArmyLootTests
    {
        [Test] public void SalvageWaitsAndAwardsExactlyOnce()
        {
            var go = new GameObject("Salvage test"); var loot = go.AddComponent<ArmyLoot>(); var resources = new PlayerResources();
            try
            {
                loot.Bind(resources, 12, 5); loot.Advance(.5f);
                Assert.That(resources.Money, Is.Zero);
                loot.Advance(.3f); loot.Advance(1);
                Assert.That(resources.Money, Is.EqualTo(12)); Assert.That(resources.Exp, Is.EqualTo(5));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }

    public sealed class ArmyStartMenuTests
    {
        PlayableNavyGame game;
        [UnitySetUp] public IEnumerator Setup(){Time.timeScale=1;yield return Load();}
        IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Main",LoadSceneMode.Single);yield return null;
            game=Object.FindAnyObjectByType<PlayableNavyGame>();Assert.That(game,Is.Not.Null);game.Achievements.enabled=false;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale=1;
            if(game!=null)game.Waves.StopWave();
            var loaded=SceneManager.GetActiveScene();var empty=SceneManager.CreateScene("FactionTestCleanup");SceneManager.SetActiveScene(empty);
            if(loaded.IsValid()&&loaded.isLoaded)yield return SceneManager.UnloadSceneAsync(loaded);
        }
        [UnityTest] public IEnumerator EveryFactionUsesSharedPanelsAndResources()
        {
            foreach(var faction in new[]{Faction.Army,Faction.Sky,Faction.Navy})
            {
                if(game.State!=NavyGameState.FactionSelection)yield return Load();
                var baseHealth=game.Base.SharedBase.Health;
                Assert.That(game.CanStartFaction(faction),Is.True);
                var cards=game.Panel.Tutorials.Current.GetComponent<FactionSelectionView>();
                (faction==Faction.Army?cards.Army:faction==Faction.Sky?cards.AirForce:cards.Navy).onClick.Invoke();
                Assert.That(game.Session.Resources.Money,Is.EqualTo(faction==Faction.Army?650:faction==Faction.Sky?300:1000));
                Assert.That(game.Session.Resources.UpgradePoints,Is.EqualTo(faction==Faction.Army?3:0));
                Assert.That(game.StartingFaction,Is.EqualTo(faction));Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo("Main"));
                Assert.That(game.ChooseStartingFaction(Faction.Navy),Is.False);
                Assert.That(Object.FindObjectsByType<GamePanelController>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
                Assert.That(Object.FindAnyObjectByType<ArmyCommandBoard>(),Is.Null);
                var air=Object.FindAnyObjectByType<AirGame>();Assert.That(air.Menu,Is.Null);Assert.That(air.Input,Is.Not.Null);Assert.That(air.Tutorials,Is.Not.Null);
                Assert.That(air.Resources,Is.SameAs(game.Session.Resources));Assert.That(air.Base.Health,Is.SameAs(baseHealth));
                AssertRegions(faction,false,false);
                Assert.That(ArmyUx.Controls,Does.Not.Contain("DESKTOP").And.Not.Contain("WASD").And.Not.Contain("mouse"));
                Assert.That(ArmyOnboarding.InstructionsAt(1),Does.Not.Contain("Esc").And.Not.Contain("click").And.Not.Contain(" R /"));
                var tower=Onboard(faction);
                if(faction==Faction.Army)Assert.That(tower.GetComponentsInChildren<GroundEnemyHealthBar>().Length,Is.Zero,"Only the shared health bar is active");
                Assert.That(tower.GetComponentsInChildren<HealthBarView>().Length,Is.EqualTo(1));
                game.Session.Resources.AddMoney(10000);game.Session.Resources.AddExp(1000);game.Session.Resources.AddUpgradePoints(100);
                var entry=tower.Definition;
                Assert.That(game.Construction.TryIndividualUpgrade(tower,out var reason),Is.True,reason);tower=game.Construction.Selected;
                if(faction==Faction.Army)Assert.That(tower.GetComponentsInChildren<GroundEnemyHealthBar>().Length,Is.Zero);
                tower.Runtime.Health.TakeDamage(new DamageInfo(10,DamageKind.Energy));
                game.Construction.Select(tower);game.Panel.Actions.Refresh();Assert.That(game.Panel.Actions.Stats.text,Does.Contain("Health"));
                Assert.That(game.Construction.TryRepair(tower,out reason),Is.True,reason);
                if(faction==Faction.Sky)Assert.That(game.Construction.TryGlobalUpgrade(entry,out reason),Is.False);else Assert.That(game.Construction.TryGlobalUpgrade(entry,out reason),Is.True,reason);
                game.Panel.ShowPhysicalPanel();game.Panel.Tutorials.Close();yield return new WaitForSecondsRealtime(.25f);Canvas.ForceUpdateCanvases();
                var back=(RectTransform)game.Panel.BackToCatalog.transform;
                Rect InActionSpace(RectTransform rect){var corners=new Vector3[4];rect.GetWorldCorners(corners);var a=game.Panel.Actions.transform.InverseTransformPoint(corners[0]);var b=game.Panel.Actions.transform.InverseTransformPoint(corners[2]);return Rect.MinMaxRect(a.x,a.y,b.x,b.y);}
                foreach(var action in new[]{game.Panel.Actions.Upgrade,game.Panel.Actions.Repair,game.Panel.Actions.Sell})Assert.That(InActionSpace(back).Overlaps(InActionSpace((RectTransform)action.transform)),Is.False,"Back to catalogue overlaps "+action.name);
                Assert.That(game.Panel.SettingsBoard,Is.Not.Null);
                Assert.That(game.Panel.ComfortMovement.transform.IsChildOf(game.Panel.SettingsBoard.transform),Is.True);
                Assert.That(game.Panel.ComfortDots.transform.IsChildOf(game.Panel.SettingsBoard.transform),Is.True);
                game.Panel.ShowPhysicalPanel();game.Panel.HandleOverviewButton();Assert.That(game.Panel.AchievementsOpen,Is.True);
                game.Panel.HandleOverviewButton();Assert.That(game.Panel.SettingsOpen&&!game.Panel.AchievementsOpen,Is.True);
                Assert.That(game.Panel.SettingsBoard.gameObject.activeInHierarchy,Is.True);
                var corners=new Vector3[4];var bounds=(RectTransform)game.Panel.PanelContent.transform;
                foreach(var control in game.Panel.SettingsBoard.GetComponentsInChildren<UnityEngine.UI.Selectable>())
                {
                    ((RectTransform)control.transform).GetWorldCorners(corners);
                    foreach(var corner in corners)Assert.That(bounds.rect.Contains(bounds.InverseTransformPoint(corner)),Is.True,control.name+" exceeds the panel bounds");
                }
                game.Panel.HandleOverviewButton();Assert.That(game.Panel.SettingsOpen||game.Panel.AchievementsOpen,Is.False);
                if(faction==Faction.Sky)
                {
                    var defense=Build(game.Session.Catalog.First(e=>e.Id=="Sky_aegis"));
                    game.Construction.Select(defense);game.Panel.Actions.Refresh();Assert.That(game.Panel.Actions.Stats.text,Does.Contain("Shield"));
                }
                yield return DrainWave(1);
                float before=baseHealth.CurrentHealth;
                var enemy=Object.Instantiate(air.Config.Enemies[0]).GetComponent<AirEnemy>();
                air.ReportBreach(enemy,10);Object.Destroy(enemy.gameObject);
                Assert.That(baseHealth.CurrentHealth,Is.EqualTo(before-10).Within(.01f));
                Assert.That(game.View.HealthWave.text,Does.Contain(baseHealth.CurrentHealth.ToString("0")));
                if(faction==Faction.Army)
                {
                    tower.Runtime.Health.TakeDamage(new DamageInfo(100000,DamageKind.Energy));
                    Assert.That(tower.RecoverableWreck,Is.True);game.Construction.Select(tower);game.Panel.ShowPhysicalPanel();
                    Assert.That(game.Panel.Actions.gameObject.activeInHierarchy,Is.True);Assert.That(game.Panel.Actions.Repair.interactable,Is.True);
                    Assert.That(game.Panel.Actions.Costs.text,Does.Contain("Sell refund: 0 Money"));
                    Assert.That(game.Construction.TryRepair(tower,out reason),Is.True,reason);Assert.That(tower.Alive,Is.True);
                }
                Assert.That(game.Construction.TrySell(tower,out reason),Is.True,reason);
                foreach(var other in new[]{Faction.Army,Faction.Navy,Faction.Sky}.Where(f=>f!=faction))
                {
                    var locked=game.Session.Catalog.First(e=>e.Faction==other);
                    Assert.That(game.Construction.State(locked,out _),Is.EqualTo(CatalogState.Locked));
                }
            }
        }
        [UnityTest] public IEnumerator UnlocksOpenRegionsAndTowersInEveryOrder()
        {
            foreach(var start in new[]{Faction.Army,Faction.Sky,Faction.Navy})
            foreach(var second in new[]{Faction.Army,Faction.Sky,Faction.Navy}.Where(f=>f!=start))
            {
                if(game.State!=NavyGameState.FactionSelection)yield return Load();
                Assert.That(game.ChooseStartingFaction(start),Is.True);Onboard(start,false);game.Achievements.enabled=true;yield return null;
                var goals=game.Achievements;Assert.That(goals.Entries.Count(e=>e.Assigned),Is.EqualTo(5));Assert.That(goals.Entries.Take(5).All(e=>e.Faction==start),Is.True);
                game.Session.Resources.AddMoney(100000);game.Session.Resources.AddExp(1000);game.Session.Resources.AddUpgradePoints(100);
                yield return DrainWave(10);
                Assert.That(game.State,Is.EqualTo(NavyGameState.FactionUnlock));
                Assert.That(game.ChooseRegionUnlock(start),Is.False);Assert.That(game.ChooseRegionUnlock(second),Is.True);Assert.That(game.ChooseRegionUnlock(second),Is.False);
                yield return null;Assert.That(goals.Entries.Count(e=>e.Assigned),Is.EqualTo(7));Assert.That(goals.Entries.Skip(5).Take(2).All(e=>e.Faction==second),Is.True);Assert.That(goals.Entries[7].Assigned,Is.False);
                Assert.That(game.Session.ActivationOrder,Is.EqualTo(new[]{start,second}));
                Assert.That(game.Session.FactionActive(second),Is.True);AssertRegions(start,second==Faction.Army,second==Faction.Sky,second==Faction.Navy);
                var entry=game.Session.Catalog.First(e=>e.Faction==second&&!e.IsFoundation);
                Assert.That(game.Construction.State(entry,out var reason),Is.EqualTo(CatalogState.Available),reason);
                var built=Build(entry);
                Assert.That(built.Runtime.Faction,Is.EqualTo(second));
                yield return DrainWave(20);
                Assert.That(game.State,Is.EqualTo(NavyGameState.FactionUnlock));
                yield return null;var last=new[]{Faction.Army,Faction.Sky,Faction.Navy}.Single(f=>f!=start&&f!=second);
                Assert.That(goals.Entries[7].Assigned,Is.True);Assert.That(goals.Entries[7].Faction,Is.EqualTo(last));Assert.That(goals.Entries.GroupBy(e=>e.Faction).Select(g=>g.Count()),Is.EquivalentTo(new[]{5,2,1}));
                foreach(var f in new[]{Faction.Army,Faction.Sky,Faction.Navy})Assert.That(game.Session.FactionActive(f),Is.True);
                foreach(var region in game.Regions.Regions)Assert.That(game.Regions.IsUnlocked(region.Id),Is.True);
                game.Panel.Tutorials.Current.Next.onClick.Invoke();Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));
                foreach(var e in game.Session.Catalog)Assert.That(game.Construction.State(e,out reason),Is.EqualTo(CatalogState.Available),e.name+": "+reason);
                game.Panel.ShowPhysicalPanel();game.Panel.SetAchievements(true);game.Panel.Tutorials.Close();yield return new WaitForSecondsRealtime(.2f);Canvas.ForceUpdateCanvases();
                foreach(var row in game.Panel.AchievementBoard.Rows){row.ForceMeshUpdate();Assert.That(row.isTextOverflowing,Is.False,"Clipped achievement: "+row.text);}
                Assert.That(game.Session.Combat.ActiveCount,Is.Zero);
                var army=game.Session.Catalog.First(e=>e.Faction==Faction.Army&&!e.IsFoundation);var oldSites=Object.FindAnyObjectByType<TowerDefence.Campaign.FactionCampaign>().ArmyBuildSites;
                foreach(var region in new[]{BattlefieldRegion.LeftLand,BattlefieldRegion.CenterLand,BattlefieldRegion.RightLand})
                {
                    var cell=game.Construction.Grid.Cells.FirstOrDefault(c=>!oldSites.Contains(c.Definition.Coordinates)&&game.Regions.At(game.Construction.Grid.World(c))==region&&game.Construction.Validate(army,c,out _));
                    Assert.That(cell,Is.Not.Null,"Army can build away from old marked pads in "+region);
                }

            }
        }
        [UnityTest] public IEnumerator SharedSettingsControlAudioReadabilityAndComfort()
        {
            Assert.That(game.ChooseStartingFaction(Faction.Army),Is.True);Onboard(Faction.Army);
            var board=game.Panel.SettingsBoard;game.Panel.ShowPhysicalPanel();game.Panel.SetSettings(true);
            float combat=SharedAudioVolume.Combat,alerts=SharedAudioVolume.Alerts,height=board.SeatedHeight.value,scale=board.TextSize.value;
            bool contrast=board.HighContrast,plain=board.SimpleText;
            var rig=game.Panel.Interaction.PhysicalCamera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();var position=rig.transform.position;
            var audioObject=new GameObject("Settings audio test");var audio=audioObject.AddComponent<AudioSource>();
            try
            {
                SharedAudioVolume.Apply(audio,false,.5f);board.CombatVolume.value=.25f;Assert.That(audio.volume,Is.EqualTo(.125f).Within(.001f));
                SharedAudioVolume.Apply(audio,true,.5f);board.AlertVolume.value=.5f;Assert.That(audio.volume,Is.EqualTo(.25f).Within(.001f));
                board.SetHeight(.3f);Assert.That(rig.transform.position,Is.EqualTo(position),"Seated offset must not lift the grounded capsule");
                var label=board.Contrast.GetComponentInChildren<TMPro.TMP_Text>();float normal=label.fontSize;
                board.SetTextScale(1.2f);Assert.That(label.fontSize,Is.GreaterThan(normal));
                board.SetPlainFont(true);Assert.That(label.font,Is.SameAs(board.SimpleFont));board.SetContrast(true);Assert.That(board.HighContrast,Is.True);
                var comfort=rig.GetComponent<ComfortLocomotion>();bool blink=comfort.SkipMovement,dots=comfort.MotionDots;
                game.Panel.ComfortMovement.onClick.Invoke();Assert.That(comfort.SkipMovement,Is.EqualTo(!blink));game.Panel.ComfortMovement.onClick.Invoke();
                game.Panel.ComfortDots.onClick.Invoke();Assert.That(comfort.MotionDots,Is.EqualTo(!dots));game.Panel.ComfortDots.onClick.Invoke();
                game.Panel.ToggleVisible();yield return new WaitForSecondsRealtime(.2f);Assert.That(game.Panel.ManagementVisible||game.Panel.SettingsOpen,Is.False);
            }
            finally
            {
                SharedAudioVolume.Set(false,combat);SharedAudioVolume.Set(true,alerts);board.SetHeight(height);board.SetTextScale(scale);board.SetContrast(contrast);board.SetPlainFont(plain);Object.Destroy(audioObject);
            }
        }
        [UnityTest] public IEnumerator OriginalSkyGridEconomyAndContextLessons()
        {
            Assert.That(game.ChooseStartingFaction(Faction.Sky),Is.True);yield return null;
            Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation),"Air Force retains optional event-driven tips");
            var air=AirGame.Instance;var welcome=game.Panel.Tutorials.Current;
            Assert.That(welcome.Title.text,Does.Contain("Air Commander"));Assert.That(welcome.Body.text,Does.Contain("air layer"));
            game.Panel.TutorialHelp.onClick.Invoke();Assert.That(game.Panel.Tutorials.HelpOpen,Is.True);Assert.That(game.Panel.Tutorials.Current.Body.text.Length,Is.GreaterThan(50));
            game.Panel.Tutorials.Current.Close.onClick.Invoke();Assert.That(game.Panel.Tutorials.Current,Is.SameAs(welcome));
            var entry=game.Session.Catalog.First(e=>e.Id=="Sky_gunship");game.Panel.BeginConstruction(entry);
            var native=game.Session.NativeConstruction;
            var point=native.Sites.First(p=>game.Regions.At(p)==BattlefieldRegion.Ocean&&native.ValidSite(p));
            var ray=new Ray(point-new Vector3(0,8,8),new Vector3(0,8,8).normalized);
            game.Panel.Interaction.HandleRay(ray,false);Assert.That(air.Preview.Hovered,Is.SameAs(air.Grid.CellAt(point)));Assert.That(game.Panel.Preview.Ghost.transform.position,Is.EqualTo(point));
            game.Panel.Interaction.HandleRay(ray,true);var placed=game.Construction.Selected;var tower=placed.Runtime.GetComponent<AirTower>();
            for(int tip=0;tip<4;tip++)game.Panel.Tutorials.Current.Next.onClick.Invoke();
            Assert.That(air.Tutorials.Seen.Contains("placing")&&air.Tutorials.Seen.Contains("first_tower"),Is.True);
            Assert.That(tower.Cell,Is.SameAs(air.Grid.CellAt(point)));Assert.That(tower.Cell.Tower,Is.SameAs(tower));Assert.That(placed.Cell,Is.Null);Assert.That(placed.transform.position.y,Is.EqualTo(air.Config.SkyHeight));
            Assert.That(game.Construction.IndividualUpgradeReason(placed,out _),Is.False);game.Session.Resources.AddExp(40);game.Session.Resources.AddMoney(1000);game.Session.Resources.AddUpgradePoints(10);
            int points=game.Session.Resources.UpgradePoints,money=game.Session.Resources.Money,cost=tower.Stats.UpgradeCost;
            placed.Runtime.Health.TakeDamage(new DamageInfo(placed.Runtime.Health.MaxHealth*.5f,DamageKind.Energy));
            Assert.That(game.Construction.TryIndividualUpgrade(placed,out var reason),Is.True,reason);placed=game.Construction.Selected;tower=placed.Runtime.GetComponent<AirTower>();
            Assert.That(tower.Level,Is.EqualTo(2));Assert.That(tower.Cell.Tower,Is.SameAs(tower));Assert.That(placed.Runtime.CurrentHealth/placed.Runtime.Health.MaxHealth,Is.EqualTo(.5f).Within(.001f));
            Assert.That(game.Session.Resources.Money,Is.EqualTo(money-cost));Assert.That(game.Session.Resources.UpgradePoints,Is.EqualTo(points),"Original air upgrades cost money and require EXP");
            game.Panel.Actions.Refresh();Assert.That(game.Panel.Actions.TargetPriority.gameObject.activeSelf,Is.True);game.Panel.Actions.TargetPriority.onClick.Invoke();Assert.That(tower.TargetMode,Is.EqualTo(AirTargetMode.Last));
            Assert.That(game.Waves.PreviewWave(1),Does.Contain("Scout Drone ×5"));
            Assert.That(game.StartNextWave(),Is.True);Assert.That(game.Construction.TrySell(placed,out reason),Is.False);Assert.That(reason,Does.Contain("between waves"));game.Waves.StopWave();
        }
        [UnityTest] public IEnumerator LandGateHelpAndTowerCardsWorkForArmyAndAir()
        {
            foreach(var faction in new[]{Faction.Army,Faction.Sky})
            {
                if(game.State!=NavyGameState.FactionSelection)yield return Load();
                Assert.That(game.ChooseStartingFaction(faction),Is.True);yield return null;
                Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t=>t.name=="NorthGateTower"),Is.False);
                var rig=game.Panel.Interaction.PhysicalCamera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();var body=rig.GetComponent<CharacterController>();
                body.enabled=false;rig.transform.position=new Vector3(0,.6f,-5);body.enabled=true;
                float side=faction==Faction.Army?-1:1;
                foreach(var goal in new[]{new Vector3(0,0,-1),new Vector3(side*6,0,-2),new Vector3(side*8,0,-1),new Vector3(side*14,0,2),new Vector3(side*20,0,5)})
                {
                    for(int step=0;step<220;step++){var delta=goal-rig.transform.position;delta.y=0;if(delta.magnitude<.3f)break;body.Move(delta.normalized*.07f-Vector3.up*.04f);yield return null;}
                    var gap=goal-rig.transform.position;gap.y=0;Assert.That(gap.magnitude,Is.LessThan(.4f),"Blocked route for "+faction+" toward "+goal+" at "+rig.transform.position+" nearby: "+string.Join("; ",Physics.OverlapSphere(rig.transform.position+Vector3.up,.9f).Where(c=>c.gameObject.layer!=8).Select(c=>c.name+" "+c.bounds)));
                }
                Assert.That(game.Regions.At(rig.transform.position),Is.EqualTo(faction==Faction.Army?BattlefieldRegion.LeftLand:BattlefieldRegion.RightLand));
                var original=game.Panel.Tutorials.Current;game.Panel.TutorialHelp.onClick.Invoke();Assert.That(game.Panel.Tutorials.HelpOpen,Is.True);Assert.That(game.Panel.Tutorials.Current.Body.text.Length,Is.GreaterThan(50));game.Panel.Tutorials.Current.Close.onClick.Invoke();Assert.That(game.Panel.Tutorials.Current,Is.SameAs(original));
                Onboard(faction);AirGame.Instance.Tutorials.Enabled=false;game.Panel.Tutorials.ReleaseGameControl();game.Construction.Select(null);game.Panel.ShowPhysicalPanel(true);yield return new WaitForSecondsRealtime(.2f);
                foreach(var row in game.Panel.ConstructionRows.GetComponentsInChildren<CatalogEntryView>()){Assert.That(row.Title.text,Is.Not.Empty);Assert.That(row.Title.gameObject.activeInHierarchy,Is.True);Assert.That(row.Thumbnail.sprite,Is.Not.Null);Assert.That(row.Thumbnail.enabled,Is.True);}
                Assert.That(game.View.Incoming.text,Does.Contain("×"));
            }
        }
        PlacedStructure Onboard(Faction faction,bool choose=false)
        {
            if(choose)Assert.That(game.ChooseStartingFaction(faction),Is.True);
            if(faction==Faction.Sky){Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));return Build(game.Session.Catalog.First(e=>e.Id=="Sky_gunship"));}
            PlacedStructure tower=null;int safety=0;
            var army=Object.FindObjectsByType<ArmyOnboarding>(FindObjectsSortMode.None).FirstOrDefault(t=>t.CampaignConstruction!=null);
            while(game.State==NavyGameState.Tutorial&&safety++<30)
            {
                if(faction==Faction.Army)
                {
                    if(army.RequiresBuild)
                    {
                        var entry=game.Session.Catalog.First(e=>e.Id=="Army_Bunker");
                        var existing=game.Construction.Structures.Where(t=>t.Alive&&t.Runtime.GetComponent<ArmyWeapon>()!=null).Select(t=>army.CampaignRoadFor(t.transform.position)).ToArray();
                        var cell=game.Construction.Grid.Cells.FirstOrDefault(c=>game.Construction.Validate(entry,c,out _)&&!existing.Contains(army.CampaignRoadFor(game.Construction.Grid.World(c))));
                        Assert.That(cell,Is.Not.Null,"Original Army lesson needs a valid site by each road");
                        Assert.That(game.Construction.TryBuild(entry,cell,Quaternion.identity,out var reason),Is.True,reason);tower=game.Construction.Selected;
                    }
                    else Assert.That(game.Tutorial.Next(),Is.True);
                }
                else
                {
                    var task=game.Settings.Tutorial[game.Tutorial.StepIndex].Task;
                    if(task==TutorialTask.Explanation)Assert.That(game.Tutorial.Next(),Is.True);
                    else {var entry=game.Session.Catalog.First(e=>e.Faction==faction&&e.Kind==(task==TutorialTask.Foundation?TowerKind.Foundation:TowerKind.Turret));var built=Build(entry);if(!entry.IsFoundation)tower=built;}
                }
            }
            Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));Assert.That(tower,Is.Not.Null);return tower;
        }
        PlacedStructure Build(ConstructionDefinition entry)
        {
            if(game.Construction.Native(entry))
            {
                game.Panel.BeginConstruction(entry);var native=game.Session.NativeConstruction;
                var point=native.Sites.First(p=>native.ValidSite(p));native.Hover(point);
                Assert.That(game.Panel.Preview.Confirm(),Is.True);return game.Construction.Selected;
            }
            if(entry.RequiresFoundation&&!game.Construction.Grid.Cells.Any(c=>game.Construction.Validate(entry,c,out _)))
                Build(game.Session.Catalog.First(e=>e.Faction==Faction.Navy&&e.IsFoundation));
            var cell=game.Construction.Grid.Cells.FirstOrDefault(c=>game.Construction.Validate(entry,c,out _));
            Assert.That(cell,Is.Not.Null,"No valid site for "+entry.DisplayName);
            Assert.That(game.Construction.TryBuild(entry,cell,Quaternion.identity,out var reason),Is.True,reason);
            return entry.IsFoundation?cell.Foundation:cell.Structure;
        }
        void AssertRegions(Faction start,bool army,bool sky,bool navy=false)
        {
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.Ocean),Is.EqualTo(start==Faction.Navy||navy));
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.LeftLand),Is.EqualTo(start==Faction.Army||army));
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.RightLand),Is.EqualTo(start==Faction.Sky||sky));
            foreach(var r in game.Regions.Regions)
            {
                bool locked=!game.Regions.IsUnlocked(r.Id);
                if(r.LockedBarrier!=null)Assert.That(r.LockedBarrier.activeSelf,Is.EqualTo(locked));
                if(r.LockedOverlay!=null)Assert.That(r.LockedOverlay.activeSelf,Is.EqualTo(locked));
            }
        }
        IEnumerator DrainWave(int wave)
        {
            // Begin just before the milestone so every choice can be tested without a 20-wave recording.
            typeof(NavyWaveManager).GetField("<CurrentWave>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(game.Waves,wave-1);
            float pause=game.Settings.WaveCompletionPause;game.Settings.WaveCompletionPause=0;Time.timeScale=20;
            Assert.That(game.StartNextWave(),Is.True);float until=Time.realtimeSinceStartup+20;
            while((game.State==NavyGameState.WaveActive||game.State==NavyGameState.WaveCompleted)&&Time.realtimeSinceStartup<until)
            {
                foreach(var enemy in game.Waves.AllEnemies.ToArray())if(enemy!=null)enemy.TakeDamage(new DamageInfo(100000,DamageKind.Energy));
                yield return null;
            }
            Time.timeScale=1;game.Settings.WaveCompletionPause=pause;
            Assert.That(game.Waves.Running,Is.False);Assert.That(game.Waves.ActiveCount,Is.Zero);
        }
    }
}
#endif
