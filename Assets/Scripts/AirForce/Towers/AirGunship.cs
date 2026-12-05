using UnityEngine;

namespace TowerDefence.AirForce
{
    // Attack: rapid single-target cannon fire. Higher levels fire piercing rounds that pass
    // through several aircraft in a line.
    public sealed class AirGunship : AirTowerBehaviour
    {
        [Header("Gunship")]
        [Min(1)] public int PierceCount = 1;
        public AirEnemy Target { get; private set; }

        private void Update()
        {
            if (!Operational) { Target = null; return; }
            if (Target == null || !Target.Alive || Vector3.Distance(Target.AimPoint, transform.position) > Runtime.AttackRange)
                Target = FindTarget(Runtime.AttackRange);
            if (Target == null) return;
            var muzzle = NextMuzzle();
            Vector3 aim = Lead(muzzle.position, Target, Stats.ProjectileSpeed);
            bool aligned = Tower.FaceTowards(aim, 25);
            if (!aligned || Runtime.FireCooldown > 0) return;

            var round = Spawn<PiercingRound>(Game.Config.PiercingRound, muzzle.position, Quaternion.LookRotation(aim - muzzle.position));
            if (round == null) return;
            round.Launch(this, (aim - muzzle.position).normalized * Stats.ProjectileSpeed, Runtime.Damage, Stats.ArmorPenetration, PierceCount);
            Runtime.FireCooldown = Runtime.AttackInterval;
            Game.Feedback.Muzzle(muzzle.position, AirSound.GunshipShot);
        }
    }
}
