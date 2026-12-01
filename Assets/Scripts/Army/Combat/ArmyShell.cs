using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    public sealed class ArmyShell : ArmyProjectile
    {
        protected override void ApplyImpact(CombatHealth victim)
        {
            Vector3 point = victim.transform.position;
            var victims = new HashSet<CombatHealth> { victim };
            foreach (var enemy in ArmyTargeting.Enemies(point, Mathf.Max(.1f, splash), TargetDomain.Ground))
                victims.Add(enemy.Health);
            foreach (var health in victims)
            {
                if (health == null || !health.IsAlive) continue;
                DealDamage(health);
                if (health.IsAlive && poisonDamage > 0)
                    health.GetComponent<StatusEffects>()?.ApplyPoison(source, poisonDamage, poisonDuration, poisonInterval);
            }
        }
    }
}
