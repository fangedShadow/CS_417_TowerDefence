using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Collision script 4 (enemy missiles): homing missile that hits a Sky structure.
    // Aegis interceptors can shoot it down before it arrives.
    public sealed class EnemyMissile : AirProjectile
    {
        public static readonly List<EnemyMissile> Active = new List<EnemyMissile>();
        public float TurnRate = 160;
        public bool Claimed { get; set; }

        private AirTower target;
        private Vector3 lastTargetPoint;
        private float speed, damage;

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() => Active.Remove(this);

        public void Launch(Object source, AirTower tower, Vector3 initialVelocity, float cruiseSpeed, float missileDamage)
        {
            Source = source;
            target = tower;
            lastTargetPoint = tower != null ? tower.transform.position : transform.position + initialVelocity;
            Velocity = initialVelocity;
            speed = cruiseSpeed;
            damage = missileDamage;
        }

        protected override void Steer(float dt)
        {
            if (target != null && target.Alive) lastTargetPoint = target.transform.position;
            Home(lastTargetPoint, speed, TurnRate, dt);
        }

        protected override void AfterMove()
        {
            if (Vector3.Distance(transform.position, lastTargetPoint) < .5f)
            {
                if (target != null && target.Alive) Hit(target, transform.position);
                else Fizzle();
            }
        }

        protected override bool OnContact(Collider other)
        {
            var tower = other.GetComponentInParent<AirTower>();
            if (tower == null || !tower.Alive) return false;
            Hit(tower, other.ClosestPoint(transform.position));
            return false; // Hit() already despawned the missile.
        }

        private void Hit(AirTower tower, Vector3 point)
        {
            if (Spent) return;
            tower.ReceiveDamage(new DamageInfo(damage, DamageKind.Kinetic, Source), point);
            if (Game != null) Game.Feedback.Explosion(point, 1.2f, false);
            Despawn();
        }

        private void Fizzle()
        {
            if (Game != null) Game.Feedback.Explosion(transform.position, .6f, false);
            Despawn();
        }

        // Shot down by an Aegis interceptor.
        public void Intercept()
        {
            if (Spent) return;
            if (Game != null) Game.Feedback.Intercepted(transform.position);
            Despawn();
        }

        protected override void Expire() => Fizzle();
        protected override void OnDespawn() => Active.Remove(this);
    }
}
