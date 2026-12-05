using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    // Desktop-only controls for the isolated preview scene, not the shipping game's HUD.
    public sealed class ArmyEnemyPreview : MonoBehaviour
    {
        public GroundEnemySpawner Spawner;
        public Camera Viewer;
        public bool FollowEnemies = true;
        private PlayerResources resources = new PlayerResources();
        private GroundEnemy followed;
        private Vector3 overviewPosition;
        private Quaternion overviewRotation;
        private float overviewSize;

        private void Start()
        {
            if (Spawner != null) Spawner.BindRewards(resources);
            if (Viewer == null) Viewer = Camera.main;
            if (Viewer == null) return;
            overviewPosition = Viewer.transform.position;
            overviewRotation = Viewer.transform.rotation;
            overviewSize = Viewer.orthographicSize;
        }

        private void LateUpdate()
        {
            if (!FollowEnemies || Viewer == null || Spawner == null) return;
            bool changed = followed == null || !followed.FollowingPath;
            if (changed)
            {
                followed = null;
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    if (enemy.FollowingPath && enemy.Runtime.IsAlive) { followed = enemy; break; }
            }
            if (followed == null) return;
            Vector3 destination = followed.transform.position + new Vector3(2, 12, -7);
            Viewer.transform.position = changed ? destination : Vector3.Lerp(Viewer.transform.position,
                destination, 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));
            Viewer.transform.LookAt(followed.transform.position + Vector3.up);
            Viewer.orthographicSize = 7;
        }

        public void ResetPreview()
        {
            if (Spawner == null) return;
            Spawner.StopAndClear();
            if (Spawner.Objective != null) Spawner.Objective.ResetHealth();
            resources = new PlayerResources();
            Spawner.BindRewards(resources);
            followed = null;
            ShowOverview();
        }

        private void ShowOverview()
        {
            if (Viewer == null) return;
            Viewer.transform.SetPositionAndRotation(overviewPosition, overviewRotation);
            Viewer.orthographicSize = overviewSize;
        }
        private void OnGUI()
        {
            if (Spawner == null) return;
            GUILayout.BeginArea(new Rect(16, 16, 340, 360), GUI.skin.box);
            GUILayout.Label("ARMY ENEMY PREVIEW");
            GUILayout.Label("Choose a wave, then test damage or status effects.");
            float baseHealth = Spawner.Objective != null ? Spawner.Objective.Health.CurrentHealth : 0;
            GUILayout.Label($"Base: {baseHealth:0}   Money: {resources.Money}   EXP: {resources.Exp}");
            GUILayout.Label($"Pending: {Spawner.PendingCount}   Alive: {Spawner.ActiveCount}");
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !Spawner.Running && baseHealth > 0;
            for (int i = 0; i < Spawner.EnemyPrefabs.Length; i++)
            {
                int index = i;
                var prefab = Spawner.EnemyPrefabs[i];
                if (prefab != null && GUILayout.Button("Spawn 3 " + prefab.name)) Spawner.BeginWave(index, 3);
            }
            GUI.enabled = wasEnabled && Spawner.ActiveCount > 0;
            if (GUILayout.Button("Damage enemies (35)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.TakeDamage(new DamageInfo(35, source: this));
            if (GUILayout.Button("Slow enemies (50%, 5 seconds)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.Effects.ApplySlow(this, .5f, 5);
            if (GUILayout.Button("Poison enemies (5 damage/sec, 5 seconds)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.Effects.ApplyPoison(this, 5, 5, 1);
            GUI.enabled = wasEnabled;
            if (GUILayout.Button(FollowEnemies ? "Camera: follow (click for overview)" : "Camera: overview (click to follow)"))
            {
                FollowEnemies = !FollowEnemies;
                if (!FollowEnemies) ShowOverview();
            }
            if (GUILayout.Button("Reset preview")) ResetPreview();
            GUILayout.Label(baseHealth <= 0 ? "Base destroyed. Reset to try again." :
                Spawner.Running ? "Batch in progress; clear it with Reset to switch types." : "Ready for the next batch.");
            GUILayout.EndArea();
        }
    }
}
