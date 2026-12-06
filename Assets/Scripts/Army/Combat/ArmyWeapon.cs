using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(TowerRuntime))]
    public sealed class ArmyWeapon : MonoBehaviour
    {
        public ArmyProjectile ProjectilePrefab;
        public Transform Muzzle, Turret;
        private TowerRuntime runtime;
        private EnemyRuntime target;
        private float scan;
        private IProductionActivity activity;
        private Transform projectileRoot;
        public int ShotsFired { get; private set; }
        public void Bind(IProductionActivity state, Transform shots) { activity = state; projectileRoot = shots; }
        private void Awake() => runtime = GetComponent<TowerRuntime>();
        private void Update()
        {
            if (!runtime.CanReceiveBuff || (activity != null && !activity.ProductionActive)) return;
            scan -= Time.deltaTime;
            if (scan <= 0)
            {
                scan = .15f;
                target = null;
                float nearest = float.MaxValue;
                foreach (var enemy in ArmyTargeting.Enemies(transform.position, runtime.AttackRange, runtime.Stats.Targets))
                {
                    float distance = (enemy.AimTransform.position - transform.position).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; target = enemy; }
                }
            }
            TryFire(target);
        }

        public bool TryFire(EnemyRuntime enemy)
        {
            if (!isActiveAndEnabled || !runtime.CanReceiveBuff || runtime.FireCooldown > 0 ||
                (activity != null && !activity.ProductionActive) || ProjectilePrefab == null ||
                enemy == null || !enemy.IsAlive || (enemy.Domain & runtime.Stats.Targets) == 0 ||
                (enemy.AimTransform.position - transform.position).sqrMagnitude > runtime.AttackRange * runtime.AttackRange) return false;
            Vector3 heading = enemy.AimTransform.position - transform.position;
            heading.y = 0;
            if (Turret != null && heading.sqrMagnitude > .001f) Turret.rotation = Quaternion.LookRotation(heading);
            Vector3 position = Muzzle != null ? Muzzle.position : transform.position + Vector3.up * 2;
            var shot = Instantiate(ProjectilePrefab, position, Quaternion.identity, projectileRoot);
            shot.Launch(runtime, enemy);
            runtime.FireCooldown = runtime.AttackInterval;
            ShotsFired++;
            return true;
        }
    }
}
