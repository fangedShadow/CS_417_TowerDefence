using System.Collections.Generic;
using System.Linq;
using TowerDefence.AirForce;
using TowerDefence.Army;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using TowerDefence.Navy;
using UnityEngine;

namespace TowerDefence.Campaign
{
    // Retain each teammate's combat, but share the Navy-style campaign and interactions.
    [DefaultExecutionOrder(-150)]
    public sealed class FactionCampaign : MonoBehaviour, IFactionCombat
    {
        public PlayableNavyGame Game;
        public GroundEnemySpawner[] GroundLanes;
        public AirGame Air;
        public Transform Projectiles;
        public Vector2Int[] ArmyBuildSites=System.Array.Empty<Vector2Int>();
        public TextAsset ArmyEncounterChart;
        public GameObject ArmySitesRoot;
        public PlayerResourceConfig ArmyStartingResources;
        ArmyWavePlan armyPlan;
        Transform[][] fullGroundRoutes;
        ArmyWave ArmyWave(int wave)=>armyPlan.Waves[(wave-1)%armyPlan.Waves.Length];
        int ArmyCount(int wave)=>Mathf.Min(32,ArmyWave(wave).Count+(wave-1)/armyPlan.Waves.Length*2);
        public int RoadFor(Vector3 point)
        {
            float Distance(Transform[] route)
            {
                float best=float.MaxValue;for(int i=1;i<route.Length;i++){var a=route[i-1].position;var d=route[i].position-a;if(d.sqrMagnitude>.001f)best=Mathf.Min(best,Vector3.Distance(point,a+d*Mathf.Clamp01(Vector3.Dot(point-a,d)/d.sqrMagnitude)));}return best;
            }
            return fullGroundRoutes.Length>1&&Distance(fullGroundRoutes[1])<Distance(fullGroundRoutes[0])?1:0;
        }
        public bool Running => GroundLanes.Any(l=>l.Running) || Air.Waves.Running;
        public int ActiveCount => GroundLanes.Sum(l=>l.ActiveCount)+AirEnemy.Active.Count;
        public IEnumerable<EnemyRuntime> ActiveEnemies => GroundLanes.SelectMany(l=>l.GetComponentsInChildren<GroundEnemy>()).Where(e=>e.Runtime.IsAlive).Select(e=>e.Runtime)
            .Concat(AirEnemy.Active.Where(e=>e!=null&&e.Alive).Select(e=>e.Runtime));
        void Awake()
        {
            Game.Session.Combat=this;
            fullGroundRoutes=GroundLanes.Select(l=>(Transform[])l.Waypoints.Clone()).ToArray();
            armyPlan=ArmyEncounterChart!=null?JsonUtility.FromJson<ArmyWavePlan>(ArmyEncounterChart.text):null;
            Air.CampaignPrimary=()=>Game.StartingFaction==Faction.Sky;
            Air.CampaignCanManage=()=>Game.CanManage&&Game.Session.FactionActive(Faction.Sky);
            Air.CampaignFactionActive=()=>Game.Session.FactionActive(Faction.Sky);
            Air.EnableCampaignPresentation();
            Air.Feedback.CampaignUiSound=(sound,point)=>NavyEffectPool.Instance?.Play(sound==AirSound.Error?NavyEffectId.InvalidAction:NavyEffectId.PanelToggled,Game.Panel.Interaction.PhysicalCamera.transform.position);
            gameObject.AddComponent<AirCampaignConstruction>().Initialize(this);
            gameObject.AddComponent<FactionLessons>().Initialize(this);
            Game.Waves.WaveCompleted+=WaveCleared;
            Game.Session.FactionActivated+=FactionActivated;
            Air.JoinCampaign(Game.Session.Resources,Game.Base.SharedBase,Game.Base.LandEntry);
            foreach(var lane in GroundLanes)
            {
                lane.Objective=Game.Base.SharedBase;lane.BindRewards(Game.Session.Resources);
                lane.Spawned+=GroundSpawned;
            }
            Air.CampaignEnemyKilled+=AirKilled;
            Game.Changed+=Sync;
            ArmyProjectile.Impacted+=GroundImpact;
        }
        void Sync(){Air.SyncCampaignState(Game.State==NavyGameState.WaveActive,Game.State==NavyGameState.GameOver);if(ArmySitesRoot!=null){ArmySitesRoot.SetActive(false);foreach(var marker in ArmySitesRoot.GetComponentsInChildren<Collider>(true))marker.enabled=false;}}
        public bool Available(Faction faction) => Game.Session.Catalog.Any(e=>e.Faction==faction&&e.Tiers.Length>0)&&
            (faction==Faction.Army?GroundLanes.Length>0&&GroundLanes.All(l=>l.EnemyPrefabs.Length>0):faction!=Faction.Sky||Air.Config!=null&&Air.Grid.Routes.Length>0);
        public void ConfigureStart(Faction faction)
        {
            var source=faction==Faction.Army?ArmyStartingResources:Game.Session.ResourceConfig;
            Game.Session.Resources.BeginSession(faction==Faction.Sky?Air.Config.StartingMoney:source.InitialMoney,faction==Faction.Sky?0:source.InitialExp,faction==Faction.Sky?0:source.InitialUpgradePoints);
        }
        public bool CanStartWave(out string reason)
        {
            foreach(var faction in new[]{Faction.Army,Faction.Sky})
                if(Game.Session.FactionActive(faction)&&!Available(faction)){reason=faction+" combat is unavailable";return false;}
            if(Game.Session.FactionActive(Faction.Army)&&(armyPlan==null||armyPlan.Waves.Length==0)){reason="Army encounter chart is missing";return false;}
            if(Game.StartingFaction==Faction.Sky&&AirTower.Active.Count==0){reason="Build at least one Sky structure before launching a wave";return false;}
            reason=string.Empty;return true;
        }
        public void BeginWave(int wave)
        {
            if(Game.Session.FactionActive(Faction.Army))
            {
                int count=ArmyCount(wave);var definition=ArmyWave(wave);
                for(int i=0;i<GroundLanes.Length;i++)
                {
                    var lane=GroundLanes[i];lane.SpawnInterval=definition.Interval;lane.Waypoints=fullGroundRoutes[i].Skip(definition.RouteStartIndex).ToArray();
                    if(!lane.BeginWave(definition.EnemyIndex,(count+i)/GroundLanes.Length))
                        Debug.LogError("The Army campaign lane could not start");
                }
            }
            if(Game.Session.FactionActive(Faction.Sky)){Air.Waves.Begin(wave);Air.ReportCampaignWaveStarted(wave);}
        }
        void WaveCleared(int wave){if(Game.Session.FactionActive(Faction.Sky))Air.ReportCampaignWaveCleared(wave);}
        void FactionActivated(Faction faction){if(faction==Faction.Sky)Air.RefreshCampaignUnlocks();}
        public string PreviewWave(int wave)
        {
            var parts=new List<string>();
            if(Game.Session.FactionActive(Faction.Army)&&armyPlan!=null)
                parts.Add(GroundLanes[0].EnemyPrefabs[ArmyWave(wave).EnemyIndex].name.Replace("_"," ")+" ×"+ArmyCount(wave));
            if(Game.Session.FactionActive(Faction.Sky))
                foreach(var group in AirWaveDirector.Roster(wave,Air.Config.BossEvery).GroupBy(k=>k))parts.Add(AirWaveDirector.Pretty(group.Key)+" ×"+group.Count());
            return string.Join("; ",parts);
        }
        public NavalWaveDefinition Reward(int wave)=>Game.StartingFaction==Faction.Army&&armyPlan!=null?new NavalWaveDefinition{Money=ArmyWave(wave).RewardMoney,Exp=20,UpgradePoints=1}:
            Game.StartingFaction==Faction.Sky?new NavalWaveDefinition{Money=Air.Config.WaveBonusMoney+Air.Config.WaveBonusMoneyPerWave*wave,Exp=Air.Config.WaveBonusExp+Air.Config.WaveBonusExpPerWave*wave,UpgradePoints=0}:Game.Settings.Wave(wave);
        void GroundSpawned(GroundEnemy enemy)
        {
            int wave=Game.Waves.CurrentWave;
            var definition=ArmyWave(wave);int cycle=(wave-1)/armyPlan.Waves.Length;
            enemy.Runtime.ApplyDifficulty(definition.HealthMultiplier*(1+cycle*.15f),1+cycle*.04f,0,definition.SpeedMultiplier,1,1);
            enemy.GetComponent<GroundEnemyAttack>()?.Bind(Game.Session,Projectiles);
            enemy.Killed+=GroundKilled;
        }
        void GroundKilled(GroundEnemy enemy)
        {
            NavyEffectPool.Instance?.Play(NavyEffectId.DeathSmall,enemy.transform.position+Vector3.up*.5f);
            Game.Waves.ReportEnemyDefeated(Faction.Army);
        }
        void GroundImpact(Vector3 point,bool hostile)=>NavyEffectPool.Instance?.Play(hostile?NavyEffectId.HeavyBulletImpact:NavyEffectId.BulletImpact,point);
        void AirKilled(AirEnemy enemy)=>Game.Waves.ReportEnemyDefeated(Faction.Sky);
        public void StopWave()
        {
            foreach(var lane in GroundLanes)lane.StopAndClear();
            if(Air==null)return;
            Air.Waves.Stop();
            foreach(var enemy in AirEnemy.Active.ToArray())if(enemy!=null)Destroy(enemy.gameObject);
            if(Projectiles!=null)foreach(Transform shot in Projectiles)Destroy(shot.gameObject);
            if(Air.ProjectileRoot!=null)foreach(Transform shot in Air.ProjectileRoot)Destroy(shot.gameObject);
        }
        public void Bind(PlacedStructure placed)
        {
            var model=placed.Runtime;
            if(placed.Definition.Faction==Faction.Army)foreach(var original in model.GetComponentsInChildren<GroundEnemyHealthBar>(true))original.gameObject.SetActive(false);
            model.GetComponent<ArmyWeapon>()?.Bind(Game.Session,Projectiles);
            model.GetComponent<ArmySupplyDepot>()?.Bind(Game.Session.Resources,Game.Session);
            model.GetComponent<ArmyFieldStation>()?.Bind(Game.Session);
        }
        public string Describe(PlacedStructure placed)
        {
            var airTower=placed.Runtime.GetComponent<AirTower>();
            var aegis=placed.Runtime.GetComponent<AirAegis>();
            if(airTower!=null&&(airTower.MaxShield>0||aegis!=null))return $"\nShield  {airTower.Shield:0} / {(airTower.MaxShield>0?airTower.MaxShield:aegis.ShieldCapacity):0}";
            var station=placed.Runtime.GetComponent<ArmyFieldStation>();
            if(station!=null)return $"\nHealing  {station.HealingAmount:0.#} / {station.HealingInterval:0.#}s\nMedical supplies  {station.MedicalSupplies:0.#}";
            var supply=placed.Runtime.GetComponent<ArmySupplyDepot>();
            return supply!=null?$"\nSupply reserve  {supply.SupplyAmount:0.#}":string.Empty;
        }
        public bool Allows(ConstructionDefinition entry,GridCell cell,out string reason)
        {
            reason=string.Empty;return true;
        }
        void OnDestroy()
        {
            ArmyProjectile.Impacted-=GroundImpact;
            if(Game!=null){Game.Waves.WaveCompleted-=WaveCleared;Game.Session.FactionActivated-=FactionActivated;}
            if(Game!=null)Game.Changed-=Sync;
            if(Air!=null)Air.CampaignEnemyKilled-=AirKilled;
            foreach(var lane in GroundLanes)if(lane!=null)lane.Spawned-=GroundSpawned;
            if(Game!=null&&Game.Session!=null&&ReferenceEquals(Game.Session.Combat,this))Game.Session.Combat=null;
        }
    }
}
