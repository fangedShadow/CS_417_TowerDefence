namespace TowerDefence.Shared
{
    // Lets the shared producer deliver physical rewards without depending on battlefield code.
    public interface IProductionDrops
    {
        void SpawnProduction(TowerRuntime source, IPlayerResources recipient, int money, int exp);
    }
}
