using System;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public enum NavyAchievementTask { Arsenal, EliteBattery, Industry, Upgrade, Repair, Kills, Unlock, Wave }
    [Serializable] public sealed class NavyAchievementDefinition
    {
        public string Id,Title,Description;
        public NavyAchievementTask Task;
        [Min(1)] public int Target=1;
        [Min(0)] public int Exp=15,UpgradePoints=1;
    }
    [CreateAssetMenu(menuName="Tower Defence/Gameplay/Navy Achievements")]
    public sealed class NavyAchievementCatalog : ScriptableObject
    {public NavyAchievementDefinition[] Entries=Array.Empty<NavyAchievementDefinition>();}
}
