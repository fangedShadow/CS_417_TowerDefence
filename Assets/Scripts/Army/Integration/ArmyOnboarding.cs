using System.Linq;
using TowerDefence.Battlefield;
using UnityEngine;

namespace TowerDefence.Army
{
    public sealed class ArmyOnboarding : MonoBehaviour, IArmyOnboarding
    {
        public ArmyDefenseGame Game;
        public ConstructionController CampaignConstruction;
        public System.Func<Vector3,int> CampaignRoadFor;
        public System.Action PresentationChanged;
        public int StepIndex { get; private set; }
        public bool Completed { get; private set; }
        public bool Replay { get; private set; }
        public bool Visible { get; private set; }
        public int StepCount => 5;
        public bool RequiresBuild => !Replay && (StepIndex == 1 || StepIndex == 2) && !TaskDone;
        public string Title => "Army tutorial " + (StepIndex + 1) + " / " + StepCount + " — " +
            new[] { "Controls and views", "Place your first defense", "Cover the other road", "Managing defenses", "Waves and regions" }[StepIndex];
        public string Instructions => InstructionsAt(StepIndex);
        public static string InstructionsAt(int index)
        {
                switch (index)
                {
                    case 0: return ArmyUx.Controls;
                    case 1: return "Select an Artillery or Bunker card. Point at free land in an unlocked land region, check the preview, then confirm with the right trigger or Confirm build. Use Rotate to turn the preview; cancel with the right grip. Army uses land sites directly; Navy needs a water foundation first.";
                    case 2: return "Both roads lead to the Main Base. Place another Artillery or Bunker covering the other road. Use Commander overview to inspect both approaches. Complete this construction task to continue.";
                    case 3: return "Select a built structure to inspect health and costs. Upgrade changes this structure. Global upgrades change future builds only. Repair restores health; Sell asks for confirmation. Field Stations repair neighbors; Supply Depots produce Money and accelerate weapons.";
                    default: return "Start waves when your defense is ready. Wave completion rewards Money, EXP and Upgrade Points. Promotions also award Upgrade Points, like Navy. At wave 10 choose another faction's regions; wave 20 opens the last regions. Unlocking a faction opens its regions and construction options. Army combat continues. Help can replay this tutorial anytime.";
                }
        }
        private bool TaskDone
        {
            get
            {
                if (Replay) return true;
                var roads = (CampaignConstruction!=null?CampaignConstruction:Game.Construction).StructureRoot.GetComponentsInChildren<PlacedStructure>()
                    .Where(t => t.Alive && t.Runtime.GetComponent<ArmyWeapon>() != null).Select(t => CampaignRoadFor!=null?CampaignRoadFor(t.transform.position):Game.RoadFor(t.transform.position)).Distinct();
                return roads.Count() >= (StepIndex == 2 && (CampaignConstruction!=null||Game.RightSpawner != null) ? 2 : 1);
            }
        }
        public void Begin(bool replay = false) { Replay = replay; StepIndex = 0; if (!replay) Completed = false; ShowCurrent(); }
        public void ShowCurrent() { Visible=true;PresentationChanged?.Invoke(); }
        public void Hide() => Visible = false;
        public bool Next()
        {
            if (RequiresBuild) return false;
            if (StepIndex + 1 >= StepCount) { if (!Replay) Completed = true; Visible = false; return true; }
            StepIndex++; ShowCurrent();return true;
        }
        public void Back() { if (StepIndex > 0) StepIndex--; ShowCurrent(); }
        public void OnBuilt()
        {
            if (!Completed && !Replay && (StepIndex == 1 || StepIndex == 2) && TaskDone)
            { Next(); GetComponent<ArmyCommandBoard>()?.ShowPanel(); }
        }
    }
}
