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
            Heading.text=$"NAVY ACHIEVEMENTS  {achievements.CompletedCount} / {achievements.Catalog.Entries.Length}";
            for(int i=0;i<Rows.Length&&i<achievements.Catalog.Entries.Length;i++)
            {
                var entry=achievements.Catalog.Entries[i];bool done=achievements.Completed(i);
                Rows[i].text=$"<b>{entry.Title}</b>  {(done?"COMPLETE":achievements.Progress(i)+" / "+entry.Target)}\n{entry.Description}\n+{entry.Exp} EXP  |  +{entry.UpgradePoints} Upgrade Points";
                Rows[i].color=done?new Color(.5f,1,.8f):new Color(.86f,.94f,1);
            }
        }
        void OnDestroy(){if(achievements!=null)achievements.Changed-=Refresh;}
    }
}
