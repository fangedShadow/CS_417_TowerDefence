using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.UI;
namespace TowerDefence.Battlefield
{
    public sealed class FactionPanelTheme : MonoBehaviour
    {
        public GamePanelController Panel;
        Faction ActiveFaction=>Panel.Session.PrimaryFaction;
        public Color Background=>Panel.SettingsBoard!=null&&Panel.SettingsBoard.HighContrast?new Color(.01f,.015f,.02f,.98f):ActiveFaction==Faction.Army?new Color(.055f,.085f,.055f,.98f):ActiveFaction==Faction.Sky?new Color(.06f,.09f,.14f,.98f):new Color(.02f,.10f,.14f,.98f);
        public Color Card=>ActiveFaction==Faction.Army?new Color(.16f,.24f,.14f):ActiveFaction==Faction.Sky?new Color(.11f,.16f,.23f):new Color(.08f,.25f,.31f);
        public Color Accent=>ActiveFaction==Faction.Army?new Color(.52f,.66f,.31f):ActiveFaction==Faction.Sky?new Color(.45f,.82f,1):new Color(.08f,.47f,.5f);
        public void Apply()
        {
            if(Panel==null)return;ApplyTo(Panel.transform);if(Panel.Hud!=null)ApplyTo(Panel.Hud.transform);
            Panel.NavyTab.targetGraphic.color=Panel.ConstructionTab.activeSelf?Accent:Card;Panel.UpgradeTab.targetGraphic.color=Panel.GlobalTab.activeSelf?Accent:Card;
            if(Panel.SettingsTab!=null)Panel.SettingsTab.targetGraphic.color=Panel.SettingsOpen?Accent:Card;
            if(Panel.AchievementTab!=null)Panel.AchievementTab.targetGraphic.color=Panel.AchievementsOpen?Accent:Card;
            if(Panel.RankProgress.fillRect!=null)Panel.RankProgress.fillRect.GetComponent<Image>().color=Accent;
        }
        public void ApplyTo(Transform root)
        {
            foreach(var image in root.GetComponentsInChildren<Image>(true))
            {
                if(image.GetComponentInParent<FactionSelectionView>()!=null)continue;
                var button=image.GetComponent<Button>();if(button!=null){image.color=Card;continue;}
                string name=image.name.ToLowerInvariant();
                if(image.gameObject==Panel.PanelContent||name.Contains("background")||name=="backdrop")image.color=Background;
            }
        }
    }
}
