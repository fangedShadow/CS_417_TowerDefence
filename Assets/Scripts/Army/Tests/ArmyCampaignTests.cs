#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefence.Army.Tests
{
    public sealed class ArmyCampaignTests
    {
        private Scene scene;
        private ArmyDefenseGame game;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Army/ArmyDefense.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Army/ArmyDefense.unity");
            game = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            game.Tutorial.enabled = false; game.Tutorial.Hide();
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (SceneManager.sceneCount == 1) SceneManager.SetActiveScene(SceneManager.CreateScene("ArmyCampaignCleanup"));
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest] public IEnumerator BothRoadsSpawnAndWaveWaitsForBothToFinish()
        {
            Assert.That(game.RightSpawner, Is.Not.Null);
            Assert.That(Vector3.Distance(game.Spawner.Waypoints[0].position, game.RightSpawner.Waypoints[0].position), Is.GreaterThan(5));
            Assert.That(game.StartNextWave(), Is.True);
            game.Spawner.Advance(.1f); game.RightSpawner.Advance(.1f);
            Assert.That(game.Spawner.ActiveCount, Is.GreaterThan(0)); Assert.That(game.RightSpawner.ActiveCount, Is.GreaterThan(0));
            ClearLane(game.Spawner);
            Assert.That(game.WaveActive, Is.True, "Finishing the left road must not finish the right road.");
            ClearLane(game.RightSpawner);
            Assert.That(game.CompletedWaves, Is.EqualTo(1)); Assert.That(game.WaveActive, Is.False);
            yield return null;
        }
        [UnityTest] public IEnumerator NavyChoiceUnlocksOceanAtTenAndSkyAtTwenty() { yield return CheckUnlocks(Faction.Navy, Faction.Sky); }
        [UnityTest] public IEnumerator SkyChoiceUnlocksRightLandAtTenAndNavyAtTwenty() { yield return CheckUnlocks(Faction.Sky, Faction.Navy); }
        private IEnumerator CheckUnlocks(Faction first, Faction final)
        {
            Assert.That(game.Campaign, Is.True); Assert.That(game.FactionsUnlocked, Is.EqualTo(1));
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.Ocean), Is.False);
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.RightLand), Is.False);
            foreach (var region in game.Regions.Regions.Where(r => r.Id == BattlefieldRegion.Ocean || r.Id == BattlefieldRegion.RightLand))
            { Assert.That(region.LockedOverlay, Is.Not.Null); Assert.That(region.LockedOverlay.activeInHierarchy, Is.True); }
            Assert.That(game.ChooseFactionUnlock(first), Is.False);
            for (int wave = 1; wave <= 20; wave++)
            {
                Assert.That(game.StartNextWave(), Is.True, "Wave " + wave);
                ClearLane(game.Spawner); ClearLane(game.RightSpawner);
                Assert.That(game.CompletedWaves, Is.EqualTo(wave));
                if (wave == 10)
                {
                    Assert.That(game.AwaitingFactionChoice, Is.True); Assert.That(game.StartNextWave(), Is.False);
                    int money = game.Session.Resources.Money;
                    Assert.That(game.Build(0, 0, out _), Is.False); Assert.That(game.Session.Resources.Money, Is.EqualTo(money));
                    Assert.That(game.ChooseFactionUnlock(Faction.Army), Is.False);
                    Assert.That(game.ChooseFactionUnlock(first), Is.True);
                    Assert.That(game.ChooseFactionUnlock(first), Is.False);
                    Assert.That(game.Session.FactionActive(first), Is.True); Assert.That(game.Session.FactionActive(final), Is.False);
                    Assert.That(game.Regions.IsUnlocked(first == Faction.Navy ? BattlefieldRegion.Ocean : BattlefieldRegion.RightLand), Is.True);
                }
                if (wave == 20)
                {
                    Assert.That(game.AwaitingFinalUnlock, Is.True); Assert.That(game.FinalFaction, Is.EqualTo(final));
                    Assert.That(game.FactionsUnlocked, Is.EqualTo(3)); Assert.That(game.StartNextWave(), Is.False);
                    game.ConfirmFinalUnlock(); Assert.That(game.CanManage, Is.True);
                    Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.Ocean), Is.True);
                    Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.RightLand), Is.True);
                }
                yield return null;
            }
            Assert.That(game.Victory, Is.False, "The Army campaign continues like Navy's campaign.");
            Assert.That(game.StartNextWave(), Is.True);
        }
        internal static void ClearLane(GroundEnemySpawner lane)
        {
            int limit = 200;
            while (lane.Running && limit-- > 0)
            {
                lane.Advance(100);
                foreach (var enemy in lane.GetComponentsInChildren<GroundEnemy>())
                    if (enemy.Runtime.IsAlive) enemy.Runtime.Health.TakeDamage(new DamageInfo(100000));
            }
            Assert.That(limit, Is.GreaterThan(0), "Configured lane must be completable.");
        }
        [UnityTest] public IEnumerator RestartResetsBothRoadsResourcesAndFactionUnlocks()
        {
            for (int i = 0; i < 10; i++)
            {
                Assert.That(game.StartNextWave(), Is.True); ClearLane(game.Spawner); ClearLane(game.RightSpawner); yield return null;
            }
            Assert.That(game.ChooseFactionUnlock(Faction.Navy), Is.True);
            Assert.That(game.Build(0, 0, out var reason), Is.True, reason);
            game.Spawner.Objective.Health.TakeDamage(new DamageInfo(50));
            var old = game;
            game.Restart();
            float deadline = Time.realtimeSinceStartup + 15;
            while (old != null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Army/ArmyDefense.unity");
            game = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            Assert.That(game.CompletedWaves, Is.Zero); Assert.That(game.FactionsUnlocked, Is.EqualTo(1));
            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.Ocean), Is.False);
            Assert.That(game.ActiveCount + game.PendingCount, Is.Zero);
            Assert.That(game.Session.Resources.Money, Is.EqualTo(game.Session.ResourceConfig.InitialMoney));
            Assert.That(game.Construction.StructureRoot.GetComponentsInChildren<PlacedStructure>(), Is.Empty);
            Assert.That(game.Spawner.Objective.Health.CurrentHealth, Is.EqualTo(game.Spawner.Objective.Health.MaxHealth));
        }
        [UnityTest] public IEnumerator SitesUseSmallCornersAndDisappearUnderBuiltTowers()
        {
            var pad = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyBuildPad>()).Single(p => p.Index == 0);
            Assert.That(pad.GetComponent<Renderer>().enabled, Is.False);
            Assert.That(pad.GetComponentsInChildren<Renderer>().Length, Is.EqualTo(2));
            Assert.That(game.Build(0, 0, out var reason), Is.True, reason); yield return null;
            Assert.That(pad.GetComponentsInChildren<Renderer>().Any(r => r.enabled), Is.False);
            Assert.That(game.Sell(out reason), Is.True, reason); yield return null;
            Assert.That(pad.GetComponentsInChildren<Renderer>().Count(r => r.enabled), Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator BalancedArmyDefensesCanReachBothCampaignUnlocks()
        {
            float scale = Time.timeScale;
            var left = game.Spawner.Waypoints[game.Spawner.Waypoints.Length / 2].position;
            var right = game.RightSpawner.Waypoints[game.RightSpawner.Waypoints.Length / 2].position;
            int[] order = Enumerable.Range(0, game.BuildPads.Length).OrderBy(i =>
            {
                var point = game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i]));
                return Mathf.Min((point - left).sqrMagnitude, (point - right).sqrMagnitude);
            }).ToArray();
            try
            {
                foreach (var center in new[] { left, right })
                    for (int role = 0; role < 2; role++)
                    {
                        int pad = order.Where(i => !game.Construction.Grid.Get(game.BuildPads[i]).Occupied).OrderBy(i =>
                            (game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i])) - center).sqrMagnitude).First();
                        Assert.That(game.Build(role, pad, out var reason), Is.True, reason);
                    }
                Time.timeScale = 12;
                float deadline = Time.realtimeSinceStartup + 150;
                while (game.CompletedWaves < 20 && !game.GameOver && Time.realtimeSinceStartup < deadline)
                {
                    if (game.AwaitingFactionChoice) Assert.That(game.ChooseFactionUnlock(Faction.Navy), Is.True);
                    foreach (var tower in game.Construction.StructureRoot.GetComponentsInChildren<PlacedStructure>())
                    {
                        if (!tower.Alive) continue;
                        game.Construction.Select(tower);
                        if (tower.Runtime.CurrentHealth < tower.Runtime.Health.MaxHealth) game.Repair(out _);
                        if (tower.Runtime.GetComponent<ArmyWeapon>() != null) game.Upgrade(out _);
                    }
                    foreach (int pad in order)
                    {
                        if (game.Session.Resources.Money < 100) break;
                        if (game.Construction.Grid.Get(game.BuildPads[pad]).Occupied) continue;
                        int type = game.CompletedWaves >= 2 && game.Session.Resources.Money >= 150 ? 0 : 1;
                        game.Build(type, pad, out _);
                    }
                    Assert.That(game.StartNextWave(), Is.True);
                    while (game.WaveActive && Time.realtimeSinceStartup < deadline) yield return null;
                }
                Assert.That(game.GameOver, Is.False, "A defense covering both roads must be able to reach the region unlocks.");
                Assert.That(game.CompletedWaves, Is.EqualTo(20));
                Assert.That(game.FactionsUnlocked, Is.EqualTo(3));
            }
            finally { Time.timeScale = scale; }
        }
    }
}
#endif
