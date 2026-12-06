using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(GroundEnemy))]
    public sealed class GroundEnemyAttack : MonoBehaviour
    {
        public GroundEnemyRound ProjectilePrefab;
        private GroundEnemy enemy;
        private IProductionActivity activity;
        private Transform projectileRoot;
        private float remaining;
        public float AttackRemaining => Mathf.Max(0, remaining);
        public void Bind(IProductionActivity state, Transform shots) { activity = state; projectileRoot = shots; }
        private void Awake() => enemy = GetComponent<GroundEnemy>();
        private void Update()
        {
            if (!enemy.FollowingPath || !enemy.Runtime.IsAlive || ProjectilePrefab == null ||
                (activity != null && !activity.ProductionActive)) return;
            remaining = Mathf.Max(0, remaining - Time.deltaTime);
            if (remaining > 0) return;
            TowerRuntime nearest = null;
            float distance = float.MaxValue;
            foreach (var tower in ArmyTargeting.Towers(enemy.Runtime.AimTransform.position, enemy.Runtime.Stats.AttackRange))
            {
                float gap = (tower.transform.position - transform.position).sqrMagnitude;
                if (gap < distance) { distance = gap; nearest = tower; }
            }
            if (nearest == null) { remaining = .2f; return; }
            var shot = Instantiate(ProjectilePrefab, enemy.Runtime.AimTransform.position, Quaternion.identity, projectileRoot);
            shot.Launch(enemy.Runtime, nearest);
            remaining = enemy.Runtime.AttackInterval;
        }
    }
}
