#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TowerDefence.Army.Tests
{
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
        [UnityTest] public IEnumerator WreckOccupiesSiteRequiresMoneyAndOffersRestoreInTheUI()
        {
            Assert.That(game.Build(1,0,out _),Is.True);
            var placed=game.Construction.Selected;Kill(placed);yield return null;
            Assert.That(game.Build(0,0,out _),Is.False);
            Assert.That(game.Upgrade(out var upgradeReason),Is.False);Assert.That(upgradeReason,Does.Contain("Repair"));
            game.Session.Resources.TrySpend(game.Session.Resources.Money,0);
            Assert.That(game.Repair(out _),Is.False);Assert.That(placed.RecoverableWreck,Is.True);
            var board=game.GetComponent<ArmyCommandBoard>();board.SetCommander(true);board.Refresh();
            Assert.That(board.Board.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("/ WRECK")),Is.True);
            var restore=board.Board.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>().text=="Restore");
            Assert.That(restore.interactable,Is.False);
            game.Session.Resources.AddMoney(placed.Runtime.Stats.RepairCost);board.Refresh();
            Assert.That(restore.interactable,Is.True);restore.onClick.Invoke();
            Assert.That(placed.Alive,Is.True);Assert.That(game.Session.Resources.Money,Is.Zero);
            int hp=Mathf.RoundToInt(placed.Runtime.CurrentHealth);
            Assert.That(game.Repair(out _),Is.False);Assert.That(game.Session.Resources.Money,Is.Zero);Assert.That(placed.Runtime.CurrentHealth,Is.EqualTo(hp));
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
}
#endif
