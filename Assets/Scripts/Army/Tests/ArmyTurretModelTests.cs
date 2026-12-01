#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Tests
{
    public class ArmyTurretModelTests
    {
        [TestCase("Bunker",1)] [TestCase("Bunker",2)]
        [TestCase("Artillery",1)] [TestCase("Artillery",2)]
        public void ModelKeepsSelectionAndFiringBindingsWithBoundedGeometry(string role,int level)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Army/Towers/{role}_L{level}.prefab");
            var go=Object.Instantiate(prefab);
            try
            {
                var weapon=go.GetComponent<ArmyWeapon>();
                Assert.That(weapon.ProjectilePrefab,Is.Not.Null);
                var healthBar=go.GetComponentInChildren<GroundEnemyHealthBar>();
                Assert.That(healthBar,Is.Not.Null);
                Assert.That(healthBar.Health,Is.SameAs(go.GetComponent<TowerDefence.Shared.CombatHealth>()));
                Assert.That(weapon.Turret,Is.Not.Null);
                Assert.That(weapon.Muzzle.IsChildOf(weapon.Turret),Is.True);
                Assert.That(weapon.Muzzle.localPosition.z,Is.GreaterThan(1.4f));
                Assert.That(go.GetComponentsInChildren<Collider>().Length,Is.EqualTo(1),"Visual detail must not obstruct targeting or placement.");
                var renderers=go.GetComponentsInChildren<MeshRenderer>();
                Assert.That(renderers.Length,Is.InRange(4,14));
                int triangles=0;
                foreach(var r in renderers)
                {
                    Assert.That(r.sharedMaterial,Is.Not.Null);
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(mesh,Is.Not.Null);
                    Assert.That(mesh.normals.Length,Is.EqualTo(mesh.vertexCount));
                    Assert.That(mesh.triangles.Length,Is.GreaterThan(0));
                    triangles+=mesh.triangles.Length/3;
                }
                Assert.That(triangles,Is.LessThan(6500));
                var footing=renderers.First(r=>!r.transform.IsChildOf(weapon.Turret));
                var oldFooting=footing.transform.position;
                var oldMuzzle=weapon.Muzzle.position;
                weapon.Turret.localRotation=Quaternion.Euler(0,90,0);
                Assert.That(Vector3.Distance(oldMuzzle,weapon.Muzzle.position),Is.GreaterThan(1));
                Assert.That(footing.transform.position,Is.EqualTo(oldFooting));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
#endif
