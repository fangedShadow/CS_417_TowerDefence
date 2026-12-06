using System.IO;
using System.Linq;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefence.Army.Editor
{
    public static class ArmyEnemyAssets
    {
        private const string Prefabs = "Assets/Prefabs/Army";
        private const string Data = "Assets/Shared/Data/Army/Enemies";
        private const string Materials = "Assets/Prefabs/Army/Materials";
        private const string PreviewScene = "Assets/Development/Army/Scenes/ArmyEnemyPreview.unity";

        [MenuItem("Tower Defence/Army/Rebuild Enemy Assets and Preview")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in new[] { Prefabs + "/Enemies", Data, Materials, Prefabs + "/Lanes", "Assets/Development/Army/Scenes" })
                Directory.CreateDirectory(path);
            AssetDatabase.Refresh();

            var red = Material("EnemyRed", new Color(.48f, .12f, .09f));
            var runner = Material("RunnerOrange", new Color(.72f, .28f, .08f));
            var armor = Material("Armor", new Color(.22f, .25f, .24f));
            var dark = Material("Dark", new Color(.08f, .09f, .1f));
            var skin = Material("Skin", new Color(.63f, .48f, .34f));
            var green = Material("Health", new Color(.15f, .85f, .32f));

            var infantry = CreateEnemy("Infantry", Stats("Infantry", 100, 0, 2.6f, 20, 12, 5), red, dark, skin, green, false);
            var fast = CreateEnemy("Runner", Stats("Runner", 60, 0, 4.2f, 12, 10, 5), runner, dark, skin, green, false);
            var vehicle = CreateEnemy("ArmoredVehicle", Stats("ArmoredVehicle", 300, 65, 1.5f, 55, 30, 15), armor, dark, red, green, true);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a scene may unload previously cached prefab assets.
            infantry = LoadEnemy("Infantry");
            fast = LoadEnemy("Runner");
            vehicle = LoadEnemy("ArmoredVehicle");
            var battlefield = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Battlefield/Battlefield.prefab"));
            var integration = battlefield.GetComponentInChildren<BaseIntegration>(true);
            if (integration == null || integration.LeftGroundRoute.Length < 2)
                throw new System.InvalidOperationException("The battlefield's left ground route is missing.");
            // Keep terrain/base/route hooks, but remove the prefab's Navy flow and HUD in this scene only.
            foreach (var component in battlefield.GetComponentsInChildren<MonoBehaviour>(true))
                if (component != null && component != integration && component.GetType().Namespace == "TowerDefence.Battlefield")
                    Object.DestroyImmediate(component);
            foreach (var canvas in battlefield.GetComponentsInChildren<Canvas>(true)) canvas.gameObject.SetActive(false);
            foreach (var existingCamera in battlefield.GetComponentsInChildren<Camera>(true)) existingCamera.enabled = false;
            foreach (var listener in battlefield.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            // Keep the practice objective available for the preview's Reset button after defeat.
            var baseHealth = new SerializedObject(integration.SharedBase.Health);
            baseHealth.FindProperty("destroyOnDeath").boolValue = false;
            baseHealth.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(integration.SharedBase.Health);
            foreach (var item in battlefield.GetComponentsInChildren<Transform>(true))
                if (item.name.EndsWith("Locked") || item.name.StartsWith("LockedRegion")) item.gameObject.SetActive(false);

            var points = GroundedRoute(integration);
            var laneRoot = new GameObject("ArmyGroundLane");
            var spawner = laneRoot.AddComponent<GroundEnemySpawner>();
            spawner.EnemyPrefabs = new[] { infantry, fast, vehicle };
            spawner.SpawnInterval = 2.5f;
            spawner.Waypoints = points.Select((point, i) =>
            {
                var go = new GameObject("Waypoint_" + i.ToString("00"));
                go.transform.SetParent(laneRoot.transform);
                go.transform.position = point;
                return go.transform;
            }).ToArray();
            PrefabUtility.SaveAsPrefabAsset(laneRoot, Prefabs + "/Lanes/ArmyGroundLane.prefab");
            Object.DestroyImmediate(laneRoot);
            var lane = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/Lanes/ArmyGroundLane.prefab"));
            spawner = lane.GetComponent<GroundEnemySpawner>();
            spawner.Objective = integration.SharedBase;
            PrefabUtility.RecordPrefabInstancePropertyModifications(spawner);
            var preview = new GameObject("ArmyEnemyPreviewControls").AddComponent<ArmyEnemyPreview>();
            preview.Spawner = spawner;

            var light = new GameObject("PreviewSun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(50, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .6f, .65f);
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(point);
            var camera = new GameObject("ArmyPreviewCamera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = bounds.center + new Vector3(0, 65, -42);
            camera.transform.LookAt(bounds.center);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(24, bounds.extents.magnitude * .8f);
            camera.farClipPlane = 300;
            camera.backgroundColor = new Color(.15f, .2f, .24f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.gameObject.AddComponent<AudioListener>();
            EditorSceneManager.SaveScene(scene, PreviewScene);
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Temp/Verification");
            Capture(camera, "Temp/Verification/army-battlefield.png");

            // Temporary close view for visual review; these extra actors are not saved in the scene.
            foreach (var name in new[] { "Infantry", "Runner", "ArmoredVehicle" })
            {
                int index = name == "Infantry" ? 0 : name == "Runner" ? 1 : 2;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadEnemy(name).gameObject);
                go.transform.position = bounds.center + new Vector3((index - 1) * 4, 12, 0);
                go.transform.rotation = Quaternion.Euler(0, 160, 0);
            }
            camera.transform.position = bounds.center + new Vector3(7, 18, -13);
            camera.transform.LookAt(bounds.center + Vector3.up * 13);
            camera.orthographicSize = 7;
            Capture(camera, "Temp/Verification/army-enemies.png");
            // Reload the saved preview so generated screenshots cannot leave unsaved actors behind.
            EditorSceneManager.OpenScene(PreviewScene);
            Debug.Log("Army enemy assets and isolated preview created. Main scene and build settings unchanged.");
        }

        [MenuItem("Tower Defence/Army/Refit Preview Lane to Terrain")]
        public static void RefitPreviewLane()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PreviewScene);
            var integration = Object.FindAnyObjectByType<BaseIntegration>();
            var preview = Object.FindAnyObjectByType<ArmyEnemyPreview>();
            var points = GroundedRoute(integration);
            string path = Prefabs + "/Lanes/ArmyGroundLane.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var spawner = root.GetComponent<GroundEnemySpawner>();
                foreach (var waypoint in spawner.Waypoints)
                    if (waypoint != null) Object.DestroyImmediate(waypoint.gameObject);
                spawner.Waypoints = points.Select((point, i) =>
                {
                    var waypoint = new GameObject("Waypoint_" + i.ToString("000")).transform;
                    waypoint.SetParent(root.transform, false);
                    waypoint.position = point;
                    return waypoint;
                }).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            if (preview.Spawner != null) Object.DestroyImmediate(preview.Spawner.gameObject);
            var lane = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var replacement = lane.GetComponent<GroundEnemySpawner>();
            replacement.Objective = integration.SharedBase;
            PrefabUtility.RecordPrefabInstancePropertyModifications(replacement);
            preview.Spawner = replacement;
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Army lane refitted to terrain. Shared battlefield and enemy stats were preserved.");
        }

        private static System.Collections.Generic.List<Vector3> GroundedRoute(BaseIntegration integration)
        {
            var source = integration.LeftGroundRoute.Select(t => t.position).ToList();
            if ((source[source.Count - 1] - integration.LandEntry.position).sqrMagnitude > .01f)
                source.Add(integration.LandEntry.position);
            Physics.SyncTransforms();
            var result = new System.Collections.Generic.List<Vector3>();
            for (int i = 1; i < source.Count; i++)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(source[i - 1], source[i]) * 2));
                for (int sample = 0; sample < count; sample++)
                    result.Add(GroundPoint(Vector3.Lerp(source[i - 1], source[i], (float)sample / count)));
            }
            result.Add(GroundPoint(source[source.Count - 1]));
            return result;
        }

        private static Vector3 GroundPoint(Vector3 point)
        {
            // Start below overhead bridges; only static floor geometry should lift the lane.
            var hits = Physics.RaycastAll(point + Vector3.up * 1.5f, Vector3.down, 3,
                ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (hit.collider.attachedRigidbody == null && hit.normal.y > .5f)
                    point.y = Mathf.Max(point.y, hit.point.y + .2f);
            return point;
        }

        private static GroundEnemy LoadEnemy(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(
            Prefabs + "/Enemies/" + name + ".prefab").GetComponent<GroundEnemy>();

        private static EnemyStatsData Stats(string name, float health, float armor, float speed, float damage, int money, int exp)
        {
            string path = Data + "/" + name + ".asset";
            var stats = AssetDatabase.LoadAssetAtPath<EnemyStatsData>(path);
            if (stats == null) { stats = ScriptableObject.CreateInstance<EnemyStatsData>(); AssetDatabase.CreateAsset(stats, path); }
            stats.EnemyId = "Army_" + name;
            stats.EnemyType = EnemyKind.Custom;
            stats.Faction = Faction.Army;
            stats.MovementType = TargetDomain.Ground;
            stats.Targets = TargetDomain.Ground;
            stats.MaxHealth = health;
            stats.Armor = armor;
            stats.MovementSpeed = speed;
            stats.AttackDamage = damage;
            stats.MoneyReward = money;
            stats.ExpReward = exp;
            stats.SlowResistance = name == "ArmoredVehicle" ? .25f : 0;
            EditorUtility.SetDirty(stats);
            return stats;
        }

        private static GroundEnemy CreateEnemy(string name, EnemyStatsData stats, Material body, Material dark, Material detail, Material green, bool vehicle)
        {
            var root = new GameObject(name);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, vehicle ? .7f : 1, 0);
            collider.size = vehicle ? new Vector3(1.8f, 1.4f, 3) : new Vector3(.8f, 2, .6f);
            var bodyPhysics = root.AddComponent<Rigidbody>();
            bodyPhysics.isKinematic = true;
            bodyPhysics.useGravity = false;
            root.AddComponent<CombatHealth>();
            root.AddComponent<StatusEffects>();
            var runtime = root.AddComponent<EnemyRuntime>();
            var aim = new GameObject("AimPoint").transform;
            aim.SetParent(root.transform, false);
            aim.localPosition = Vector3.up * (vehicle ? .8f : 1.2f);
            var serialized = new SerializedObject(runtime);
            serialized.FindProperty("stats").objectReferenceValue = stats;
            serialized.FindProperty("aimPoint").objectReferenceValue = aim;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<GroundEnemy>();
            if (vehicle)
            {
                Part(root.transform, "Hull", PrimitiveType.Cube, new Vector3(0, .7f, 0), new Vector3(1.5f, .7f, 2.7f), body);
                Part(root.transform, "Turret", PrimitiveType.Cube, new Vector3(0, 1.2f, 0), new Vector3(.9f, .45f, 1), body);
                Part(root.transform, "Barrel", PrimitiveType.Cube, new Vector3(0, 1.2f, 1), new Vector3(.15f, .15f, 1.4f), dark);
                foreach (int sign in new[] { -1, 1 })
                    Part(root.transform, "Track", PrimitiveType.Cube, new Vector3(sign * .8f, .35f, 0), new Vector3(.35f, .5f, 2.8f), dark);
            }
            else
            {
                Part(root.transform, "Torso", PrimitiveType.Cube, new Vector3(0, 1.15f, 0), new Vector3(.55f, .65f, .35f), body);
                Part(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0, 1.75f, 0), Vector3.one * .38f, detail);
                Part(root.transform, "Helmet", PrimitiveType.Cube, new Vector3(0, 1.94f, 0), new Vector3(.44f, .15f, .42f), dark);
                foreach (int sign in new[] { -1, 1 })
                {
                    Part(root.transform, "Leg", PrimitiveType.Cube, new Vector3(sign * .16f, .4f, 0), new Vector3(.22f, .8f, .26f), dark);
                    Part(root.transform, "Arm", PrimitiveType.Cube, new Vector3(sign * .38f, 1.1f, .12f), new Vector3(.18f, .55f, .2f), body);
                }
            }
            var bar = new GameObject("HealthBar").transform;
            bar.SetParent(root.transform, false);
            bar.localPosition = Vector3.up * (vehicle ? 1.9f : 2.25f);
            Part(bar, "Background", PrimitiveType.Cube, Vector3.zero, new Vector3(1.08f, .18f, .04f), dark);
            var fill = Part(bar, "Fill", PrimitiveType.Cube, new Vector3(0, 0, -.03f), new Vector3(1, .12f, .04f), green);
            var view = bar.gameObject.AddComponent<GroundEnemyHealthBar>();
            view.Health = root.GetComponent<CombatHealth>();
            view.Fill = fill;
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/Enemies/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return LoadEnemy(name);
        }

        private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        private static Material Material(string name, Color color)
        {
            string path = Materials + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Capture(Camera camera, string path)
        {
            var previous = RenderTexture.active;
            var texture = new RenderTexture(1280, 800, 24);
            var image = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = texture;
                camera.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
