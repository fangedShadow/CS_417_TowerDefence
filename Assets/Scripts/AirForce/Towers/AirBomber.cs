using UnityEngine;

namespace TowerDefence.AirForce
{
    // Attack: slow volleys of homing cluster missiles that explode in an area. From level 3
    // the warheads are incendiary and leave a burning damage-over-time effect.
    public sealed class AirBomber : AirTowerBehaviour
    {
        [Header("Bomber")]
        [Min(1)] public int MissilesPerVolley = 1;
        [Tooltip("Seconds between missiles inside one volley.")]
        public float VolleySpacing = .18f;

        private AirEnemy target;
        private int queued;
        private float nextLaunch;

        private void Update()
        {
            if (!Operational) { queued = 0; return; }
            if (target == null || !target.Alive || Vector3.Distance(target.AimPoint, transform.position) > Runtime.AttackRange)
                target = FindTarget(Runtime.AttackRange);
            if (target == null) return;
            Tower.FaceTowards(target.AimPoint, 45);

            if (queued == 0 && Runtime.FireCooldown <= 0)
            {
                queued = MissilesPerVolley;
                nextLaunch = 0;
                Runtime.FireCooldown = Runtime.AttackInterval;
            }
            if (queued > 0)
            {
                nextLaunch -= Time.deltaTime;
                if (nextLaunch > 0) return;
                nextLaunch = VolleySpacing;
                queued--;
                var muzzle = NextMuzzle();
                // Missiles launch upward first, then curve onto the target.
                var missile = Spawn<ClusterMissile>(Game.Config.ClusterMissile, muzzle.position, Quaternion.LookRotation(Vector3.up + muzzle.forward * .3f));
                if (missile == null) return;
                missile.Launch(this, target, (Vector3.up * .6f + muzzle.forward).normalized * Stats.ProjectileSpeed * .6f,
                    Stats.ProjectileSpeed, Runtime.Damage, Stats.SplashRadius, Stats.ArmorPenetration,
                    Stats.PoisonDamage, Stats.PoisonDuration, Stats.PoisonTickInterval);
                Game.Feedback.Muzzle(muzzle.position, AirSound.MissileLaunch);
            }
        }
    }
}
