using UnityEngine;

namespace TowerDefence.AirForce
{
    // Collision script 5 (Aegis): fast homing interceptor that destroys an enemy missile on contact.
    public sealed class InterceptorRound : AirProjectile
    {
        public float TurnRate = 720;
        private EnemyMissile target;
        private float speed;

        public void Launch(Object source, EnemyMissile missile, float cruiseSpeed)
        {
            Source = source;
            target = missile;
            speed = cruiseSpeed;
            Velocity = Vector3.up * cruiseSpeed * .5f;
        }

        protected override void Steer(float dt)
        {
            if (target == null) { Despawn(); return; }
            Home(target.transform.position, speed, TurnRate, dt);
        }

        protected override void AfterMove()
        {
            if (target != null && Vector3.Distance(transform.position, target.transform.position) < .8f)
            {
                target.Intercept();
                Despawn();
            }
        }

        protected override bool OnContact(Collider other)
        {
            var missile = other.GetComponentInParent<EnemyMissile>();
            if (missile == null) return false;
            missile.Intercept();
            return true;
        }

        protected override void OnDespawn()
        {
            // A missed interceptor releases its claim so another can try.
            if (target != null) target.Claimed = false;
        }
    }
}
