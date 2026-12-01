using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    public static class ArmyTargeting
    {
        public static IEnumerable<EnemyRuntime> Enemies(Vector3 point, float range, TargetDomain domains)
        {
            var seen = new HashSet<EnemyRuntime>();
            foreach (var hit in Physics.OverlapSphere(point, range, ~0, QueryTriggerInteraction.Ignore))
            {
                var enemy = hit.GetComponentInParent<EnemyRuntime>();
                if (enemy != null && enemy.IsAlive && (enemy.Domain & domains) != 0 && seen.Add(enemy)) yield return enemy;
            }
        }

        public static IEnumerable<TowerRuntime> Towers(Vector3 point, float range)
        {
            var seen = new HashSet<TowerRuntime>();
            foreach (var hit in Physics.OverlapSphere(point, range, ~0, QueryTriggerInteraction.Ignore))
            {
                var tower = hit.GetComponentInParent<TowerRuntime>();
                if (tower != null && tower.Faction == Faction.Army && tower.CanReceiveBuff && seen.Add(tower)) yield return tower;
            }
        }
    }
}
