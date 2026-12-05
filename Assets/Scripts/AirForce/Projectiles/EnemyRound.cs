using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Collision script 3 (enemy guns): straight cannon round that damages the first Sky
    // structure it touches. Aegis shields absorb the hit before health.
    public sealed class EnemyRound : AirProjectile
    {
        private float damage;
        private AirTower intended;

        public void Launch(Object source, AirTower target, Vector3 velocity, float roundDamage)
        {
            Source = source;
            intended = target;
            Velocity = velocity;
            damage = roundDamage;
        }

        protected override bool OnContact(Collider other)
        {
            var tower = other.GetComponentInParent<AirTower>();
            if (tower == null || !tower.Alive) return false;
            tower.ReceiveDamage(new DamageInfo(damage, DamageKind.Kinetic, Source), other.ClosestPoint(transform.position));
            return true;
        }

        protected override void AfterMove()
        {
            // Rounds that pass their target's position without contact simply burn out.
            if (intended == null && Age > 1.5f) Despawn();
        }
    }
}
