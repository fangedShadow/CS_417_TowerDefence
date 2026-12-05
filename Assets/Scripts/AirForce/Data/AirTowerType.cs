using System;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // One purchasable Sky structure line. Each level is its own prefab (4 types x 4 levels = 16 prefabs).
    [Serializable]
    public sealed class AirTowerLevel
    {
        public GameObject Prefab;
        [Tooltip("Total EXP the player must have earned before this level can be bought or upgraded to.")]
        [Min(0)] public int RequiredExp;

        public TowerStatsData Stats
        {
            get
            {
                if (Prefab == null) return null;
                var runtime = Prefab.GetComponent<TowerRuntime>();
                return runtime != null ? runtime.Stats : null;
            }
        }
    }

    [CreateAssetMenu(menuName = "Tower Defence/Air Force/Tower Type")]
    public sealed class AirTowerType : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [TextArea(2, 5)] public string Description;
        public StructureCategory Category;
        public Color AccentColor = Color.white;
        public AirTowerLevel[] Levels = Array.Empty<AirTowerLevel>();

        public int MaxLevel => Levels.Length;
        public int UnlockExp => Levels.Length > 0 ? Levels[0].RequiredExp : 0;
        public bool HasLevel(int level) => level >= 1 && level <= Levels.Length && Levels[level - 1].Prefab != null;
        public AirTowerLevel Level(int level) => Levels[Mathf.Clamp(level - 1, 0, Levels.Length - 1)];
        public TowerStatsData Stats(int level) => Levels.Length > 0 ? Level(level).Stats : null;
    }
}
