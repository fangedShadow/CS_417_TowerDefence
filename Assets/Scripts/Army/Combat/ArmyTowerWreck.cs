using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Army
{
    [RequireComponent(typeof(TowerRuntime))]
    public sealed class ArmyTowerWreck : MonoBehaviour
    {
        private CombatHealth health;
        private Renderer[] renderers;
        private MaterialPropertyBlock[] original;
        private bool wrecked;
        private static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        private void Awake()
        {
            health=GetComponent<CombatHealth>();
            renderers=System.Array.FindAll(GetComponentsInChildren<Renderer>(),r=>r.GetComponentInParent<GroundEnemyHealthBar>()==null);
            original=new MaterialPropertyBlock[renderers.Length];
            for(int i=0;i<renderers.Length;i++) {original[i]=new MaterialPropertyBlock();renderers[i].GetPropertyBlock(original[i]);}
            health.Changed+=Refresh;
            Refresh();
        }
        private void Refresh()
        {
            bool next=!health.IsAlive;
            if(next==wrecked)return;
            wrecked=next;
            for(int i=0;i<renderers.Length;i++)
            {
                if(renderers[i]==null)continue;
                if(wrecked)
                {
                    var block=new MaterialPropertyBlock();renderers[i].GetPropertyBlock(block);
                    block.SetColor(BaseColor,new Color(.19f,.17f,.15f));renderers[i].SetPropertyBlock(block);
                }
                else renderers[i].SetPropertyBlock(original[i]);
            }
        }
        private void OnDestroy() {if(health!=null)health.Changed-=Refresh;}
    }
}
