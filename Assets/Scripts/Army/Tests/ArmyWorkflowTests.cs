#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TowerDefence.Battlefield;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace TowerDefence.Army.Tests
{
    public sealed class ArmyWorkflowTests
    {
        private Scene scene;
        private ArmyDefenseGame game;
        private ArmyCommandBoard board;
        private ArmyWorkflow workflow;
        private InputSettings.BackgroundBehavior previousBackground;
        private InputSettings.EditorInputBehaviorInPlayMode previousEditorInput;
        [UnityTest] public IEnumerator MouseClickAdvancesTheGuidedTutorialThroughTheEventSystem()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                Canvas.ForceUpdateCanvases();
                var button=board.Board.GetComponentsInChildren<Button>().Single(b=>b.name==ArmyUx.Next);
                var position=RectTransformUtility.WorldToScreenPoint(null,button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
                var hits=new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=position},hits);
                Assert.That(hits.Any(h=>h.gameObject==button.gameObject),Is.True,"The desktop pointer must hit the visible tutorial button.");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=position}); yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=position}.WithButton(MouseButton.Left)); yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=position}); yield return null;
                Assert.That(game.Tutorial.StepIndex,Is.EqualTo(1),"A mouse click must invoke the tutorial button, without calling onClick directly.");
            }
            finally {InputSystem.RemoveDevice(mouse);}
        }
        [UnityTest] public IEnumerator KeyboardEventsToggleViewsAndCancelPlacement()
        {
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                board.SetCommander(false);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.X)); yield return null;
                Assert.That(board.CommanderOpen,Is.True,"X input must reach the Army workflow Update.");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab)); yield return null;
                Assert.That(board.PanelVisible,Is.False,"Tab must hide the menu.");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState()); yield return null;
                Assert.That(workflow.Begin(1),Is.True);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R)); yield return null;
                Assert.That(workflow.Preview.Rotation,Is.EqualTo(90));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape)); yield return null;
                Assert.That(workflow.Preview.Entry,Is.Null);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }
        [UnityTest] public IEnumerator KeyboardMovementMovesTheRenderedDesktopCamera()
        {
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                board.SetCommander(false);
                Assert.That(board.PhysicalCamera.isActiveAndEnabled,Is.True);
                Assert.That(board.PhysicalCamera.targetTexture,Is.Null);
                var start=board.PhysicalCamera.transform.position;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                for(int i=0;i<8;i++) yield return null;
                var end=board.PhysicalCamera.transform.position;
                Assert.That(Vector2.Distance(new Vector2(start.x,start.z),new Vector2(end.x,end.z)),Is.GreaterThan(.05f));
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }
        [UnitySetUp] public IEnumerator Setup()
        {
            previousBackground=InputSystem.settings.backgroundBehavior;
            previousEditorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Army/ArmyDefense.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath("Assets/Scenes/Army/ArmyDefense.unity");
            game = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArmyDefenseGame>()).Single();
            board = game.GetComponent<ArmyCommandBoard>(); workflow = board.Workflow; yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            InputSystem.settings.backgroundBehavior=previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode=previousEditorInput;
        }
        [Test] public void SelectingRotatingAndCancellingPreviewNeverSpendsMoney()
        {
            int money = game.Session.Resources.Money;
            Assert.That(workflow.Begin(0), Is.True); Assert.That(workflow.Preview.Ghost, Is.Not.Null);
            Assert.That(game.Construction.Selected, Is.Null); Assert.That(game.Session.Resources.Money, Is.EqualTo(money));
            workflow.Rotate(); Assert.That(workflow.Preview.Rotation, Is.EqualTo(90));
            workflow.Cancel(); Assert.That(workflow.Preview.Entry, Is.Null);
            Assert.That(game.Session.Resources.Money, Is.EqualTo(money));
            Assert.That(game.Construction.StructureRoot.GetComponentsInChildren<PlacedStructure>(), Is.Empty);
        }
        [UnityTest] public IEnumerator PreviewConfirmationBuildsExactlyOnceAtChosenRotation()
        {
            game.Tutorial.enabled = false; int money = game.Session.Resources.Money;
            Assert.That(workflow.Begin(1), Is.True); workflow.Rotate();
            Assert.That(workflow.Confirm(), Is.True);
            Assert.That(game.Construction.Selected, Is.Not.Null);
            Assert.That(game.Construction.Selected.transform.eulerAngles.y, Is.EqualTo(90).Within(.1f));
            int after = game.Session.Resources.Money;
            Assert.That(after, Is.LessThan(money)); Assert.That(workflow.Confirm(), Is.False); Assert.That(game.Session.Resources.Money, Is.EqualTo(after));
            yield return null;
        }
        [UnityTest] public IEnumerator SellingRequiresConfirmationAndRejectsStaleSelection()
        {
            Assert.That(game.Build(0, 0, out _), Is.True);
            var target = game.Construction.Selected; int money = game.Session.Resources.Money;
            workflow.RequestSell(); Assert.That(workflow.SalePending, Is.True);
            Assert.That(target.Alive, Is.True); Assert.That(game.Session.Resources.Money, Is.EqualTo(money));
            workflow.CancelSale(); Assert.That(target.Alive, Is.True);
            workflow.RequestSell(); game.Construction.Select(null); Assert.That(workflow.ConfirmSale(), Is.False);
            game.Construction.Select(target); workflow.RequestSell(); Assert.That(workflow.ConfirmSale(), Is.True);
            Assert.That(game.Session.Resources.Money, Is.EqualTo(money + target.Runtime.Stats.SellValue));
            Assert.That(workflow.ConfirmSale(), Is.False); yield return null;
        }
        [UnityTest] public IEnumerator GuidedTutorialCannotBeSkippedByHidingOrClickingNext()
        {
            var guide = game.Tutorial;
            Assert.That(guide.Completed, Is.False); Assert.That(game.StartNextWave(), Is.False);
            guide.Hide(); Assert.That(game.StartNextWave(), Is.False);
            Assert.That(guide.Next(), Is.True); Assert.That(guide.StepIndex, Is.EqualTo(1));
            Assert.That(guide.Next(), Is.False);
            board.SetCommander(true);
            BuildOnRoad(0); Assert.That(guide.StepIndex, Is.EqualTo(2)); Assert.That(guide.Next(), Is.False);
            BuildOnRoad(1); Assert.That(guide.StepIndex, Is.EqualTo(3));
            guide.Back(); Assert.That(guide.StepIndex, Is.EqualTo(2)); Assert.That(guide.Next(), Is.True);
            Assert.That(guide.Next(), Is.True); Assert.That(guide.Next(), Is.True);
            Assert.That(guide.Completed, Is.True); Assert.That(game.StartNextWave(), Is.True);
            int money = game.Session.Resources.Money, wave = game.CompletedWaves;
            guide.Begin(true); while (guide.Visible) Assert.That(guide.Next(), Is.True);
            Assert.That(guide.Completed, Is.True); Assert.That(game.Session.Resources.Money, Is.EqualTo(money)); Assert.That(game.CompletedWaves, Is.EqualTo(wave));
            yield return null;
        }
        private void BuildOnRoad(int road)
        {
            int pad = Enumerable.Range(0, game.BuildPads.Length).First(i => !game.Construction.Grid.Get(game.BuildPads[i]).Occupied && game.RoadFor(game.Construction.Grid.World(game.Construction.Grid.Get(game.BuildPads[i]))) == road);
            board.SelectPad(pad); Assert.That(workflow.Begin(1), Is.True); Assert.That(workflow.Confirm(), Is.True);
        }
        [Test] public void ArmyUsesExistingInputAssetsAndFiveRankThresholdsWithoutEditingNavy()
        {
            Assert.That(workflow.MenuAction.action.name, Is.EqualTo("Menu"));
            Assert.That(workflow.CommanderAction.action.name, Is.EqualTo("Commander"));
            Assert.That(workflow.CancelAction.action.bindings.Any(b => b.path.Contains("gripPressed")), Is.True);
            var navyRanks = AssetDatabase.LoadAssetAtPath<FactionRankData>("Assets/Shared/Data/Phase2/NavyRanks.asset");
            Assert.That(game.Ranks.Ranks.Select(r => r.RequiredExp), Is.EqualTo(navyRanks.Ranks.Select(r => r.RequiredExp)));
            int before = game.Session.Resources.UpgradePoints;
            game.Session.Resources.AddExp(1500);
            Assert.That(game.Session.RankNumberFor(TowerDefence.Shared.Faction.Army), Is.EqualTo(5));
            Assert.That(game.Session.Resources.UpgradePoints, Is.EqualTo(before + 4));
            game.Session.Resources.AddExp(1); Assert.That(game.Session.Resources.UpgradePoints, Is.EqualTo(before + 4));
        }
        [Test] public void PanelsAndCommanderModeDoNotDisableLocomotionOrCancelPlacement()
        {
            var origin = board.PhysicalCamera.GetComponentInParent<XROrigin>();
            var move = origin.GetComponentInChildren<ContinuousMoveProvider>();
            Assert.That(move, Is.Not.Null); Assert.That(move.isActiveAndEnabled, Is.True);
            Assert.That(workflow.Begin(0), Is.True);
            board.TogglePanel(); board.SetCommander(true); board.TogglePanel(); board.ShowPanel();
            Assert.That(workflow.Preview.Entry, Is.Not.Null); Assert.That(move.isActiveAndEnabled, Is.True);
            workflow.Cancel(); Assert.That(workflow.Preview.Entry, Is.Null);
        }
    }
}
#endif
