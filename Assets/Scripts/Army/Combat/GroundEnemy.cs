using System;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(EnemyRuntime))]
    public sealed class GroundEnemy : MonoBehaviour
    {
        private EnemyRuntime runtime;
        private CombatHealth health;
        private BoxCollider body;
        [SerializeField, Min(0)] private float baseContactMargin = 1;
        private Vector3[] route;
        private CenterBase objective;
        private int waypoint;
        private bool finished;

        public EnemyRuntime Runtime => runtime != null ? runtime : runtime = GetComponent<EnemyRuntime>();
        public bool FollowingPath => route != null && !finished;
        public float DistanceTravelled { get; private set; }
        public float RemainingDistance { get; private set; }
        public float ArrivalRadius => FootprintRadius + Mathf.Max(0, baseContactMargin);
        public float FootprintRadius
        {
            get
            {
                var box = body != null ? body : GetComponent<BoxCollider>();
                if (box == null) return .5f;
                Vector3 half = Vector3.Scale(box.size * .5f, transform.lossyScale);
                return new Vector2(half.x, half.z).magnitude;
            }
        }
        public event Action<GroundEnemy> Killed;
        public event Action<GroundEnemy> ReachedBase;
        public event Action<GroundEnemy> Removed;

        private void Awake()
        {
            runtime = GetComponent<EnemyRuntime>();
            health = GetComponent<CombatHealth>();
            body = GetComponent<BoxCollider>();
        }

        private void OnEnable() => health.Died += OnKilled;
        private void OnDisable()
        {
            health.Died -= OnKilled;
            route = null;
            Removed?.Invoke(this);
        }

        // The wave director owns route selection. Copy it so later edits cannot redirect a live enemy.
        public void FollowPath(Vector3[] points, CenterBase target)
        {
            if (points == null || points.Length < 2) throw new ArgumentException("A ground route needs at least two points.", nameof(points));
            if (target == null) throw new ArgumentNullException(nameof(target));
            foreach (var point in points)
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z))
                    throw new ArgumentException("Route points must be finite.", nameof(points));

            route = (Vector3[])points.Clone();
            objective = target;
            waypoint = 0;
            finished = false;
            DistanceTravelled = 0;
            RemainingDistance = Vector3.Distance(transform.position, points[0]);
            for (int i = 1; i < points.Length; i++) RemainingDistance += Vector3.Distance(points[i - 1], points[i]);
        }

        private void Update() => Advance(Time.deltaTime);

        public void Advance(float deltaTime)
        {
            if (!FollowingPath || !Runtime.IsAlive || objective == null || !objective.Health.IsAlive ||
                !float.IsFinite(deltaTime) || deltaTime <= 0) return;

            float remaining = Runtime.MovementSpeed * deltaTime;
            float arrivalRadius = ArrivalRadius;
            // Carry unused travel across bends, including coincident points, without cutting corners.
            while (waypoint < route.Length)
            {
                // Leak when the body's front reaches the entrance, before its center enters the base platform.
                if (RemainingDistance <= arrivalRadius + .0001f) { ReachObjective(); return; }
                Vector3 offset = route[waypoint] - transform.position;
                float distance = offset.magnitude;
                if (distance > .001f)
                {
                    if (remaining <= 0) return;
                    Vector3 heading = Vector3.ProjectOnPlane(offset, Vector3.up);
                    if (heading.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(heading);
                    float step = Mathf.Min(Mathf.Min(distance, remaining), RemainingDistance - arrivalRadius);
                    transform.position += offset / distance * step;
                    DistanceTravelled += step;
                    RemainingDistance = Mathf.Max(0, RemainingDistance - step);
                    remaining -= step;
                    if (RemainingDistance <= arrivalRadius + .0001f) { ReachObjective(); return; }
                    if (step < distance) return;
                }
                transform.position = route[waypoint++];
            }

            ReachObjective();
        }

        private void ReachObjective()
        {
            finished = true;
            // Reaching the base is a leak, not a kill: no money/EXP is awarded.
            objective.Health.TakeDamage(new DamageInfo(Runtime.AttackDamage, DamageKind.Kinetic, this));
            ReachedBase?.Invoke(this);
            Destroy(gameObject);
        }

        private void OnKilled()
        {
            if (finished) return;
            finished = true;
            Killed?.Invoke(this);
        }
    }
}
