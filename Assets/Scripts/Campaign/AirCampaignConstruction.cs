using System.Collections.Generic;
using System.Linq;
using TowerDefence.AirForce;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Campaign
{
    // Adapts the original sky-grid controller to the shared cards and management panel.
    public sealed class AirCampaignConstruction : MonoBehaviour, IFactionConstruction
    {
        FactionCampaign campaign;
        AirGame Air=>campaign.Air;
        ConstructionController Controller=>campaign.Game.Construction;
        ConstructionDefinition entry;
        bool reportingBuild;
        public bool Active=>Air.Preview.Active;
        public bool Valid=>Air.Preview.Valid;
        public string Reason=>Air.Preview.Reason;
        public GameObject Ghost=>Air.Preview.Ghost;
        public IEnumerable<Vector3> Sites=>Air.Grid.Cells.Select(c=>c.Position);
        public bool Handles(ConstructionDefinition definition)=>definition!=null&&definition.Faction==Faction.Sky;
        AirTowerType Type(ConstructionDefinition definition)=>Air.Config.Towers.FirstOrDefault(t=>"Sky_"+t.Id==definition.Id);
        AirTower Tower(PlacedStructure target)=>target!=null&&target.Runtime!=null?target.Runtime.GetComponent<AirTower>():null;
        public void Initialize(FactionCampaign owner)
        {
            campaign=owner;campaign.Game.Session.NativeConstruction=this;
            Air.TowerBuilt+=Built;Air.Build.SelectionChanged+=Selected;
            Air.Preview.Changed+=PreviewChanged;Air.Preview.Ended+=Ended;
        }
        bool Allowed(out string reason)
        {
            if(!campaign.Game.Session.FactionActive(Faction.Sky)){reason="Unlock Air Force first";return false;}
            if(!campaign.Game.CanManage){reason="Finish the current tutorial or faction dialog first";return false;}
            reason=string.Empty;return true;
        }
        public CatalogState State(ConstructionDefinition definition,out string reason)
        {
            if(!Allowed(out reason))return CatalogState.Locked;
            if(Air.Build.CanBuy(Type(definition),out reason))return CatalogState.Available;
            return Air.IsUnlocked(Type(definition))?CatalogState.Unaffordable:CatalogState.Locked;
        }
        public bool Begin(ConstructionDefinition definition)
        {
            if(State(definition,out _)!=CatalogState.Available)return false;
            entry=definition;Air.Preview.Begin(Type(definition));return Active;
        }
        public bool HandleRay(Ray ray,bool pressed)
        {
            if(!Active)return false;
            Air.Input.HandleSharedPlacementRay(ray,pressed);return true;
        }
        public void Hover(Vector3 point){if(Active)Air.Preview.Hover(Air.Grid.CellAt(point),point);}
        public bool ValidSite(Vector3 point)=>entry!=null&&Air.Build.ValidateCell(Type(entry),Air.Grid.CellAt(point),point,out _,out _);
        public bool Confirm()=>Active&&Allowed(out _)&&Air.Preview.Confirm();
        public void Cancel()=>Air.Preview.Cancel();
        public bool Build(ConstructionDefinition definition,Vector3 point,out string reason)
        {
            if(State(definition,out reason)!=CatalogState.Available)return false;
            var cell=Air.Grid.CellAt(point);
            if(!Air.Build.ValidateCell(Type(definition),cell,point,out reason,out _))return false;
            return Air.Build.TryBuild(Type(definition),cell,point);
        }
        PlacedStructure Wrap(AirTower tower)
        {
            var existing=tower.GetComponentInParent<PlacedStructure>();if(existing!=null)return existing;
            var definition=campaign.Game.Session.Catalog.First(e=>e.Id=="Sky_"+tower.Type.Id);
            var wrapper=new GameObject(tower.DisplayName);wrapper.transform.SetParent(Controller.StructureRoot,false);wrapper.transform.position=tower.transform.position;
            tower.transform.SetParent(wrapper.transform,true);
            var placed=wrapper.AddComponent<PlacedStructure>();placed.Bind(Controller,definition,tower.Level-1,null,tower.Runtime);return placed;
        }
        void Built(AirTower tower)
        {
            var placed=Wrap(tower);
            // Let AirBuildController emit its own selection event after TowerBuilt, as authored.
            reportingBuild=true;
            try{Controller.Select(placed);Controller.NotifyExternal(ConstructionAction.Built,placed,placed.Definition,tower.transform.position);}
            finally{reportingBuild=false;}
        }
        void Selected(AirTower tower)
        {
            var placed=tower!=null?tower.GetComponentInParent<PlacedStructure>():null;
            if(placed!=null&&Controller.Selected!=placed)Controller.Select(placed);
        }
        public void Select(PlacedStructure target)
        {if(reportingBuild)return;var tower=Tower(target);if(Air.Build.Selected!=tower)Air.Build.Select(tower);}
        public bool CanUpgrade(PlacedStructure target,out string reason)=>Allowed(out reason)&&Air.Build.CanUpgrade(Tower(target),out reason,out _);
        public bool Upgrade(PlacedStructure target,out string reason)
        {
            if(!CanUpgrade(target,out reason))return false;
            if(!Air.Build.TryUpgrade(Tower(target)))return false;
            var replacement=Wrap(Air.Build.Selected);target.Retire();Destroy(target.gameObject);
            Controller.Select(replacement);Controller.NotifyExternal(ConstructionAction.IndividualUpgrade,replacement,replacement.Definition,replacement.transform.position);return true;
        }
        public int RepairCost(PlacedStructure target)=>Air.Build.RepairCost(Tower(target));
        public int SellValue(PlacedStructure target)=>Air.Build.SellValue(Tower(target));
        public string UpgradeCost(PlacedStructure target)=>Air.Build.CanUpgrade(Tower(target),out _,out var cost)||Tower(target).Type.HasLevel(Tower(target).Level+1)?cost+" Money":"MAXIMUM LEVEL";
        public bool Repair(PlacedStructure target,out string reason)
        {
            if(!Allowed(out reason)||!Air.Build.CanRepair(Tower(target),out reason,out _))return false;
            if(!Air.Build.TryRepair(Tower(target)))return false;
            Controller.NotifyExternal(ConstructionAction.Repaired,target,target.Definition,target.transform.position);return true;
        }
        public bool CanSell(PlacedStructure target,out string reason)=>Allowed(out reason)&&Air.Build.CanSell(Tower(target),out reason,out _);
        public bool Sell(PlacedStructure target,out string reason)
        {
            if(!CanSell(target,out reason))return false;
            var where=target.transform.position;var definition=target.Definition;
            if(!Air.Build.TrySell(Tower(target)))return false;
            target.Retire();Destroy(target.gameObject);Controller.Select(null);Controller.NotifyExternal(ConstructionAction.Sold,null,definition,where);return true;
        }
        public string Targeting(PlacedStructure target)
        {
            var tower=Tower(target);return tower!=null&&(tower.GetComponent<AirGunship>()!=null||tower.GetComponent<AirBomber>()!=null)?"Target: "+tower.TargetMode:string.Empty;
        }
        public void CycleTargeting(PlacedStructure target)=>Air.Build.CycleTargeting(Tower(target));
        void PreviewChanged()=>campaign.Game.Panel.Preview.Refresh();
        void Ended(){entry=null;campaign.Game.Panel.Preview.EndExternal();}
        void OnDestroy()
        {
            if(campaign==null||Air==null)return;
            Air.TowerBuilt-=Built;if(Air.Build!=null)Air.Build.SelectionChanged-=Selected;
            if(Air.Preview!=null){Air.Preview.Changed-=PreviewChanged;Air.Preview.Ended-=Ended;}
        }
    }
}
