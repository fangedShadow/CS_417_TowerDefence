using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public abstract class ArmyProjectile : MonoBehaviour
    {
        protected Object source;
        protected float damage, penetration, splash, slow, slowDuration;
        protected float poisonDamage, poisonDuration, poisonInterval;
        public static event System.Action<Vector3, bool> Impacted;
        private CombatHealth target;
        private Transform aim;
        private bool enemyShot, armed;
        private float speed, lifetime;
        public bool Spent { get; private set; }

        public void Launch(TowerRuntime owner, EnemyRuntime enemy)
        {
            source = owner;
            damage = owner.Damage;
            penetration = owner.Stats.ArmorPenetration;
            splash = owner.Stats.SplashRadius;
            slow = owner.Stats.SlowStrength;
            slowDuration = owner.Stats.SlowDuration;
            poisonDamage = owner.Stats.PoisonDamage;
            poisonDuration = owner.Stats.PoisonDuration;
            poisonInterval = owner.Stats.PoisonTickInterval;
            speed = Mathf.Max(1, owner.Stats.ProjectileSpeed);
            target = enemy.Health;
            aim = enemy.AimTransform;
            Arm();
        }

        public void Launch(EnemyRuntime owner, TowerRuntime tower)
        {
            source = owner;
            damage = owner.AttackDamage;
            speed = Mathf.Max(1, owner.Stats.ShotSpeed);
            target = tower.Health;
            aim = tower.transform;
            enemyShot = true;
            Arm();
        }

        private void Arm()
        {
            armed = true;
            lifetime = 6;
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            GetComponent<SphereCollider>().isTrigger = true;
        }

        private void Update()
        {
            if (!armed || Spent) return;
            lifetime -= Time.deltaTime;
            if (lifetime <= 0 || target == null || !target.IsAlive || aim == null) { Destroy(gameObject); return; }
            var collider = target.GetComponent<Collider>();
            Vector3 destination = collider != null ? collider.bounds.center : aim.position;
            Vector3 heading = destination - transform.position;
            float step = speed * Time.deltaTime;
            if (heading.sqrMagnitude <= (step + .12f) * (step + .12f)) { Impact(target); return; }
            transform.rotation = Quaternion.LookRotation(heading);
            transform.position = Vector3.MoveTowards(transform.position, destination, step);
        }

        private void OnTriggerEnter(Collider other) => TryHit(other);
        public bool TryHit(Collider other)
        {
            if (!armed || Spent || other == null) return false;
            if (enemyShot)
            {
                var tower = other.GetComponentInParent<TowerRuntime>();
                if (tower == null || tower.Faction != Faction.Army || !tower.CanReceiveBuff) return false;
                Impact(tower.Health);
            }
            else
            {
                var enemy = other.GetComponentInParent<EnemyRuntime>();
                if (enemy == null || enemy.Domain != TargetDomain.Ground || !enemy.IsAlive) return false;
                Impact(enemy.Health);
            }
            return true;
        }

        private void Impact(CombatHealth victim)
        {
            if (Spent) return;
            Spent = true;
            Impacted?.Invoke(victim.transform.position + Vector3.up, enemyShot);
            // Lock first: health callbacks can destroy the shooter or finish the wave.
            ApplyImpact(victim);
            Destroy(gameObject);
        }

        protected void DealDamage(CombatHealth victim) => victim.TakeDamage(new DamageInfo(damage, DamageKind.Kinetic, source, penetration));
        protected abstract void ApplyImpact(CombatHealth victim);
    }
}
