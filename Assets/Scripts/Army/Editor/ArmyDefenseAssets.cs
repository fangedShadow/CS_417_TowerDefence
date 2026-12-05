using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    public static class ArmyDefenseAssets
    {
        private const string Root = "Assets/Prefabs/Army";
        private const string Data = "Assets/Shared/Data/Army";
        public const string ScenePath = "Assets/Scenes/Army/ArmyDefense.unity";

        [MenuItem("Tower Defence/Army/Build Defense Assets")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in new[] { Root + "/Towers", Root + "/Projectiles", Data + "/Towers", Data + "/Construction", Data + "/Encounters" }) Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            var friendly = Material("TurretOlive", new Color(.29f, .36f, .19f));
            var trim = Material("ArmyBlue", new Color(.1f, .6f, .8f));
            var medical = Material("SupportIvory", new Color(.77f, .80f, .69f));
            var amber = Material("ArmyAmber", new Color(.9f, .6f, .1f));
            var dark = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Dark.mat");
            Projectile<ArmyRound>("BunkerRound", trim, .12f);
            Projectile<ArmyShell>("ArtilleryShell", amber, .2f);
            Projectile<GroundEnemyRound>("EnemyRound", AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/EnemyRed.mat"), .12f);
            var catalogs = new List<ConstructionDefinition>();
            foreach (var name in new[] { "Artillery", "Bunker", "FieldStation", "SupplyDepot" })
            {
                var level2 = Stats(name, 2);
                var next = Tower(name, level2, null, friendly, trim, medical, dark);
                var level1 = Stats(name, 1);
                var first = Tower(name, level1, next, friendly, trim, medical, dark);
                var entry = Asset<ConstructionDefinition>(Data + "/Construction/" + name + ".asset");
                entry.Id = "Army_" + name;
                entry.DisplayName = name == "FieldStation" ? "Field Station" : name == "SupplyDepot" ? "Supply Depot" : name;
                entry.Faction = Faction.Army;
                entry.Kind = level1.Kind;
                entry.RequiresFoundation = false;
                entry.Tiers = new[]
                {
                    new ConstructionTier { Prefab = first, RequiredRank = 1 },
                    new ConstructionTier { Prefab = next, RequiredRank = 1, IndividualMoneyCost = level1.UpgradeCost, IndividualPointCost = 1, GlobalPointCost = 2 }
                };
                EditorUtility.SetDirty(entry);
                catalogs.Add(entry);
            }
            AddEnemyWeapons();
            Charts();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene("Assets/Development/Army/Scenes/ArmyEnemyPreview.unity");
            var preview = Object.FindAnyObjectByType<ArmyEnemyPreview>();
            var spawner = preview.Spawner;
            var baseSettings = new SerializedObject(spawner.Objective);
            baseSettings.FindProperty("maxHealth").floatValue = 600;
            baseSettings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(spawner.Objective);
            var camera = Camera.main;
            Object.DestroyImmediate(preview.gameObject);
            var root = new GameObject("ArmyDefenseGame");
            var game = root.AddComponent<ArmyDefenseGame>();
            var session = root.AddComponent<BattlefieldSession>();
            var grid = root.AddComponent<BattlefieldGrid>();
            var construction = root.AddComponent<ConstructionController>();
            game.Session = session;
            game.Construction = construction;
            game.Spawner = spawner;
            game.ProjectileRoot = new GameObject("ArmyProjectiles").transform;
            var config = Asset<PlayerResourceConfig>(Data + "/ArmyResources.asset");
            config.InitialMoney = 650;
            config.InitialUpgradePoints = 3;
            EditorUtility.SetDirty(config);
            session.ResourceConfig = config;
            var ranks = Asset<FactionRankData>(Data + "/ArmyRanks.asset");
            ranks.Faction = Faction.Army;
            ranks.Ranks = new[] { new RankEntry { Name = "Private", RequiredExp = 0 },
                new RankEntry { Name = "Corporal", RequiredExp = 100 }, new RankEntry { Name = "Sergeant", RequiredExp = 300 } };
            EditorUtility.SetDirty(ranks);
            game.Ranks = ranks;
            session.Catalog = new[] { "Artillery", "Bunker", "FieldStation", "SupplyDepot" }.Select(name => AssetDatabase.LoadAssetAtPath<ConstructionDefinition>(Data + "/Construction/" + name + ".asset")).ToArray();
            construction.Session = session;
            construction.Grid = grid;
            construction.StructureRoot = new GameObject("ArmyStructures").transform;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Battlefield/Battlefield.prefab").GetComponentInChildren<BattlefieldGrid>(true);
            grid.CellSize = source.CellSize;
            grid.LocalOrigin = source.LocalOrigin;
            Physics.SyncTransforms();
            var definitions = new List<GridCellDefinition>();
            foreach (var cell in source.Definitions)
            {
                if (!cell.Buildable || cell.Surface != BuildSurface.Land) continue;
                var point = source.transform.TransformPoint(cell.LocalPosition);
                if (point.x > 1 || point.z < 5 || point.z > 50) continue;
                float distance = LaneDistance(point, spawner.Waypoints);
                if (distance < 3 || distance > 7.5f) continue;
                if (!Physics.Raycast(new Vector3(point.x, 30, point.z), Vector3.down, out var hit, 40,
                    ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore) || hit.normal.y < .9f) continue;
                point.y = hit.point.y + .08f;
                definitions.Add(new GridCellDefinition { Coordinates = cell.Coordinates, LocalPosition = point, Surface = BuildSurface.Land, Buildable = true });
            }
            definitions = definitions.OrderByDescending(d => d.LocalPosition.z).ThenBy(d => d.LocalPosition.x).ToList();
            if (definitions.Count < 4) throw new InvalidOperationException("Not enough Army build pads near the lane.");
            grid.Definitions = definitions.ToArray();
            game.BuildPads = definitions.Select(d => d.Coordinates).ToArray();
            for (int i = 0; i < definitions.Count; i++)
            {
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "ArmyBuildPad_" + (i + 1).ToString("00");
                pad.transform.position = definitions[i].LocalPosition - Vector3.up * .04f;
                pad.transform.localScale = new Vector3(2.6f, .08f, 2.6f);
                pad.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/ArmyBlue.mat");
                var binding = pad.AddComponent<ArmyBuildPad>(); binding.Game = game; binding.Index = i;
            }
            game.EncounterChart = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/Encounters/Standard.json");
            game.AvailableCharts = new[] { game.EncounterChart, AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/Encounters/Fast.json") };
            var board = root.AddComponent<ArmyCommandBoard>(); board.Game = game; board.MapCamera = camera;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            // Keep Main first. This makes restart work in an exported Army build as well as the editor.
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            ArmyPolishAssets.Install();
            ArmyCampaignAssets.UpdateScene();
            ArmyConsistencyAssets.Apply();
            ArmyTurretModels.Install();
            ArmySupportModels.Install();
            ArmyWreckAssets.Install();
            Debug.Log("Army defense assets built: 4 structures x 2 levels, 3 projectiles, 2 JSON encounters, " + definitions.Count + " build pads.");
        }

        private static float LaneDistance(Vector3 point, Transform[] route)
        {
            float nearest = float.MaxValue;
            var p = new Vector2(point.x, point.z);
            for (int i = 1; i < route.Length; i++)
            {
                var a = new Vector2(route[i - 1].position.x, route[i - 1].position.z);
                var b = new Vector2(route[i].position.x, route[i].position.z);
                var line = b - a;
                float t = line.sqrMagnitude > .001f ? Mathf.Clamp01(Vector2.Dot(p - a, line) / line.sqrMagnitude) : 0;
                nearest = Mathf.Min(nearest, Vector2.Distance(p, a + line * t));
            }
            return nearest;
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (value == null) { value = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(value, path); }
            return value;
        }
        private static Material Material(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material); return material;
        }
        private static void Projectile<T>(string name, Material material, float radius) where T : ArmyProjectile
        {
            var go = new GameObject(name);
            var body = go.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
            var hit = go.AddComponent<SphereCollider>(); hit.radius = radius; hit.isTrigger = true;
            go.AddComponent<T>();
            Part(go.transform, "Round", PrimitiveType.Sphere, Vector3.zero, Vector3.one * radius * 2, material);
            PrefabUtility.SaveAsPrefabAsset(go, Root + "/Projectiles/" + name + ".prefab");
            Object.DestroyImmediate(go);
        }
        private static TowerStatsData Stats(string name, int level)
        {
            var stats = Asset<TowerStatsData>(Data + "/Towers/" + name + "_L" + level + ".asset");
            stats.TowerId = "Army_" + name;
            stats.Faction = Faction.Army;
            stats.UpgradeLevel = level;
            bool artillery = name == "Artillery", bunker = name == "Bunker", field = name == "FieldStation";
            stats.Kind = artillery ? TowerKind.Cannon : bunker ? TowerKind.Turret : field ? TowerKind.Support : TowerKind.Resource;
            stats.Category = artillery ? StructureCategory.Attack : bunker ? StructureCategory.Defense : field ? StructureCategory.Support : StructureCategory.Building;
            stats.MaxHealth = (bunker ? 500 : artillery ? 240 : 220) * (level == 2 ? 1.4f : 1);
            stats.Armor = bunker ? 40 : 10;
            stats.Damage = (artillery ? 45 : bunker ? 12 : 0) * (level == 2 ? 1.4f : 1);
            stats.AttackRange = (artillery ? 16 : bunker ? 12 : 0) * (level == 2 ? 1.15f : 1);
            stats.AttackInterval = artillery ? 2 : .45f;
            stats.Targets = TargetDomain.Ground;
            stats.ProjectileSpeed = artillery ? 24 : 32;
            stats.SplashRadius = artillery ? 3 : 0;
            stats.ArmorPenetration = artillery ? 15 : 0;
            stats.SlowStrength = bunker ? .2f : 0;
            stats.SlowDuration = 1;
            int cost = artillery ? 150 : bunker ? 100 : field ? 120 : 160;
            stats.PurchaseCost = level == 1 ? cost : cost * 3 / 2;
            stats.SellValue = stats.PurchaseCost / 2;
            stats.RepairCost = level == 1 ? 20 : 30;
            stats.UpgradeCost = level == 1 ? cost * 2 / 3 : 0;
            stats.SupportRange = level == 1 ? 9 : 11;
            stats.ResourceGenerationAmount = level == 1 ? 20 : 30;
            stats.ResourceGenerationInterval = 8;
            EditorUtility.SetDirty(stats);
            return stats;
        }

        private static GameObject Tower(string name, TowerStatsData stats, GameObject next, Material olive, Material blue, Material white, Material dark)
        {
            var go = new GameObject(name + "_L" + stats.UpgradeLevel);
            var hit = go.AddComponent<BoxCollider>(); hit.center = Vector3.up; hit.size = new Vector3(2.2f, 2, 2.2f);
            go.AddComponent<CombatHealth>();
            var runtime = go.AddComponent<TowerRuntime>();
            var upgrade = Asset<TowerUpgradeData>(Data + "/Towers/" + go.name + "_Upgrade.asset");
            upgrade.CurrentStats = stats;
            upgrade.NextPrefab = next;
            upgrade.NextStats = next != null ? next.GetComponent<TowerRuntime>().Stats : null;
            upgrade.UpgradePointCost = next != null ? 1 : 0;
            EditorUtility.SetDirty(upgrade);
            var serialized = new SerializedObject(runtime);
            serialized.FindProperty("stats").objectReferenceValue = stats;
            serialized.FindProperty("upgrade").objectReferenceValue = upgrade;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Part(go.transform, "Footing", PrimitiveType.Cylinder, Vector3.up * .2f, new Vector3(1.3f, .2f, 1.3f), dark);
            if (name == "Artillery" || name == "Bunker")
            {
                Part(go.transform, "Body", PrimitiveType.Cube, Vector3.up * .8f, new Vector3(2, 1.1f, 1.8f), olive);
                var turret = new GameObject("Turret").transform; turret.SetParent(go.transform, false); turret.localPosition = Vector3.up * 1.6f;
                Part(turret, "Mount", PrimitiveType.Cube, Vector3.zero, new Vector3(1.1f, .5f, 1), stats.UpgradeLevel == 2 ? blue : olive);
                Part(turret, "Barrel", PrimitiveType.Cube, Vector3.forward * .8f, new Vector3(.2f, .2f, 1.6f), dark);
                var muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(turret, false); muzzle.localPosition = Vector3.forward * 1.7f;
                var weapon = go.AddComponent<ArmyWeapon>(); weapon.Turret = turret; weapon.Muzzle = muzzle;
                weapon.ProjectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Projectiles/" + (name == "Artillery" ? "ArtilleryShell" : "BunkerRound") + ".prefab").GetComponent<ArmyProjectile>();
            }
            else if (name == "FieldStation")
            {
                Part(go.transform, "Clinic", PrimitiveType.Cube, Vector3.up, new Vector3(1.9f, 1.6f, 1.9f), white);
                Part(go.transform, "CrossVertical", PrimitiveType.Cube, new Vector3(0, 1.2f, -1), new Vector3(.2f, .8f, .08f), blue);
                Part(go.transform, "CrossHorizontal", PrimitiveType.Cube, new Vector3(0, 1.2f, -1), new Vector3(.8f, .2f, .08f), blue);
                var station = go.AddComponent<ArmyFieldStation>(); station.HealingAmount = stats.UpgradeLevel == 2 ? 18 : 12;
            }
            else
            {
                Part(go.transform, "Storage", PrimitiveType.Cube, Vector3.up, new Vector3(2, 1.5f, 1.9f), olive);
                Part(go.transform, "Roof", PrimitiveType.Cube, Vector3.up * 1.9f, new Vector3(2.2f, .2f, 2.1f), blue);
                go.AddComponent<ArmySupplyDepot>();
            }
            var bar = new GameObject("HealthBar").transform; bar.SetParent(go.transform, false); bar.localPosition = Vector3.up * 2.7f;
            Part(bar, "Background", PrimitiveType.Cube, Vector3.zero, new Vector3(1.08f, .18f, .04f), dark);
            var fill = Part(bar, "Fill", PrimitiveType.Cube, new Vector3(0, 0, -.03f), new Vector3(1, .12f, .04f), AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Health.mat"));
            var health = bar.gameObject.AddComponent<GroundEnemyHealthBar>(); health.Health = go.GetComponent<CombatHealth>(); health.Fill = fill;
            string path = Root + "/Towers/" + go.name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, path); Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }
        private static void AddEnemyWeapons()
        {
            var bullet = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Projectiles/EnemyRound.prefab").GetComponent<GroundEnemyRound>();
            foreach (var name in new[] { "Infantry", "Runner", "ArmoredVehicle" })
            {
                string path = Root + "/Enemies/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var attack = root.GetComponent<GroundEnemyAttack>();
                    if (attack == null) attack = root.AddComponent<GroundEnemyAttack>();
                    attack.ProjectilePrefab = bullet;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                var stats = AssetDatabase.LoadAssetAtPath<EnemyStatsData>(Data + "/Enemies/" + name + ".asset");
                stats.AttackRange = 6;
                stats.AttackInterval = name == "Runner" ? 2 : 1.5f;
                EditorUtility.SetDirty(stats);
            }
        }
        private static void Charts()
        {
            var standard = new ArmyWavePlan { Title = "Army defense", Waves = new[]
            {
                new ArmyWave { EnemyIndex = 0, Count = 6 }, new ArmyWave { EnemyIndex = 1, Count = 8, Interval = 1.4f },
                new ArmyWave { EnemyIndex = 2, Count = 4, Interval = 3 }, new ArmyWave { EnemyIndex = 0, Count = 14, Interval = 1.2f, HealthMultiplier = 1.3f },
                new ArmyWave { EnemyIndex = 2, Count = 7, Interval = 2.5f, HealthMultiplier = 1.3f, RewardMoney = 100 }
            } };
            var fast = new ArmyWavePlan { Title = "Forward assault", Waves = new[]
            {
                new ArmyWave { EnemyIndex = 1, Count = 5, RouteStartIndex = 16, SpeedMultiplier = 1.2f },
                new ArmyWave { EnemyIndex = 0, Count = 8, RouteStartIndex = 16, HealthMultiplier = 1.2f },
                new ArmyWave { EnemyIndex = 2, Count = 4, RouteStartIndex = 16, HealthMultiplier = 1.2f }
            } };
            File.WriteAllText(Data + "/Encounters/Standard.json", JsonUtility.ToJson(standard, true));
            File.WriteAllText(Data + "/Encounters/Fast.json", JsonUtility.ToJson(fast, true));
            AssetDatabase.Refresh();
        }
    }
}
