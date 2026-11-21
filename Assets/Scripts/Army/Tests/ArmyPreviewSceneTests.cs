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
            const string path = "Assets/Scenes/Army/ArmyEnemyPreview.unity";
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
            // Verify the existing lane clears the infantry body, rather than only checking its drawn line.
            for (int i = 1; i < spawner.Waypoints.Length; i++)
            {
                Vector3 start = spawner.Waypoints[i - 1].position;
                Vector3 end = spawner.Waypoints[i].position;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end)));
                for (int step = 0; step < steps; step++)
                {
                    Vector3 point = Vector3.Lerp(start, end, (float)step / steps);
                    var obstacles = Physics.OverlapCapsule(point + Vector3.up * .4f, point + Vector3.up * 1.6f,
                        .25f, ~(1 << 2 | 1 << 5 | 1 << 8 | 1 << 9), QueryTriggerInteraction.Ignore);
                    Assert.That(obstacles.Length, Is.Zero,
                        $"Ground route segment {i} at {point} intersects {string.Join(", ", obstacles.Select(o => o.name))}");
                }
            }
            Assert.That(spawner.BeginWave(0, 1), Is.True);
            yield return new WaitForSeconds(.2f);
            var enemy = spawner.GetComponentInChildren<GroundEnemy>();
            Assert.That(enemy, Is.Not.Null);
            Assert.That(enemy.FollowingPath, Is.True);
            Assert.That(enemy.Runtime.CurrentHealth, Is.GreaterThan(0));
            Assert.That(enemy.DistanceTravelled, Is.GreaterThan(0));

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
        }
    }
}
#endif
