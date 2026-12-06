using System.Collections.Generic;
using System.Linq;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class NavyOnboarding : MonoBehaviour
    {
        public PlayableNavyGame Game;
        public int StepIndex {get;private set;}
        public bool Completed {get;private set;}
        public bool Replay {get;private set;}
        readonly HashSet<int> accomplished=new HashSet<int>();
        public void Begin(bool replay=false)
        {
            if(Game.StartingFaction!=Faction.Navy&&Game.Session.FactionLessons!=null){Replay=replay;if(!replay)Completed=false;Game.Session.FactionLessons.BeginTutorial(replay);return;}
            Replay=replay;StepIndex=0;if(!replay){Completed=false;accomplished.Clear();}ShowCurrent();
        }
        public void ShowCurrent()
        {
            if(Game.StartingFaction!=Faction.Navy&&Game.Session.FactionLessons!=null){Game.Session.FactionLessons.ShowTutorial();return;}
            var steps=Game.Settings.Tutorial;if(steps.Length==0){Finish();return;}
            var step=steps[StepIndex];
            if(Game.StartingFaction!=Faction.Navy&&step.Task==TutorialTask.Foundation){accomplished.Add(StepIndex);Next();return;}
            var popup=Game.Panel.Tutorials.ShowForGame(step.PopupId);
            if(popup==null)return;
            Game.Panel.Tutorials.MarkSeen(step.PopupId);
            bool task=step.Task!=TutorialTask.Explanation&&!Replay&&!accomplished.Contains(StepIndex);
            string title=step.Title,instructions=step.Instructions;
            if(Game.StartingFaction!=Faction.Navy&&step.Task==TutorialTask.Turret)
            {title="Build your first defense";instructions=Game.StartingFaction==Faction.Army?"• Choose Bunker and aim at free Army land.\n• Trigger: build. Grip: cancel.":"• Choose Gunship and aim at free Air Force land.\n• The preview rises to the flight layer. Trigger: build.";}
            if(step.PopupId=="RankExplanation"){title="Ranks and tower tiers";instructions="• EXP raises your faction rank.\n• Higher ranks and EXP unlock tower tiers.\n• Spend Upgrade Points in Global Upgrades.";}
            popup.Present(title,
                instructions+(task?"\n\nBuild it to continue.":""),
                task?step.Task==TutorialTask.Foundation?"Choose foundation":"Choose turret":StepIndex==steps.Length-1?"Finish tutorial":"Next",
                ()=>{if(task)ChooseConstruction(step.Task);else Next();},
                StepIndex>0?"Back":null,StepIndex>0?(System.Action)Back:null,"Hide",()=>Game.Panel.Tutorials.Close());
            if(popup.Progress!=null)popup.Progress.text=$"{StepIndex+1} / {steps.Length}";Game.Refresh();
        }
        void ChooseConstruction(TutorialTask task)
        {
            var kind=task==TutorialTask.Foundation?TowerKind.Foundation:TowerKind.Turret;
            var entry=Game.Session.Catalog.FirstOrDefault(e=>e.Faction==Game.StartingFaction&&e.Kind==kind);
            Game.Panel.Tutorials.Close();if(entry!=null)Game.Panel.BeginConstruction(entry);
        }
        public bool Next()
        {
            if(Game.StartingFaction!=Faction.Navy&&Game.Session.FactionLessons!=null)return Game.Session.FactionLessons.NextTutorial();
            var step=Game.Settings.Tutorial[StepIndex];
            if(!Replay&&step.Task!=TutorialTask.Explanation&&!accomplished.Contains(StepIndex))return false;
            if(StepIndex+1>=Game.Settings.Tutorial.Length){Finish();return true;}
            StepIndex++;ShowCurrent();return true;
        }
        public void Back(){if(Game.StartingFaction!=Faction.Navy&&Game.Session.FactionLessons!=null){Game.Session.FactionLessons.BackTutorial();return;}if(StepIndex>0){StepIndex--;ShowCurrent();}}
        public void OnBuilt(PlacedStructure structure)
        {
            if(Game.StartingFaction!=Faction.Navy&&Game.Session.FactionLessons!=null){Game.Session.FactionLessons.TutorialBuilt(structure);return;}
            if(Completed||Replay||Game.State!=NavyGameState.Tutorial||structure==null)return;
            var task=Game.Settings.Tutorial[StepIndex].Task;
            if(task==TutorialTask.Foundation&&structure.Definition.IsFoundation||task==TutorialTask.Turret&&structure.Definition.Kind==TowerKind.Turret&&structure.Definition.Faction==Game.StartingFaction)
            {accomplished.Add(StepIndex);Next();}
        }
        public void FinishFaction(){Completed=true;Game.Panel.Tutorials.ReleaseGameControl();Game.FinishTutorial();Game.Refresh();}
        void Finish()
        {
            if(!Replay)Completed=true;Game.Panel.Tutorials.ReleaseGameControl();
            if(Game.State==NavyGameState.Tutorial)Game.FinishTutorial();Game.Refresh();
        }
    }
}
