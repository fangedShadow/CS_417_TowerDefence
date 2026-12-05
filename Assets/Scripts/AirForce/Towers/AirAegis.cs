using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Defense: a heavily armoured platform that projects regenerating shields onto itself and
    // nearby Sky structures, draws enemy fire toward itself, and shoots down incoming missiles.
    public sealed class AirAegis : AirTowerBehaviour
    {
        public static readonly List<AirAegis> Active = new List<AirAegis>();

        [Header("Aegis shield projector")]
        public float ShieldCapacity = 60;
        public float ShieldRegenPerSecond = 6;
        [Tooltip("How often shields are renewed on neighbours.")]
        public float PulseInterval = .4f;
        [Header("Visuals")]
        public Transform ShieldDome;
        public Transform Ring;
        public float RingSpeed = 40;

        // Enemy aircraft within this radius prefer to attack the Aegis (decoy flares).
        public float TauntRadius => Runtime.SupportRange;
        public float ShieldRadius => Runtime.SupportRange;
        public int ShieldedCount { get; private set; }

        private float pulse;
        private Vector3 domeScale;
        private AirAuraLinks links;
        private readonly List<Transform> linkTargets = new List<Transform>();

        protected override void Awake()
        {
            base.Awake();
            if (ShieldDome != null) domeScale = ShieldDome.localScale;
        }

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() { Active.Remove(this); if (links != null) links.Clear(); }

        private void Start()
        {
            if (Game != null) links = AirAuraLinks.Create(transform, Game.Config.LineMaterial, new Color(.3f, .85f, 1f, .55f));
        }

        private void Update()
        {
            if (Ring != null) Ring.Rotate(0, RingSpeed * Time.deltaTime, 0, Space.Self);
            if (ShieldDome != null)
            {
                float fill = Tower.MaxShield > 0 ? Tower.Shield / Tower.MaxShield : 0;
                ShieldDome.localScale = domeScale * (.9f + .1f * fill + .02f * Mathf.Sin(Time.time * 3));
            }
            if (!Operational) return;

            pulse -= Time.deltaTime;
            if (pulse <= 0)
            {
                pulse = PulseInterval;
                ShieldedCount = 0;
                linkTargets.Clear();
                float radius = ShieldRadius;
                foreach (var tower in AirTower.Active)
                {
                    if (tower == null || !tower.Alive) continue;
                    if (tower != Tower && Vector3.Distance(tower.transform.position, transform.position) > radius) continue;
                    tower.GrantShield(this, ShieldCapacity, ShieldRegenPerSecond, PulseInterval * 2.5f);
                    if (tower.ShieldedBy(this))
                    {
                        ShieldedCount++;
                        if (tower != Tower) linkTargets.Add(tower.transform);
                    }
                }
                if (links != null) links.Show(linkTargets);
            }

            if (Runtime.FireCooldown > 0) return;
            var missile = ClosestMissile(Runtime.AttackRange);
            if (missile == null) return;
            var muzzle = NextMuzzle();
            var interceptor = Spawn<InterceptorRound>(Game.Config.InterceptorRound, muzzle.position, Quaternion.LookRotation(Vector3.up));
            if (interceptor == null) return;
            missile.Claimed = true;
            interceptor.Launch(this, missile, Stats.ProjectileSpeed);
            Runtime.FireCooldown = Runtime.AttackInterval;
            Game.Feedback.Muzzle(muzzle.position, AirSound.Interceptor);
        }

        private EnemyMissile ClosestMissile(float range)
        {
            EnemyMissile best = null;
            float bestDistance = range * range;
            foreach (var missile in EnemyMissile.Active)
            {
                if (missile == null || missile.Claimed) continue;
                float d2 = (missile.transform.position - transform.position).sqrMagnitude;
                if (d2 < bestDistance) { bestDistance = d2; best = missile; }
            }
            return best;
        }
    }
}
