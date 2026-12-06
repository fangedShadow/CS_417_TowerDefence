using TowerDefence.Shared;

namespace TowerDefence.Army
{
    public sealed class ArmyRound : ArmyProjectile
    {
        protected override void ApplyImpact(CombatHealth victim)
        {
            DealDamage(victim);
            var effects = victim.GetComponent<StatusEffects>();
            if (effects != null && victim.IsAlive && slow > 0) effects.ApplySlow(this, slow, slowDuration);
        }
    }
}
