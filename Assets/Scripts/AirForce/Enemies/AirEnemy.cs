using System;
using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    public enum AirEnemyWeapon { None, Guns, Missiles, GunsAndMissiles }

    // An enemy aircraft. Follows a predefined flight route at sky height, banks through turns,
    // shoots Sky structures in range, then dives into the headquarters if it survives.
    // Health, speed, rewards and status effects come from the shared EnemyRuntime.
    [RequireComponent(typeof(EnemyRuntime))]
    public sealed class AirEnemy : MonoBehaviour
    {
        public static readonly List<AirEnemy> Active = new List<AirEnemy>();

        public AirEnemyKind Kind;
        public string DisplayName = "Aircraft";
        [Tooltip("Damage dealt to the headquarters when this aircraft breaches.")]
        public float BaseDamage = 50;
        public AirEnemyWeapon Weapon;
        [Header("Animation")]
        public Transform Model;
        public Transform[] Rotors = Array.Empty<Transform>();
        public float RotorSpeed = 1100;
        public float MaxBank = 28;
        public Transform[] Muzzles = Array.Empty<Transform>();

        public EnemyRuntime Runtime { get; private set; }
        public bool Alive => !finished && Runtime != null && Runtime.IsAlive;
        public Vector3 AimPoint => Runtime != null ? Runtime.AimTransform.position : transform.position;
        public Vector3 Velocity { get; private set; }
        // 0..1 along the route; above 1 while diving into the base.
        public float Progress => route != null && route.Length > 0 ? distance / route.Length + (diving ? diveTime : 0) : 0;
        public float DamageScale { get; set; } = 1;

        private AirFlightRoute route;
        private float distance, lateral, bank;
        private bool diving, finished;
        private float diveTime;
        private Vector3 diveStart, lastPosition, lastTangent = Vector3.forward;
        private float gunCooldown, missileCooldown;
        private int muzzleIndex;
        private AirWorldBar bar;

        private void Awake()
        {
            Runtime = GetComponent<EnemyRuntime>();
            if (Runtime.Health == null) Runtime.ResetRuntime();
            if (Model == null) Model = transform;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            Runtime.Health.Died += OnDied;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (Runtime != null && Runtime.Health != null) Runtime.Health.Died -= OnDied;
        }

        public void Launch(AirFlightRoute flightRoute, float lateralOffset, float startDistance)
        {
            route = flightRoute;
            lateral = lateralOffset;
            distance = startDistance;
            transform.position = RoutePoint(distance, out lastTangent);
            transform.rotation = Quaternion.LookRotation(lastTangent, Vector3.up);
            lastPosition = transform.position;
            gunCooldown = UnityEngine.Random.Range(.3f, 1.2f);
            missileCooldown = UnityEngine.Random.Range(1f, 2.5f);
        }

        private void Start()
        {
            var game = AirGame.Instance;
            if (game == null) return;
            float radius = 1;
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null) radius = sphere.radius * transform.lossyScale.x;
            bar = AirWorldBar.Create(transform, new Vector3(0, radius + .5f, 0), Mathf.Clamp(radius * 1.4f, .9f, 3f), game.Config.BarMaterial,
                () => Runtime.Health != null ? Runtime.Health.CurrentHealth / Runtime.Health.MaxHealth : 0, null, true);
        }

        private Vector3 RoutePoint(float d, out Vector3 tangent)
        {
            var p = route.Evaluate(d, out tangent);
            var side = Vector3.Cross(Vector3.up, tangent).normalized;
            return p + side * lateral;
        }

        private void Update()
        {
            var game = AirGame.Instance;
            if (finished || route == null || game == null || game.State == AirGameState.GameOver || !Runtime.IsAlive) return;
            float dt = Time.deltaTime;
            foreach (var rotor in Rotors) if (rotor != null) rotor.Rotate(0, RotorSpeed * dt, 0, Space.Self);

            if (diving) { Dive(game, dt); return; }

            distance += Runtime.MovementSpeed * dt;
            var position = RoutePoint(distance, out var tangent);
            Velocity = dt > 0 ? (position - lastPosition) / dt : Vector3.zero;
            lastPosition = position;
            transform.position = position;
            // Bank into turns: signed yaw change per second drives the roll angle.
            float yawRate = Vector3.SignedAngle(lastTangent, tangent, Vector3.up) / Mathf.Max(dt, .0001f);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * .35f, -MaxBank, MaxBank), dt * 3);
            lastTangent = tangent;
            transform.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0, 0, bank);

            UpdateWeapons(game, dt);
            if (distance >= route.Length) { diving = true; diveTime = 0; diveStart = transform.position; }
        }

        private void Dive(AirGame game, float dt)
        {
            diveTime += dt / Mathf.Max(.1f, game.Config.BreachDiveSeconds);
            Vector3 target = game.BaseAimPoint;
            float t = Mathf.Clamp01(diveTime);
            var position = Vector3.Lerp(diveStart, target, t * t);
            Velocity = (position - transform.position) / Mathf.Max(dt, .0001f);
            if ((position - transform.position).sqrMagnitude > .0001f)
                transform.rotation = Quaternion.LookRotation(position - transform.position, Vector3.up);
            transform.position = position;
            if (t >= 1)
            {
                finished = true;
                Active.Remove(this);
                game.ReportBreach(this, BaseDamage * DamageScale);
                Destroy(gameObject);
            }
        }

        // ---------- Enemy weapons ----------
        private void UpdateWeapons(AirGame game, float dt)
        {
            if (Weapon == AirEnemyWeapon.None || Runtime.Stats == null) return;
            gunCooldown -= dt;
            missileCooldown -= dt;
            bool guns = Weapon == AirEnemyWeapon.Guns || Weapon == AirEnemyWeapon.GunsAndMissiles;
            bool missiles = Weapon == AirEnemyWeapon.Missiles || Weapon == AirEnemyWeapon.GunsAndMissiles;
            if ((guns && gunCooldown <= 0) || (missiles && missileCooldown <= 0))
            {
                var target = PickTarget(Runtime.Stats.AttackRange);
                if (target == null) return;
                if (guns && gunCooldown <= 0)
                {
                    // Combined-arms aircraft split their damage: fast guns plus slower missiles.
                    bool mixed = Weapon == AirEnemyWeapon.GunsAndMissiles;
                    gunCooldown = mixed ? Runtime.AttackInterval * .3f : Runtime.AttackInterval;
                    FireGun(game, target, mixed ? Runtime.AttackDamage * .25f : Runtime.AttackDamage);
                }
                if (missiles && missileCooldown <= 0)
                {
                    missileCooldown = Runtime.AttackInterval;
                    FireMissile(game, target, Runtime.AttackDamage);
                }
            }
        }

        // Aegis platforms draw fire (decoys); otherwise attack the nearest structure in range.
        private AirTower PickTarget(float range)
        {
            AirTower best = null;
            float bestDistance = range * range;
            foreach (var aegis in AirAegis.Active)
            {
                if (aegis == null) continue;
                var tower = aegis.GetComponent<AirTower>();
                if (tower == null || !tower.Alive) continue;
                float d = Vector3.Distance(aegis.transform.position, transform.position);
                if (d <= aegis.TauntRadius && d <= range * 1.25f) return tower;
            }
            foreach (var tower in AirTower.Active)
            {
                if (tower == null || !tower.Alive) continue;
                float d2 = (tower.transform.position - transform.position).sqrMagnitude;
                if (d2 < bestDistance) { bestDistance = d2; best = tower; }
            }
            return best;
        }

        private Transform Muzzle()
        {
            if (Muzzles == null || Muzzles.Length == 0) return transform;
            muzzleIndex = (muzzleIndex + 1) % Muzzles.Length;
            return Muzzles[muzzleIndex] != null ? Muzzles[muzzleIndex] : transform;
        }

        private void FireGun(AirGame game, AirTower target, float damage)
        {
            var prefab = game.Config.EnemyRound;
            if (prefab == null) return;
            var muzzle = Muzzle();
            var aim = target.transform.position + Vector3.up * .3f;
            var round = Instantiate(prefab, muzzle.position, Quaternion.LookRotation(aim - muzzle.position), game.ProjectileRoot).GetComponent<EnemyRound>();
            if (round == null) return;
            round.Launch(this, target, (aim - muzzle.position).normalized * Runtime.Stats.ShotSpeed, damage);
            game.Feedback.EnemyShot(muzzle.position);
        }

        private void FireMissile(AirGame game, AirTower target, float damage)
        {
            var prefab = game.Config.EnemyMissile;
            if (prefab == null) return;
            var muzzle = Muzzle();
            var missile = Instantiate(prefab, muzzle.position, transform.rotation, game.ProjectileRoot).GetComponent<EnemyMissile>();
            if (missile == null) return;
            missile.Launch(this, target, transform.forward * Runtime.Stats.ShotSpeed * .5f, Runtime.Stats.ShotSpeed, damage);
            game.Feedback.EnemyMissileLaunch(muzzle.position);
        }

        private void OnDied()
        {
            if (finished) return;
            finished = true;
            Active.Remove(this);
            if (AirGame.Instance != null) AirGame.Instance.ReportKill(this);
            // CombatHealth destroys this GameObject right after Died.
        }
    }
}
