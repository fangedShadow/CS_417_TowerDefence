#if UNITY_EDITOR
using NUnit.Framework;
using TowerDefence.Shared;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace TowerDefence.Army.Tests
{
    public class ArmySupportModelTests
    {
        [TestCase("FieldStation",1)] [TestCase("FieldStation",2)]
        [TestCase("SupplyDepot",1)] [TestCase("SupplyDepot",2)]
        public void SupportModelRetainsRuntimeHealthAndCompactSelection(string role,int level)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Army/Towers/{role}_L{level}.prefab");
            var go=Object.Instantiate(prefab);
            try
            {
                var runtime=go.GetComponent<TowerRuntime>();
                Assert.That(runtime.Stats.UpgradeLevel,Is.EqualTo(level));
                Assert.That(runtime.Stats.SupportRange,Is.GreaterThan(0));
                if(role=="FieldStation") Assert.That(go.GetComponent<ArmyFieldStation>().HealingAmount,Is.EqualTo(level==1?12:18));
                else Assert.That(go.GetComponent<ArmySupplyDepot>(),Is.Not.Null);
                var bar=go.GetComponentInChildren<GroundEnemyHealthBar>();
                Assert.That(bar,Is.Not.Null);
                Assert.That(bar.Health,Is.SameAs(go.GetComponent<CombatHealth>()));
                Assert.That(bar.Fill,Is.Not.Null);
                Assert.That(go.GetComponentsInChildren<Collider>().Length,Is.EqualTo(1));
                var model=go.transform.Find("LowPolyModel");
                Assert.That(model,Is.Not.Null);
                var renderers=model.GetComponentsInChildren<MeshRenderer>();
                Assert.That(renderers.Length,Is.InRange(3,9));
                int triangles=0;
                foreach(var renderer in renderers)
                {
                    Assert.That(renderer.sharedMaterial,Is.Not.Null);
                    var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(mesh,Is.Not.Null);
                    Assert.That(mesh.normals.Length,Is.EqualTo(mesh.vertexCount));
                    Assert.That(renderer.bounds.min.y,Is.GreaterThanOrEqualTo(-.01f));
                    Assert.That(renderer.bounds.max.y,Is.LessThan(2.5f),"Equipment must leave room below the existing health bar.");
                    triangles+=mesh.triangles.Length/3;
                }
                Assert.That(triangles,Is.InRange(1500,6500));
            }
            finally {Object.DestroyImmediate(go);}
        }
    }
}
#endif
