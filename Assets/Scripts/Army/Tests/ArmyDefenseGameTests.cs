#if UNITY_EDITOR
using System.Collections;
using System.IO;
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
    public sealed class ArmyDefenseGameTests
    {
        private Scene scene;
        private ArmyDefenseGame game;
        private float timeScale;
        [UnitySetUp] public IEnumerator Setup()
        {
            timeScale = Time.timeScale;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Army/ArmyDefense.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Army/ArmyDefense.unity");
            game = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            game.Tutorial.enabled = false; game.Tutorial.Hide(); // Preparation fixture; onboarding is tested separately.
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = timeScale;
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest] public IEnumerator SharedConstructionSupportsArmyBuildUpgradeRepairAndSell()
        {
            game.Session.Resources.AddExp(100);
            var resources = game.Session.Resources;
            int initial = resources.Money;
            Assert.That(game.Build(0, 0, out var reason), Is.True, reason);
            var placed = game.Construction.Selected;
            Assert.That(resources.Money, Is.EqualTo(initial - placed.Runtime.Stats.PurchaseCost));
            Assert.That(game.Build(1, 0, out _), Is.False);
            placed.Runtime.Health.TakeDamage(new DamageInfo(80));
            float fraction = placed.Runtime.CurrentHealth / placed.Runtime.Health.MaxHealth;
            Assert.That(game.Upgrade(out reason), Is.True, reason);
            placed = game.Construction.Selected;
            Assert.That(placed.TierIndex, Is.EqualTo(1));
            Assert.That(placed.Runtime.CurrentHealth / placed.Runtime.Health.MaxHealth, Is.EqualTo(fraction).Within(.001f));
            Assert.That(game.Repair(out reason), Is.True, reason);
            Assert.That(placed.Runtime.CurrentHealth, Is.EqualTo(placed.Runtime.Health.MaxHealth));
            int before = resources.Money, refund = placed.Runtime.Stats.SellValue;
            Assert.That(game.Sell(out reason), Is.True, reason);
            Assert.That(resources.Money, Is.EqualTo(before + refund));
            Assert.That(game.Construction.Grid.Get(game.BuildPads[0]).Occupied, Is.False);
            yield return null;
        }
        [Test] public void ChartsAreValidatedAndCannotChangeDuringCombat()
        {
            Assert.That(game.LoadChart(game.AvailableCharts[1]), Is.True);
            Assert.That(game.EncounterName, Is.EqualTo("Forward assault"));
            var invalid = new TextAsset("{\"Waves\":[{\"EnemyIndex\":999,\"Count\":1,\"Interval\":1,\"HealthMultiplier\":1,\"SpeedMultiplier\":1}]}");
            try { Assert.That(game.LoadChart(invalid), Is.False); } finally { Object.DestroyImmediate(invalid); }
            Assert.That(game.StartNextWave(), Is.True);
            Assert.That(game.LoadChart(game.AvailableCharts[0]), Is.False);
            Assert.That(game.StartNextWave(), Is.False);
        }
        [Test] public void GameOverCancelsWaveAndBlocksSpending()
        {
            game.StartNextWave();
            game.Spawner.Objective.Health.TakeDamage(new DamageInfo(100000));
            Assert.That(game.GameOver, Is.True);
            Assert.That(game.WaveActive, Is.False);
            Assert.That(game.Spawner.Running, Is.False);
            int before = game.Session.Resources.Money;
            Assert.That(game.Build(0, 0, out _), Is.False);
            Assert.That(game.Session.Resources.Money, Is.EqualTo(before));
        }
        [UnityTest] public IEnumerator BuiltDefensesFightThroughRealWaveAndEarnRewards()
        {
            // Cluster the first four structures so the healing and supply ranges overlap.
            Assert.That(game.BuildPads.Length, Is.GreaterThanOrEqualTo(4));
            int[] pads = Enumerable.Range(0, game.BuildPads.Length).OrderBy(i =>
                (game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i])) -
                 game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[0]))).sqrMagnitude).Take(4).ToArray();
            for (int type = 0; type < 4; type++) Assert.That(game.Build(type, pads[type], out var reason), Is.True, reason);
            int expBefore = game.Session.Resources.Exp;
            Assert.That(game.StartNextWave(), Is.True);
            Time.timeScale = 5;
            yield return new WaitForSeconds(3);
            CaptureDefense();
            float deadline = Time.realtimeSinceStartup + 25;
            while (game.WaveActive && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(game.GameOver, Is.False);
            Assert.That(game.CompletedWaves, Is.EqualTo(1));
            Assert.That(game.Session.Resources.Exp, Is.GreaterThan(expBefore + 20), "Towers must kill enemies, not only let them leak.");
            Assert.That(game.Session.Resources.UpgradePoints, Is.EqualTo(4));
            Assert.That(game.Construction.StructureRoot.GetComponentsInChildren<ArmyWeapon>().Any(w => w.ShotsFired > 0), Is.True);
        }

        private void CaptureDefense()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = game.GetComponent<ArmyCommandBoard>().MapCamera;
            Vector3 point = game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[0]));
            camera.transform.position = point + new Vector3(3, 18, -10);
            camera.transform.LookAt(point);
            camera.orthographicSize = 13;
            var target = new RenderTexture(1280, 800, 24);
            var image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); image.Apply();
                Directory.CreateDirectory("Temp/Verification"); File.WriteAllBytes("Temp/Verification/army-defense.png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget; RenderTexture.active = previous;
                Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target);
            }
        }

        [UnityTest] public IEnumerator StandardEncounterCanBeWonWithBuildingRepairsAndUpgrades()
            => DefendEncounter(0);

        [UnityTest] public IEnumerator ForwardEncounterCanBeWonWithBuildingRepairsAndUpgrades()
            => DefendEncounter(1);

        private IEnumerator DefendEncounter(int chart)
        {
            Assert.That(game.LoadChart(game.AvailableCharts[chart]), Is.True);
            var center = game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[0]));
            int[] pads = Enumerable.Range(0, game.BuildPads.Length).OrderBy(i =>
                (game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i])) - center).sqrMagnitude).ToArray();
            for (int type = 0; type < 4; type++) Assert.That(game.Build(type, pads[type], out var reason), Is.True, reason);
            Time.timeScale = 6;
            float deadline = Time.realtimeSinceStartup + 60;
            while (!game.Victory && !game.GameOver && Time.realtimeSinceStartup < deadline)
            {
                foreach (var structure in game.Construction.StructureRoot.GetComponentsInChildren<PlacedStructure>())
                {
                    if (!structure.Alive) continue;
                    game.Construction.Select(structure);
                    if (structure.Runtime.CurrentHealth < structure.Runtime.Health.MaxHealth) game.Repair(out _);
                    if (structure.Runtime.GetComponent<ArmyWeapon>() != null) game.Upgrade(out _);
                }
                foreach (int pad in pads)
                {
                    if (game.Session.Resources.Money < 100) break;
                    var cell = game.Construction.Grid.Get(game.BuildPads[pad]);
                    if (cell.Occupied) continue;
                    int type = game.CompletedWaves >= 2 && game.Session.Resources.Money >= 150 ? 0 : 1;
                    game.Build(type, pad, out _);
                }
                Assert.That(game.StartNextWave(), Is.True);
                while (game.WaveActive && Time.realtimeSinceStartup < deadline) yield return null;
            }
            Assert.That(game.GameOver, Is.False, "A paid build/repair/upgrade strategy must survive the standard encounter.");
            Assert.That(game.Victory, Is.True);
            Assert.That(game.CompletedWaves, Is.EqualTo(game.WaveCount));
            Assert.That(game.StartNextWave(), Is.False);
            Assert.That(game.ProductionActive, Is.False);
        }
    }
}
#endif
