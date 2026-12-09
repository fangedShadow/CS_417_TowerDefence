using System;
using System.Collections.Generic;
using System.Linq;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class NavyAchievements : MonoBehaviour
    {
        public PlayableNavyGame Game;
        public NavyAchievementCatalog Catalog;
        public AchievementNotification NotificationPrefab;
        readonly int[] progress=new int[8];
        readonly bool[] completed=new bool[8];
        readonly NavyAchievementDefinition[] entries=new NavyAchievementDefinition[8];
        readonly Dictionary<Faction,int> kills=new Dictionary<Faction,int>();
        readonly Dictionary<Faction,int> repairs=new Dictionary<Faction,int>();
        readonly Queue<NavyAchievementDefinition> notifications=new Queue<NavyAchievementDefinition>();
        float nextNotification;
        bool countersDirty;
        int clearedWave;
        public IReadOnlyList<NavyAchievementDefinition> Entries=>entries;
        public event Action Changed;
        public int CompletedCount {get;private set;}
        void Awake()=>AssignGoals();
        void OnEnable()
        {
            Game.Construction.Completed+=Construction;Game.Waves.EnemyFactionDefeated+=EnemyDefeated;
            Game.Waves.WaveCompleted+=WaveCompleted;Game.Session.FactionActivated+=FactionActivated;
            Game.Session.Changed+=MarkCountersDirty;MarkCountersDirty();
        }
        void OnDisable()
        {
            if(Game==null)return;
            Game.Construction.Completed-=Construction;Game.Waves.EnemyFactionDefeated-=EnemyDefeated;
            Game.Waves.WaveCompleted-=WaveCompleted;Game.Session.FactionActivated-=FactionActivated;
            Game.Session.Changed-=MarkCountersDirty;
        }
        static string Name(Faction faction)=>faction==Faction.Sky?"Air Force":faction.ToString();
        static int Count(Dictionary<Faction,int> counts,Faction faction)=>counts.TryGetValue(faction,out int value)?value:0;
        void AssignGoals()
        {
            for(int i=0;i<entries.Length;i++)
            {
                int slot=i<5?0:i<7?1:2;
                if(slot>=Game.Session.ActivationOrder.Count)
                {
                    entries[i]=new NavyAchievementDefinition {Id="pending"+i,Title=(slot==0?"Starting":slot==1?"Second":"Final")+" faction — locked",Description=slot==0?"Choose your starting faction.":"Unlock this faction at Wave "+(slot==1?10:20)+" to reveal its achievement.",UnlockSlot=slot};
                    continue;
                }
                var faction=Game.Session.ActivationOrder[slot];
                if(entries[i]!=null&&entries[i].Assigned&&entries[i].Faction==faction)continue;
                bool air=faction==Faction.Sky,army=faction==Faction.Army;
                var difficulty=Catalog.Difficulty(faction);
                int elite=slot==0?difficulty.StartingElite:slot==1?difficulty.SecondElite:difficulty.FinalElite;
                int killTarget=slot==0?difficulty.StartingKills:difficulty.SecondKills;
                var task=i==0?NavyAchievementTask.Arsenal:i==2?NavyAchievementTask.Repair:i==3||i==6?NavyAchievementTask.Kills:i==4?NavyAchievementTask.Wave:NavyAchievementTask.EliteBattery;
                int target=task==NavyAchievementTask.Arsenal?Game.Session.Catalog.Where(e=>e.Faction==faction).Sum(e=>e.Tiers.Length):task==NavyAchievementTask.EliteBattery?elite:task==NavyAchievementTask.Repair?difficulty.PaidRepairs:task==NavyAchievementTask.Kills?killTarget:difficulty.Wave;
                string goal=task==NavyAchievementTask.Arsenal?"Full arsenal":task==NavyAchievementTask.EliteBattery?"Elite battery":task==NavyAchievementTask.Repair?"Veteran engineer":task==NavyAchievementTask.Kills?"Frontline veteran":"Enduring commander";
                string description=task==NavyAchievementTask.Arsenal?"Unlock every "+Name(faction)+" structure tier.":task==NavyAchievementTask.EliteBattery?"Field "+target+" max-level "+Name(faction)+" attack towers at once.":task==NavyAchievementTask.Repair?"Complete "+target+" paid repairs on damaged "+Name(faction)+" structures.":task==NavyAchievementTask.Kills?"Defeat "+target+" "+(air?"aircraft":army?"ground enemies":"ships")+".":"Clear Wave "+target+" with your starting faction.";
                var reward=Array.Find(Catalog.Entries,e=>e.Task==task);
                entries[i]=new NavyAchievementDefinition {Id=faction+"_"+slot+"_"+task,Title=Name(faction)+" · "+goal,Description=description,Task=task,Target=Mathf.Max(1,target),Exp=slot==2?200:reward?.Exp??150,UpgradePoints=slot==2?5:reward?.UpgradePoints??3,Faction=faction,UnlockSlot=slot,Assigned=true};
            }
        }
        bool Playing=>isActiveAndEnabled&&(Game.CanManage||Game.State==NavyGameState.FactionUnlock);
        void Construction(ConstructionAction action,PlacedStructure target,ConstructionDefinition definition,Vector3 point)
        {
            if(!Playing||definition==null)return;
            if(action==ConstructionAction.Repaired)repairs[definition.Faction]=Count(repairs,definition.Faction)+1;
            RefreshCounters();
        }
        void EnemyDefeated(Faction faction)
        {if(!Playing)return;kills[faction]=Count(kills,faction)+1;RefreshCounters();}
        void WaveCompleted(int wave){clearedWave=Mathf.Max(clearedWave,wave);RefreshCounters();}
        void FactionActivated(Faction faction)=>MarkCountersDirty();
        void MarkCountersDirty()=>countersDirty=true;
        void RefreshCounters()
        {
            AssignGoals();countersDirty=false;
            if(!Playing){Changed?.Invoke();return;}
            var fleet=Game.Construction.Structures.Where(p=>p!=null&&p.Alive).ToArray();
            for(int i=0;i<entries.Length;i++)
            {
                var entry=entries[i];if(!entry.Assigned||completed[i])continue;
                int value=0;
                switch(entry.Task)
                {
                    case NavyAchievementTask.Arsenal:
                        foreach(var definition in Game.Session.Catalog.Where(e=>e.Faction==entry.Faction))
                            for(int tier=0;tier<definition.Tiers.Length;tier++)
                                if(entry.Faction==Faction.Sky?Game.Session.Resources.Exp>=definition.Tiers[tier].RequiredExp:
                                    tier<=Game.Session.GlobalTier(definition)&&Game.Session.RankNumberFor(entry.Faction)>=definition.Tiers[tier].RequiredRank)value++;
                        break;
                    case NavyAchievementTask.EliteBattery:
                        value=fleet.Count(p=>p.Definition.Faction==entry.Faction&&p.TierIndex==p.Definition.Tiers.Length-1&&
                            p.Runtime.Stats.Damage>0);break;
                    case NavyAchievementTask.Repair:value=Count(repairs,entry.Faction);break;
                    case NavyAchievementTask.Kills:value=Count(kills,entry.Faction);break;
                    case NavyAchievementTask.Wave:value=clearedWave;break;
                }
                progress[i]=Mathf.Clamp(value,0,entry.Target);
                if(progress[i]<entry.Target)continue;
                // Commit first: reward callbacks can notify resource and faction listeners.
                completed[i]=true;CompletedCount++;
                Game.Session.Resources.AddExp(entry.Exp);Game.Session.Resources.AddUpgradePoints(entry.UpgradePoints);
                notifications.Enqueue(entry);
            }
            Changed?.Invoke();
        }
        public int Progress(int index)=>progress[index];
        public bool Completed(int index)=>completed[index];
        void Update()
        {
            if(countersDirty)RefreshCounters();
            if(notifications.Count==0||Time.unscaledTime<nextNotification||NotificationPrefab==null)return;
            Instantiate(NotificationPrefab).Show(notifications.Dequeue(),Game.Panel.Interaction.PhysicalCamera,CompletedCount);
            nextNotification=Time.unscaledTime+4.2f;
        }
    }
}
