using System.Collections.Generic;
using TowerDefence.Shared;

namespace TowerDefence.Battlefield
{
    // Faction combat joins the campaign without creating another wallet, UI or objective.
    public interface IFactionCombat
    {
        bool Available(Faction faction);
        void ConfigureStart(Faction faction);
        bool CanStartWave(out string reason);
        void BeginWave(int wave);
        string PreviewWave(int wave);
        NavalWaveDefinition Reward(int wave);
        bool Running { get; }
        int ActiveCount { get; }
        IEnumerable<EnemyRuntime> ActiveEnemies { get; }
        void StopWave();
        void Bind(PlacedStructure structure);
        string Describe(PlacedStructure structure);
        bool Allows(ConstructionDefinition entry, GridCell cell, out string reason);
    }
}
