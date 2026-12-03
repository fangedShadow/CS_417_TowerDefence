using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // Support: an AWACS radar airship. Nearby Sky structures gain damage, range and fire rate
    // through the shared TowerRuntime buff contract, and a periodic EMP pulse slows aircraft.
    public sealed class AirRadar : AirTowerBehaviour
    {
        [Header("Radar buffs (fractions, 0.2 = +20%)")]
        public float RangeBuff = .1f;
        public float FireRateBuff = .1f;
        public float PulseInterval = .5f;
        [Header("Visuals")]
        public Transform Dish;
        public float DishSpeed = 90;

        public int BuffedCount => buffed.Count;
        private readonly HashSet<TowerRuntime> buffed = new HashSet<TowerRuntime>();
        private readonly List<TowerRuntime> stale = new List<TowerRuntime>();
        private readonly List<Transform> linkTargets = new List<Transform>();
        private float pulse;
        private AirAuraLinks links;

        private void Start()
        {
            if (Game != null) links = AirAuraLinks.Create(transform, Game.Config.LineMaterial, new Color(1f, .8f, .2f, .55f));
        }

        private void Update()
        {
            if (Dish != null) Dish.Rotate(0, DishSpeed * Time.deltaTime, 0, Space.Self);
            if (!Operational) { ClearBuffs(); return; }

            pulse -= Time.deltaTime;
            if (pulse <= 0)
            {
                pulse = PulseInterval;
                RefreshBuffs();
            }

            // EMP: slow every aircraft inside the radius when the ability is ready.
            if (Runtime.AbilityCooldown <= 0 && Stats.SlowStrength > 0)
            {
                bool any = false;
                float limit = Runtime.AttackRange * Runtime.AttackRange;
                foreach (var enemy in AirEnemy.Active)
                {
                    if (enemy == null || !enemy.Alive) continue;
                    if ((enemy.AimPoint - transform.position).sqrMagnitude > limit) continue;
                    enemy.Runtime.Effects.ApplySlow(this, Stats.SlowStrength, Stats.SlowDuration);
                    any = true;
                }
                if (any)
                {
                    Runtime.AbilityCooldown = Mathf.Max(.5f, Stats.AbilityCooldown);
                    Game.Feedback.EmpPulse(transform.position, Runtime.AttackRange);
                }
            }
        }

        private void RefreshBuffs()
        {
            var buff = new TowerBuff(Stats.BuffStrength, RangeBuff, FireRateBuff);
            float radius = Runtime.SupportRange;
            stale.Clear();
            stale.AddRange(buffed);
            linkTargets.Clear();
            foreach (var tower in AirTower.Active)
            {
                if (tower == null || tower == Tower || !tower.Alive) continue;
                if (Vector3.Distance(tower.transform.position, transform.position) > radius) continue;
                tower.Runtime.SetBuff(this, buff);
                buffed.Add(tower.Runtime);
                stale.Remove(tower.Runtime);
                linkTargets.Add(tower.transform);
            }
            foreach (var runtime in stale)
            {
                if (runtime != null) runtime.RemoveBuff(this);
                buffed.Remove(runtime);
            }
            if (links != null) links.Show(linkTargets);
        }

        private void ClearBuffs()
        {
            foreach (var runtime in buffed) if (runtime != null) runtime.RemoveBuff(this);
            buffed.Clear();
            if (links != null) links.Clear();
        }

        private void OnDisable() => ClearBuffs();
    }
}
