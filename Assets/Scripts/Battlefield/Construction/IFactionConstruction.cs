using System.Collections.Generic;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    // The shared panels present actions; the faction retains its placement and economy rules.
    public interface IFactionConstruction
    {
        bool Handles(ConstructionDefinition entry);
        CatalogState State(ConstructionDefinition entry,out string reason);
        bool Active {get;}
        bool Valid {get;}
        string Reason {get;}
        GameObject Ghost {get;}
        IEnumerable<Vector3> Sites {get;}
        bool ValidSite(Vector3 point);
        bool Begin(ConstructionDefinition entry);
        bool HandleRay(Ray ray,bool pressed);
        void Hover(Vector3 point);
        bool Confirm();
        void Cancel();
        bool Build(ConstructionDefinition entry,Vector3 point,out string reason);
        bool CanUpgrade(PlacedStructure target,out string reason);
        bool Upgrade(PlacedStructure target,out string reason);
        bool Repair(PlacedStructure target,out string reason);
        bool CanSell(PlacedStructure target,out string reason);
        bool Sell(PlacedStructure target,out string reason);
        int RepairCost(PlacedStructure target);
        int SellValue(PlacedStructure target);
        string UpgradeCost(PlacedStructure target);
        string Targeting(PlacedStructure target);
        void CycleTargeting(PlacedStructure target);
        void Select(PlacedStructure target);
    }
}
