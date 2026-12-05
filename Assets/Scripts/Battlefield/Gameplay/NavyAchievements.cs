using System;
using System.Collections.Generic;
using System.Linq;
using TowerDefence.Navy;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class NavyAchievements : MonoBehaviour
    {
        public PlayableNavyGame Game;
        public NavyAchievementCatalog Catalog;
        public AchievementNotification NotificationPrefab;
        int[] progress;
        bool[] completed;
        readonly Queue<NavyAchievementDefinition> notifications=new Queue<NavyAchievementDefinition>();
        float nextNotification;
        bool countersDirty;
        public event Action Changed;
        public int CompletedCount {get;private set;}
        void Awake(){progress=new int[Catalog.Entries.Length];completed=new bool[progress.Length];}
        void OnEnable()
        {
            Game.Construction.Completed+=Construction;Game.Waves.EnemyDefeated+=EnemyDefeated;
            Game.Waves.WaveCompleted+=WaveCompleted;Game.Session.FactionActivated+=FactionActivated;
            Game.Session.Changed+=MarkCountersDirty;MarkCountersDirty();
        }
        void OnDisable()
        {
            if(Game==null)return;
            Game.Construction.Completed-=Construction;Game.Waves.EnemyDefeated-=EnemyDefeated;
            Game.Waves.WaveCompleted-=WaveCompleted;Game.Session.FactionActivated-=FactionActivated;
            Game.Session.Changed-=MarkCountersDirty;
        }
        void Construction(ConstructionAction action,PlacedStructure target,ConstructionDefinition definition,Vector3 point)
        {
            if(definition==null||definition.Faction!=Faction.Navy)return;
            if(action==ConstructionAction.Repaired)Advance(NavyAchievementTask.Repair);
            RefreshCounters();
        }
        void EnemyDefeated()=>Advance(NavyAchievementTask.Kills);
        void WaveCompleted(int wave)=>Advance(NavyAchievementTask.Wave,wave,true);
        void FactionActivated(Faction faction)=>MarkCountersDirty();
        void MarkCountersDirty()=>countersDirty=true;
        void RefreshCounters()
        {
            if(!isActiveAndEnabled||!Game.CanManage&&Game.State!=NavyGameState.FactionUnlock)return;
            countersDirty=false;
            int arsenal=0,upgrades=0;
            foreach(var entry in Game.Session.Catalog.Where(e=>e.Faction==Faction.Navy))
            {
                int tier=Game.Session.GlobalTier(entry);upgrades+=tier;
                for(int i=0;i<=tier;i++)if(Game.Session.RankNumberFor(entry.Faction)>=entry.Tiers[i].RequiredRank)arsenal++;
            }
            // Use committed grid occupants, never temporary replacement models or repeated purchase events.
            var fleet=Game.Construction.Grid.Cells.Where(c=>c.Structure!=null&&c.Structure.Alive&&c.Structure.Definition.Faction==Faction.Navy).Select(c=>c.Structure).ToArray();
            Advance(NavyAchievementTask.Arsenal,arsenal,true);
            Advance(NavyAchievementTask.Upgrade,upgrades,true);
            Advance(NavyAchievementTask.EliteBattery,fleet.Count(p=>p.Runtime.Stats.UpgradeLevel>=3&&(p.Definition.Kind==TowerKind.Turret||p.Definition.Kind==TowerKind.Cannon||p.Definition.Kind==TowerKind.Slow)),true);
            Advance(NavyAchievementTask.Industry,fleet.Count(p=>p.Runtime.Stats.UpgradeLevel>=3&&p.Definition.Kind==TowerKind.Resource),true);
            Advance(NavyAchievementTask.Unlock,new[]{Faction.Army,Faction.Sky}.Count(Game.Session.FactionActive),true);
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
        void Advance(NavyAchievementTask task,int amount=1,bool maximum=false)
        {
            if(!isActiveAndEnabled||!Game.CanManage&&Game.State!=NavyGameState.FactionUnlock)return;
            for(int i=0;i<progress.Length;i++)
            {
                var entry=Catalog.Entries[i];if(entry.Task!=task||completed[i])continue;
                progress[i]=Mathf.Min(entry.Target,maximum?amount:progress[i]+amount);
                if(progress[i]>=entry.Target)
                {
                    // Mark completion before resource callbacks can trigger progression events.
                    completed[i]=true;CompletedCount++;
                    Game.Session.Resources.AddExp(entry.Exp);Game.Session.Resources.AddUpgradePoints(entry.UpgradePoints);
                    notifications.Enqueue(entry);
                }
            }
            Changed?.Invoke();
        }
    }
}
