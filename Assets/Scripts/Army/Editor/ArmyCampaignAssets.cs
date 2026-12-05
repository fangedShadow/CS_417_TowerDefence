using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TowerDefence.Battlefield;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerDefence.Army.Editor
{
    public static class ArmyCampaignAssets
    {
        [MenuItem("Tower Defence/Army/Update Campaign and Both Roads")]
        public static void UpdateScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ArmyPolishAssets.RemoveUnusedMusicGroup();
            var scene = EditorSceneManager.OpenScene(ArmyDefenseAssets.ScenePath);
            var game = Object.FindAnyObjectByType<ArmyDefenseGame>();
            var integration = Object.FindAnyObjectByType<BaseIntegration>();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Battlefield/Battlefield.prefab");
            var originalRegions = source.GetComponentInChildren<BattlefieldRegions>(true);
            var regions = game.GetComponent<BattlefieldRegions>() ?? game.gameObject.AddComponent<BattlefieldRegions>();
            Transform Resolve(Component component) => component != null ? integration.transform.root.Find(AnimationUtility.CalculateTransformPath(component.transform, source.transform)) : null;
            GameObject ResolveObject(GameObject item) => item != null ? Resolve(item.transform)?.gameObject : null;
            regions.Regions = originalRegions.Regions.Select(r => new RegionBinding
            {
                Id = r.Id, Terrain = Resolve(r.Terrain)?.GetComponent<MeshFilter>(),
                LockedOverlay = ResolveObject(r.LockedOverlay), LockedBarrier = ResolveObject(r.LockedBarrier),
                TopTriangles = r.TopTriangles != null ? (Vector3[])r.TopTriangles.Clone() : Array.Empty<Vector3>()
            }).ToArray();
            regions.WaterBounds = Resolve(originalRegions.WaterBounds)?.GetComponent<Collider>();
            game.Regions = regions;
            regions.ResetRegions(); regions.Unlock(TowerDefence.Shared.Faction.Army);

            var left = GroundRoute(integration.LeftGroundRoute, integration.LandEntry);
            var right = GroundRoute(integration.RightGroundRoute, integration.LandEntry);
            if (game.RightSpawner == null)
            {
                game.RightSpawner = new GameObject("ArmyRightRoad").AddComponent<GroundEnemySpawner>();
                game.RightSpawner.EnemyPrefabs = game.Spawner.EnemyPrefabs;
            }
            game.RightSpawner.Objective = game.Spawner.Objective;
            SetRoute(game.RightSpawner, right);
            SetRoute(game.Spawner, left);

            foreach (var old in Object.FindObjectsByType<ArmyBuildPad>(FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            var grid = game.Construction.Grid;
            var originalGrid = source.GetComponentInChildren<BattlefieldGrid>(true);
            var definitions = new List<GridCellDefinition>();
            Physics.SyncTransforms();
            foreach (var cell in originalGrid.Definitions)
            {
                if (!cell.Buildable || cell.Surface != BuildSurface.Land) continue;
                Vector3 point = originalGrid.transform.TransformPoint(cell.LocalPosition);
                float distance = Mathf.Min(LaneDistance(point, left), LaneDistance(point, right));
                if (distance < 3 || distance > 7.5f) continue;
                if (point.z < Mathf.Min(left.Min(p => p.z), right.Min(p => p.z)) - 2 || point.z > Mathf.Max(left.Max(p => p.z), right.Max(p => p.z)) + 2) continue;
                if (!Physics.Raycast(point + Vector3.up * 30, Vector3.down, out var hit, 60,
                    ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore) || hit.normal.y < .9f) continue;
                point.y = hit.point.y + .05f;
                definitions.Add(new GridCellDefinition { Coordinates = cell.Coordinates, LocalPosition = grid.transform.InverseTransformPoint(point), Surface = BuildSurface.Land, Buildable = true });
            }
            // Preserve left-road ordering for existing references; then expose the second approach.
            definitions = definitions.OrderBy(d => LaneDistance(grid.transform.TransformPoint(d.LocalPosition), left) <= 7.5f ? 0 : 1)
                .ThenByDescending(d => d.LocalPosition.z).ThenBy(d => d.LocalPosition.x).ToList();
            grid.Definitions = definitions.ToArray(); game.BuildPads = definitions.Select(d => d.Coordinates).ToArray();
            var concrete = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/Army/Materials/ArmySiteConcrete.mat");
            if (concrete == null)
            {
                concrete = new Material(Shader.Find("Universal Render Pipeline/Lit")); concrete.color = new Color(.36f, .38f, .31f);
                AssetDatabase.CreateAsset(concrete, "Assets/Prefabs/Army/Materials/ArmySiteConcrete.mat");
            }
            var corners = CornerMesh();
            for (int i = 0; i < definitions.Count; i++)
            {
                var pad = new GameObject("ArmySite_" + (i + 1).ToString("00"), typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
                pad.transform.position = grid.transform.TransformPoint(definitions[i].LocalPosition);
                pad.GetComponent<MeshRenderer>().enabled = false;
                pad.GetComponent<BoxCollider>().size = new Vector3(2.6f, .08f, 2.6f);
                var marker = new GameObject("Corner markers", typeof(MeshFilter), typeof(MeshRenderer)); marker.transform.SetParent(pad.transform, false);
                marker.GetComponent<MeshFilter>().sharedMesh = corners; marker.GetComponent<MeshRenderer>().sharedMaterial = concrete;
                var binding = pad.AddComponent<ArmyBuildPad>(); binding.Game = game; binding.Index = i;
            }
            string campaignPath = "Assets/Shared/Data/Army/Encounters/Campaign.json";
            var standard = JsonUtility.FromJson<ArmyWavePlan>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Shared/Data/Army/Encounters/Standard.json").text);
            standard.Title = "Army campaign"; standard.Repeat = true;
            File.WriteAllText(campaignPath, JsonUtility.ToJson(standard, true)); AssetDatabase.Refresh();
            var campaign = AssetDatabase.LoadAssetAtPath<TextAsset>(campaignPath);
            game.AvailableCharts = new[] { AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Shared/Data/Army/Encounters/Standard.json"),
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Shared/Data/Army/Encounters/Fast.json"), campaign };
            game.EncounterChart = campaign;
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"Army campaign updated: {left.Count}/{right.Count} route points, {definitions.Count} discreet construction sites; waves 10/20 unlock regions.");
        }
        private static void SetRoute(GroundEnemySpawner lane, List<Vector3> points)
        {
            foreach (var old in lane.Waypoints) if (old != null) Object.DestroyImmediate(old.gameObject);
            lane.Waypoints = points.Select((p, i) => { var t = new GameObject("Route_" + i.ToString("000")).transform; t.SetParent(lane.transform); t.position = p; return t; }).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(lane);
        }
        private static List<Vector3> GroundRoute(Transform[] route, Transform entry)
        {
            if (route == null || route.Length < 2 || route.Any(t => t == null)) throw new InvalidOperationException("Army road is incomplete.");
            var source = route.Select(t => t.position).ToList();
            if (Vector3.Distance(source.Last(), entry.position) > .1f) source.Add(entry.position);
            var result = new List<Vector3>(); Physics.SyncTransforms();
            for (int i = 1; i < source.Count; i++)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(source[i - 1], source[i]) * 2));
                for (int sample = 0; sample < count; sample++) result.Add(Ground(Vector3.Lerp(source[i - 1], source[i], (float)sample / count)));
            }
            result.Add(Ground(source.Last())); return result;
        }
        private static Vector3 Ground(Vector3 p)
        {
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 3, ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore))
                if (hit.collider.attachedRigidbody == null && hit.normal.y > .5f) p.y = Mathf.Max(p.y, hit.point.y + .2f);
            return p;
        }
        private static float LaneDistance(Vector3 p, List<Vector3> route)
        {
            var point = new Vector2(p.x, p.z); float best = float.MaxValue;
            for (int i = 1; i < route.Count; i++)
            {
                var a = new Vector2(route[i - 1].x, route[i - 1].z); var delta = new Vector2(route[i].x, route[i].z) - a;
                if (delta.sqrMagnitude < .0001f) continue;
                best = Mathf.Min(best, Vector2.Distance(point, a + delta * Mathf.Clamp01(Vector2.Dot(point - a, delta) / delta.sqrMagnitude)));
            }
            return best;
        }
        private static Mesh CornerMesh()
        {
            const string path = "Assets/Prefabs/Army/Models/Environment/ArmySiteCorners.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var source = cube.GetComponent<MeshFilter>().sharedMesh;
            var parts = new List<CombineInstance>();
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
            {
                parts.Add(new CombineInstance { mesh = source, transform = Matrix4x4.TRS(new Vector3(x * 1.18f, .02f, z * 1f), Quaternion.identity, new Vector3(.1f, .04f, .45f)) });
                parts.Add(new CombineInstance { mesh = source, transform = Matrix4x4.TRS(new Vector3(x * 1f, .02f, z * 1.18f), Quaternion.identity, new Vector3(.45f, .04f, .1f)) });
            }
            mesh = new Mesh { name = "Discreet Army site corners" }; mesh.CombineMeshes(parts.ToArray());
            Object.DestroyImmediate(cube); AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
    }
}
