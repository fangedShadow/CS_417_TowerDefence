using TMPro;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class AchievementBoardView : MonoBehaviour
    {
        public TMP_Text Heading;
        public TMP_Text[] Rows;
        NavyAchievements achievements;
        public void Bind(NavyAchievements source)
        {if(achievements!=null)achievements.Changed-=Refresh;achievements=source;if(source!=null)source.Changed+=Refresh;Refresh();}
        public void Refresh()
        {
            if(achievements==null)return;
            Heading.text=$"ACHIEVEMENTS  {achievements.CompletedCount} / {achievements.Entries.Count}";
            for(int i=0;i<Rows.Length&&i<achievements.Entries.Count;i++)
            {
                var entry=achievements.Entries[i];bool done=achievements.Completed(i);
                Rows[i].text=$"<b>{entry.Title}</b>  {(!entry.Assigned?"LOCKED":done?"COMPLETE":achievements.Progress(i)+" / "+entry.Target)}\n{entry.Description}"+(entry.Assigned?$"\n+{entry.Exp} EXP  |  +{entry.UpgradePoints} Upgrade Points":"");
                Rows[i].color=!entry.Assigned?new Color(.6f,.68f,.73f):done?new Color(.5f,1,.8f):new Color(.86f,.94f,1);
            }
        }
        void OnDestroy(){if(achievements!=null)achievements.Changed-=Refresh;}
    }
}
