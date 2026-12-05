#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefence.Army.Tests
{
    public sealed class ArmyStartMenuTests
    {
        private PlayableNavyGame menu;
        [UnitySetUp] public IEnumerator Setup()
        {
            Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Main.unity", LoadSceneMode.Single);
            yield return null;
            menu = Object.FindAnyObjectByType<PlayableNavyGame>();
            Assert.That(menu, Is.Not.Null);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            var loaded = SceneManager.GetActiveScene();
            var empty = SceneManager.CreateScene("ArmyMenuTestCleanup");
            SceneManager.SetActiveScene(empty);
            if (loaded.IsValid() && loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(loaded);
        }

        [UnityTest] public IEnumerator ArmyMenuButtonOpensBuildableArmyGame()
        {
            Assert.That(menu.ArmyStartAvailable, Is.True);
            var popup = menu.Panel.Tutorials.Current;
            Assert.That(popup, Is.Not.Null);
            var cards=popup.GetComponent<FactionSelectionView>();
            Assert.That(cards, Is.Not.Null);
            Assert.That(cards.Army.interactable, Is.True);
            cards.Army.onClick.Invoke();
            Assert.That(menu.ChooseStartingFaction(Faction.Navy), Is.False, "No second faction selection while loading.");
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().path != PlayableNavyGame.ArmyScenePath && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            var army = Object.FindAnyObjectByType<ArmyDefenseGame>();
            Assert.That(army, Is.Not.Null);
            Assert.That(army.CanManage, Is.True);
            Assert.That(army.Build(0, 0, out var reason), Is.True, reason);
        }

        [UnityTest] public IEnumerator AirForceCardOpensMergedAirForceScene()
        {
            Assert.That(menu.AirForceStartAvailable, Is.True);
            var cards=menu.Panel.Tutorials.Current.GetComponent<FactionSelectionView>();
            Assert.That(cards.AirForce.interactable, Is.True);
            cards.AirForce.onClick.Invoke();
            float deadline=Time.realtimeSinceStartup+15;
            while(SceneManager.GetActiveScene().path!=PlayableNavyGame.AirForceScenePath && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(PlayableNavyGame.AirForceScenePath));
            yield return null;
        }

        [Test] public void NavyStillStartsInMain()
        {
            Assert.That(menu.ChooseStartingFaction(Faction.Navy), Is.True);
            Assert.That(menu.State, Is.EqualTo(NavyGameState.Tutorial));
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo("Assets/Scenes/Main.unity"));
        }
    }
}
#endif
