using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Shared helpers for the four Sky structure behaviours (targeting, game state, spawning).
    [RequireComponent(typeof(AirTower))]
    public abstract class AirTowerBehaviour : MonoBehaviour
    {
        [Tooltip("Projectile spawn points. The body position is used when empty.")]
        public Transform[] Muzzles = new Transform[0];

        protected AirTower Tower { get; private set; }
        protected TowerRuntime Runtime { get; private set; }
        protected TowerStatsData Stats => Runtime.Stats;
        protected AirGame Game => AirGame.Instance;
        protected bool Operational => Game != null && Game.State != AirGameState.GameOver && Tower.Alive && Stats != null;
        private int muzzleIndex;

        protected virtual void Awake()
        {
            Tower = GetComponent<AirTower>();
            Runtime = GetComponent<TowerRuntime>();
        }

        public static float Score(AirTargetMode mode, AirEnemy enemy, float sqrDistance)
        {
            switch (mode)
            {
                case AirTargetMode.Last: return -enemy.Progress;
                case AirTargetMode.Strongest: return enemy.Runtime.CurrentHealth;
                case AirTargetMode.Closest: return -sqrDistance;
                default: return enemy.Progress;
            }
        }

        protected AirEnemy FindTarget(float range)
        {
            AirEnemy best = null;
            float bestScore = float.MinValue, limit = range * range;
            Vector3 origin = transform.position;
            for (int i = 0; i < AirEnemy.Active.Count; i++)
            {
                var enemy = AirEnemy.Active[i];
                if (enemy == null || !enemy.Alive) continue;
                float d2 = (enemy.AimPoint - origin).sqrMagnitude;
                if (d2 > limit) continue;
                float score = Score(Tower.TargetMode, enemy, d2);
                if (score > bestScore) { bestScore = score; best = enemy; }
            }
            return best;
        }

        protected Transform NextMuzzle()
        {
            if (Muzzles == null || Muzzles.Length == 0) return Tower.Body;
            muzzleIndex = (muzzleIndex + 1) % Muzzles.Length;
            return Muzzles[muzzleIndex] != null ? Muzzles[muzzleIndex] : Tower.Body;
        }

        protected T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation) where T : Component
        {
            if (prefab == null) return null;
            var instance = Instantiate(prefab, position, rotation, Game.ProjectileRoot);
            var component = instance.GetComponent<T>();
            if (component == null) Destroy(instance);
            return component;
        }

        // Where to shoot so a straight-flying round meets a moving aircraft.
        protected static Vector3 Lead(Vector3 from, AirEnemy target, float projectileSpeed)
        {
            Vector3 point = target.AimPoint;
            float time = Vector3.Distance(from, point) / Mathf.Max(1, projectileSpeed);
            return point + target.Velocity * time;
        }
    }
}
