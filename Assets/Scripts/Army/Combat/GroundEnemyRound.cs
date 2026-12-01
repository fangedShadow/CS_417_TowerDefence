using TowerDefence.Shared;

namespace TowerDefence.Army
{
    public sealed class GroundEnemyRound : ArmyProjectile
    {
        protected override void ApplyImpact(CombatHealth victim) => DealDamage(victim);
    }
}
