using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Collision script 1 (Gunship): damages each aircraft it touches once and keeps flying
    // until its pierce count is used up.
    public sealed class PiercingRound : AirProjectile
    {
        private float damage, armorPenetration;
        private int pierceLeft;

        public void Launch(Object source, Vector3 velocity, float roundDamage, float penetration, int pierce)
        {
            Source = source;
            Velocity = velocity;
            damage = roundDamage;
            armorPenetration = penetration;
            pierceLeft = Mathf.Max(1, pierce);
        }

        protected override bool OnContact(Collider other)
        {
            var enemy = other.GetComponentInParent<AirEnemy>();
            if (enemy == null || !enemy.Alive || !FirstContact(enemy)) return false;
            Vector3 point = other.ClosestPoint(transform.position);
            enemy.Runtime.TakeDamage(new DamageInfo(damage, DamageKind.Kinetic, Source, armorPenetration));
            if (Game != null) Game.Feedback.EnemyHit(point, pierceLeft > 1);
            pierceLeft--;
            // Each pierced aircraft weakens the round a little.
            damage *= .8f;
            return pierceLeft <= 0;
        }
    }
}
