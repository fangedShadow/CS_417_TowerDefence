using System;
using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class BattlefieldSession : MonoBehaviour, IProductionActivity, IProductionDrops
    {
        public PlayerResourceConfig ResourceConfig;
        public FactionRankData NavyRanks;
        public ConstructionDefinition[] Catalog = Array.Empty<ConstructionDefinition>();
        public PlayableNavyGame Game { get; internal set; }
        public IFactionCombat Combat { get; set; }
        public IFactionConstruction NativeConstruction { get; set; }
        public IFactionLessons FactionLessons { get; set; }
        public FactionRankData[] RankTables = Array.Empty<FactionRankData>();
        public Faction PrimaryFaction => Game != null && Game.StartingFaction.HasValue ? Game.StartingFaction.Value : Faction.Navy;
        public FactionRankData RanksFor(Faction faction) => additionalRanks.TryGetValue(faction,out var registered) ? registered :
            Array.Find(RankTables, r=>r!=null&&r.Faction==faction) ?? NavyRanks;
        private FactionRankData PrimaryRanks => RanksFor(PrimaryFaction);
        public bool ProductionActive=>Game!=null&&Game.isActiveAndEnabled&&Game.State==NavyGameState.WaveActive&&Game.Waves.Running;
        public void SpawnProduction(TowerRuntime source,IPlayerResources recipient,int money,int exp)
        {if(ProductionActive&&Game.Pickups!=null)Game.Pickups.SpawnProduction(source,recipient,money,exp);}
        private PlayerResources resources;
        private readonly Dictionary<string, int> globalTiers = new Dictionary<string, int>();
        private readonly HashSet<Faction> activeFactions = new HashSet<Faction> { Faction.Navy };
        private readonly List<Faction> activationOrder=new List<Faction>{Faction.Navy};
        public IReadOnlyList<Faction> ActivationOrder=>activationOrder;
        private readonly Dictionary<Faction, FactionRankData> additionalRanks = new Dictionary<Faction, FactionRankData>();
        public event Action Changed;
        public event Action<Faction> FactionRequested;
        public event Action<Faction> FactionActivated;
        public PlayerResources Resources
        {
            get
            {
                if (resources == null)
                {
                    resources = ResourceConfig != null ? ResourceConfig.CreateRuntime() : new PlayerResources();
                    resources.Changed += NotifyChanged;
                }
                return resources;
            }
        }
        public int RankIndex => PrimaryRanks != null ? PrimaryRanks.IndexFor(Resources.Exp) : 0;
        public int RankNumber => RankIndex + 1;
        public string RankName => PrimaryRanks != null && PrimaryRanks.Ranks.Length > 0 ? PrimaryRanks.Ranks[RankIndex].Name : "Seaman";
        public int NextRankExp => PrimaryRanks != null && RankIndex + 1 < PrimaryRanks.Ranks.Length ? PrimaryRanks.Ranks[RankIndex + 1].RequiredExp : -1;
        public float RankProgress
        {
            get
            {
                if (NextRankExp < 0) return 1;
                int start = PrimaryRanks.Ranks[RankIndex].RequiredExp;
                return Mathf.InverseLerp(start, NextRankExp, Resources.Exp);
            }
        }
        public int GlobalTier(ConstructionDefinition entry) => entry != null && globalTiers.TryGetValue(entry.Id, out int tier) ? tier : 0;
        public void SetGlobalTier(ConstructionDefinition entry, int tier) { globalTiers[entry.Id] = Mathf.Clamp(tier, 0, entry.Tiers.Length - 1); NotifyChanged(); }
        public bool FactionActive(Faction faction) => activeFactions.Contains(faction);
        public void BeginFactionSelection()
        { activeFactions.Clear();activationOrder.Clear();NotifyChanged(); }
        public void RegisterFaction(Faction faction, FactionRankData ranks = null)
        {
            bool newlyActive = activeFactions.Add(faction);
            if(newlyActive)activationOrder.Add(faction);
            if (ranks != null && ranks.Faction == faction) additionalRanks[faction] = ranks;
            NotifyChanged();
            if (newlyActive) FactionActivated?.Invoke(faction);
        }
        public int RankNumberFor(Faction faction) => RanksFor(faction) != null ? RanksFor(faction).IndexFor(Resources.Exp) + 1 : 1;
        public bool RequestFaction(Faction faction)
        {
            FactionRequested?.Invoke(faction);
            return FactionActive(faction);
        }
        public void NotifyChanged() => Changed?.Invoke();
    }
}
