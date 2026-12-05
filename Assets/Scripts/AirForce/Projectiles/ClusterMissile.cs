using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Collision script 2 (Bomber): homing missile that explodes on contact or arrival, dealing
    // area damage with falloff and, at higher levels, an incendiary burn (damage over time).
    public sealed class ClusterMissile : AirProjectile
    {
        public float TurnRate = 240;
        public float ArmDelay = .25f;

        private AirEnemy target;
        private Vector3 lastTargetPoint;
        private float speed, damage, splash, penetration, burnDamage, burnDuration, burnTick;
        private static readonly Collider[] Overlaps = new Collider[48];
        private static readonly HashSet<AirEnemy> Struck = new HashSet<AirEnemy>();

        public void Launch(Object source, AirEnemy enemy, Vector3 initialVelocity, float cruiseSpeed, float missileDamage,
            float splashRadius, float armorPenetration, float burnPerTick, float burnSeconds, float burnInterval)
        {
            Source = source;
            target = enemy;
            lastTargetPoint = enemy != null ? enemy.AimPoint : transform.position + initialVelocity;
            Velocity = initialVelocity;
            speed = cruiseSpeed;
            damage = missileDamage;
            splash = Mathf.Max(.5f, splashRadius);
            penetration = armorPenetration;
            burnDamage = burnPerTick;
            burnDuration = burnSeconds;
            burnTick = burnInterval;
        }

        protected override void Steer(float dt)
        {
            if (target != null && target.Alive) lastTargetPoint = target.AimPoint + target.Velocity * .1f;
            if (Age < ArmDelay) return;
            Home(lastTargetPoint, speed, TurnRate, dt);
        }

        protected override void AfterMove()
        {
            if (Age >= ArmDelay && Vector3.Distance(transform.position, lastTargetPoint) < .7f) Explode();
        }

        protected override bool OnContact(Collider other)
        {
            if (Age < ArmDelay) return false;
            var enemy = other.GetComponentInParent<AirEnemy>();
            if (enemy == null || !enemy.Alive) return false;
            Detonate();
            return true;
        }

        protected override void Expire() => Explode();

        private void Explode()
        {
            if (Spent) return;
            Detonate();
            Despawn();
        }

        private void Detonate()
        {
            Vector3 center = transform.position;
            Struck.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, splash, Overlaps, 1 << 0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var enemy = Overlaps[i].GetComponentInParent<AirEnemy>();
                if (enemy == null || !enemy.Alive || !Struck.Add(enemy)) continue;
                float falloff = Mathf.Lerp(1f, .5f, Vector3.Distance(center, enemy.AimPoint) / splash);
                if (burnDamage > 0 && burnDuration > 0)
                    enemy.Runtime.Effects.ApplyPoison(Source != null ? Source : this, burnDamage, burnDuration, burnTick);
                enemy.Runtime.TakeDamage(new DamageInfo(damage * falloff, DamageKind.Kinetic, Source, penetration));
            }
            if (Game != null) Game.Feedback.Explosion(center, splash, burnDamage > 0);
        }
    }
}
