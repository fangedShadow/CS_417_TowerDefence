using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Base for every air projectile. Movement is swept each frame (so fast rounds cannot skip
    // through aircraft) and trigger contacts are also handled. Subclasses decide what a contact does.
    [RequireComponent(typeof(Rigidbody))]
    public abstract class AirProjectile : MonoBehaviour
    {
        public float Radius = .2f;
        public float MaxLifetime = 4;

        protected Vector3 Velocity;
        protected float Age;
        protected Object Source;
        protected bool Spent { get; private set; }

        private readonly HashSet<Object> contacted = new HashSet<Object>();
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly IComparer<RaycastHit> ByDistance = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));
        protected virtual int SweepMask => 1 << 0;
        protected AirGame Game => AirGame.Instance;

        protected virtual void Awake()
        {
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        protected virtual void Update()
        {
            if (Spent) return;
            if (Game == null || Game.State == AirGameState.GameOver) { Despawn(); return; }
            float dt = Time.deltaTime;
            Age += dt;
            if (Age >= MaxLifetime) { Expire(); return; }
            Steer(dt);
            Vector3 from = transform.position, step = Velocity * dt;
            float length = step.magnitude;
            if (length > 0.0001f)
            {
                int count = Physics.SphereCastNonAlloc(from, Radius, step / length, Hits, length, SweepMask, QueryTriggerInteraction.Collide);
                System.Array.Sort(Hits, 0, count, ByDistance);
                for (int i = 0; i < count && !Spent; i++)
                {
                    if (!Consider(Hits[i].collider)) continue;
                    transform.position = from + step / length * Hits[i].distance;
                    return;
                }
                transform.position = from + step;
                transform.rotation = Quaternion.LookRotation(Velocity);
            }
            if (!Spent) AfterMove();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!Spent) Consider(other);
        }

        // Returns true when the projectile was consumed by this contact.
        private bool Consider(Collider other)
        {
            if (other == null || other.transform.IsChildOf(transform)) return false;
            if (!OnContact(other)) return false;
            Despawn();
            return true;
        }

        protected bool FirstContact(Object target) => target != null && contacted.Add(target);

        protected abstract bool OnContact(Collider other);
        protected virtual void Steer(float dt) { }
        protected virtual void AfterMove() { }
        protected virtual void Expire() => Despawn();

        protected void Despawn()
        {
            if (Spent) return;
            Spent = true;
            OnDespawn();
            Destroy(gameObject);
        }

        protected virtual void OnDespawn() { }

        protected void Home(Vector3 target, float speed, float turnDegreesPerSecond, float dt)
        {
            var desired = (target - transform.position).normalized * speed;
            Velocity = Vector3.RotateTowards(Velocity, desired, turnDegreesPerSecond * Mathf.Deg2Rad * dt, speed * 2 * dt);
            if (Velocity.sqrMagnitude < .01f) Velocity = desired;
        }
    }
}
