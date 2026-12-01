using TMPro;
using TowerDefence.Navy;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class AchievementNotification : MonoBehaviour
    {
        public TMP_Text Label;
        float expires;
        public void Show(NavyAchievementDefinition entry,Camera viewer,int number)
        {
            var forward=Vector3.ProjectOnPlane(viewer.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            transform.SetPositionAndRotation(viewer.transform.position+forward*2.3f+Vector3.up*1.2f,Quaternion.LookRotation(forward));
            Label.text=$"ACHIEVEMENT UNLOCKED\n<b>{entry.Title}</b>\n+{entry.Exp} EXP   +{entry.UpgradePoints} Upgrade Points";
            NavyEffectPool.Instance?.Play(NavyEffectId.AchievementUnlocked,transform.position,scale:.12f);
            expires=Time.unscaledTime+4; // A world-anchored toast; never follows the player's face.
        }
        void Update(){if(expires>0&&Time.unscaledTime>=expires)Destroy(gameObject);}
    }
}
