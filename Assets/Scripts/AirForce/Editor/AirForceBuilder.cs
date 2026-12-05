using System.Collections.Generic;
using System.IO;
using System.Linq;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TowerDefence.AirForce.EditorTools
{
    // One-click generator for the Sky / Air Force faction:
    //   Tower Defence > Air Force > Build Everything
    // Creates/updates materials, effects, projectiles, 16 tower prefabs, 5 enemy prefabs, their
    // stats assets, the faction config, and the AirForce scene (a copy of Main with the Navy
    // gameplay objects switched off). Safe to run again: existing assets keep their GUIDs.
    public static class AirForceBuilder
    {
        private const string PrefabRoot = "Assets/Prefabs/AirForce";
        private const string MaterialRoot = PrefabRoot + "/Materials";
        private const string TowerPrefabs = PrefabRoot + "/Towers";
        private const string EnemyPrefabs = PrefabRoot + "/Enemies";
        private const string ProjectilePrefabs = PrefabRoot + "/Projectiles";
        private const string EffectPrefabs = PrefabRoot + "/Effects";
        private const string DataRoot = "Assets/Shared/Data/AirForce";
        private const string TowerStatsRoot = "Assets/Shared/Data/Towers/Sky";
        private const string EnemyStatsRoot = "Assets/Shared/Data/Enemies/Sky";
        private const string MainScene = "Assets/Scenes/Main.unity";
        private const string AirScene = "Assets/Scenes/AirForce.unity";
        private const string ConfigPath = DataRoot + "/AirFactionConfig.asset";

        // Battlefield children that belong to the Navy game loop and its UI.
        private static readonly string[] NavyOnlyObjects =
        {
            "GridSystem", "ConstructionPreview", "GamePanel", "TacticalHUD", "IndependentTutorialCanvas",
            "LiveMinimapCamera", "RegionPermissions", "LockedRegionBarriers"
        };

        [MenuItem("Tower Defence/Air Force/Build Everything (assets + scene)", priority = 1)]
        public static void BuildEverything()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                var config = BuildAssets();
                BuildScene(config);
                Debug.Log("[Air Force] Build complete. Open Assets/Scenes/AirForce.unity and press Play.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Tower Defence/Air Force/Rebuild Assets Only", priority = 2)]
        public static void BuildAssetsMenu()
        {
            try { BuildAssets(); Debug.Log("[Air Force] Assets rebuilt."); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Tower Defence/Air Force/Open Air Force Scene", priority = 3)]
        public static void OpenScene()
        {
            if (!File.Exists(AirScene)) { Debug.LogWarning("[Air Force] Run Build Everything first."); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(AirScene);
        }

        // =====================================================================================
        public static AirFactionConfig BuildAssets()
        {
            foreach (var folder in new[] { MaterialRoot, TowerPrefabs, EnemyPrefabs, ProjectilePrefabs, EffectPrefabs, DataRoot, DataRoot + "/Types", TowerStatsRoot, EnemyStatsRoot })
                EnsureFolder(folder);

            Progress("Materials", .05f);
            var palette = BuildPalette(out var particleMaterial, out var lineMaterial);
            var config = LoadOrCreate<AirFactionConfig>(ConfigPath);
            config.CellValid = Unlit("Air_CellValid", new Color(.3f, 1f, .5f, .3f));
            config.CellInvalid = Unlit("Air_CellInvalid", new Color(1f, .3f, .3f, .12f));
            config.CellOccupied = Unlit("Air_CellOccupied", new Color(.7f, .45f, 1f, .32f));
            config.CellLane = Unlit("Air_CellLane", new Color(1f, .6f, .2f, .26f));
            config.GhostValid = Unlit("Air_GhostValid", new Color(.4f, 1f, .6f, .45f));
            config.GhostInvalid = Unlit("Air_GhostInvalid", new Color(1f, .35f, .3f, .45f));
            config.Selection = Unlit("Air_Selection", new Color(.1f, .85f, 1f, .5f));
            config.BarMaterial = Unlit("Air_WorldBar", Color.white);
            config.LineMaterial = lineMaterial;

            Progress("Effects", .15f);
            config.SparkEffect = Effect("FX_Spark", particleMaterial, new Color(1f, .95f, .6f), new Color(1f, .6f, .2f), 14, .2f, .4f, 5, 10, .06f, .14f, .05f, 0);
            config.ExplosionEffect = Effect("FX_Explosion", particleMaterial, new Color(1f, .75f, .25f), new Color(1f, .3f, .1f), 30, .35f, .8f, 2, 6, .5f, 1.2f, .3f, -.1f, true);
            config.BigExplosionEffect = Effect("FX_BigExplosion", particleMaterial, new Color(1f, .8f, .3f), new Color(1f, .25f, .05f), 60, .6f, 1.2f, 4, 10, 1f, 2.4f, .6f, -.1f, true);
            config.MuzzleEffect = Effect("FX_Muzzle", particleMaterial, new Color(1f, .95f, .6f), new Color(1f, .7f, .3f), 6, .05f, .1f, 1, 3, .25f, .45f, .02f, 0);
            config.BuildEffect = Effect("FX_Build", particleMaterial, new Color(.4f, 1f, .8f), new Color(.3f, .7f, 1f), 40, .6f, 1.0f, 2, 4, .1f, .25f, 1.2f, -.2f);
            config.CoinEffect = Effect("FX_Coins", particleMaterial, new Color(1f, .9f, .3f), new Color(1f, .7f, .1f), 18, .6f, .9f, 2, 5, .12f, .22f, .2f, .6f);
            config.RepairEffect = Effect("FX_Repair", particleMaterial, new Color(.4f, 1f, .5f), new Color(.7f, 1f, .7f), 24, .7f, 1f, 1, 2, .15f, .3f, .8f, -.3f);
            config.ShieldEffect = Effect("FX_Shield", particleMaterial, new Color(.4f, .9f, 1f), new Color(.7f, 1f, 1f), 16, .2f, .35f, 3, 5, .1f, .2f, .1f, 0);
            config.PulseEffect = PulseEffect("FX_EmpPulse", particleMaterial);

            Progress("Projectiles", .25f);
            config.PiercingRound = Projectile<PiercingRound>("Proj_PiercingRound", PrimitiveType.Capsule, new Vector3(.08f, .25f, .08f), palette.Glow, lineMaterial, new Color(.5f, .9f, 1f), .08f, .07f, .2f, 2);
            config.ClusterMissile = Projectile<ClusterMissile>("Proj_ClusterMissile", PrimitiveType.Capsule, new Vector3(.15f, .35f, .15f), palette.Bomber, lineMaterial, new Color(1f, .6f, .25f), .45f, .16f, .3f, 5);
            config.InterceptorRound = Projectile<InterceptorRound>("Proj_Interceptor", PrimitiveType.Sphere, new Vector3(.14f, .14f, .14f), palette.Glow, lineMaterial, new Color(.4f, 1f, .9f), .15f, .07f, .3f, 3);
            config.EnemyRound = Projectile<EnemyRound>("Proj_EnemyRound", PrimitiveType.Capsule, new Vector3(.07f, .2f, .07f), palette.EnemyGlow, lineMaterial, new Color(1f, .3f, .2f), .06f, .06f, .15f, 2.5f);
            config.EnemyMissile = Projectile<EnemyMissile>("Proj_EnemyMissile", PrimitiveType.Capsule, new Vector3(.16f, .35f, .16f), palette.EnemyRed, lineMaterial, new Color(.8f, .8f, .8f), .5f, .14f, .3f, 6);

            Progress("Sky structures", .35f);
            config.Towers = new[]
            {
                BuildTowerType("gunship", "Gunship", "Rapid-fire attack helicopter. Level 3+ rounds pierce through several aircraft.", StructureCategory.Attack, new Color(.3f, .8f, 1f), palette, AirModels.Gunship, GunshipStats, new[] { 0, 40, 160, 400 }),
                BuildTowerType("bomber", "Bomber", "Launches homing cluster missiles with area damage. Level 3+ warheads burn.", StructureCategory.Attack, new Color(1f, .55f, .2f), palette, AirModels.Bomber, BomberStats, new[] { 30, 90, 220, 480 }),
                BuildTowerType("aegis", "Aegis Platform", "Shields nearby structures, draws enemy fire, intercepts missiles.", StructureCategory.Defense, new Color(.35f, .95f, .75f), palette, AirModels.Aegis, AegisStats, new[] { 80, 140, 280, 520 }),
                BuildTowerType("radar", "AWACS Radar", "Boosts nearby damage, range and fire rate; EMP pulse slows aircraft.", StructureCategory.Support, new Color(1f, .85f, .3f), palette, AirModels.Radar, RadarStats, new[] { 150, 220, 360, 600 }),
            };

            Progress("Enemy aircraft", .75f);
            config.Enemies = new[]
            {
                BuildEnemy(AirEnemyKind.ScoutDrone, "Scout Drone", AirModels.ScoutDrone(palette), AirEnemyWeapon.None, 40,
                    s => { s.MaxHealth = 45; s.Armor = 0; s.MovementSpeed = 8; s.AttackDamage = 0; s.AttackRange = 0; s.AttackInterval = 1; s.MoneyReward = 7; s.ExpReward = 2; }),
                BuildEnemy(AirEnemyKind.StrikeFighter, "Strike Fighter", AirModels.StrikeFighter(palette), AirEnemyWeapon.Guns, 70,
                    s => { s.MaxHealth = 110; s.Armor = 5; s.MovementSpeed = 6.5f; s.AttackDamage = 7; s.AttackRange = 11; s.AttackInterval = .9f; s.ShotSpeed = 30; s.MoneyReward = 14; s.ExpReward = 4; }),
                BuildEnemy(AirEnemyKind.AttackHelicopter, "Attack Helicopter", AirModels.AttackHelicopter(palette), AirEnemyWeapon.Missiles, 90,
                    s => { s.MaxHealth = 190; s.Armor = 10; s.MovementSpeed = 4.5f; s.AttackDamage = 28; s.AttackRange = 14; s.AttackInterval = 3.2f; s.ShotSpeed = 14; s.MoneyReward = 20; s.ExpReward = 6; }),
                BuildEnemy(AirEnemyKind.HeavyBomber, "Heavy Bomber", AirModels.HeavyBomber(palette), AirEnemyWeapon.None, 250,
                    s => { s.MaxHealth = 450; s.Armor = 30; s.MovementSpeed = 3.2f; s.AttackDamage = 0; s.AttackRange = 0; s.MoneyReward = 35; s.ExpReward = 10; s.SlowResistance = .3f; }),
                BuildEnemy(AirEnemyKind.SkyFortress, "Sky Fortress", AirModels.SkyFortress(palette), AirEnemyWeapon.GunsAndMissiles, 800,
                    s => { s.MaxHealth = 3200; s.Armor = 40; s.MovementSpeed = 2.2f; s.AttackDamage = 40; s.AttackRange = 16; s.AttackInterval = 2.5f; s.ShotSpeed = 18; s.MoneyReward = 300; s.ExpReward = 80; s.StatusEffectResistance = .4f; s.SlowResistance = .5f; }),
            };

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return config;
        }

        // =====================================================================================
        // Stats tables. Index 0..3 = level 1..4.
        private delegate void StatFill(TowerStatsData s, int level, out int extraInt, out float extraA, out float extraB, out float extraC);

        private static void Economy(TowerStatsData s, int level, int purchase, int[] upgrades, int[] repairs)
        {
            s.PurchaseCost = purchase;
            s.UpgradeCost = upgrades[level - 1];
            s.RepairCost = repairs[level - 1];
            int invested = purchase;
            for (int i = 0; i < level - 1; i++) invested += upgrades[i];
            s.SellValue = Mathf.RoundToInt(invested * .6f);
        }

        private static void GunshipStats(TowerStatsData s, int l, out int pierce, out float a, out float b, out float c)
        {
            int i = l - 1;
            s.Kind = TowerKind.Turret;
            s.MaxHealth = new[] { 220f, 280, 350, 440 }[i];
            s.Armor = new[] { 5f, 8, 12, 16 }[i];
            s.Damage = new[] { 12f, 16, 22, 30 }[i];
            s.AttackRange = new[] { 13f, 14, 15, 16.5f }[i];
            s.AttackInterval = new[] { .45f, .38f, .32f, .25f }[i];
            s.ProjectileSpeed = 48;
            s.ProjectileSize = .25f;
            s.ArmorPenetration = new[] { 0f, 2, 5, 8 }[i];
            s.SplashRadius = 0;
            Economy(s, l, 100, new[] { 90, 160, 260, 0 }, new[] { 25, 35, 45, 60 });
            pierce = new[] { 1, 1, 2, 3 }[i];
            a = b = c = 0;
        }

        private static void BomberStats(TowerStatsData s, int l, out int missiles, out float a, out float b, out float c)
        {
            int i = l - 1;
            s.Kind = TowerKind.Cannon;
            s.MaxHealth = new[] { 260f, 320, 400, 500 }[i];
            s.Armor = new[] { 6f, 9, 13, 18 }[i];
            s.Damage = new[] { 30f, 42, 58, 80 }[i];
            s.SplashRadius = new[] { 3.5f, 4, 4.6f, 5.4f }[i];
            s.AttackRange = new[] { 17f, 18, 19.5f, 21 }[i];
            s.AttackInterval = new[] { 2.4f, 2.2f, 2.0f, 1.7f }[i];
            s.ProjectileSpeed = 20;
            s.ProjectileSize = .35f;
            s.ArmorPenetration = new[] { 5f, 8, 12, 16 }[i];
            s.PoisonDamage = new[] { 0f, 0, 6, 10 }[i];
            s.PoisonDuration = l >= 3 ? 3 : 0;
            s.PoisonTickInterval = .5f;
            Economy(s, l, 160, new[] { 140, 230, 340, 0 }, new[] { 30, 40, 55, 70 });
            missiles = new[] { 1, 2, 2, 3 }[i];
            a = b = c = 0;
        }

        private static void AegisStats(TowerStatsData s, int l, out int unused, out float capacity, out float regen, out float c)
        {
            int i = l - 1;
            s.Kind = TowerKind.Turret;
            s.MaxHealth = new[] { 600f, 780, 1000, 1300 }[i];
            s.Armor = new[] { 20f, 25, 30, 40 }[i];
            s.Damage = 0;
            s.AttackRange = new[] { 10f, 11, 12, 13 }[i];
            s.AttackInterval = new[] { 1.6f, 1.3f, 1.0f, .7f }[i];
            s.ProjectileSpeed = 30;
            s.SupportRange = new[] { 8f, 9, 10, 11 }[i];
            s.BuffStrength = 0;
            Economy(s, l, 180, new[] { 150, 240, 360, 0 }, new[] { 40, 55, 70, 90 });
            unused = 0;
            capacity = new[] { 60f, 90, 130, 180 }[i];
            regen = new[] { 6f, 9, 13, 18 }[i];
            c = 0;
        }

        private static void RadarStats(TowerStatsData s, int l, out int unused, out float rangeBuff, out float rateBuff, out float c)
        {
            int i = l - 1;
            s.Kind = TowerKind.Support;
            s.MaxHealth = new[] { 200f, 240, 290, 350 }[i];
            s.Armor = new[] { 4f, 6, 9, 12 }[i];
            s.Damage = 0;
            s.SupportRange = new[] { 9f, 10, 11, 12.5f }[i];
            s.BuffStrength = new[] { .15f, .2f, .28f, .38f }[i];
            s.AttackRange = new[] { 10f, 11, 12, 13 }[i];
            s.SlowStrength = new[] { .25f, .3f, .38f, .45f }[i];
            s.SlowDuration = new[] { 2f, 2.2f, 2.5f, 3 }[i];
            s.AbilityCooldown = new[] { 6f, 5.2f, 4.5f, 3.6f }[i];
            Economy(s, l, 150, new[] { 130, 210, 320, 0 }, new[] { 25, 35, 45, 60 });
            unused = 0;
            rangeBuff = new[] { .1f, .12f, .15f, .2f }[i];
            rateBuff = new[] { .1f, .15f, .2f, .3f }[i];
            c = 0;
        }

        private static AirTowerType BuildTowerType(string id, string displayName, string description, StructureCategory category, Color accent,
            AirPalette palette, System.Func<int, AirPalette, ModelParts> model, StatFill fill, int[] requiredExp)
        {
            var type = LoadOrCreate<AirTowerType>(DataRoot + "/Types/" + displayName.Replace(" ", "") + ".asset");
            type.Id = id;
            type.DisplayName = displayName;
            type.Description = description;
            type.Category = category;
            type.AccentColor = accent;
            var levels = new AirTowerLevel[4];
            for (int level = 1; level <= 4; level++)
            {
                string assetName = "Sky_" + displayName.Replace(" ", "") + "_L" + level;
                var stats = LoadOrCreate<TowerStatsData>(TowerStatsRoot + "/" + assetName + ".asset");
                stats.TowerId = assetName;
                stats.Faction = Faction.Sky;
                stats.Category = category;
                stats.UpgradeLevel = level;
                stats.Targets = TargetDomain.Air;
                fill(stats, level, out int extraInt, out float extraA, out float extraB, out float extraC);
                EditorUtility.SetDirty(stats);

                var parts = model(level, palette);
                parts.Root.name = assetName;
                var root = parts.Root;
                var runtime = root.AddComponent<TowerRuntime>();
                SetPrivate(runtime, "stats", stats);
                var tower = root.AddComponent<AirTower>();
                tower.Type = type;
                tower.Level = level;
                tower.Body = parts.Body;
                tower.Rotors = parts.Rotors.ToArray();
                tower.TurnSpeed = category == StructureCategory.Attack ? 220 : 0;
                AirTowerBehaviour behaviour;
                switch (id)
                {
                    case "gunship": behaviour = root.AddComponent<AirGunship>(); ((AirGunship)behaviour).PierceCount = extraInt; break;
                    case "bomber": behaviour = root.AddComponent<AirBomber>(); ((AirBomber)behaviour).MissilesPerVolley = extraInt; break;
                    case "aegis":
                        var aegis = root.AddComponent<AirAegis>();
                        aegis.ShieldCapacity = extraA; aegis.ShieldRegenPerSecond = extraB; aegis.ShieldDome = parts.Dome; aegis.Ring = parts.Ring;
                        behaviour = aegis; break;
                    default:
                        var radar = root.AddComponent<AirRadar>();
                        radar.RangeBuff = extraA; radar.FireRateBuff = extraB; radar.Dish = parts.Dish;
                        behaviour = radar; break;
                }
                behaviour.Muzzles = parts.Muzzles.ToArray();
                var bounds = LocalBounds(root, parts.Dome);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = Vector3.Max(bounds.size, Vector3.one * 1.2f);
                var prefab = SavePrefab(root, TowerPrefabs + "/" + assetName + ".prefab");
                levels[level - 1] = new AirTowerLevel { Prefab = prefab, RequiredExp = requiredExp[level - 1] };
            }
            type.Levels = levels;
            EditorUtility.SetDirty(type);
            return type;
        }

        private static GameObject BuildEnemy(AirEnemyKind kind, string displayName, ModelParts parts, AirEnemyWeapon weapon, float baseDamage, System.Action<EnemyStatsData> fill)
        {
            string assetName = "Sky_Enemy_" + kind;
            var stats = LoadOrCreate<EnemyStatsData>(EnemyStatsRoot + "/" + assetName + ".asset");
            stats.EnemyId = assetName;
            stats.EnemyType = EnemyKind.Custom;
            stats.Faction = Faction.Sky;
            stats.MovementType = TargetDomain.Air;
            stats.Targets = TargetDomain.Air;
            stats.ShotsPerAttack = 1;
            stats.ShotSpeed = 18;
            fill(stats);
            EditorUtility.SetDirty(stats);

            var root = parts.Root;
            root.name = "Enemy_" + kind;
            var runtime = root.AddComponent<EnemyRuntime>();
            SetPrivate(runtime, "stats", stats);
            var enemy = root.AddComponent<AirEnemy>();
            enemy.Kind = kind;
            enemy.DisplayName = displayName;
            enemy.BaseDamage = baseDamage;
            enemy.Weapon = weapon;
            enemy.Model = parts.Body;
            enemy.Rotors = parts.Rotors.ToArray();
            enemy.Muzzles = parts.Muzzles.ToArray();
            enemy.MaxBank = kind == AirEnemyKind.SkyFortress ? 8 : kind == AirEnemyKind.HeavyBomber ? 14 : 30;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var bounds = LocalBounds(root, null);
            var sphere = root.AddComponent<SphereCollider>();
            sphere.center = bounds.center;
            sphere.radius = Mathf.Max(.5f, (bounds.extents.x + bounds.extents.y + bounds.extents.z) / 3f * 1.1f);
            return SavePrefab(root, EnemyPrefabs + "/" + root.name + ".prefab");
        }

        // =====================================================================================
        private static GameObject Projectile<T>(string name, PrimitiveType shape, Vector3 scale, Material material, Material trailMaterial,
            Color trailColor, float trailTime, float trailWidth, float radius, float lifetime) where T : AirProjectile
        {
            var root = new GameObject(name);
            var visual = AirModels.Part(root.transform, shape, "Visual", Vector3.zero, scale, shape == PrimitiveType.Capsule ? new Vector3(90, 0, 0) : Vector3.zero, material);
            visual.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = trailTime;
            trail.widthMultiplier = trailWidth;
            trail.startColor = trailColor;
            trail.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.minVertexDistance = .1f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var collider = root.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = radius;
            var projectile = root.AddComponent<T>();
            projectile.Radius = radius * .8f;
            projectile.MaxLifetime = lifetime;
            SetLayer(root, 2);
            return SavePrefab(root, ProjectilePrefabs + "/" + name + ".prefab");
        }

        private static GameObject Effect(string name, Material material, Color a, Color b, int burst, float lifeMin, float lifeMax,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float radius, float gravity, bool smoke = false)
        {
            var root = new GameObject(name);
            ConfigureParticles(root, material, a, b, burst, lifeMin, lifeMax, speedMin, speedMax, sizeMin, sizeMax, radius, gravity, true);
            if (smoke)
            {
                var child = new GameObject("Smoke");
                child.transform.SetParent(root.transform, false);
                ConfigureParticles(child, material, new Color(.35f, .33f, .32f, .7f), new Color(.2f, .2f, .2f, .5f), burst / 2,
                    lifeMax, lifeMax * 2, speedMin * .2f, speedMax * .3f, sizeMax, sizeMax * 1.8f, radius, -.05f, false);
            }
            SetLayer(root, 2);
            return SavePrefab(root, EffectPrefabs + "/" + name + ".prefab");
        }

        private static GameObject PulseEffect(string name, Material material)
        {
            var root = new GameObject(name);
            var ps = ConfigureParticles(root, material, new Color(1f, .9f, .35f), new Color(.6f, .9f, 1f), 90, .45f, .6f, .3f, .8f, .25f, .45f, 5, 0, true);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5;
            shape.radiusThickness = 0;
            shape.rotation = new Vector3(90, 0, 0);
            SetLayer(root, 2);
            return SavePrefab(root, EffectPrefabs + "/" + name + ".prefab");
        }

        private static ParticleSystem ConfigureParticles(GameObject go, Material material, Color a, Color b, int burst, float lifeMin, float lifeMax,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float radius, float gravity, bool destroyRoot)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = .5f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(32, burst * 2);
            main.stopAction = destroyRoot ? ParticleSystemStopAction.Destroy : ParticleSystemStopAction.None;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(.01f, radius);
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            colour.color = new ParticleSystem.MinMaxGradient(gradient);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        // =====================================================================================
        private static AirPalette BuildPalette(out Material particles, out Material lines)
        {
            var p = new AirPalette
            {
                White = Lit("Air_White", new Color(.86f, .89f, .93f), .2f, .55f),
                Grey = Lit("Air_Grey", new Color(.46f, .51f, .57f), .4f, .5f),
                Dark = Lit("Air_Dark", new Color(.15f, .17f, .21f), .5f, .45f),
                Glass = Lit("Air_Glass", new Color(.2f, .55f, .85f), .3f, .92f),
                Rotor = Lit("Air_Rotor", new Color(.08f, .08f, .1f), .2f, .3f),
                Glow = Lit("Air_Glow", new Color(.4f, .95f, 1f), 0, .8f, new Color(.4f, 1.6f, 2f)),
                EnemyRed = Lit("Air_EnemyRed", new Color(.72f, .1f, .1f), .3f, .5f),
                EnemyBlack = Lit("Air_EnemyBlack", new Color(.11f, .09f, .1f), .5f, .5f),
                EnemyGlow = Lit("Air_EnemyGlow", new Color(1f, .25f, .15f), 0, .8f, new Color(2.2f, .4f, .2f)),
                EnemyGlass = Lit("Air_EnemyGlass", new Color(.6f, .1f, .05f), .3f, .95f),
                Gunship = Lit("Air_AccentGunship", new Color(.3f, .8f, 1f), .2f, .6f),
                Bomber = Lit("Air_AccentBomber", new Color(1f, .55f, .2f), .2f, .6f),
                Aegis = Lit("Air_AccentAegis", new Color(.35f, .95f, .75f), .1f, .7f, new Color(.1f, .45f, .35f)),
                Radar = Lit("Air_AccentRadar", new Color(1f, .85f, .3f), .2f, .6f),
            };
            p.Level[0] = Lit("Air_Level1", new Color(.62f, .66f, .72f), .5f, .5f);
            p.Level[1] = Lit("Air_Level2", new Color(.2f, .55f, 1f), .4f, .6f, new Color(.05f, .15f, .4f));
            p.Level[2] = Lit("Air_Level3", new Color(.68f, .3f, 1f), .4f, .6f, new Color(.25f, .08f, .45f));
            p.Level[3] = Lit("Air_Level4", new Color(1f, .78f, .2f), .8f, .7f, new Color(.6f, .4f, .05f));
            p.Shield = TransparentLit("Air_ShieldDome", new Color(.35f, .85f, 1f, .16f));

            var texture = SoftTexture(MaterialRoot + "/Air_SoftParticle.png");
            particles = ParticleMaterial("Air_ParticleAdditive", texture, true);
            lines = ParticleMaterial("Air_Line", null, false);
            return p;
        }

        private static Material LoadOrCreateMaterial(string name, string shaderName)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogWarning("[Air Force] Shader not found: " + shaderName); shader = Shader.Find("Universal Render Pipeline/Lit"); }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader) material.shader = shader;
            return material;
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness, Color? emission = null)
        {
            var m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material TransparentLit(string name, Color color)
        {
            var m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", .9f);
            MakeTransparent(m, false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Unlit(string name, Color color)
        {
            var m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", color);
            MakeTransparent(m, false);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ParticleMaterial(string name, Texture2D texture, bool additive)
        {
            var m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Particles/Unlit");
            if (texture != null) m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", Color.white);
            MakeTransparent(m, additive);
            EditorUtility.SetDirty(m);
            return m;
        }

        // Mirrors what the URP material inspector does when "Surface Type" is set to Transparent.
        private static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
        }

        private static Texture2D SoftTexture(string path)
        {
            if (!File.Exists(path))
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float alpha = Mathf.Clamp01(1 - d);
                    texture.SetPixel(x, y, new Color(1, 1, 1, alpha * alpha * (3 - 2 * alpha)));
                }
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // =====================================================================================
        public static void BuildScene(AirFactionConfig config)
        {
            Progress("AirForce scene", .9f);
            if (!File.Exists(AirScene))
            {
                if (!AssetDatabase.CopyAsset(MainScene, AirScene))
                {
                    Debug.LogError("[Air Force] Could not copy " + MainScene + " to " + AirScene);
                    return;
                }
            }
            var scene = EditorSceneManager.OpenScene(AirScene, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();

            // Keep the shared battlefield (terrain, base, XR rig, event system) but switch off the
            // Navy game loop and its UI in THIS scene only. Main.unity and the prefab are untouched.
            var battlefield = roots.FirstOrDefault(g => g.name == "Battlefield");
            if (battlefield == null) Debug.LogWarning("[Air Force] No 'Battlefield' object found in the scene.");
            else
            {
                foreach (var name in NavyOnlyObjects)
                {
                    var target = FindDeep(battlefield.transform, name);
                    if (target == null) continue;
                    target.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target.gameObject);
                }
                foreach (var behaviour in battlefield.GetComponents<MonoBehaviour>())
                {
                    if (behaviour == null || behaviour.GetType().Name != "Phase41Bindings") continue;
                    behaviour.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
                }
            }

            // Rebuild the air game object, keeping any flight routes the user edited.
            Transform keptRoutes = null;
            foreach (var old in roots.Where(g => g.name == "AirForceGame"))
            {
                var routes = old.transform.Find("AirFlightRoutes");
                if (routes != null && keptRoutes == null) { routes.SetParent(null, true); keptRoutes = routes; }
                Object.DestroyImmediate(old);
            }

            var game = new GameObject("AirForceGame");
            SceneManager.MoveGameObjectToScene(game, scene);
            var air = game.AddComponent<AirGame>();
            game.AddComponent<AirSkyGrid>();
            game.AddComponent<AirBuildController>();
            game.AddComponent<AirPlacementPreview>();
            game.AddComponent<AirWaveDirector>();
            game.AddComponent<AirFeedback>();
            game.AddComponent<AirInput>();
            game.AddComponent<AirCommandMenu>();
            game.AddComponent<AirTutorials>();
            air.Config = config;
            air.Base = Object.FindAnyObjectByType<CenterBase>();
            if (air.Base != null)
            {
                var aim = air.Base.transform.Find("IntegrationPoints/ObjectiveAim");
                air.BaseAim = aim != null ? aim : air.Base.transform;
            }
            else Debug.LogWarning("[Air Force] No CenterBase found; assign AirGame.Base manually.");

            if (keptRoutes != null) keptRoutes.SetParent(game.transform, true);
            else BuildRoutes(game.transform, config.SkyHeight);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == AirScene))
            {
                scenes.Add(new EditorBuildSettingsScene(AirScene, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Selection.activeGameObject = game;
        }

        // Five editable approaches. Early waves only use the first; later waves open the rest.
        private static void BuildRoutes(Transform parent, float h)
        {
            var root = new GameObject("AirFlightRoutes").transform;
            root.SetParent(parent, false);
            Route(root, "North", new Color(1f, .4f, .2f), h, new Vector2(0, 75), new Vector2(8, 50), new Vector2(-8, 32), new Vector2(8, 14), new Vector2(-3, 2), new Vector2(0, -7));
            Route(root, "NorthWest", new Color(1f, .6f, .2f), h, new Vector2(-72, 62), new Vector2(-42, 46), new Vector2(-30, 24), new Vector2(-15, 8), new Vector2(-5, -6));
            Route(root, "NorthEast", new Color(1f, .6f, .2f), h, new Vector2(72, 62), new Vector2(42, 46), new Vector2(30, 24), new Vector2(15, 8), new Vector2(5, -6));
            Route(root, "West", new Color(1f, .3f, .5f), h, new Vector2(-78, -22), new Vector2(-46, -32), new Vector2(-28, -12), new Vector2(-14, -16), new Vector2(-6, -12));
            Route(root, "SouthSea", new Color(1f, .3f, .5f), h, new Vector2(22, -82), new Vector2(26, -52), new Vector2(10, -36), new Vector2(-4, -26), new Vector2(0, -18));
        }

        private static void Route(Transform parent, string name, Color color, float h, params Vector2[] points)
        {
            var route = new GameObject(name).AddComponent<AirFlightRoute>();
            route.transform.SetParent(parent, false);
            route.GizmoColor = color;
            for (int i = 0; i < points.Length; i++)
            {
                var waypoint = new GameObject("Waypoint_" + i).transform;
                waypoint.SetParent(route.transform, false);
                waypoint.position = new Vector3(points[i].x, h, points[i].y);
            }
            route.transform.position = route.transform.GetChild(0).position;
            // Re-apply child positions after moving the route root to its first waypoint.
            for (int i = 0; i < points.Length; i++) route.transform.GetChild(i).position = new Vector3(points[i].x, h, points[i].y);
        }

        // =====================================================================================
        private static void Progress(string step, float value) => EditorUtility.DisplayProgressBar("Building Air Force", step, value);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetPrivate(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null) { Debug.LogError("[Air Force] Field '" + field + "' not found on " + target.GetType().Name); return; }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetLayer(GameObject root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private static Bounds LocalBounds(GameObject root, Transform exclude)
        {
            bool any = false;
            var bounds = new Bounds(Vector3.zero, Vector3.one);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (exclude != null && renderer.transform.IsChildOf(exclude)) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
