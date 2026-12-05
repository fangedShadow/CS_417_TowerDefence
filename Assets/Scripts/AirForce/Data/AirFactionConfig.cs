using System;
using UnityEngine;

namespace TowerDefence.AirForce
{
    public enum AirEnemyKind { ScoutDrone, StrikeFighter, AttackHelicopter, HeavyBomber, SkyFortress }

    // Every tunable number and generated asset the air game needs, in one place.
    [CreateAssetMenu(menuName = "Tower Defence/Air Force/Faction Config")]
    public sealed class AirFactionConfig : ScriptableObject
    {
        [Header("Structures (4 types x 4 levels)")]
        public AirTowerType[] Towers = Array.Empty<AirTowerType>();

        [Header("Enemies, indexed by AirEnemyKind")]
        public GameObject[] Enemies = new GameObject[5];

        [Header("Sky layer and grid")]
        [Tooltip("World height shared by every Sky tower and every air enemy.")]
        public float SkyHeight = 11f;
        [Min(1)] public float CellSize = 4f;
        [Tooltip("World X/Z of the first grid cell centre.")]
        public Vector2 GridMin = new Vector2(-38, -54);
        [Tooltip("World X/Z limit of the last grid cell centre.")]
        public Vector2 GridMax = new Vector2(38, 52);
        [Tooltip("Cells this close (XZ metres) to a flight route stay clear for enemy aircraft.")]
        public float LaneHalfWidth = 2.6f;
        [Tooltip("No construction directly above the headquarters.")]
        public float BaseNoBuildRadius = 6f;

        [Header("Economy")]
        [Min(0)] public int StartingMoney = 300;
        [Min(0)] public int WaveBonusMoney = 40;
        [Min(0)] public int WaveBonusMoneyPerWave = 6;
        [Min(0)] public int WaveBonusExp = 8;
        [Min(0)] public int WaveBonusExpPerWave = 2;
        [Tooltip("Repair always costs at least this much when a structure is damaged.")]
        [Min(0)] public int MinimumRepairCost = 5;

        [Header("Waves")]
        [Min(1)] public int CampaignWaves = 20;
        [Min(1)] public int BossEvery = 10;
        public float BreachDiveSeconds = 1.1f;

        [Header("Placement and selection materials")]
        public Material CellValid;
        public Material CellInvalid;
        public Material CellOccupied;
        public Material CellLane;
        public Material GhostValid;
        public Material GhostInvalid;
        public Material Selection;
        [Tooltip("Unlit material tinted per renderer for world health bars and reticles.")]
        public Material BarMaterial;
        [Tooltip("Vertex-coloured additive material for range rings, links and lasers.")]
        public Material LineMaterial;

        [Header("Effects")]
        public GameObject SparkEffect;
        public GameObject ExplosionEffect;
        public GameObject BigExplosionEffect;
        public GameObject MuzzleEffect;
        public GameObject BuildEffect;
        public GameObject CoinEffect;
        public GameObject RepairEffect;
        public GameObject ShieldEffect;
        public GameObject PulseEffect;

        [Header("Projectiles")]
        public GameObject PiercingRound;
        public GameObject ClusterMissile;
        public GameObject InterceptorRound;
        public GameObject EnemyRound;
        public GameObject EnemyMissile;

        public GameObject EnemyPrefab(AirEnemyKind kind)
        {
            int index = (int)kind;
            return Enemies != null && index < Enemies.Length ? Enemies[index] : null;
        }
    }
}
