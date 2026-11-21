using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    // Desktop-only controls for the isolated preview scene, not the shipping game's HUD.
    public sealed class ArmyEnemyPreview : MonoBehaviour
    {
        public GroundEnemySpawner Spawner;
        private readonly PlayerResources resources = new PlayerResources();
        private void Start() => Spawner.BindRewards(resources);
        private void OnGUI()
        {
            if (Spawner == null) return;
            GUILayout.BeginArea(new Rect(16, 16, 340, 300), GUI.skin.box);
            GUILayout.Label("ARMY ENEMY PREVIEW");
            GUILayout.Label("Fixed lanes / automatic enemies / no troop orders");
            float baseHealth = Spawner.Objective != null ? Spawner.Objective.Health.CurrentHealth : 0;
            GUILayout.Label($"Base: {baseHealth:0}   Money: {resources.Money}   EXP: {resources.Exp}");
            GUILayout.Label($"Pending: {Spawner.PendingCount}   Alive: {Spawner.ActiveCount}");
            for (int i = 0; i < Spawner.EnemyPrefabs.Length; i++)
            {
                int index = i;
                if (GUILayout.Button("Spawn 3 " + Spawner.EnemyPrefabs[i].name)) Spawner.BeginWave(index, 3);
            }
            if (GUILayout.Button("Damage enemies (35)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.TakeDamage(new DamageInfo(35, source: this));
            if (GUILayout.Button("Slow enemies (50%, 5 seconds)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.Effects.ApplySlow(this, .5f, 5);
            if (GUILayout.Button("Poison enemies (5 damage/sec, 5 seconds)"))
                foreach (var enemy in Spawner.GetComponentsInChildren<GroundEnemy>())
                    enemy.Runtime.Effects.ApplyPoison(this, 5, 5, 1);
            if (GUILayout.Button("Clear / reset base"))
            {
                Spawner.StopAndClear();
                if (Spawner.Objective != null) Spawner.Objective.ResetHealth();
            }
            GUILayout.EndArea();
        }
    }
}
