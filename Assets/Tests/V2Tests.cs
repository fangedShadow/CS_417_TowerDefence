#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using TowerDefence.Battlefield;
using TowerDefence.Navy;
using TowerDefence.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using Object = UnityEngine.Object;

namespace TowerDefence.Tests
{
    // V2 integration checks cover saved assets and runtime behavior; no generation or builds.
    public sealed class V2Tests
    {
        const string Root="Assets/Prefabs/Navy/";
        static readonly Vector3 Origin=new Vector3(1000,0,1000);
        static readonly Vector3 origin=Origin;
        readonly List<Object> spawned=new List<Object>();
        PlayableNavyGame game;
        NavyGameSettings copy;
        ConstructionController construction=>game.Construction;
        GamePanelController panel=>game.Panel;
        NavyEffectPool pool=>NavyEffectPool.Instance;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            Time.timeScale=1;
            yield return SceneManager.LoadSceneAsync("Main",LoadSceneMode.Single);
            yield return null;
            game=Object.FindAnyObjectByType<PlayableNavyGame>();Assert.That(game,Is.Not.Null);
            // Legacy balance checks isolate achievement bonuses; the dedicated progression check enables them.
            if(game.Achievements!=null)game.Achievements.enabled=false;
            copy=Object.Instantiate(game.Settings);game.Settings=copy;game.Waves.Settings=copy;
            copy.WaveCompletionPause=0;pool.Clear();
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale=1;if(game!=null)game.Waves.StopWave();
            foreach(var shot in Object.FindObjectsByType<NavyProjectile>(FindObjectsSortMode.None))Object.Destroy(shot.gameObject);
            foreach(var item in spawned.AsEnumerable().Reverse())if(item!=null)Object.Destroy(item);
            spawned.Clear();if(copy!=null)Object.Destroy(copy);yield return null;pool.Clear();
        }
        IEnumerator ResetScene()
        {
            yield return Cleanup();
            yield return Setup();
        }

        [Test]
        public void SavedAssetsResourcesAndRigConfiguration()
        {
            {
                var paths = Directory.GetFiles(Root, "*.prefab", SearchOption.AllDirectories)
                    .Where(p => !p.EndsWith("NavyRoot.prefab") && !p.Replace('\\','/').Contains("/Effects/")&&!p.Replace('\\','/').Contains("/Pickups/")).ToArray();
                Assert.That(paths.Length, Is.EqualTo(27));
                foreach (string path in paths)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    foreach (var transform in prefab.GetComponentsInChildren<Transform>(true))
                        Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject),
                            Is.Zero, path);
                    Assert.That(prefab.GetComponent<Collider>(), Is.Not.Null, path);
                    Assert.That(prefab.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0), path);
                    foreach (var renderer in prefab.GetComponentsInChildren<Renderer>())
                        Assert.That(renderer.sharedMaterial, Is.Not.Null, path);
                    if (prefab.TryGetComponent<TowerRuntime>(out var tower))
                    {
                        Assert.That(tower.Stats, Is.Not.Null, path);
                        Assert.That(tower.Stats.Faction, Is.EqualTo(Faction.Navy));
                        if (tower.Kind == TowerKind.Turret || tower.Kind == TowerKind.Cannon ||
                            tower.Kind == TowerKind.Slow || tower.Kind == TowerKind.Resource)
                        {
                            Assert.That(tower.Upgrade, Is.Not.Null);
                            Assert.That(tower.Upgrade.CurrentStats, Is.SameAs(tower.Stats));
                            Assert.That(tower.Upgrade.HasNextLevel, Is.EqualTo(tower.Stats.UpgradeLevel < 3));
                            if (tower.Upgrade.HasNextLevel)
                                Assert.That(tower.Upgrade.NextPrefab.GetComponent<TowerRuntime>().Stats,
                                    Is.SameAs(tower.Upgrade.NextStats));
                        }
                    }
                    if (prefab.TryGetComponent<EnemyRuntime>(out var enemy))
                    {
                        Assert.That(enemy.Stats, Is.Not.Null);
                        Assert.That(enemy.Stats.MovementType, Is.EqualTo(TargetDomain.Water));
                        Assert.That(prefab.GetComponent<StatusEffects>(), Is.Not.Null);
                        Assert.That(prefab.GetComponent<NavalEnemy>(), Is.Not.Null);
                    }
                    if (prefab.TryGetComponent<NavyWeapon>(out var weapon))
                    {
                        Assert.That(weapon.ProjectilePrefab, Is.Not.Null);
                        Assert.That(weapon.MountPoint, Is.Not.Null);
                        Assert.That(weapon.Muzzles.All(m => m != null), Is.True);
                    }
                }
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
                    var names = new[] { typeof(TowerStatsData), typeof(EnemyStatsData) }
                        .SelectMany(t => t.GetFields(flags))
                        .Where(f => f.FieldType == typeof(int) || f.FieldType == typeof(float))
                        .Select(f => f.Name == "AttackDamage" ? "Damage" : f.Name).Distinct().ToArray();
                    Assert.That(names.Length, Is.GreaterThan(21));
                    Assert.That(names, Does.Contain("Damage"));
                    Assert.That(names, Does.Contain("MaxHealth"));
                    Assert.That(names, Does.Contain("MovementSpeed"));
                    Assert.That(names, Does.Contain("ResourceGenerationAmount"));
                    var balances = typeof(IPlayerResources).GetProperties().Where(p => p.PropertyType == typeof(int))
                        .Select(p => p.Name).ToArray();
                    Assert.That(balances, Is.EquivalentTo(new[] { "Money", "Exp", "UpgradePoints" }));
                    var config = AssetDatabase.LoadAssetAtPath<PlayerResourceConfig>(
                        "Assets/Shared/Data/Resources/PlayerResources.asset");
                    var resources = config.CreateRuntime();
                    int money = resources.Money, exp = resources.Exp, points = resources.UpgradePoints;
                    resources.AddMoney(17); resources.AddExp(11); resources.AddUpgradePoints(3);
                    Assert.That(resources.Money, Is.EqualTo(money + 17));
                    Assert.That(resources.Exp, Is.EqualTo(exp + 11));
                    Assert.That(resources.UpgradePoints, Is.EqualTo(points + 3));
                }
                {
                    Assert.That(pool.Catalog.Prefabs.Length,Is.EqualTo(Enum.GetValues(typeof(NavyEffectId)).Length));
                    foreach(var effect in pool.Catalog.Prefabs)
                    {
                        Assert.That(AssetDatabase.GetAssetPath(effect),Does.StartWith("Assets/Prefabs/Navy/Effects/"));
                        Assert.That(effect.GetComponent<NavyWeapon>(),Is.Null);Assert.That(effect.GetComponent<NavyProjectile>(),Is.Null);
                        Assert.That(effect.GetComponent<CombatHealth>(),Is.Null);Assert.That(effect.GetComponentsInChildren<Collider>(),Is.Empty);
                        Assert.That(effect.GetComponent<AudioSource>().playOnAwake,Is.False);
                        foreach(var p in effect.GetComponentsInChildren<ParticleSystem>())Assert.That(p.main.maxParticles,Is.LessThanOrEqualTo(48));
                    }
                    Assert.That(pool.Catalog.Find(NavyEffectId.Repaired).Audio.Clip.name,Is.EqualTo("towerBuilding"));
                    Assert.That(pool.Catalog.Find(NavyEffectId.FactionUnlocked).Audio.Clip.name,Is.EqualTo("waveClear"));
                    var wave=pool.Catalog.Find(NavyEffectId.WaveProjectile);
                    Assert.That(AssetDatabase.LoadAssetAtPath<TowerStatsData>("Assets/Shared/Data/Towers/Navy/Cannon_L3.asset").WaveWidth,Is.EqualTo(3.2f));
                    Assert.That(Vector3.Dot(wave.Ring.localRotation*Vector3.forward,Vector3.forward),Is.GreaterThan(.999f));
                    Assert.That(wave.SecondaryRing,Is.Not.Null);
                    foreach(var id in new[]{NavyEffectId.SlowPulse1,NavyEffectId.SlowPulse2,NavyEffectId.ToxicPulse})
                    {
                        var audio=pool.Catalog.Find(id).Audio;
                        Assert.That(audio.Clip.name,Is.EqualTo("slowTowerShot"));
                        Assert.That(audio.Pitch,Is.EqualTo(new Vector2(.97f,1.03f)));
                        Assert.That(audio.Volume,Is.EqualTo(.4f));
                    }
                }
                foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs/Shared"}))
                {
                    var shared=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    foreach(var child in shared.GetComponentsInChildren<Transform>(true))
                        Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject),Is.Zero,shared.name);
                }
            }
            {
                {
                    var origin=Object.FindAnyObjectByType<XROrigin>();var interaction=game.Panel.Interaction;
                    Assert.That(origin.name,Is.EqualTo("XR Origin (XR Rig)"));Assert.That(interaction.PhysicalCamera,Is.SameAs(origin.Camera));
                    Assert.That(interaction.RightNearFar,Is.Not.Null);Assert.That(game.View,Is.Not.Null);
                    Assert.That(game.Panel.GetComponent<Canvas>().renderMode,Is.EqualTo(RenderMode.WorldSpace));
                    Assert.That(game.Panel.GetComponent<Canvas>().worldCamera,Is.SameAs(origin.Camera));
                    Assert.That(origin.gameObject.layer,Is.EqualTo(LayerMask.NameToLayer("Player")));
                    Assert.That(origin.GetComponent<CharacterController>().enabled,Is.True);
                    var assets=Object.FindObjectsByType<InputActionManager>(FindObjectsSortMode.None).SelectMany(m=>m.actionAssets).ToArray();
                    Assert.That(assets.Any(a=>a.name=="XRI Default Input Actions"),Is.True);Assert.That(assets.Any(a=>a.name=="BattlefieldControls"),Is.True);
                    var move=origin.GetComponentInChildren<ContinuousMoveProvider>();
                    Assert.That(move.leftHandMoveInput.inputActionReference.action.enabled,Is.True);
                    Assert.That(game.Panel.GetComponent<Canvas>().transform.IsChildOf(origin.transform),Is.False);
                    var quest=AssetDatabase.LoadAllAssetsAtPath("Assets/XR/Settings/OpenXR Package Settings.asset").Single(a=>a.name=="MetaQuestFeature Android");
                    Assert.That(new SerializedObject(quest).FindProperty("m_enabled").boolValue,Is.True);
                    Assert.That(interaction.MenuAction.action.bindings.Single().path,Is.EqualTo("<XRController>{LeftHand}/secondaryButton"));
                    Assert.That(interaction.SwitchTabAction.action.bindings.Single().path,Is.EqualTo("<XRController>{LeftHand}/primaryButton"));
                    Assert.That(interaction.SecondaryMapAction.action.bindings.Single().path,Is.EqualTo("<XRController>{RightHand}/primaryButton"));
                    Assert.That(interaction.CancelAction.action.bindings.All(b=>b.path!="<XRController>{RightHand}/secondaryButton"),Is.True);
                    var overlays=game.Panel.Hud.GetComponentsInChildren<TacticalMapOverlay>(true);Assert.That(overlays.Length,Is.EqualTo(2));
                    foreach(var overlay in overlays)
                    {
                        Assert.That(overlay.GetComponent<CanvasRenderer>(),Is.Not.Null);Assert.That(overlay.raycastTarget,Is.False);
                        Assert.That(overlay.MapCamera.targetTexture.height,Is.GreaterThan(overlay.MapCamera.targetTexture.width));
                        Assert.That(overlay.Player,Is.SameAs(origin.Camera.transform));Assert.That(overlay.MapPoint(origin.Camera.transform.position,out var point),Is.True);
                        Assert.That(overlay.rectTransform.rect.Contains(point),Is.True);
                    }
                }
                {
                    var root=GameObject.Find("Battlefield").transform;
                    foreach(string name in new[]{"LeftLand","CenterLand","RightLand"})
                        Assert.That(root.Find("Land/"+name).GetComponent<MeshCollider>(),Is.Not.Null);
                    Assert.That(root.Find("Land/CanyonPaths").childCount,Is.GreaterThanOrEqualTo(3));
                    Assert.That(root.Find("Land/Bridges").childCount,Is.EqualTo(2));
                    Assert.That(root.Find("Ocean/WaterSurface").GetComponent<Collider>().isTrigger,Is.True);
                    Assert.That(root.Find("Ocean/OceanFloor").GetComponent<Collider>(),Is.Not.Null);
                    Assert.That(Object.FindObjectsByType<CenterBase>().Length,Is.EqualTo(1));
                    Assert.That(root.Find("MainBase/FortifiedBasePlatform").GetComponent<MeshCollider>(),Is.Not.Null);
                    Assert.That(root.Find("MainBase").GetComponent<BaseIntegration>().NavalApproach.Length,Is.GreaterThan(1));
                }
                {
                    var borders=GameObject.Find("Battlefield/Environment/PlayerSafetyBorders");
                    Assert.That(borders,Is.Not.Null);
                    var colliders=borders.GetComponentsInChildren<Collider>();
                    Assert.That(colliders.Length,Is.GreaterThan(20));
                    Assert.That(borders.GetComponentsInChildren<Renderer>(),Is.Empty);
                    foreach(var wall in colliders)
                    {
                        Assert.That(wall.enabled,Is.True);Assert.That(wall.isTrigger,Is.False);
                        Assert.That(wall.gameObject.layer,Is.EqualTo(LayerMask.NameToLayer("PlayerBoundary")));
                    }
                    for(int layer=0;layer<32;layer++)Assert.That(Physics.GetIgnoreLayerCollision(9,layer),Is.EqualTo(layer!=8));
                    Assert.That(((UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster)panel.Interaction.RightNearFar.farInteractionCaster).raycastMask.value&(1<<9),Is.Zero);
                }
                foreach(var point in new[]{new Vector2(-28,-44),new Vector2(28,-44),new Vector2(0,-36),new Vector2(36,-52)})
                {
                    float x=point.x,z=point.y;
                    var support=GameObject.Find("Battlefield/Ocean/PlayerWaterSupport");
                    Assert.That(support,Is.Not.Null);Assert.That(support.GetComponent<Renderer>(),Is.Null);
                    Assert.That(support.GetComponent<Collider>().isTrigger,Is.False);Assert.That(support.layer,Is.EqualTo(9));
                    var probe=new GameObject("WaterStandingProbe");probe.layer=8;probe.transform.position=new Vector3(x,.65f,z);
                    try
                    {
                        var body=probe.AddComponent<CharacterController>();body.height=1.8f;body.radius=.25f;body.center=Vector3.up*.9f;
                        Physics.SyncTransforms();
                        for(int i=0;i<120;i++)body.Move(Vector3.down*.05f);
                        Assert.That(probe.transform.position.y,Is.InRange(.015f,.16f),"Player sank beneath the water support");
                        Assert.That(body.isGrounded,Is.True);
                    }
                    finally{Object.DestroyImmediate(probe);}
                }
            }
            {
                var comfort=game.Panel.Interaction.PhysicalCamera.GetComponentInParent<ComfortLocomotion>();
                Assert.That(comfort,Is.Not.Null);Assert.That(comfort.Overlay,Is.Not.Null);
                Assert.That(comfort.SkipMovement,Is.True);Assert.That(comfort.MotionDots,Is.True);
                Assert.That(comfort.Move,Is.SameAs(comfort.GetComponentInChildren<ContinuousMoveProvider>()));
                Assert.That(comfort.Move.leftHandMoveInput.inputActionReference.action.enabled,Is.True);
                Assert.That(comfort.Overlay.GetComponentsInChildren<Collider>(),Is.Empty);
                var jump=comfort.GetComponent<JumpInteractionGate>();
                Assert.That(jump.JumpAction.action.bindings.Any(b=>b.path=="<XRController>{RightHand}/secondaryButton"),Is.True);
                Assert.That(jump.Jump.enabled,Is.True);
                Assert.That(ShaderUtil.GetShaderMessages(comfort.OverlayShader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),Is.False);
                var panel=game.Panel;Assert.That(panel.ComfortMovement,Is.Not.Null);Assert.That(panel.ComfortDots,Is.Not.Null);
                panel.ComfortMovement.onClick.Invoke();Assert.That(comfort.SkipMovement,Is.False);
                Assert.That(panel.ComfortMovement.GetComponentInChildren<TMPro.TMP_Text>().text,Does.Contain("Smooth"));
                panel.ComfortDots.onClick.Invoke();Assert.That(comfort.MotionDots,Is.False);
                Assert.That(panel.ComfortDots.GetComponentInChildren<TMPro.TMP_Text>().text,Does.Contain("Off"));
                panel.ComfortMovement.onClick.Invoke();panel.ComfortDots.onClick.Invoke();
                Assert.That(comfort.SkipMovement&&comfort.MotionDots,Is.True);
                Assert.That(jump.Jump.enabled,Is.True);
                foreach(var button in new[]{panel.ComfortMovement,panel.ComfortDots})
                {
                    var rect=(RectTransform)button.transform;
                    var bounds=new Vector3[4];rect.GetWorldCorners(bounds);
                    foreach(var corner in bounds)Assert.That(((RectTransform)panel.PanelContent.transform).rect.Contains(panel.PanelContent.transform.InverseTransformPoint(corner)),Is.True);
                }
            }
        }

        [UnityTest]
        public IEnumerator ConstructionEconomyFoundationsAndSupport()
        {
            {
                game.enabled=false;
                foreach(var entry in new[]{("Normal",.8f,1f),("Medium",1.8f,1.25f),("High",3.2f,1.75f)})
                {
                    var (name,height,multiplier)=entry;
                    var foundation = Foundation(name);
                    var tower = Tower("Attack/Turret/Turret_L1", Vector3.right * 5);
                    float baseRange = tower.Stats.AttackRange;
                    Assert.That(foundation.Height, Is.EqualTo(height));
                    Assert.That(foundation.RangeMultiplier, Is.EqualTo(multiplier));
                    Assert.That(foundation.TowerMount.localPosition.y, Is.EqualTo(height));
                    Assert.That(foundation.GetComponent<TowerRuntime>().Kind, Is.EqualTo(TowerKind.Foundation));
                    Assert.That(foundation.GetComponent<Collider>(), Is.Not.Null);
                    Assert.That(foundation.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(10));
                    Assert.That(foundation.TryMount(tower), Is.True);
                    Assert.That(tower.transform.parent, Is.SameAs(foundation.TowerMount));
                    Assert.That(tower.transform.localPosition, Is.EqualTo(Vector3.zero));
                    Assert.That(tower.AttackRange, Is.EqualTo(baseRange * multiplier).Within(0.001f));
                    Assert.That(tower.Stats.AttackRange, Is.EqualTo(baseRange));
                    Assert.That(foundation.Unmount(tower), Is.True);
                    Assert.That(tower.AttackRange, Is.EqualTo(baseRange));
                }
                {
                    var foundation = Foundation("High");
                    var tower = Tower("Attack/Turret/Turret_L1");
                    var support = Tower("Support/NavySupportTower", Vector3.left * 3).GetComponent<NavySupportTower>();
                    foundation.TryMount(tower);
                    Physics.SyncTransforms(); support.RefreshBuffs();
                    Assert.That(tower.AttackRange, Is.EqualTo(tower.Stats.AttackRange * 1.75f * 1.25f).Within(0.001f));
                    support.enabled = false;
                    Assert.That(tower.AttackRange, Is.EqualTo(tower.Stats.AttackRange * 1.75f));
                    foundation.enabled = false;
                    Assert.That(tower.AttackRange, Is.EqualTo(tower.Stats.AttackRange));
                    foundation.enabled = true;
                    Assert.That(tower.AttackRange, Is.EqualTo(tower.Stats.AttackRange * 1.75f));
                    foundation.Unmount(tower);
                    Assert.That(tower.AttackRange, Is.EqualTo(tower.Stats.AttackRange));
                    Assert.That(tower.Stats.AttackRange, Is.EqualTo(10.4f));
                }
            }
            yield return ResetScene();
            {
                var tower=Onboard();var wallet=game.Session.Resources;var cell=tower.Cell;var foundation=cell.Foundation;
                int money=wallet.Money;
                Assert.That(construction.TryBuild(Entry(TowerKind.Foundation),cell,Quaternion.identity,out _),Is.False);
                Assert.That(construction.TryBuild(Entry(TowerKind.Turret),Cell(4,-32),Quaternion.identity,out _),Is.False);
                Assert.That(wallet.Money,Is.EqualTo(money));
                wallet.AddMoney(3000);wallet.AddExp(400);wallet.AddUpgradePoints(10);
                int points=wallet.UpgradePoints;money=wallet.Money;
                Assert.That(construction.TryGlobalUpgrade(Entry(TowerKind.Turret),out _),Is.True);
                Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.UpgradePoints,Is.LessThan(points));Assert.That(tower.TierIndex,Is.Zero);
                var nextCell=Cell(4,-32);Build(TowerKind.Foundation,nextCell);var next=Build(TowerKind.Turret,nextCell);
                Assert.That(next.TierIndex,Is.EqualTo(1));Assert.That(tower.TierIndex,Is.Zero);
                tower.Runtime.Health.TakeDamage(new DamageInfo(30));float fraction=tower.Runtime.CurrentHealth/tower.Runtime.Health.MaxHealth;
                var old=tower;Assert.That(construction.TryIndividualUpgrade(tower,out _),Is.True);tower=cell.Structure;
                Assert.That(old.Runtime.GetComponent<NavyWeapon>().enabled,Is.False);Assert.That(tower.TierIndex,Is.EqualTo(1));
                Assert.That(cell.Foundation,Is.SameAs(foundation));Assert.That(tower.transform.parent,Is.SameAs(foundation.Foundation.TowerMount));
                Assert.That(tower.Runtime.CurrentHealth/tower.Runtime.Health.MaxHealth,Is.EqualTo(fraction).Within(.0001f));
                money=wallet.Money;Assert.That(construction.TryRepair(tower,out _),Is.True);
                Assert.That(wallet.Money,Is.EqualTo(money-tower.Runtime.Stats.RepairCost));Assert.That(tower.Runtime.CurrentHealth,Is.EqualTo(tower.Runtime.Health.MaxHealth));
                money=wallet.Money;Assert.That(construction.TryRepair(tower,out _),Is.False);Assert.That(wallet.Money,Is.EqualTo(money));
                Assert.That(construction.TryIndividualUpgrade(foundation,out _),Is.True);
                Assert.That(cell.Structure,Is.SameAs(tower));Assert.That(tower.Runtime.AttackRange,Is.EqualTo(tower.Runtime.Stats.AttackRange*1.25f).Within(.001f));
                Assert.That(construction.TrySell(cell.Foundation,out _),Is.False);
                money=wallet.Money;int refund=tower.Runtime.Stats.SellValue;Assert.That(construction.TrySell(tower,out _),Is.True);
                Assert.That(cell.Structure,Is.Null);Assert.That(wallet.Money,Is.EqualTo(money+refund));
                Assert.That(construction.TrySell(tower,out _),Is.False);Assert.That(wallet.Money,Is.EqualTo(money+refund));
                yield return null;Assert.That(old==null,Is.True);
            }
        }

        [UnityTest]
        public IEnumerator TowerAndEnemyCombat()
        {
            {
                game.enabled=false;
                var enemy=Enemy();enemy.Health.Initialize(100000);
                foreach(string path in Directory.GetFiles("Assets/Prefabs/Navy/Towers","*.prefab",SearchOption.AllDirectories))
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab.GetComponent<NavyWeapon>()==null)continue;
                    var go=Object.Instantiate(prefab,origin,Quaternion.identity);spawned.Add(go);var weapon=go.GetComponent<NavyWeapon>();var fx=go.GetComponent<NavyTowerEffects>();var runtime=go.GetComponent<TowerRuntime>();
                    var rest=fx.RecoilParts.Select(t=>t.localPosition).ToArray();var accessoryRest=fx.BarrelAccessories.Select(g=>g.Parts.Select(t=>t.localPosition).ToArray()).ToArray();var rotations=fx.RecoilParts.Select(t=>t.localRotation).ToArray();var body=go.transform.position;var rotation=go.transform.rotation;var head=go.transform.Find("Visuals/YawPivot");var headPosition=head.localPosition;
                    var fired=new HashSet<int>();var seen=new HashSet<int>();var emitted=new List<NavyProjectile>();
                    weapon.Fired+=(m,p)=>{int index=Array.IndexOf(weapon.Muzzles,m);fired.Add(index);seen.Add(index);emitted.Add(p);};
                    Physics.SyncTransforms();
                    for(int step=0;seen.Count<weapon.Muzzles.Length&&step<6;step++)
                    {
                        fired.Clear();emitted.Clear();float before=enemy.CurrentHealth;
                        weapon.enabled=true;runtime.AdvanceCooldowns(10000);Assert.That(weapon.TryFire(enemy),Is.True,path);weapon.enabled=false;
                        Assert.That(emitted.Count,Is.EqualTo(fired.Count));
                        yield return new WaitForSeconds(.035f);
                        for(int i=0;i<rest.Length;i++)
                        {
                            float delta=Vector3.Distance(rest[i],fx.RecoilParts[i].localPosition);
                            if(fired.Contains(i))Assert.That(delta,Is.GreaterThan(.001f),path+" barrel "+i);else Assert.That(delta,Is.LessThan(.0001f),path+" idle barrel "+i);
                            Assert.That(Quaternion.Angle(fx.RecoilParts[i].localRotation,rotations[i]),Is.LessThan(.001f));
                            Assert.That(fx.BarrelAccessories[i].Parts.Length,Is.GreaterThan(0),path+" attachments");
                            for(int j=0;j<fx.BarrelAccessories[i].Parts.Length;j++)
                            {
                                var part=fx.BarrelAccessories[i].Parts[j];var travel=part.parent.TransformVector(part.localPosition-accessoryRest[i][j]);
                                var barrelTravel=fx.RecoilParts[i].parent.TransformVector(fx.RecoilParts[i].localPosition-rest[i]);
                                Assert.That(Vector3.Distance(travel,barrelTravel),Is.LessThan(.001f),path+" accessory "+part.name);
                            }
                        }
                        // Close targets can already be hit during the recoil animation frame.
                        var projectiles=emitted.Where(p=>p!=null).ToArray();
                        foreach(var shot in projectiles)shot.Advance(1);
                        float after=enemy.CurrentHealth;Assert.That(after,Is.LessThan(before),path);
                        foreach(var shot in projectiles)shot.Advance(.01f);
                        Assert.That(enemy.CurrentHealth,Is.EqualTo(after),"A projectile must not damage the same ship twice");
                        if(runtime.Kind==TowerKind.Slow)
                        {
                            Assert.That(enemy.Effects.SlowRemaining,Is.GreaterThan(0));
                            Assert.That(enemy.Effects.PoisonRemaining>0,Is.EqualTo(runtime.Stats.UpgradeLevel==3));
                            float health=enemy.CurrentHealth;enemy.Effects.Advance(1);
                            if(runtime.Stats.UpgradeLevel==3)Assert.That(enemy.CurrentHealth,Is.LessThan(health));
                            enemy.Effects.Clear();
                        }
                        foreach(var shot in projectiles)Object.Destroy(shot.gameObject);
                        Assert.That(go.transform.position,Is.EqualTo(body));Assert.That(go.transform.rotation,Is.EqualTo(rotation));Assert.That(head.localPosition,Is.EqualTo(headPosition));
                        yield return new WaitForSeconds(fx.RecoilDuration+.04f);
                        for(int i=0;i<rest.Length;i++)Assert.That(Vector3.Distance(rest[i],fx.RecoilParts[i].localPosition),Is.LessThan(.0001f));
                    }
                    Assert.That(seen.Count,Is.EqualTo(weapon.Muzzles.Length));Object.Destroy(go);yield return null;
                }
                {
                    var go=Actor("Towers/Attack/Cannon/Cannon_L3");var runtime=go.GetComponent<TowerRuntime>();var weapon=go.GetComponent<NavyWeapon>();Enemy();Physics.SyncTransforms();
                    runtime.FireCooldown=.5f;runtime.AbilityCooldown=.5f;int shots=weapon.ShotsFired;
                    yield return null;yield return null;
                    Assert.That(weapon.HasValidTarget,Is.True);Assert.That(weapon.ShotsFired,Is.EqualTo(shots));
                    Assert.That(Object.FindObjectsByType<NavyEffect>(FindObjectsSortMode.None).Any(e=>e.Id==NavyEffectId.WaveCharge&&e.IsLeased),Is.True);
                    Assert.That(runtime.FireCooldown,Is.LessThan(.5f));
                    var charge=Object.FindObjectsByType<NavyEffect>(FindObjectsSortMode.None).Single(e=>e.Id==NavyEffectId.WaveCharge&&e.IsLeased);
                    Assert.That(charge.ChargeProgress,Is.GreaterThan(.5f));Assert.That(charge.Loop,Is.True);
                    Assert.That(Vector3.Dot(charge.Ring.forward,charge.transform.forward),Is.GreaterThan(.999f));
                    charge.SetChargeProgress(.1f);float ringSize=charge.Ring.localScale.x,coreSize=charge.ChargeCore.localScale.x;
                    charge.SetChargeProgress(.9f);Assert.That(charge.Ring.localScale.x,Is.LessThan(ringSize));Assert.That(charge.ChargeCore.localScale.x,Is.GreaterThan(coreSize));
                    Assert.That(charge.SecondaryRing,Is.Not.Null);
                    go.SetActive(false);
                    Assert.That(Object.FindObjectsByType<NavyEffect>(FindObjectsSortMode.None).Any(e=>e.Id==NavyEffectId.WaveCharge&&e.IsLeased),Is.False);
                }
                {
                    int created=pool.InstancesCreated;
                    for(int i=0;i<25;i++){var fx=pool.Play(NavyEffectId.BulletImpact,origin);Assert.That(fx,Is.Not.Null);fx.Release();foreach(var p in fx.GetComponentsInChildren<ParticleSystem>())Assert.That(p.particleCount,Is.Zero);}
                    Assert.That(pool.InstancesCreated,Is.EqualTo(created));
                    foreach(var id in new[]{NavyEffectId.TurretFire1,NavyEffectId.CannonFire1,NavyEffectId.WaveFire,NavyEffectId.DeathLarge,NavyEffectId.CannonImpact1,NavyEffectId.Upgraded,NavyEffectId.OilMachinery})
                        for(int i=0;i<18;i++)pool.Play(id,origin);
                    Assert.That(pool.ActiveAudioVoices,Is.LessThanOrEqualTo(pool.Catalog.MaximumAudioVoices));Assert.That(pool.ActiveCount,Is.LessThanOrEqualTo(pool.Catalog.MaximumActiveEffects));
                    pool.Clear();Assert.That(pool.ActiveCount,Is.Zero);Assert.That(pool.ActiveAudioVoices,Is.Zero);
                }
            }
            yield return ResetScene();
            {
                var turret=Onboard();game.Panel.Tutorials.Close();Vector3 origin=new Vector3(1200,0,1200);
                foreach(var type in copy.Enemies)
                {
                    var actor=Object.Instantiate(type.Prefab,origin,Quaternion.identity);actor.enabled=false;
                    actor.BindAssault(new[]{origin,origin+Vector3.forward*10},game.Base.SharedBase,origin+Vector3.right,type.AttackProjectile,type.MuzzleLocal);
                    var shots=new List<NavyProjectile>();var launches=new List<Vector3>();actor.Attacked+=(p,q,shot)=>{shots.Add(shot);launches.Add(p);};
                    actor.AdvanceAssault(.001f);Assert.That(shots.Count,Is.EqualTo(1));
                    for(int i=1;i<actor.Runtime.Stats.ShotsPerAttack;i++)actor.AdvanceAssault(actor.BurstShotInterval+.0001f);
                    Assert.That(shots.Count,Is.EqualTo(actor.Runtime.Stats.ShotsPerAttack));
                    Assert.That(shots.Sum(p=>p.HostileDamage),Is.EqualTo(actor.Runtime.AttackDamage).Within(.001f));
                    if(actor.Runtime.Stats.EnemyType==EnemyKind.Battleship)
                    {
                        Assert.That(shots.Count,Is.EqualTo(8));Assert.That(launches.Distinct().Count(),Is.EqualTo(8));
                        Assert.That(shots.All(p=>p.Kind==NavyProjectileKind.Round&&p.HostileDamage<actor.Runtime.AttackDamage/4),Is.True);
                        Assert.That(actor.Runtime.Stats.ShotVisualScale,Is.LessThan(.6f));
                    }
                    int count=shots.Count;actor.AdvanceAssault(.001f);Assert.That(shots.Count,Is.EqualTo(count));
                    if(actor.Runtime.Stats.ShotsPerAttack>1)
                    {
                        actor.AdvanceAssault(actor.AttackCycleInterval);Assert.That(actor.PendingShots,Is.GreaterThan(0));
                        count=shots.Count;actor.transform.position+=Vector3.back*100;actor.AdvanceAssault(actor.BurstShotInterval+.001f);
                        Assert.That(actor.PendingShots,Is.Zero);Assert.That(shots.Count,Is.EqualTo(count),"Leaving attack range must cancel remaining burst shots");
                    }
                    foreach(var shot in shots)Object.Destroy(shot.gameObject);Object.Destroy(actor.gameObject);yield return null;
                }
                {
                    SimpleWaves();Assert.That(game.StartNextWave(),Is.True);
                    var ship=game.Waves.ActiveEnemies.Single();ship.transform.position=new Vector3(-2,0,-32);Physics.SyncTransforms();
                    float health=turret.Runtime.CurrentHealth;var position=ship.transform.position;
                    ship.AdvanceAssault(.01f);var shots=Object.FindObjectsByType<NavyProjectile>(FindObjectsSortMode.None).Where(p=>p.HostileTarget==turret.Runtime.Health).ToArray();
                    Assert.That(shots.Length,Is.EqualTo(1),"Nearby ship did not fire within its configured range");var shot=shots[0];
                    Assert.That(ship.transform.position,Is.Not.EqualTo(position));int attacks=ship.AttackCount;shot.Advance(5);
                    float after=turret.Runtime.CurrentHealth;Assert.That(after,Is.LessThan(health));shot.Advance(5);Assert.That(turret.Runtime.CurrentHealth,Is.EqualTo(after));
                    ship.AdvanceAssault(.1f);Assert.That(ship.AttackCount,Is.EqualTo(attacks));
                    int money=game.Session.Resources.Money;Assert.That(construction.TryRepair(turret,out _),Is.True);
                    Assert.That(turret.Runtime.CurrentHealth,Is.EqualTo(health));Assert.That(game.Session.Resources.Money,Is.EqualTo(money-turret.Runtime.Stats.RepairCost));
                    var cell=turret.Cell;var foundation=cell.Foundation;turret.Runtime.Health.Initialize(1,0);money=game.Session.Resources.Money;
                    ship.AdvanceAssault(ship.Runtime.Stats.AttackInterval);
                    foreach(var projectile in Object.FindObjectsByType<NavyProjectile>(FindObjectsSortMode.None).Where(p=>p.HostileTarget==turret.Runtime.Health))projectile.Advance(5);
                    Assert.That(cell.Structure,Is.Null);Assert.That(cell.Foundation,Is.SameAs(foundation));Assert.That(game.Session.Resources.Money,Is.EqualTo(money));yield return null;
                }
            }
        }

        [UnityTest]
        public IEnumerator PanelControlsAndTutorials()
        {
            {
                var viewer=panel.Interaction.PhysicalCamera.transform;var originalPose=(position:viewer.position,rotation:viewer.rotation);
                var headset=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.XR.XRHMD>();
                var pose=viewer.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();bool wasTracking=pose.enabled;pose.enabled=false;
                try
                {
                    panel.Tutorials.FaceInitialSelectionWhenTracked();var anchor=panel.Tutorials.PopupAnchor;var before=anchor.position;
                    viewer.rotation=Quaternion.Euler(0,137,0);yield return null;yield return null;
                    Assert.That(anchor.position,Is.EqualTo(before),"Wait for actual headset tracking before the one-time spawn alignment");
                    using(var state=UnityEngine.InputSystem.LowLevel.StateEvent.From(headset,out var pointer))
                    {
                        headset.isTracked.WriteValueIntoEvent(1f,pointer);
                        headset.trackingState.WriteValueIntoEvent((int)(UnityEngine.XR.InputTrackingState.Position|UnityEngine.XR.InputTrackingState.Rotation),pointer);
                        UnityEngine.InputSystem.InputSystem.QueueEvent(pointer);
                    }
                    yield return null;yield return null;yield return null;yield return null;
                    Assert.That(Vector3.Angle(viewer.forward,anchor.position-viewer.position),Is.LessThan(.5f),"The first valid headset pose must face the faction popup");
                    Assert.That(Vector3.Distance(viewer.position,anchor.position),Is.EqualTo(panel.Tutorials.OpenDistance).Within(.02f));
                    var placed=anchor.position;var facing=anchor.rotation;viewer.rotation=Quaternion.Euler(0,215,0);yield return null;yield return null;
                    Assert.That(anchor.position,Is.EqualTo(placed));Assert.That(anchor.rotation,Is.EqualTo(facing),"The popup stays in the world after spawn alignment");
                }
                finally {UnityEngine.InputSystem.InputSystem.RemoveDevice(headset);viewer.SetPositionAndRotation(originalPose.position,originalPose.rotation);pose.enabled=wasTracking;}
                var popup=panel.Tutorials.Current;var cards=popup.GetComponent<FactionSelectionView>();
                Assert.That(cards,Is.Not.Null);Assert.That(cards.Cards.activeSelf,Is.True);Assert.That(popup.Body.gameObject.activeSelf,Is.False);
                Assert.That(cards.Navy.interactable,Is.True);Assert.That(cards.Army.interactable,Is.EqualTo(game.ArmyStartAvailable));Assert.That(cards.AirForce.interactable,Is.EqualTo(game.AirForceStartAvailable));
                var navy=cards.Navy.GetComponent<UnityEngine.UI.Image>().color;var army=cards.Army.GetComponent<UnityEngine.UI.Image>().color;var air=cards.AirForce.GetComponent<UnityEngine.UI.Image>().color;
                Assert.That(navy.b,Is.GreaterThan(navy.r));Assert.That(army.g,Is.GreaterThan(army.r));Assert.That(Mathf.Abs(air.r-air.b),Is.LessThan(.1f));Assert.That(air.maxColorComponent,Is.LessThan(.8f));
                foreach(var button in new[]{cards.Navy,cards.Army,cards.AirForce})
                {
                    var rect=(RectTransform)button.transform;Assert.That(rect.rect.height,Is.GreaterThan(450));
                    Assert.That(button.GetComponentInChildren<TMPro.TMP_Text>().text,Does.Contain("\n"));
                }
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(game.State,Is.EqualTo(NavyGameState.FactionSelection));
                cards.Navy.onClick.Invoke();Assert.That(game.State,Is.EqualTo(NavyGameState.Tutorial));
                var controls=copy.Tutorial.Single(t=>t.PopupId=="CommanderMode");var management=copy.Tutorial.Single(t=>t.PopupId=="BuyTower");
                Assert.That(controls.Instructions.Split('\n').Length,Is.LessThanOrEqualTo(3));Assert.That(management.Instructions.Split('\n').Length,Is.LessThanOrEqualTo(4));
                var resources=copy.Tutorial.Single(t=>t.Title.Contains("Money, EXP"));
                Assert.That(resources.Instructions,Does.Contain("raises faction rank"));Assert.That(resources.Instructions,Does.Contain("gold coins"));
                foreach(var lesson in panel.Tutorials.PopupPrefabs)foreach(var page in lesson.Definition.Pages)Assert.That(page,Does.StartWith("•"),lesson.Definition.Id);
                game.Tutorial.Next();yield return new WaitForSecondsRealtime(.2f);
                Assert.That(((RectTransform)panel.Tutorials.Current.transform).rect.height,Is.EqualTo(460));
            }
            yield return ResetScene();
            {
                {
                    var tower=Onboard();var panel=game.Panel;panel.SetCommander(true);panel.Tutorials.Close();panel.CloseMap.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(.17f);Assert.That(panel.CommanderOpen,Is.False);Assert.That(panel.PanelContent.activeSelf,Is.False);
                    Assert.That(panel.Hud.Collapsed.activeInHierarchy,Is.True);
                    panel.ShowPhysicalPanel();var previous=panel.transform.position;
                    var origin=panel.Interaction.PhysicalCamera.GetComponentInParent<XROrigin>();origin.transform.position+=Vector3.right*6;Physics.SyncTransforms();
                    panel.Interaction.HandleRay(new Ray(tower.transform.position+Vector3.up*20,Vector3.down),true);
                    Assert.That(construction.Selected,Is.SameAs(tower));Assert.That(panel.PanelContent.activeSelf,Is.True);
                    Assert.That(Vector3.Distance(previous,panel.transform.position),Is.GreaterThan(4));
                    var offset=panel.transform.position-origin.Camera.transform.position;offset.y=0;Assert.That(offset.magnitude,Is.EqualTo(panel.OpenDistance).Within(.02f));
                }
                {
                    var hud=game.Panel.Hud;Assert.That(hud.EconomyLabels.Length,Is.EqualTo(2));
                    Assert.That(((RectTransform)hud.Collapsed.transform).sizeDelta,Is.EqualTo(new Vector2(350,460)));
                    Assert.That(((RectTransform)hud.Expanded.transform).sizeDelta,Is.EqualTo(new Vector2(520,970)));
                    game.Session.Resources.AddMoney(137);game.Session.Resources.AddExp(120);
                    foreach(var label in hud.EconomyLabels)
                    {Assert.That(label.text,Does.Contain(game.Session.Resources.Money.ToString("N0")));Assert.That(label.text,Does.Contain(game.Session.RankName));Assert.That(label.text,Does.Contain("RANK "+game.Session.RankNumber));}
                }
                {
                    var origin=Object.FindAnyObjectByType<XROrigin>();var move=origin.GetComponentInChildren<ContinuousMoveProvider>();
                    var input=move.leftHandMoveInput;var source=input.inputSourceMode;
                    // Exercise the Quest path: desktop WASD/gravity does not run on Android.
                    var desktop=origin.GetComponent<DesktopNavigation>();desktop.enabled=false;
                    try
                    {
                        input.inputSourceMode=XRInputValueReader.InputSourceMode.ManualValue;input.manualValue=Vector2.right;
                        Assert.That(move.mediator.xrOrigin,Is.SameAs(origin));
                        var start=origin.transform.position;float until=Time.time+.3f;int frames=0;while(Time.time<until||frames++<8)yield return null;
                        var body=origin.GetComponent<CharacterController>();
                        Assert.That(origin.transform.position.x-start.x,Is.GreaterThan(.2f),"start="+start+" end="+origin.transform.position+" input="+input.ReadValue()+" move="+move.enabled+" elapsed="+(Time.time-until+.3f)+" delta="+Time.deltaTime+" flags="+body.collisionFlags+" center="+body.center+" height="+body.height+" transformer="+move.mediator.bodyTransformer.isActiveAndEnabled+" colliders="+string.Join(",",Physics.OverlapCapsule(body.bounds.min+Vector3.up*.25f,body.bounds.max-Vector3.up*.25f,.3f).Select(c=>c.name)));
                        game.Panel.SetCommander(true);yield return null;start=origin.transform.position;
                        until=Time.time+.2f;while(Time.time<until)yield return null;
                        Assert.That(Vector3.Distance(origin.transform.position,start),Is.GreaterThan(.2f),"Overview must leave real XR movement running");
                        game.Panel.SetCommander(false);Assert.That(move.enabled,Is.True);
                    }
                    finally{input.manualValue=Vector2.zero;input.inputSourceMode=source;desktop.enabled=true;}
                }
                game.Panel.BeginConstruction(Entry(TowerKind.Foundation));game.Panel.Tutorials.Close();
                yield return new WaitForSecondsRealtime(.17f);Assert.That(game.Panel.PanelContent.activeSelf,Is.False);Assert.That(game.Panel.Preview.Entry,Is.Not.Null);
                game.Panel.Preview.Cancel();game.Panel.ShowPhysicalPanel();
                Assert.That(game.Panel.Hud.GetComponentsInChildren<TacticalMapOverlay>(true).Length,Is.EqualTo(2));
            }
            yield return ResetScene();
            {
                Onboard();panel.Tutorials.Close();panel.HideForPlacement();yield return new WaitForSecondsRealtime(.17f);
                panel.HandleOverviewButton();Assert.That(panel.CommanderOpen&&panel.ManagementVisible,Is.True);
                bool map=panel.Hud.CompactVisible;panel.ToggleMinimap();Assert.That(panel.Hud.CompactVisible,Is.EqualTo(!map));Assert.That(panel.CommanderOpen,Is.True);
                panel.HandleOverviewButton();yield return new WaitForSecondsRealtime(.17f);Assert.That(panel.ManagementVisible||panel.CommanderOpen||panel.AchievementsOpen,Is.False,"X closes overview");
                panel.ToggleVisible();Assert.That(panel.ManagementVisible&&!panel.AchievementsOpen&&!panel.CommanderOpen,Is.True);
                panel.HandleOverviewButton();Assert.That(panel.AchievementsOpen,Is.True);panel.HandleOverviewButton();Assert.That(panel.AchievementsOpen,Is.False);Assert.That(panel.SettingsOpen,Is.True);
                panel.HandleOverviewButton();Assert.That(panel.SettingsOpen||panel.AchievementsOpen,Is.False);
                Assert.That(panel.Tutorials.PopupPrefabs.Any(p=>p.Definition.Id=="Achievements"),Is.True);Assert.That(panel.Tutorials.PopupPrefabs.Any(p=>p.Definition.Id=="ResourcePickups"),Is.True);
                Assert.That(copy.Tutorial.Single(t=>t.PopupId=="Achievements").Instructions,Does.Contain("Upgrade Points"));
                SimpleWaves(4);Assert.That(game.StartNextWave(),Is.True);
                var foundation=Build(TowerKind.Foundation,Cell(8,-32));var oil=Build(TowerKind.Resource,foundation.Cell);yield return null;
                var steam=Object.FindObjectsByType<NavyEffect>().Single(e=>e.IsLeased&&e.Id==NavyEffectId.OilSteam);
                float rate=(oil.Runtime.Stats.ResourceGenerationAmount+oil.Runtime.Stats.ResourceExpGenerationAmount+oil.Runtime.Stats.ResourceUpgradePointGenerationAmount)/oil.Runtime.Stats.ResourceGenerationInterval;
                Assert.That(steam.ProductionRate,Is.EqualTo(rate).Within(.001f));
                foreach(var p in steam.GetComponentsInChildren<ParticleSystem>())Assert.That(p.emission.rateOverTime.constant,Is.EqualTo(rate).Within(.001f));
                int deaths=pool.PlayCount(NavyEffectId.DeathMedium);oil.Runtime.Health.TakeDamage(new DamageInfo(100000));
                yield return null;Assert.That(pool.PlayCount(NavyEffectId.DeathMedium),Is.EqualTo(deaths+1));Assert.That(foundation.Cell.Structure,Is.Null);
            }
        }

        [UnityTest]
        public IEnumerator PlayerMovementAndComfort()
        {
            {
                Onboard();game.Panel.Tutorials.Close();var origin=game.Panel.Interaction.PhysicalCamera.GetComponentInParent<XROrigin>();
                var gate=origin.GetComponent<JumpInteractionGate>();var jump=gate.Jump;
                Assert.That(gate.JumpAction.action.bindings.Any(b=>b.path=="<XRController>{RightHand}/secondaryButton"),Is.True);
                var pose=origin.Camera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();bool tracking=pose.enabled;
                var body=origin.GetComponent<CharacterController>();body.enabled=false;origin.transform.position=new Vector3(-8,2,-32);body.enabled=true;Physics.SyncTransforms();
                yield return new WaitForSeconds(1.2f);float baseline=origin.transform.position.y;
                Assert.That(baseline,Is.GreaterThan(-.5f));Assert.That(jump.CanJump(),Is.True);
                jump.Jump();yield return new WaitForSeconds(.18f);Assert.That(origin.transform.position.y,Is.GreaterThan(baseline+.08f));
                Assert.That(jump.CanJump(),Is.True,"One air jump should remain");jump.Jump();yield return new WaitForSeconds(.12f);
                Assert.That(jump.CanJump(),Is.False,"A third jump is forbidden");
                game.Panel.SetCommander(true);game.Panel.SetCommander(false);game.Panel.Tutorials.Close();Assert.That(jump.CanJump(),Is.False,"Opening a map cannot reset the air allowance");
                yield return new WaitForSeconds(1.4f);Assert.That(jump.CanJump(),Is.True);Assert.That(origin.transform.position.y,Is.EqualTo(baseline).Within(.12f));Assert.That(pose.enabled,Is.EqualTo(tracking));
                game.Panel.Preview.Begin(Entry(TowerKind.Foundation));yield return null;Assert.That(gate.Blocked,Is.True);Assert.That(jump.enabled,Is.True);Assert.That(gate.ReadIsPerformed(),Is.False);game.Panel.Preview.Cancel();
            }
            yield return ResetScene();
            {
                Onboard();panel.Tutorials.Close();
                var comfort=panel.Interaction.PhysicalCamera.GetComponentInParent<ComfortLocomotion>();
                var body=comfort.Body;comfort.GetComponent<DesktopNavigation>().enabled=false;
                body.enabled=false;comfort.transform.SetPositionAndRotation(new Vector3(-8,2,-32),Quaternion.identity);body.enabled=true;
                comfort.Viewer.transform.localRotation=Quaternion.identity;Physics.SyncTransforms();
                yield return new WaitForSeconds(1.1f);Assert.That(comfort.IsGrounded,Is.True);
                var start=comfort.transform.position;
                panel.SetCommander(true);panel.Tutorials.Close();panel.Preview.Begin(Entry(TowerKind.Foundation));
                Assert.That(comfort.TrySkip(Vector2.up*.1f),Is.False);
                Assert.That(comfort.TrySkip(Vector2.up),Is.True);
                Assert.That(comfort.TrySkip(Vector2.up),Is.False,"A held stick cannot overlap steps");
                bool moved=false;float timeout=Time.realtimeSinceStartup+2;
                while(comfort.IsSkipping&&Time.realtimeSinceStartup<timeout)
                {
                    if(!moved&&Vector3.ProjectOnPlane(comfort.transform.position-start,Vector3.up).magnitude>.1f)
                    {moved=true;Assert.That(comfort.Overlay.FadeAlpha,Is.EqualTo(1).Within(.001f));}
                    yield return null;
                }
                Assert.That(moved,Is.True);Assert.That(comfort.IsSkipping,Is.False);Assert.That(comfort.Overlay.FadeAlpha,Is.Zero);
                Assert.That(comfort.transform.position.z-start.z,Is.EqualTo(comfort.SkipDistance).Within(.08f));
                Assert.That(comfort.transform.position.y,Is.EqualTo(start.y).Within(.08f));
                panel.Preview.Cancel();panel.SetCommander(false);

                var wall=new GameObject("Test invisible border");spawned.Add(wall);wall.layer=9;
                wall.transform.position=comfort.transform.position+new Vector3(0,2,.55f);
                wall.AddComponent<BoxCollider>().size=new Vector3(4,4,.05f);Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(.5f);start=comfort.transform.position;
                Assert.That(comfort.TrySkip(Vector2.up),Is.True);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(comfort.transform.position.z-start.z,Is.LessThan(.4f),"CharacterController must sweep against thin safety walls");
                Assert.That(body.enabled,Is.True);wall.SetActive(false);

                yield return new WaitForSecondsRealtime(.5f);start=comfort.transform.position;
                Assert.That(comfort.TrySkip(Vector2.up),Is.True);comfort.SetSkipMovement(false);
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(comfort.IsSkipping,Is.False);Assert.That(comfort.Overlay.FadeAlpha,Is.Zero);
                Assert.That(comfort.transform.position.z,Is.EqualTo(start.z).Within(.01f));

                var platform=new GameObject("Isolated safe ground");spawned.Add(platform);
                platform.transform.position=Origin-Vector3.up*.1f;platform.AddComponent<BoxCollider>().size=new Vector3(4,.2f,1);
                body.enabled=false;comfort.transform.position=Origin+new Vector3(0,.15f,.2f);body.enabled=true;Physics.SyncTransforms();
                comfort.SetSkipMovement(true);yield return new WaitForSecondsRealtime(.6f);
                Assert.That(comfort.IsGrounded,Is.True);Assert.That(comfort.TrySkip(Vector2.up),Is.False,"Do not blink over unsupported water or gaps");

                var ramp=new GameObject("Test walkable ramp");spawned.Add(ramp);
                ramp.transform.SetPositionAndRotation(Origin+new Vector3(10,1,0),Quaternion.Euler(-20,0,0));
                ramp.AddComponent<BoxCollider>().size=new Vector3(4,.2f,8);
                body.enabled=false;comfort.transform.position=Origin+new Vector3(10,2,-2);body.enabled=true;Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(1.1f);start=comfort.transform.position;
                Assert.That(comfort.TrySkip(Vector2.up),Is.True);yield return new WaitForSecondsRealtime(.5f);
                Assert.That(comfort.transform.position.y-start.y,Is.InRange(.25f,.6f),"Climb supported slopes");
                Assert.That(comfort.TrySkip(Vector2.down),Is.True);yield return new WaitForSecondsRealtime(.4f);
                Assert.That(comfort.transform.position.y,Is.EqualTo(start.y).Within(.08f),"Descend without falling");
            }
            yield return ResetScene();
            {
                var comfort=panel.Interaction.PhysicalCamera.GetComponentInParent<ComfortLocomotion>();
                var overlay=comfort.Overlay;var move=comfort.Move;var reader=move.leftHandMoveInput;
                Assert.That(reader.bypass,Is.Not.Null);comfort.enabled=false;Assert.That(reader.bypass,Is.Null);
                comfort.enabled=true;Assert.That(reader.bypass,Is.Not.Null);
                var head=comfort.Viewer.transform;var headPosition=head.localPosition;var headRotation=head.localRotation;
                var navigation=comfort.GetComponent<DesktopNavigation>();bool desktopEnabled=navigation.enabled;navigation.enabled=false;
                var pose=head.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();bool tracked=pose.enabled;pose.enabled=false;
                var providers=comfort.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>();
                var providerStates=providers.Select(p=>p.enabled).ToArray();foreach(var provider in providers)provider.enabled=false;
                var body=comfort.Body;bool bodyEnabled=body.enabled;body.enabled=false;
                try
                {
                comfort.enabled=false;overlay.SetCues(true);yield return null;yield return null;
                Assert.That(overlay.transform.parent,Is.EqualTo(head.parent),"Dots belong to the physical tracking frame");
                Assert.That(overlay.CuesVisible,Is.False,"Rest frames fade out while stationary");
                var anchors=Enumerable.Range(0,overlay.DotCount).Select(overlay.AnchorInTrackingSpace).ToArray();
                Vector3 WorldAnchor()=>overlay.transform.TransformPoint(anchors[0]);
                var initial=comfort.Viewer.WorldToViewportPoint(WorldAnchor());
                head.localRotation=headRotation*Quaternion.Euler(0,25,0);overlay.AdvanceMotion(.02f);yield return null;
                Assert.That(comfort.Viewer.WorldToViewportPoint(WorldAnchor()).x,Is.LessThan(initial.x-.1f),"Real head turns change the view of a fixed dot");
                Assert.That(overlay.TargetVisibility,Is.Zero,"Physical head turning alone adds no artificial motion");
                head.localRotation=headRotation*Quaternion.Euler(-20,0,0);overlay.AdvanceMotion(.02f);yield return null;
                Assert.That(Mathf.Abs(comfort.Viewer.WorldToViewportPoint(WorldAnchor()).y-initial.y),Is.GreaterThan(.1f));
                head.localRotation=headRotation;head.localPosition=headPosition+Vector3.right*.2f;overlay.AdvanceMotion(.02f);yield return null;
                Assert.That(comfort.Viewer.WorldToViewportPoint(WorldAnchor()).x,Is.LessThan(initial.x-.01f),"Physical translation produces parallax");
                Assert.That(overlay.Visibility,Is.EqualTo(0).Within(.001f),"Room-scale movement alone leaves the cues hidden");
                head.SetLocalPositionAndRotation(headPosition,headRotation);overlay.AdvanceMotion(.02f);
                var beforeTravel=comfort.Viewer.WorldToViewportPoint(WorldAnchor());
                void Travel(Vector3 velocity,int steps=30)
                {for(int i=0;i<steps;i++){comfort.transform.position+=velocity*.02f;overlay.AdvanceMotion(.02f);}}
                Travel(Vector3.forward*3);float walking=overlay.Visibility;
                Assert.That(walking,Is.InRange(.25f,.5f));Assert.That(overlay.CuesVisible,Is.True);
                Assert.That(Vector3.Distance(comfort.Viewer.WorldToViewportPoint(WorldAnchor()),beforeTravel),Is.LessThan(.0001f),"Stick travel leaves the physical rest frame stationary in view");
                Travel(Vector3.forward*7);Assert.That(overlay.Visibility,Is.GreaterThan(walking+.25f),"Faster virtual travel makes cues clearer");
                for(int i=0;i<30;i++){comfort.transform.Rotate(0,1.8f,0);overlay.AdvanceMotion(.02f);}
                Assert.That(overlay.TargetVisibility,Is.EqualTo(.8f).Within(.01f));
                Assert.That(Vector3.Distance(comfort.Viewer.WorldToViewportPoint(WorldAnchor()),beforeTravel),Is.LessThan(.0001f),"Artificial turning does not move the rest frame");
                Travel(Vector3.up*4);Assert.That(overlay.Visibility,Is.GreaterThan(walking+.3f),"Virtual jumping/falling strengthens visibility");
                float moving=overlay.Visibility;overlay.AdvanceMotion(.02f);
                Assert.That(overlay.TargetVisibility,Is.Zero);Assert.That(overlay.Visibility,Is.GreaterThan(0).And.LessThan(moving),"Stopping fades the dots gradually");
                for(int i=0;i<120;i++)overlay.AdvanceMotion(.02f);
                Assert.That(overlay.Visibility,Is.LessThan(.005f));Assert.That(overlay.CuesVisible,Is.False);
                overlay.SetCues(false);overlay.SetCues(true);overlay.AdvanceMotion(.02f);
                for(int i=0;i<anchors.Length;i++)Assert.That(overlay.AnchorInTrackingSpace(i),Is.EqualTo(anchors[i]),"Visibility never recenters physical anchors");
                Travel(Vector3.forward*8);
                overlay.SetFade(1);comfort.transform.position+=Vector3.forward*1.1f;overlay.AdvanceMotion(.02f);
                Assert.That(overlay.Visibility,Is.Zero,"Blink displacement is covered by the fade, without a motion pulse");
                overlay.SetFade(0);overlay.AdvanceMotion(.02f);Assert.That(overlay.TargetVisibility,Is.Zero);
                Travel(Vector3.forward*8);yield return null;
                Assert.That(overlay.CuesVisible,Is.True);Assert.That(overlay.DotCount,Is.EqualTo(12));
                var mesh=overlay.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount,Is.GreaterThan(0));
                foreach(var vertex in mesh.vertices)
                {
                    var projected=comfort.Viewer.WorldToViewportPoint(overlay.transform.TransformPoint(vertex));
                    Assert.That(Mathf.Abs(projected.x*2-1)>.3f||Mathf.Abs(projected.y*2-1)>.65f,Is.True,"The initial rest frame leaves the centre clear");
                }
                Assert.That(mesh.colors32.Any(c=>c.b>c.g&&c.g>c.r&&c.a>0),Is.True,"Light-blue cues");
                var view=comfort.Viewer;int width=Mathf.RoundToInt(800*view.aspect);
                var target=new RenderTexture(width,800,24);var pixels=new Texture2D(width,800,TextureFormat.RGB24,false);
                var previous=RenderTexture.active;int mask=view.cullingMask,layer=overlay.gameObject.layer;var clear=view.clearFlags;var background=view.backgroundColor;
                try
                {
                    overlay.gameObject.layer=31;view.cullingMask=1<<31;view.clearFlags=CameraClearFlags.SolidColor;
                    foreach(var backdrop in new[]{new Color(.04f,.04f,.04f),new Color(.93f,.93f,.93f)})
                    {
                        view.backgroundColor=backdrop;
                        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(view,new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=target});
                        RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,width,800),0,0);pixels.Apply();var rendered=pixels.GetPixels();
                        Assert.That(rendered.Count(c=>c.b>c.r+.15f&&c.g>c.r+.08f),Is.GreaterThan(100),"Blue dots remain distinct against dark and bright scenery");
                        if(backdrop.r>.5f)
                        {
                            Assert.That(rendered.Count(c=>Mathf.Max(c.r,Mathf.Max(c.g,c.b))<.75f),Is.GreaterThan(30),"Dark outlines contrast with the bright background");
                        }
                        Assert.That(Vector4.Distance(pixels.GetPixel(width/2,400),pixels.GetPixel(0,0)),Is.LessThan(.01f),"The centre stays clear");
                    }
                }
                finally
                {overlay.gameObject.layer=layer;view.cullingMask=mask;view.clearFlags=clear;view.backgroundColor=background;RenderTexture.active=previous;Object.Destroy(target);Object.Destroy(pixels);}
                overlay.SetCues(false);overlay.SetFade(1);yield return null;yield return null;
                Assert.That(overlay.CuesVisible,Is.False);Assert.That(mesh.colors32.All(c=>c.a==255&&c.r==0&&c.g==0&&c.b==0),Is.True,"Fade still covers the view with dots off");
                overlay.SetFade(0);yield return null;Assert.That(mesh.vertexCount,Is.Zero);
                }
                finally
                {
                    for(int i=0;i<providers.Length;i++)providers[i].enabled=providerStates[i];
                    body.enabled=bodyEnabled;pose.enabled=tracked;navigation.enabled=desktopEnabled;
                }
            }
        }

        [UnityTest]
        public IEnumerator NavalRoutesAndDifficulty()
        {
            {
                {
                    var stats=copy.Enemies[0].Prefab.GetComponent<EnemyRuntime>().Stats;
                    var bytes=File.ReadAllBytes(AssetDatabase.GetAssetPath(stats));var actor=Object.Instantiate(copy.Enemies[0].Prefab);copy.ScaleEnemies=true;
                    copy.ScaleSpawn(actor.Runtime,1);float early=actor.Runtime.Health.MaxHealth,damage=actor.Runtime.AttackDamage;
                    copy.ScaleSpawn(actor.Runtime,15);Assert.That(actor.Runtime.Health.MaxHealth,Is.GreaterThan(early));Assert.That(actor.Runtime.AttackDamage,Is.GreaterThan(damage));
                    copy.ScaleSpawn(actor.Runtime,30);Assert.That(actor.Runtime.AttackInterval,Is.GreaterThanOrEqualTo(.1f));Assert.That(actor.Runtime.MovementSpeed,Is.LessThanOrEqualTo(stats.MovementSpeed*1.5f));
                    Assert.That(File.ReadAllBytes(AssetDatabase.GetAssetPath(stats)),Is.EqualTo(bytes));Assert.That(stats.MaxHealth,Is.EqualTo(early));Object.DestroyImmediate(actor.gameObject);
                }
                var turret=Onboard();Assert.That(game.Waves.Routes.Select(r=>r.Id),Is.EquivalentTo(new[]{"South","West","East","WestCurve","EastCurve"}));
                foreach(var enemy in copy.Enemies)for(int route=0;route<game.Waves.Routes.Length;route++)Assert.That(game.Waves.SafeRoute(route,enemy.Prefab),Is.Not.Null);
                var prefab=copy.Enemies[0].Prefab;var raw=game.Waves.SafeRoute(3,prefab);var smooth=game.Waves.SmoothRoute(raw,prefab);
                Assert.That(smooth.Length,Is.GreaterThan(raw.Length));
                float DistanceToSegment(Vector3 p,Vector3 a,Vector3 b){var delta=b-a;return Vector3.Distance(p,a+delta*Mathf.Clamp01(Vector3.Dot(p-a,delta)/delta.sqrMagnitude));}
                Assert.That(smooth.Any(p=>Enumerable.Range(1,raw.Length-1).Min(i=>DistanceToSegment(p,raw[i-1],raw[i]))>.1f),Is.True,"Water routes are curved, rather than just subdivided straight lines");
                foreach(var point in smooth.Where(p=>Vector3.Distance(p,game.Base.NavalEntry.position)>12))Assert.That(game.Regions.At(point),Is.EqualTo(BattlefieldRegion.Ocean));
                var mover=Object.Instantiate(prefab,new Vector3(0,0,-48),Quaternion.identity);spawned.Add(mover.gameObject);
                var path=new[]{new Vector3(0,0,-48),new Vector3(0,0,-47.9f),new Vector3(0,0,-47.8f),new Vector3(0,0,-20)};
                mover.BindAssault(path,game.Base.SharedBase,game.Base.NavalEntry.position+Vector3.up*.9f,copy.Enemies[0].AttackProjectile,copy.Enemies[0].MuzzleLocal);
                float speed=mover.Runtime.MovementSpeed;mover.AdvanceAssault(.5f);Assert.That(mover.transform.position.z,Is.EqualTo(-48+speed*.5f).Within(.01f),"Dense route samples must not slow ships");
                mover.transform.rotation=Quaternion.LookRotation(Vector3.right);var rotation=mover.transform.rotation;mover.MoveTowards(mover.transform.position+Vector3.forward*10,.02f);
                Assert.That(Quaternion.Angle(rotation,mover.transform.rotation),Is.GreaterThan(0).And.LessThan(3),"Ships turn progressively, like the aircraft");Object.DestroyImmediate(mover.gameObject);
                int money=game.Session.Resources.Money;
                Assert.That(construction.TryBuild(Entry(TowerKind.Foundation),Cell(-24,-44),Quaternion.identity,out var why),Is.False);
                Assert.That(why,Does.Contain("lanes"));Assert.That(game.Session.Resources.Money,Is.EqualTo(money));
                Assert.That(game.Waves.IsShippingLane(construction.Grid.World(Cell())),Is.False);
                SimpleWaves(0,24,.1f);copy.RandomizeWaterRoutes=true;
                var random=UnityEngine.Random.state;UnityEngine.Random.InitState(314159);var directions=new HashSet<int>();
                try
                {
                    Assert.That(game.StartNextWave(),Is.True);float until=Time.realtimeSinceStartup+10;
                    while((game.State==NavyGameState.WaveActive||game.State==NavyGameState.WaveCompleted)&&Time.realtimeSinceStartup<until)
                    {
                        foreach(var ship in game.Waves.ActiveEnemies.ToArray())
                        {var bar=ship.GetComponentInChildren<HealthBarView>();Assert.That(bar,Is.Not.Null);Assert.That(bar.Health,Is.SameAs(ship.Runtime.Health));Assert.That(bar.Label,Is.Not.Empty);directions.Add(ship.transform.position.x< -10?-1:ship.transform.position.x>10?1:0);ship.Runtime.TakeDamage(new DamageInfo(10000,DamageKind.Energy,turret.Runtime));}
                        yield return null;
                    }
                    Assert.That(directions,Is.EquivalentTo(new[]{-1,0,1}));Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));
                }
                finally{UnityEngine.Random.state=random;}
            }
        }

        [UnityTest]
        public IEnumerator WaveProgressionAndRestart()
        {
            {
                var tower=Onboard();
                foreach(var cell in new[]{Cell(4,-32),Cell(-4,-24),Cell(4,-24)}){Build(TowerKind.Foundation,cell);Build(TowerKind.Turret,cell);}
                Assert.That(game.StartNextWave(),Is.True);float combatUntil=Time.realtimeSinceStartup+30;int health=(int)game.Base.SharedBase.Health.CurrentHealth;
                while((game.State==NavyGameState.WaveActive||game.State==NavyGameState.WaveCompleted)&&Time.realtimeSinceStartup<combatUntil)yield return null;
                Assert.That(tower.Runtime.GetComponent<NavyWeapon>().ShotsFired,Is.GreaterThan(0));
                Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation),"Real tower fire did not defeat the moving ships: "+string.Join("; ",game.Waves.ActiveEnemies.Select(e=>e.transform.position+" HP="+e.Runtime.CurrentHealth+" attacks="+e.AttackCount)));
                Assert.That(game.Session.Resources.Money,Is.GreaterThan(400));Assert.That(game.Base.SharedBase.Health.CurrentHealth,Is.EqualTo(health));
                {
                    SimpleWaves(0,2,.35f);int money=game.Session.Resources.Money,exp=game.Session.Resources.Exp,points=game.Session.Resources.UpgradePoints;
                    Assert.That(game.StartNextWave(),Is.True);Assert.That(game.StartNextWave(),Is.False);Assert.That(game.Waves.ScheduledCount,Is.EqualTo(2));
                    var first=game.Waves.ActiveEnemies.Single();var stats=first.Runtime.Stats;first.Runtime.TakeDamage(new DamageInfo(10000,DamageKind.Energy,tower.Runtime));
                    first.Runtime.TakeDamage(new DamageInfo(10000,DamageKind.Energy,tower.Runtime));Assert.That(game.State,Is.EqualTo(NavyGameState.WaveActive));
                    float until=Time.realtimeSinceStartup+4;while(game.Waves.SpawnedCount<2&&Time.realtimeSinceStartup<until)yield return null;
                    Assert.That(game.Waves.SpawnedCount,Is.EqualTo(2));game.Waves.ActiveEnemies.Single().Runtime.TakeDamage(new DamageInfo(10000,DamageKind.Energy,tower.Runtime));
                    until=Time.realtimeSinceStartup+3;while(game.State!=NavyGameState.Preparation&&Time.realtimeSinceStartup<until)yield return null;
                    Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));Assert.That(game.Session.Resources.Money,Is.EqualTo(money+stats.MoneyReward*2+20));
                    Assert.That(game.Session.Resources.Exp,Is.EqualTo(exp+stats.ExpReward*2+10));Assert.That(game.Session.Resources.UpgradePoints,Is.EqualTo(points+1));
                    yield return null;Assert.That(game.Session.Resources.Money,Is.EqualTo(money+stats.MoneyReward*2+20));
                }
                {
                    SimpleWaves();
                    for(int wave=game.Waves.CurrentWave+1;wave<=20;wave++)
                    {
                        yield return FinishWave(tower.Runtime);
                        if(wave==10)
                        {
                            Assert.That(game.State,Is.EqualTo(NavyGameState.FactionUnlock));Assert.That(game.StartNextWave(),Is.False);
                            Assert.That(game.ChooseRegionUnlock(Faction.Army),Is.True);Assert.That(game.ChooseRegionUnlock(Faction.Army),Is.False);
                            Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.LeftLand),Is.True);Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.RightLand),Is.False);
                        }
                        if(wave==20)
                        {
                            Assert.That(game.Session.FactionActive(Faction.Sky),Is.True);Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.RightLand),Is.True);
                            Assert.That(game.Panel.Tutorials.Current.Body.text,Does.Contain("towers are available"));game.Panel.Tutorials.Current.Next.onClick.Invoke();
                        }
                    }
                    Assert.That(game.Waves.CurrentWave,Is.EqualTo(20));Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));Assert.That(game.Session.Catalog.Select(x=>x.Faction).Distinct().Count(),Is.EqualTo(3));
                    int points=game.Session.Resources.UpgradePoints;game.Session.Resources.AddExp(0);Assert.That(game.Session.Resources.UpgradePoints,Is.EqualTo(points));
                }
            }
            yield return ResetScene();
            {
                Onboard();SimpleWaves(4);game.Session.Resources.AddExp(400);game.Session.Resources.AddUpgradePoints(5);construction.TryGlobalUpgrade(Entry(TowerKind.Turret),out _);
                Assert.That(game.StartNextWave(),Is.True);game.Base.SharedBase.Health.Initialize(120,25);
                var attacker=game.Waves.ActiveEnemies.Single();attacker.transform.position=new Vector3(0,0,-30);
                void AttackCycle()
                {
                    attacker.AdvanceAssault(attacker.AttackCycleInterval+.01f);
                    for(int shot=1;shot<attacker.Runtime.Stats.ShotsPerAttack;shot++)attacker.AdvanceAssault(attacker.BurstShotInterval+.001f);
                    foreach(var shot in Object.FindObjectsByType<NavyProjectile>(FindObjectsSortMode.None).Where(p=>p.Owner==null))shot.Advance(2);
                }
                for(int i=0;i<3;i++)AttackCycle();
                Assert.That(game.View.HealthWave.color.r,Is.GreaterThan(.8f));Assert.That(game.Panel.StatusText.text,Does.Contain("critical"));
                AttackCycle();
                Assert.That(game.State,Is.EqualTo(NavyGameState.GameOver));Assert.That(game.Waves.Running,Is.False);Assert.That(game.Waves.ActiveCount,Is.Zero);
                Assert.That(game.StartNextWave(),Is.False);int money=game.Session.Resources.Money;Assert.That(construction.TryBuild(Entry(TowerKind.Foundation),Cell(4,-40),Quaternion.identity,out _),Is.False);Assert.That(game.Session.Resources.Money,Is.EqualTo(money));
                Assert.That(game.Panel.Tutorials.Current.Title.text,Does.Contain("GAME OVER"));game.Restart();yield return null;
                float until=Time.realtimeSinceStartup+10;while((Object.FindAnyObjectByType<PlayableNavyGame>()==game||Object.FindAnyObjectByType<PlayableNavyGame>()==null)&&Time.realtimeSinceStartup<until)yield return null;
                game=Object.FindAnyObjectByType<PlayableNavyGame>();yield return null;
                Assert.That(game.State,Is.EqualTo(NavyGameState.FactionSelection));Assert.That(game.Waves.CurrentWave,Is.Zero);Assert.That(game.Session.Resources.Money,Is.EqualTo(1000));Assert.That(game.Session.Resources.Exp,Is.Zero);Assert.That(game.Session.Resources.UpgradePoints,Is.Zero);
                Assert.That(game.Construction.Grid.Cells.Any(c=>c.Occupied),Is.False);Assert.That(game.Session.GlobalTier(Entry(TowerKind.Turret)),Is.Zero);Assert.That(game.Base.SharedBase.Health.CurrentHealth,Is.EqualTo(game.Base.SharedBase.MaxHealth));Assert.That(game.Regions.IsUnlocked(BattlefieldRegion.Ocean),Is.False);
            }
        }

        [UnityTest]
        public IEnumerator ExtractorProductionAndCollectibleRewards()
        {
            {
                Onboard();game.Session.Resources.AddExp(400);game.Session.Resources.AddMoney(3000);
                var foundation=Build(TowerKind.Foundation,Cell(8,-32));var placed=Build(TowerKind.Resource,foundation.Cell);
                Assert.That(construction.TryIndividualUpgrade(placed,out var reason),Is.True,reason);placed=foundation.Cell.Structure;
                game.Session.Resources.AddUpgradePoints(2);Assert.That(construction.TryIndividualUpgrade(placed,out reason),Is.True,reason);placed=foundation.Cell.Structure;
                var oil=placed.Runtime.GetComponent<OilExtractor>();var stats=placed.Runtime.Stats;var wallet=game.Session.Resources;
                int money=wallet.Money,exp=wallet.Exp,points=wallet.UpgradePoints;float remaining=oil.ProductionRemaining;
                oil.AdvanceProduction(100);Assert.That(oil.IsOperating,Is.False);Assert.That(oil.ProductionRemaining,Is.EqualTo(remaining));
                Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.Exp,Is.EqualTo(exp));Assert.That(wallet.UpgradePoints,Is.EqualTo(points));
                SimpleWaves(4);Assert.That(game.StartNextWave(),Is.True);Assert.That(oil.IsOperating,Is.True);
                oil.AdvanceProduction(stats.ResourceGenerationInterval+.001f);
                Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.Exp,Is.EqualTo(exp));CollectProducedDrops(oil.GetComponent<TowerRuntime>());
                Assert.That(wallet.Money,Is.EqualTo(money+stats.ResourceGenerationAmount));Assert.That(wallet.Exp,Is.EqualTo(exp+stats.ResourceExpGenerationAmount));
                Assert.That(wallet.UpgradePoints,Is.EqualTo(points+stats.ResourceUpgradePointGenerationAmount));
                yield return null;
                Assert.That(Object.FindObjectsByType<NavyEffect>(FindObjectsSortMode.None).Any(e=>e.IsLeased&&e.Id==NavyEffectId.OilMachinery),Is.True);
                foreach(int level in new[]{1,2,3})
                {
                    var actor=Actor("Towers/Buildings/"+(level==1?"OilExtractor":"OilExtractor_L"+level),new Vector3(14,1,-40));
                    var extractor=actor.GetComponent<OilExtractor>();var balance=new PlayerResources();var definition=actor.GetComponent<TowerRuntime>().Stats;
                    extractor.BindResources(balance,game.Session);extractor.AdvanceProduction(definition.ResourceGenerationInterval+.001f);
                    Assert.That(balance.Money,Is.Zero);Assert.That(balance.Exp,Is.Zero);CollectProducedDrops(actor.GetComponent<TowerRuntime>());
                    Assert.That(balance.Money,Is.EqualTo(definition.ResourceGenerationAmount));Assert.That(balance.Exp,Is.EqualTo(level==1?0:5));
                    Assert.That(balance.UpgradePoints,Is.EqualTo(level==3?1:0));
                    actor.SetActive(false);
                }
                game.Waves.StopWave();remaining=oil.ProductionRemaining;money=wallet.Money;exp=wallet.Exp;points=wallet.UpgradePoints;
                oil.AdvanceProduction(100);yield return null;
                Assert.That(oil.IsOperating,Is.False);Assert.That(oil.ProductionRemaining,Is.EqualTo(remaining));
                Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.Exp,Is.EqualTo(exp));Assert.That(wallet.UpgradePoints,Is.EqualTo(points));
                Assert.That(Object.FindObjectsByType<NavyEffect>(FindObjectsSortMode.None).Any(e=>e.IsLeased&&(e.Id==NavyEffectId.OilSteam||e.Id==NavyEffectId.OilMachinery||e.Id==NavyEffectId.Income)),Is.False);
            }
            yield return ResetScene();
            {
                var manager=game.Pickups;Assert.That(manager,Is.Not.Null);Assert.That(manager.Active,Is.Empty,"No base or map-wide startup drops");
                Onboard();panel.Tutorials.Close();yield return null;Assert.That(manager.Active,Is.Empty,"Building defenses alone does not create gifts");
                SimpleWaves(4);Assert.That(game.StartNextWave(),Is.True);
                var oil=Tower("Buildings/OilExtractor_L3");var extractor=oil.GetComponent<OilExtractor>();var wallet=new PlayerResources();
                // Place the producer at an actual water location; generated drops must remain near this building.
                oil.transform.position=new Vector3(8,1,-40);extractor.BindResources(wallet,game.Session);
                for(int i=0;i<8;i++)extractor.AdvanceProduction(oil.Stats.ResourceGenerationInterval*1.2f);
                Assert.That(manager.Active.Count,Is.GreaterThanOrEqualTo(4));Assert.That(wallet.Money,Is.Zero);Assert.That(wallet.Exp,Is.Zero);Assert.That(wallet.UpgradePoints,Is.GreaterThan(0));
                foreach(var p in manager.Active)Assert.That(Vector3.ProjectOnPlane(p.transform.position-oil.transform.position,Vector3.up).magnitude,Is.InRange(1.99f,4.01f));
                Assert.That(manager.Active.Select(p=>p.transform.position).Distinct().Count(),Is.GreaterThan(2));
                int money=manager.Active.Where(p=>p.Resource==PickupResource.Money).Sum(p=>p.Amount),exp=manager.Active.Where(p=>p.Resource==PickupResource.Exp).Sum(p=>p.Amount);
                var rig=manager.Viewer.GetComponentInParent<XROrigin>();var body=rig.GetComponent<CharacterController>();var previousPosition=rig.transform.position;
                var coin=manager.Active.First(p=>p.Resource==PickupResource.Money);
                var outward=Vector3.ProjectOnPlane(coin.transform.position-oil.transform.position,Vector3.up).normalized;
                body.enabled=false;rig.transform.position+=coin.transform.position+outward*1.2f+Vector3.up*.5f-manager.Viewer.transform.position;body.enabled=true;Physics.SyncTransforms();
                panel.Interaction.HandleRay(new Ray(manager.Viewer.transform.position,(coin.transform.position-manager.Viewer.transform.position).normalized),true);
                Assert.That(wallet.Money,Is.EqualTo(coin.Amount),"Right-trigger collection credits the producer's recipient");
                var orb=manager.Active.First(p=>p.Resource==PickupResource.Exp);
                body.enabled=false;rig.transform.position+=orb.transform.position+Vector3.up*.3f-manager.Viewer.transform.position;body.enabled=true;Physics.SyncTransforms();yield return null;yield return null;
                Assert.That(wallet.Exp,Is.GreaterThanOrEqualTo(orb.Amount),"Walking close collects extractor supplies");
                body.enabled=false;rig.transform.position=previousPosition;body.enabled=true;Physics.SyncTransforms();
                CollectProducedDrops(oil);Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.Exp,Is.EqualTo(exp));Assert.That(manager.Active,Is.Empty);
                manager.MaximumPickups=2;
                for(int i=0;i<8;i++)extractor.AdvanceProduction(oil.Stats.ResourceGenerationInterval*1.2f);
                Assert.That(manager.Active.Count,Is.EqualTo(2),"Consolidate local rewards instead of spawning unlimited objects");
                money=wallet.Money+manager.Active.Where(p=>p.Resource==PickupResource.Money).Sum(p=>p.Amount);exp=wallet.Exp+manager.Active.Where(p=>p.Resource==PickupResource.Exp).Sum(p=>p.Amount);
                CollectProducedDrops(oil);Assert.That(wallet.Money,Is.EqualTo(money));Assert.That(wallet.Exp,Is.EqualTo(exp));manager.MaximumPickups=48;
                var obstruction=new GameObject("Blocked extractor surroundings");spawned.Add(obstruction);obstruction.transform.position=new Vector3(8,8,-40);obstruction.AddComponent<BoxCollider>().size=new Vector3(20,20,20);Physics.SyncTransforms();
                extractor.AdvanceProduction(oil.Stats.ResourceGenerationInterval*1.2f);Assert.That(manager.Active,Is.Empty);Assert.That(manager.PendingCount,Is.EqualTo(2),"Blocked rewards wait rather than appearing inside a building");
                obstruction.SetActive(false);Physics.SyncTransforms();yield return new WaitForSeconds(1.2f);
                Assert.That(manager.PendingCount,Is.Zero);Assert.That(manager.Active.Count,Is.EqualTo(2));CollectProducedDrops(oil);
                extractor.AdvanceProduction(oil.Stats.ResourceGenerationInterval*1.2f);var pending=manager.Active.Count;game.Waves.StopWave();extractor.AdvanceProduction(100);
                Assert.That(manager.Active.Count,Is.EqualTo(pending));Assert.That(extractor.IsOperating,Is.False);CollectProducedDrops(oil);
                Assert.That(manager.Active,Is.Empty,"Existing drops can be collected between waves");
                Assert.That(manager.CoinPrefab.GetComponent<Collider>().isTrigger,Is.True);Assert.That(manager.ExpPrefab.GetComponentsInChildren<Renderer>().Length,Is.GreaterThan(1));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AchievementsAndRewards()
        {
            {
                var achievements=game.Achievements;Assert.That(achievements.Catalog.Entries.Length,Is.EqualTo(8));achievements.enabled=true;
                var tower=Onboard();panel.Tutorials.Close();Assert.That(achievements.CompletedCount,Is.Zero,"Tutorial actions are not achievements");
                Assert.That(game.Session.Resources.Exp,Is.Zero);Assert.That(game.Session.Resources.UpgradePoints,Is.Zero);
                game.Session.Resources.AddExp(1000);game.Session.Resources.AddMoney(100000);game.Session.Resources.AddUpgradePoints(100);
                Assert.That(construction.TryIndividualUpgrade(tower,out var why),Is.True,why);tower=tower.Cell.Structure;
                Assert.That(construction.TryIndividualUpgrade(tower,out why),Is.True,why);tower=tower.Cell.Structure;
                int Index(NavyAchievementTask task)=>Enumerable.Range(0,8).First(i=>achievements.Entries[i].Assigned&&achievements.Entries[i].UnlockSlot==0&&achievements.Entries[i].Task==task);
                Assert.That(achievements.Entries.Count(e=>e.Assigned),Is.EqualTo(5));
                Assert.That(achievements.Entries.Take(5).All(e=>e.Faction==Faction.Navy),Is.True);
                foreach(var entry in game.Session.Catalog.Where(e=>e.Faction==Faction.Navy))
                    while(game.Session.GlobalTier(entry)<entry.Tiers.Length-1)Assert.That(construction.TryGlobalUpgrade(entry,out why),Is.True,why);
                Assert.That(achievements.Completed(Index(NavyAchievementTask.Arsenal)),Is.True);
                GridCell FreeCell()=>construction.Grid.Cells.First(c=>construction.Validate(Entry(TowerKind.Foundation),c,out _));
                PlacedStructure Fleet(TowerKind kind){var cell=FreeCell();Build(TowerKind.Foundation,cell);return Build(kind,cell);}
                PlacedStructure last=null;for(int i=0;i<4;i++)last=Fleet(TowerKind.Turret);
                int elite=Index(NavyAchievementTask.EliteBattery);Assert.That(achievements.Progress(elite),Is.EqualTo(5));Assert.That(achievements.Completed(elite),Is.False);
                Assert.That(construction.TrySell(last,out why),Is.True,why);Assert.That(achievements.Progress(elite),Is.EqualTo(4),"Fleet goals count live occupants, not purchases");
                Fleet(TowerKind.Turret);Fleet(TowerKind.Turret);Assert.That(achievements.Completed(elite),Is.True);
                var oil=Fleet(TowerKind.Resource);
                for(int i=0;i<10;i++){oil.Runtime.Health.TakeDamage(new DamageInfo(20));Assert.That(construction.TryRepair(oil,out why),Is.True,why);}
                Assert.That(achievements.CompletedCount,Is.EqualTo(3));SimpleWaves(0,6);
                for(int i=1;i<=25;i++)
                {
                    yield return FinishWave(tower.Runtime);
                    if(i==10)
                    {
                        var selection=panel.Tutorials.Current.GetComponent<FactionSelectionView>();selection.Army.onClick.Invoke();yield return null;
                        Assert.That(achievements.Entries[5].Faction,Is.EqualTo(Faction.Army));Assert.That(achievements.Entries[7].Assigned,Is.False);
                        var army=game.Session.Catalog.First(e=>e.Faction==Faction.Army&&e.Kind==TowerKind.Turret);
                        while(game.Session.GlobalTier(army)<army.Tiers.Length-1)Assert.That(construction.TryGlobalUpgrade(army,out why),Is.True,why);
                        for(int n=0;n<achievements.Entries[5].Target;n++)
                        {var cell=construction.Grid.Cells.First(c=>construction.Validate(army,c,out _));Assert.That(construction.TryBuild(army,cell,Quaternion.identity,out why),Is.True,why);}
                        Assert.That(achievements.Completed(5),Is.True,"Army max level is its native second tier");
                        int before=achievements.Progress(6);game.Waves.ReportEnemyDefeated(Faction.Sky);Assert.That(achievements.Progress(6),Is.EqualTo(before));
                        for(int n=0;n<achievements.Entries[6].Target;n++)game.Waves.ReportEnemyDefeated(Faction.Army);
                        Assert.That(achievements.Completed(6),Is.True);
                    }
                    if(i==20)
                    {
                        panel.Tutorials.Current.Next.onClick.Invoke();yield return null;
                        Assert.That(achievements.Entries[7].Faction,Is.EqualTo(Faction.Sky));
                        var air=game.Session.Catalog.First(e=>e.Id=="Sky_gunship");
                        for(int n=0;n<achievements.Entries[7].Target;n++)
                        {
                            panel.BeginConstruction(air);var native=game.Session.NativeConstruction;native.Hover(native.Sites.First(native.ValidSite));Assert.That(panel.Preview.Confirm(),Is.True);
                            var placed=construction.Selected;
                            while(placed.TierIndex<air.Tiers.Length-1){Assert.That(construction.TryIndividualUpgrade(placed,out why),Is.True,why);placed=construction.Selected;}
                        }
                        Assert.That(achievements.Completed(7),Is.True,"Original Air towers need all four native levels");
                    }
                }
                yield return null;Assert.That(achievements.CompletedCount,Is.EqualTo(8));
                foreach(int i in Enumerable.Range(0,8)){Assert.That(achievements.Completed(i),Is.True);Assert.That(achievements.Progress(i),Is.EqualTo(achievements.Entries[i].Target));}
                int exp=game.Session.Resources.Exp,points=game.Session.Resources.UpgradePoints;
                oil.Runtime.Health.TakeDamage(new DamageInfo(5));Assert.That(construction.TryRepair(oil,out why),Is.True,why);
                game.Waves.ReportEnemyDefeated(Faction.Army);game.Session.NotifyChanged();yield return null;
                Assert.That(game.Session.Resources.Exp,Is.EqualTo(exp));Assert.That(game.Session.Resources.UpgradePoints,Is.EqualTo(points));
                panel.SetCommander(true);panel.SetAchievements(true);panel.Tutorials.Close();yield return new WaitForSecondsRealtime(.2f);
                Assert.That(panel.AchievementBoard.Heading.text,Does.Contain("8 / 8"));
                pool.Clear();var effect=pool.Play(NavyEffectId.AchievementUnlocked,panel.transform.position);Assert.That(effect.EventAnimation.clip.legacy,Is.True);Assert.That(effect.EventAnimation.clip.wrapMode,Is.Not.EqualTo(WrapMode.Loop));
                Assert.That(effect.EventAnimation.isPlaying,Is.True);Assert.That(pool.Catalog.Find(NavyEffectId.AchievementUnlocked).Audio.Clip.name,Is.EqualTo("achievement_sound"));
                game.Restart();yield return null;float deadline=Time.realtimeSinceStartup+10;
                while((Object.FindAnyObjectByType<PlayableNavyGame>()==game||Object.FindAnyObjectByType<PlayableNavyGame>()==null)&&Time.realtimeSinceStartup<deadline)yield return null;
                game=Object.FindAnyObjectByType<PlayableNavyGame>();yield return null;Assert.That(game.Achievements.CompletedCount,Is.Zero);Assert.That(game.Session.Resources.Exp,Is.Zero);
            }
        }

        GameObject Actor(string path,Vector3? point=null)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+path+".prefab");Assert.That(prefab,Is.Not.Null,path);
            var go=Object.Instantiate(prefab,point??Origin,Quaternion.identity);spawned.Add(go);return go;
        }
        TowerRuntime Tower(string path,Vector3 offset=default)=>Actor("Towers/"+path,Origin+offset).GetComponent<TowerRuntime>();
        EnemyRuntime Enemy()=>Actor("Enemies/Battleship",Origin+Vector3.forward*5).GetComponent<EnemyRuntime>();
        NavyFoundation Foundation(string name)=>Actor("Foundations/Foundation_"+name).GetComponent<NavyFoundation>();
        ConstructionDefinition Entry(TowerKind kind)=>game.Session.Catalog.Single(x=>x.Kind==kind&&x.Faction==Faction.Navy);
        GridCell Cell(float x=-4,float z=-32)=>construction.Grid.At(new Vector3(x,0,z));
        PlacedStructure Build(TowerKind kind,GridCell cell)
        {
            Assert.That(construction.TryBuild(Entry(kind),cell,Quaternion.identity,out string why),Is.True,why);
            return kind==TowerKind.Foundation?cell.Foundation:cell.Structure;
        }
        PlacedStructure Onboard()
        {
            Assert.That(game.ChooseStartingFaction(Faction.Navy),Is.True);PlacedStructure turret=null;
            int safety=0;
            while(game.State==NavyGameState.Tutorial&&safety++<30)
            {
                var step=game.Settings.Tutorial[game.Tutorial.StepIndex];
                if(step.Task==TutorialTask.Foundation)Build(TowerKind.Foundation,Cell());
                else if(step.Task==TutorialTask.Turret)turret=Build(TowerKind.Turret,Cell());
                else Assert.That(game.Tutorial.Next(),Is.True);
            }
            Assert.That(game.State,Is.EqualTo(NavyGameState.Preparation));return turret;
        }
        void SimpleWaves(int archetype=0,int count=1,float interval=.1f)
        {
            copy.RandomizeWaterRoutes=false;copy.ScaleEnemies=false;copy.Waves=Enumerable.Range(0,20).Select(_=>new NavalWaveDefinition{Groups=new[]{new NavalWaveGroup{Archetype=archetype,Count=count,SpawnInterval=interval}},Money=20,Exp=10,UpgradePoints=1}).ToArray();
        }
        IEnumerator FinishWave(TowerRuntime source)
        {
            float timeScale=Time.timeScale;Time.timeScale=20;
            Assert.That(game.StartNextWave(),Is.True);float deadline=Time.realtimeSinceStartup+12;
            while((game.State==NavyGameState.WaveActive||game.State==NavyGameState.WaveCompleted)&&Time.realtimeSinceStartup<deadline)
            {
                foreach(var enemy in game.Waves.AllEnemies.ToArray())if(enemy!=null)enemy.TakeDamage(new DamageInfo(100000,DamageKind.Energy,source));
                yield return null;
            }
            Time.timeScale=timeScale;Assert.That(game.State,Is.Not.EqualTo(NavyGameState.WaveActive));
        }

        void CollectProducedDrops(TowerRuntime source)
        {
            var view=game.Pickups.Viewer;var rig=view.GetComponentInParent<XROrigin>();var body=rig.GetComponent<CharacterController>();
            var start=rig.transform.position;bool enabled=body.enabled;body.enabled=false;
            try
            {
                foreach(var pickup in game.Pickups.Active.Where(p=>(p.SpawnAnchor-source.transform.position).sqrMagnitude<.01f).ToArray())
                {
                    Assert.That(Vector3.ProjectOnPlane(pickup.transform.position-source.transform.position,Vector3.up).magnitude,Is.LessThanOrEqualTo(game.Pickups.DropRadius+.01f));
                    rig.transform.position+=pickup.transform.position-view.transform.position+Vector3.up*.5f;
                    Assert.That(pickup.TryCollect(),Is.True);Assert.That(pickup.TryCollect(),Is.False,"Exactly once");
                }
            }
            finally{rig.transform.position=start;body.enabled=enabled;Physics.SyncTransforms();}
        }

    }
    public sealed class RecordingQuitGameButton : QuitGameButton
    {
        public int QuitRequests;
        protected override void QuitApplication() => QuitRequests++;
    }

    public sealed class QuitGameButtonTests
    {
        private GameObject root;
        private Button button;
        private TMP_Text label;
        private RecordingQuitGameButton quit;
        private float previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            previousTimeScale = Time.timeScale;
            root = new GameObject("Quit", typeof(RectTransform), typeof(Button));
            root.SetActive(false);
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            text.transform.SetParent(root.transform, false);
            label = text.GetComponent<TMP_Text>();
            button = root.GetComponent<Button>();
            quit = root.AddComponent<RecordingQuitGameButton>();
            root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = previousTimeScale;
            Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator QuitConfirmationReopenTimeoutAndSavedWiring()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/UI/GamePanel.prefab");
            var saved=prefab.transform.Find("PanelContent/Quit");Assert.That(saved,Is.Not.Null);
            var serialized=new SerializedObject(saved.GetComponent<QuitGameButton>());
            Assert.That(serialized.FindProperty("label").objectReferenceValue,Is.Not.Null);
            Assert.That(prefab.GetComponent<GamePanelController>().TutorialHelp,
                Is.EqualTo(prefab.transform.Find("PanelContent/Help").GetComponent<Button>()));

            button.onClick.Invoke();Assert.That(quit.QuitRequests,Is.Zero);Assert.That(label.text,Is.EqualTo("Quit game?"));
            button.onClick.Invoke();Assert.That(quit.QuitRequests,Is.EqualTo(1));Assert.That(label.text,Is.EqualTo("Quit"));
            quit.QuitRequests=0;button.onClick.Invoke();root.SetActive(false);root.SetActive(true);
            Assert.That(label.text,Is.EqualTo("Quit"));button.onClick.Invoke();Assert.That(quit.QuitRequests,Is.Zero);
            button.onClick.Invoke();Assert.That(quit.QuitRequests,Is.EqualTo(1),"Reopening must not duplicate listeners");

            quit.QuitRequests=0;Time.timeScale=0;button.onClick.Invoke();yield return new WaitForSecondsRealtime(5.1f);
            Assert.That(label.text,Is.EqualTo("Quit"));button.onClick.Invoke();Assert.That(quit.QuitRequests,Is.Zero,"Expired confirmations cannot quit");
        }
    }

}
#endif
