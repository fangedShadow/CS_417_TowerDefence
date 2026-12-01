#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TowerDefence.Army.Tests
{
    public sealed class ArmyPolishTests
    {
        private Scene scene;
        private ArmyDefenseGame game;
        private ArmyCommandBoard board;
        private float originalScale;
        private string[] keys = { "Contrast", "SimpleText", "TextSize", "Height", "Combat", "Alerts" };
        private float[] values;
        private bool[] existed;
        [UnitySetUp] public IEnumerator Setup()
        {
            originalScale = Time.timeScale; Time.timeScale = 1;
            existed = keys.Select(k => PlayerPrefs.HasKey("Army." + k)).ToArray();
            values = keys.Select(k => k == "Contrast" || k == "SimpleText" ? PlayerPrefs.GetInt("Army." + k) : PlayerPrefs.GetFloat("Army." + k)).ToArray();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Army/ArmyDefense.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Army/ArmyDefense.unity");
            game = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            game.Tutorial.enabled = false; game.Tutorial.Hide();
            board = game.GetComponent<ArmyCommandBoard>();
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = originalScale;
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            for (int i = 0; i < keys.Length; i++)
                if (!existed[i]) PlayerPrefs.DeleteKey("Army." + keys[i]);
                else if (keys[i] == "Contrast" || keys[i] == "SimpleText") PlayerPrefs.SetInt("Army." + keys[i], (int)values[i]);
                else PlayerPrefs.SetFloat("Army." + keys[i], values[i]);
        }
        [UnityTest] public IEnumerator CommandBoardUsesRealButtonsAndSelectableRenderedMap()
        {
            Assert.That(board.Ready, Is.True);
            Assert.That(game.GetComponent<ArmyDefenseView>().enabled, Is.False);
            Assert.That(EventSystem.current, Is.Not.Null);
            Assert.That(board.MapCamera.targetTexture, Is.Not.Null);
            Assert.That(board.RigPrefab, Is.Not.Null);
            board.SetCommander(true);
            var button = board.Board.GetComponentsInChildren<Button>().First(b => b.name == "Build card");
            button.onClick.Invoke();
            Assert.That(game.Construction.Selected, Is.Null, "Selecting a card must not spend Money or build immediately.");
            Assert.That(board.Workflow.Confirm(), Is.True);
            Assert.That(game.Construction.Selected, Is.Not.Null);
            Assert.That(game.Construction.Selected.Runtime.GetComponent<ArmyWeapon>(), Is.Not.Null);
            var point = game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[1]));
            var uv = board.MapCamera.WorldToViewportPoint(point);
            Physics.SyncTransforms(); board.MapClick(uv);
            Assert.That(game.SelectedPad, Is.EqualTo(1));
            Assert.That(board.TutorialCount, Is.GreaterThanOrEqualTo(2));
            yield return null;
        }
        [Test] public void AccessibilitySwitchesFontsSizesColorsAndIndependentMixerChannels()
        {
            Assert.That(board.Font, Is.Not.Null); Assert.That(board.SimpleFont, Is.Not.Null);
            Assert.That(board.Font, Is.Not.SameAs(board.SimpleFont));
            board.SetSimpleText(true); board.SetTextSize(22); board.SetContrast(true);
            board.Board.GetComponentsInChildren<Slider>(true).Single(s => s.name == "Text size slider").value = 22;
            Assert.That(board.Board.GetComponentsInChildren<Text>(true).All(t => t.font == board.SimpleFont && t.fontSize >= 22), Is.True);
            board.SetVolume("Combat", .8f); board.SetVolume("Alerts", 0);
            var mixer = board.Feedback.Mixer;
            Assert.That(mixer, Is.Not.Null);
            Assert.That(mixer.GetFloat("ArmyCombat", out float combat), Is.True);
            Assert.That(mixer.GetFloat("ArmyAlerts", out float alerts), Is.True);
            Assert.That(combat, Is.EqualTo(Mathf.Log10(.8f) * 20).Within(.05f));
            Assert.That(alerts, Is.EqualTo(-80).Within(.05f));
            Assert.That(board.Board.GetComponentsInChildren<Slider>(true).Any(s => s.name == "Music slider"), Is.False);
            Assert.That(game.GetComponentsInChildren<AudioSource>().Any(s => s.loop), Is.False, "Army must not start background music.");
        }
        [Test] public void CommandBoardHasTrackedUIRaycasterAndBothHandsHaveActivePokeInteractors()
        {
            Assert.That(board.Board.GetComponents<Behaviour>().Any(c => c.GetType().Name == "TrackedDeviceGraphicRaycaster" && c.enabled), Is.True);
            var pokes = board.RigPrefab.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null && c.GetType().Name == "XRPokeInteractor").ToArray();
            Assert.That(pokes.Length, Is.EqualTo(2));
            Assert.That(pokes.All(c => c.enabled && c.gameObject.activeSelf), Is.True);
            Assert.That(board.RigPrefab.GetComponentsInChildren<MonoBehaviour>(true).Any(c => c != null && c.GetType().Name == "InputActionManager" && c.enabled), Is.True);
        }
        [UnityTest] public IEnumerator WorldSpaceBoardAndHeightAdjustmentCanBeExercisedWithoutHeadsetInput()
        {
            board.UseVRBoard();
            board.SetCommander(true);
            Assert.That(board.Board.renderMode, Is.EqualTo(RenderMode.WorldSpace));
            Assert.That(board.Board.worldCamera, Is.Not.Null);
            Assert.That(board.Board.transform.localScale.x, Is.EqualTo(.0015f).Within(.000001f));
            board.SetHeight(0); float before = board.Board.worldCamera.transform.position.y;
            board.SetHeight(.3f);
            Assert.That(board.Board.worldCamera.transform.position.y - before, Is.EqualTo(.3f).Within(.001f));
            board.Recenter();
            Assert.That(Vector3.Distance(board.Board.worldCamera.transform.position, board.Board.transform.position), Is.InRange(2.58f, 2.65f));
            Assert.That(game.Build(0, 0, out var reason), Is.True, reason);
            Assert.That(game.Construction.Selected.GetComponentInChildren<GroundEnemyHealthBar>().Viewer, Is.SameAs(board.MapCamera));
            Assert.That(game.StartNextWave(), Is.True);
            yield return null;
            game.Spawner.Advance(.1f);
            Assert.That(game.Spawner.GetComponentInChildren<GroundEnemyHealthBar>().Viewer, Is.SameAs(board.MapCamera));
        }
        [UnityTest] public IEnumerator BothLevelsOfEveryRoleCanBeBuiltRepairedAndSold()
        {
            game.Session.Resources.AddExp(100);
            game.Session.Resources.AddMoney(10000); game.Session.Resources.AddUpgradePoints(100);
            for (int level = 0; level < 2; level++)
                for (int role = 0; role < 4; role++)
                {
                    if (level == 1) Assert.That(game.UpgradeBlueprint(role, out var globalReason), Is.True, globalReason);
                    Assert.That(game.Build(role, 0, out var reason), Is.True, reason);
                    var placed = game.Construction.Selected;
                    Assert.That(placed.TierIndex, Is.EqualTo(level));
                    placed.Runtime.Health.TakeDamage(new DamageInfo(30));
                    Assert.That(game.Repair(out reason), Is.True, reason);
                    Assert.That(placed.Runtime.CurrentHealth, Is.EqualTo(placed.Runtime.Health.MaxHealth));
                    int cash = game.Session.Resources.Money;
                    Assert.That(game.Sell(out reason), Is.True, reason);
                    Assert.That(game.Session.Resources.Money, Is.GreaterThan(cash));
                    yield return null;
                }
        }
        [UnityTest] public IEnumerator UndefendedStandardEncounterEventuallyLosesNaturally()
        {
            Assert.That(game.LoadChart(game.AvailableCharts[0]), Is.True);
            Time.timeScale = 10;
            float deadline = Time.realtimeSinceStartup + 50;
            while (!game.GameOver && !game.Victory && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(game.StartNextWave(), Is.True);
                while (game.WaveActive && Time.realtimeSinceStartup < deadline) yield return null;
            }
            Assert.That(game.GameOver, Is.True, "An empty lane must not win by letting everything breach.");
            Assert.That(game.Victory, Is.False);
            Assert.That(game.Kills, Is.Zero);
            Assert.That(game.Breaches, Is.GreaterThan(0));
        }
        [UnityTest] public IEnumerator CaptureBoardAtMaximumReadableTextSize()
        {
            board.SetCommander(true);
            game.Session.Resources.AddMoney(1000);
            board.Build(0); Assert.That(board.Workflow.Confirm(), Is.True);
            board.SelectPad(1); board.Build(1); Assert.That(board.Workflow.Confirm(), Is.True);
            board.SelectPad(2); board.Build(2); Assert.That(board.Workflow.Confirm(), Is.True);
            board.SelectPad(3); board.Build(3); Assert.That(board.Workflow.Confirm(), Is.True);
            board.SetSimpleText(true); board.SetTextSize(22); board.SetContrast(true);
            board.Board.GetComponentsInChildren<Slider>(true).Single(s => s.name == "Text size slider").value = 22;
            game.StartNextWave(); Time.timeScale = 4; yield return new WaitForSeconds(3); Time.timeScale = 1;
            yield return CaptureBoard("army-command-board.png");
            yield return CaptureBoard("army-compact.png", 1024, 768);
            board.Board.GetComponentsInChildren<Button>().Single(b => b.name == "Settings").onClick.Invoke();
            yield return CaptureBoard("army-settings.png");
            board.SetSimpleText(false);
            yield return CaptureBoard("army-settings-default-font.png");
            board.Board.GetComponentsInChildren<Button>().Single(b => b.name == "Settings").onClick.Invoke();
            yield return CaptureBoard("army-default-font.png");
            board.SetContrast(false); board.SetTextSize(18);
            yield return CaptureBoard("army-natural-sites.png");
            board.SetContrast(true); board.SetTextSize(22);
            while (game.CompletedWaves < 20)
            {
                if (!game.WaveActive) Assert.That(game.StartNextWave(), Is.True);
                ArmyCampaignTests.ClearLane(game.Spawner); ArmyCampaignTests.ClearLane(game.RightSpawner);
                yield return null;
                var acknowledge = board.Board.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name.StartsWith("Understood"));
                if (acknowledge != null) acknowledge.onClick.Invoke();
                board.Refresh();
                if (game.AwaitingFactionChoice)
                {
                    yield return CaptureBoard("army-wave10-unlock.png");
                    board.Board.GetComponentsInChildren<Button>().Single(b => b.name == "Navy: Ocean").onClick.Invoke();
                    Assert.That(game.Session.FactionActive(Faction.Navy), Is.True);
                }
                if (game.AwaitingFinalUnlock)
                {
                    yield return CaptureBoard("army-wave20-unlock.png");
                    board.Board.GetComponentsInChildren<Button>().Single(b => b.name == "Continue").onClick.Invoke();
                    Assert.That(game.CanManage, Is.True);
                }
            }
            board.SetContrast(false); board.SetTextSize(18);
            board.Board.GetComponentsInChildren<Button>().Single(b => b.name == "World").onClick.Invoke();
            yield return CaptureBoard("army-world-unlocked.png");
        }
        private IEnumerator CaptureBoard(string name, int width = 1280, int height = 850)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            board.MapCamera.Render();
            var go = new GameObject("Verification UI camera"); var camera = go.AddComponent<Camera>();
            camera.cullingMask = 1 << 5; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            var target = new RenderTexture(width, height, 24); camera.targetTexture = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var mode = board.Board.renderMode; var oldCamera = board.Board.worldCamera; var previous = RenderTexture.active;
            try
            {
                board.Board.renderMode = RenderMode.ScreenSpaceCamera; board.Board.worldCamera = camera; board.Board.planeDistance = 1;
                yield return null;
                Canvas.ForceUpdateCanvases(); camera.Render();
                // Let the canvas finish rebinding its batches to the verification camera.
                yield return null;
                foreach (var text in board.Board.GetComponentsInChildren<Text>()) text.SetAllDirty();
                Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
                Directory.CreateDirectory("../verification/Army");
                File.WriteAllText("../verification/Army/" + name + ".txt", string.Join("\n", board.Board.GetComponentsInChildren<Text>().Select(t =>
                    t.text.Replace("\n", " / ") + " | rect " + t.rectTransform.rect + " | preferred " + t.preferredHeight + " | glyphs " + t.cachedTextGenerator.characterCountVisible + " | culled " + t.canvasRenderer.cull + " | color " + t.color + " | viewport " + camera.WorldToViewportPoint(t.transform.position))));
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                Directory.CreateDirectory("../verification/Army"); File.WriteAllBytes("../verification/Army/" + name, texture.EncodeToPNG());
            }
            finally
            {
                board.Board.renderMode = mode; board.Board.worldCamera = oldCamera; RenderTexture.active = previous;
                Object.DestroyImmediate(go); Object.DestroyImmediate(texture); target.Release(); Object.DestroyImmediate(target);
            }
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
}
#endif
