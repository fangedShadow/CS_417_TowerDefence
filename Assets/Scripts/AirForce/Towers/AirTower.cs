using System;
using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    public enum AirTargetMode { First, Last, Strongest, Closest }

    // Common brain of every Sky structure: placement info, the shield granted by Aegis
    // platforms, damage intake, hover/rotor animation and the floating health bar.
    // Combat numbers come from the shared TowerRuntime + TowerStatsData on the same object.
    [RequireComponent(typeof(TowerRuntime))]
    public sealed class AirTower : MonoBehaviour
    {
        public static readonly List<AirTower> Active = new List<AirTower>();

        public AirTowerType Type;
        [Min(1)] public int Level = 1;
        [Header("Animation")]
        [Tooltip("Visual body that bobs and yaws toward targets.")]
        public Transform Body;
        public Transform[] Rotors = Array.Empty<Transform>();
        public float RotorSpeed = 900;
        public float HoverAmplitude = .12f;
        public float HoverFrequency = .55f;
        [Tooltip("Degrees per second the body turns to face a target.")]
        public float TurnSpeed = 220;

        public TowerRuntime Runtime { get; private set; }
        public CombatHealth Health => Runtime != null ? Runtime.Health : null;
        public TowerStatsData Stats => Runtime != null ? Runtime.Stats : null;
        public AirCell Cell { get; set; }
        public AirTargetMode TargetMode { get; set; } = AirTargetMode.First;
        public bool Alive => !retired && Health != null && Health.IsAlive;
        public string DisplayName => (Type != null ? Type.DisplayName : name) + " L" + Level;
        public float Shield { get; private set; }
        public float MaxShield { get; private set; }
        public float ShieldRegen { get; private set; }
        public int InvestedMoney { get; set; }

        private bool retired;
        private Vector3 bodyRest;
        private float phase;
        private UnityEngine.Object shieldSource;
        private float shieldLease;
        private AirWorldBar bar;

        private void Awake()
        {
            Runtime = GetComponent<TowerRuntime>();
            // Component Awake order is not guaranteed; make sure health exists before subscribing.
            if (Runtime.Health == null) Runtime.ResetRuntime();
            if (Body == null) Body = transform;
            bodyRest = Body.localPosition;
            phase = UnityEngine.Random.value * 10;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            if (Health != null) Health.Died += OnDied;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (Health != null) Health.Died -= OnDied;
        }

        private void Start()
        {
            var game = AirGame.Instance;
            if (game == null || game.SharedCampaign) return;
            float top = 1.6f;
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
                top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
            bar = AirWorldBar.Create(transform, new Vector3(0, top + .45f, 0), 1.6f, game.Config.BarMaterial,
                () => Health != null ? Health.CurrentHealth / Health.MaxHealth : 0,
                () => MaxShield > 0 ? Shield / MaxShield : 0);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Body != transform)
                Body.localPosition = bodyRest + Vector3.up * Mathf.Sin((Time.time + phase) * HoverFrequency * Mathf.PI * 2) * HoverAmplitude;
            foreach (var rotor in Rotors) if (rotor != null) rotor.Rotate(0, RotorSpeed * dt, 0, Space.Self);

            // Shield regenerates while an Aegis keeps renewing its lease, then decays away.
            if (shieldLease > 0)
            {
                shieldLease -= dt;
                Shield = Mathf.Min(MaxShield, Shield + ShieldRegen * dt);
            }
            else if (MaxShield > 0)
            {
                Shield = Mathf.Max(0, Shield - MaxShield * .5f * dt);
                if (Shield <= 0) { MaxShield = 0; shieldSource = null; }
            }
        }

        // Called repeatedly by an Aegis in range. The strongest shield source wins.
        public void GrantShield(UnityEngine.Object source, float capacity, float regenPerSecond, float leaseSeconds)
        {
            if (!Alive) return;
            if (shieldSource != null && shieldSource != source && shieldLease > 0 && capacity < MaxShield) return;
            shieldSource = source;
            MaxShield = capacity;
            ShieldRegen = regenPerSecond;
            shieldLease = leaseSeconds;
            Shield = Mathf.Min(Shield, MaxShield);
        }

        public bool ShieldedBy(UnityEngine.Object source) => shieldSource == source && shieldLease > 0;

        // All enemy fire goes through here so shields absorb damage before health.
        public void ReceiveDamage(DamageInfo damage, Vector3 hitPoint)
        {
            if (!Alive) return;
            float absorbed = Mathf.Min(Shield, damage.Amount);
            Shield -= absorbed;
            var feedback = AirGame.Instance != null ? AirGame.Instance.Feedback : null;
            if (absorbed > 0 && feedback != null) feedback.ShieldHit(hitPoint);
            float remaining = damage.Amount - absorbed;
            if (remaining > 0)
            {
                if (feedback != null) feedback.TowerHit(this, hitPoint);
                Health.TakeDamage(new DamageInfo(remaining, damage.Kind, damage.Source, damage.ArmorPenetration));
            }
            if (AirGame.Instance != null) AirGame.Instance.NotifyChanged();
        }

        // Smoothly yaw the body toward a world point. Returns true once roughly aligned.
        public bool FaceTowards(Vector3 point, float toleranceDegrees = 12)
        {
            var flat = point - Body.position; flat.y = 0;
            if (flat.sqrMagnitude < .01f) return true;
            var goal = Quaternion.LookRotation(flat, Vector3.up);
            Body.rotation = Quaternion.RotateTowards(Body.rotation, goal, TurnSpeed * Time.deltaTime);
            return Quaternion.Angle(Body.rotation, goal) <= toleranceDegrees;
        }

        // Selling or upgrading removes the structure without counting as a combat loss.
        public void Retire()
        {
            if (retired) return;
            retired = true;
            if (Health != null) Health.Died -= OnDied;
            if (Cell != null && Cell.Tower == this) Cell.Tower = null;
            foreach (var behaviour in GetComponents<MonoBehaviour>())
                if (behaviour != this && !(behaviour is CombatHealth)) behaviour.enabled = false;
            if (bar != null) bar.gameObject.SetActive(false);
            Active.Remove(this);
        }

        private void OnDied()
        {
            if (retired) return;
            retired = true;
            if (Cell != null && Cell.Tower == this) Cell.Tower = null;
            Active.Remove(this);
            var game = AirGame.Instance;
            if (game != null)
            {
                if (game.Build.Selected == this) game.Build.Select(null);
                game.ReportTowerDestroyed(this);
            }
            // CombatHealth destroys this GameObject right after Died.
        }
    }
}
