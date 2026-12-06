using System;
using System.Linq;
using TowerDefence.Army;
using TowerDefence.AirForce;
using TowerDefence.Shared;
using TowerDefence.Battlefield;
using UnityEngine;

namespace TowerDefence.Campaign
{
    public sealed class FactionLessons : MonoBehaviour, IFactionLessons
    {
        FactionCampaign campaign;
        PlayableNavyGame Game=>campaign.Game;
        ArmyOnboarding army;
        PopupView airPopup;
        public ArmyOnboarding ArmyTutorial=>army;
        public void Initialize(FactionCampaign owner)
        {
            campaign=owner;Game.Session.FactionLessons=this;
            army=gameObject.AddComponent<ArmyOnboarding>();army.CampaignConstruction=Game.Construction;army.CampaignRoadFor=campaign.RoadFor;
            army.PresentationChanged=ShowArmy;
            campaign.Air.Tutorials.CampaignPresent=PresentAir;
            campaign.Air.Tutorials.CampaignHide=()=>{if(Game.Panel.Tutorials.Current==airPopup)Game.Panel.Tutorials.Close();};
            campaign.Air.Tutorials.CampaignVisible=()=>airPopup!=null&&Game.Panel.Tutorials.Current==airPopup;
            campaign.Air.Tutorials.CampaignCanPresent=()=>!Game.Panel.Tutorials.HelpOpen&&Game.Session.FactionActive(Faction.Sky)&&Game.CanManage&&(Game.StartingFaction==Faction.Sky||campaign.Air.Preview.Active||Game.Construction.Selected!=null&&Game.Construction.Selected.Definition.Faction==Faction.Sky)&&(Game.Panel.Tutorials.Current==null||Game.Panel.Tutorials.Current==airPopup);
        }
        public void BeginTutorial(bool replay)
        {
            if(Game.StartingFaction==Faction.Army)army.Begin(replay);
            else {if(!replay)Game.Tutorial.FinishFaction();campaign.Air.Tutorials.BeginCampaign(replay);}
        }
        public void ShowTutorial(){if(Game.StartingFaction==Faction.Army)army.ShowCurrent();else campaign.Air.Tutorials.BeginCampaign(true);}
        public bool NextTutorial()
        {
            if(Game.StartingFaction!=Faction.Army)return true;
            bool result=army.Next();if(army.Completed&&!army.Replay)Game.Tutorial.FinishFaction();return result;
        }
        public void BackTutorial()=>army.Back();
        public void TutorialBuilt(PlacedStructure structure)
        {if(Game.StartingFaction==Faction.Army&&structure!=null&&structure.Definition.Faction==Faction.Army)army.OnBuilt();}
        void ShowArmy()
        {
            if(!army.Visible)return;
            var popup=Game.Panel.Tutorials.ShowForGame("CommanderMode");
            popup.Present(army.Title,army.Instructions,army.RequiresBuild?"Choose a defense":army.StepIndex==4?"Finish tutorial":"Next",
                ()=>{if(army.RequiresBuild){Game.Panel.Tutorials.Close();Game.Panel.ShowPhysicalPanel();}else NextTutorial();},
                army.StepIndex>0?"Back":null,army.StepIndex>0?(Action)BackTutorial:null,"Hide instructions",()=>{army.Hide();Game.Panel.Tutorials.Close();});
            popup.ExpandLesson();Game.Panel.Theme?.ApplyTo(popup.transform);
        }
        void PresentAir(string title,string body,string primary,Action next,string secondary,Action close)
        {
            if(Game.Panel.Tutorials.HelpOpen)return;
            var popup=Game.Panel.Tutorials.Show("CommanderMode");if(popup==null)return;
            airPopup=popup;popup.Present(title,body,primary,next,null,null,secondary,close);
            // Keep the native multi-paragraph lessons readable in the shared popup skin.
            popup.ExpandLesson();Game.Panel.Theme?.ApplyTo(popup.transform);
        }
        public void ShowHelp()
        {
            if(Game.StartingFaction==Faction.Army)
            {
                string[] titles={"Controls and views","Place your first defense","Cover the other road","Managing defenses","Waves and regions"};
                // Read the original five lessons without changing the active tutorial task.
                var body=Enumerable.Range(0,5).Select(ArmyOnboarding.InstructionsAt).ToArray();
                Game.Panel.Tutorials.ShowHelp(titles,body);
            }
            else
            {
                var tips=AirTutorials.Tips.Values.ToArray();Game.Panel.Tutorials.ShowHelp(tips.Select(t=>t.Title).ToArray(),tips.Select(t=>t.Body).ToArray());
            }
        }
    }
}
