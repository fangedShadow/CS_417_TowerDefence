#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefence.Army.Tests
{
    public sealed class ArmyPreviewSceneTests
    {
        private Scene scene;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator SavedPreviewSpawnsOnTheAuthoredLaneWithoutNavyFlow()
        {
            const string path = "Assets/Development/Army/Scenes/ArmyEnemyPreview.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath(path);
            var roots = scene.GetRootGameObjects();
            var spawner = roots.SelectMany(r => r.GetComponentsInChildren<GroundEnemySpawner>(true)).Single();
            Assert.That(spawner.Objective, Is.Not.Null);
            Assert.That(spawner.Waypoints.Length, Is.GreaterThan(2));
            Assert.That(spawner.EnemyPrefabs.All(p => p != null), Is.True);
            Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                .Any(c => c != null && c.GetType().Name == "PlayableNavyGame"), Is.False);
            Physics.SyncTransforms();
            var distanceToEnd = new float[spawner.Waypoints.Length];
            for (int i = distanceToEnd.Length - 2; i >= 0; i--)
                distanceToEnd[i] = distanceToEnd[i + 1] + Vector3.Distance(spawner.Waypoints[i].position, spawner.Waypoints[i + 1].position);
            // Test actual footprints, especially the wider vehicle, rather than only the route's center line.
            foreach (var prefab in spawner.EnemyPrefabs)
            for (int i = 1; i < spawner.Waypoints.Length; i++)
            {
                Vector3 start = spawner.Waypoints[i - 1].position;
                Vector3 end = spawner.Waypoints[i].position;
                float allowed = distanceToEnd[i - 1] - prefab.ArrivalRadius;
                if (allowed <= 0) break;
                float segmentLength = Vector3.Distance(start, end);
                if (segmentLength > allowed) end = Vector3.MoveTowards(start, end, allowed);
                Vector3 heading = Vector3.ProjectOnPlane(end - start, Vector3.up);
                Quaternion rotation = heading.sqrMagnitude > .0001f ? Quaternion.LookRotation(heading) : Quaternion.identity;
                var collider = prefab.GetComponent<BoxCollider>();
                Assert.That(collider, Is.Not.Null);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) * 2));
                for (int step = 0; step <= steps; step++)
                {
                    Vector3 point = Vector3.Lerp(start, end, (float)step / steps);
                    Vector3 center = point + rotation * Vector3.Scale(collider.center, prefab.transform.lossyScale);
                    Vector3 half = Vector3.Scale(collider.size * .5f, prefab.transform.lossyScale);
                    var obstacles = Physics.OverlapBox(center, half, rotation,
                        ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore)
                        .Where(hit => hit.GetComponentInParent<TowerDefence.Shared.CenterBase>() != spawner.Objective).ToArray();
                    Assert.That(obstacles.Length, Is.Zero,
                        $"{prefab.name} route segment {i} at {point} intersects {string.Join(", ", obstacles.Select(o => o.name))}");
                }
            }
            Assert.That(spawner.BeginWave(0, 1), Is.True);
            yield return new WaitForSeconds(.2f);
            var enemy = spawner.GetComponentInChildren<GroundEnemy>();
            Assert.That(enemy, Is.Not.Null);
            Assert.That(enemy.FollowingPath, Is.True);
            Assert.That(enemy.Runtime.CurrentHealth, Is.GreaterThan(0));
            Assert.That(enemy.DistanceTravelled, Is.GreaterThan(0));
            var preview = roots.SelectMany(r => r.GetComponentsInChildren<ArmyEnemyPreview>()).Single();
            Assert.That(preview.Viewer, Is.Not.Null);
            Assert.That(Vector3.Distance(preview.Viewer.transform.position, enemy.transform.position), Is.LessThan(16));

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var camera = roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).Single(c => c.enabled);
            camera.transform.position = enemy.transform.position + new Vector3(2, 12, -7);
            camera.transform.LookAt(enemy.transform.position + Vector3.up);
            camera.orthographicSize = 5;
            var target = new RenderTexture(1000, 700, 24);
            var image = new Texture2D(1000, 700, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Temp/Verification");
                File.WriteAllBytes("Temp/Verification/army-runtime.png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }

            // Exercise full batches, including an immobilized leader at the entrance, on the real lane.
            preview.ResetPreview();
            int completions = 0;
            spawner.WaveCompleted += () => completions++;
            for (int type = 0; type < spawner.EnemyPrefabs.Length; type++)
            {
                Assert.That(spawner.BeginWave(type, 3), Is.True);
                bool appliedSlow = false;
                for (int tick = 0; tick < 1000 && spawner.Running; tick++)
                {
                    spawner.Advance(.25f);
                    foreach (var unit in spawner.GetComponentsInChildren<GroundEnemy>())
                    {
                        if (!unit.FollowingPath) continue;
                        if (!appliedSlow) { unit.Runtime.Effects.ApplySlow(unit, 1, 4); appliedSlow = true; }
                        unit.Runtime.Effects.Advance(.25f);
                        unit.Advance(.25f);
                    }
                }
                Assert.That(spawner.Running, Is.False, spawner.EnemyPrefabs[type].name + " batch stalled");
                Assert.That(spawner.ActiveCount, Is.Zero);
                Assert.That(spawner.PendingCount, Is.Zero);
                Assert.That(completions, Is.EqualTo(type + 1));
                Assert.That(spawner.Objective.Health.CurrentHealth, Is.LessThan(spawner.Objective.Health.MaxHealth));
                preview.ResetPreview();
                Assert.That(spawner.Objective.Health.CurrentHealth, Is.EqualTo(spawner.Objective.Health.MaxHealth));
            }
        }
    }
}
#endif
