using System;
using UnityEngine;
using TowerDefence.Shared;

namespace TowerDefence.Battlefield
{
    public enum NavyAchievementTask { Arsenal, EliteBattery, Industry, Upgrade, Repair, Kills, Unlock, Wave }
    [Serializable] public sealed class NavyAchievementDefinition
    {
        public string Id,Title,Description;
        public NavyAchievementTask Task;
        [NonSerialized] public Faction Faction;
        [NonSerialized] public int UnlockSlot;
        [NonSerialized] public bool Assigned;
        [Min(1)] public int Target=1;
        [Min(0)] public int Exp=15,UpgradePoints=1;
    }
    [Serializable] public sealed class FactionAchievementDifficulty
    {
        public Faction Faction;
        [Min(1)] public int StartingElite=6,SecondElite=3,FinalElite=4;
        [Min(1)] public int StartingKills=150,SecondKills=75,PaidRepairs=10,Wave=25;
    }
    [CreateAssetMenu(menuName="Tower Defence/Gameplay/Navy Achievements")]
    public sealed class NavyAchievementCatalog : ScriptableObject
    {
        // Reward templates are shared; targets and ownership are resolved for this run.
        public NavyAchievementDefinition[] Entries=Array.Empty<NavyAchievementDefinition>();
        public FactionAchievementDifficulty[] Difficulties={
            new FactionAchievementDifficulty{Faction=Faction.Navy},
            new FactionAchievementDifficulty{Faction=Faction.Army,SecondElite=4,FinalElite=5,StartingKills=200,SecondKills=90},
            new FactionAchievementDifficulty{Faction=Faction.Sky,StartingElite=4,StartingKills=150,SecondKills=60,PaidRepairs=8,Wave=20}
        };
        public FactionAchievementDifficulty Difficulty(Faction faction)=>Array.Find(Difficulties,d=>d.Faction==faction)??new FactionAchievementDifficulty{Faction=faction};
    }
}
