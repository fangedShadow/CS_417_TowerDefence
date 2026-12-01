using System.Collections.Generic;
using TowerDefence.Navy;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class NavyPickupManager : MonoBehaviour
    {
        public PlayableNavyGame Game;
        public Camera Viewer;
        public ResourcePickup CoinPrefab,ExpPrefab;
        [Range(2,6)] public float DropRadius=4;
        public float SelectReach=5,CollectRadius=1.05f;
        [Min(2)] public int MaximumPickups=48;
        readonly List<ResourcePickup> active=new List<ResourcePickup>();
        sealed class Pending
        {public PickupResource Kind;public int Amount;public IPlayerResources Recipient;public Vector3 Anchor;public float Radius;}
        readonly List<Pending> pending=new List<Pending>();
        float nextPending;
        public IReadOnlyList<ResourcePickup> Active=>active;
        public int PendingCount=>pending.Count;
        public bool CanCollect=>isActiveAndEnabled&&Game!=null&&Game.CanManage&&Viewer!=null;
        public event System.Action<ResourcePickup> PickupCollected;
        void Update()
        {
            if(!CanCollect)return;
            for(int i=active.Count-1;i>=0;i--)
            {
                var pickup=active[i];if(pickup==null){active.RemoveAt(i);continue;}
                if(Vector3.Distance(Viewer.transform.position,pickup.transform.position)<=CollectRadius)pickup.TryCollect();
            }
            if(Game.Session.ProductionActive&&active.Count<MaximumPickups&&pending.Count>0&&Time.time>=nextPending)
            {nextPending=Time.time+.5f;var p=pending[0];pending.RemoveAt(0);Spawn(p.Kind,p.Amount,p.Recipient,p.Anchor,p.Radius);}
        }
        public void SpawnProduction(TowerRuntime source,IPlayerResources recipient,int money,int exp)
        {
            if(source==null||source.Kind!=TowerKind.Resource||source.GetComponent<OilExtractor>()==null||!Game.Session.ProductionActive)return;
            Spawn(PickupResource.Money,money,recipient,source.transform.position,DropRadius);
            Spawn(PickupResource.Exp,exp,recipient,source.transform.position,DropRadius);
        }
        void Spawn(PickupResource kind,int amount,IPlayerResources recipient,Vector3 anchor,float radius)
        {
            if(amount<=0||recipient==null)return;
            active.RemoveAll(p=>p==null);
            // Combine only rewards from this same building; capped populations never move income to another producer.
            if(active.Count>=MaximumPickups)
            {
                foreach(var p in active)if(p.Resource==kind&&ReferenceEquals(p.Recipient,recipient)&&(p.SpawnAnchor-anchor).sqrMagnitude<.01f)
                {p.AddAmount(amount);return;}
                Enqueue(kind,amount,recipient,anchor,radius);return;
            }
            var prefab=kind==PickupResource.Money?CoinPrefab:ExpPrefab;if(prefab==null)return;
            Vector3 point=default;bool found=false;
            for(int attempt=0;attempt<40;attempt++)
            {
                float angle=Random.Range(0,Mathf.PI*2),r=Mathf.Sqrt(Random.Range(4,radius*radius));
                var candidate=anchor+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r);
                if(!Physics.Raycast(new Vector3(candidate.x,20,candidate.z),Vector3.down,out var ground,40,~(1<<2|1<<5|1<<8),QueryTriggerInteraction.Ignore)||ground.normal.y<.8f||Mathf.Abs(ground.point.y)>1.4f)continue;
                point=ground.point+Vector3.up*.95f;
                if(Physics.CheckSphere(point,.3f,~(1<<2|1<<5|1<<8|1<<9),QueryTriggerInteraction.Ignore))continue;
                found=true;break;
            }
            if(!found)
            {
                // Keep an existing local reward when all nearby spaces are occupied.
                foreach(var p in active)if(p.Resource==kind&&ReferenceEquals(p.Recipient,recipient)&&(p.SpawnAnchor-anchor).sqrMagnitude<.01f){p.AddAmount(amount);return;}
                Enqueue(kind,amount,recipient,anchor,radius);return;
            }
            var pickup=Instantiate(prefab,point,Quaternion.identity,transform);
            pickup.Bind(this,recipient,amount,anchor);active.Add(pickup);
        }
        void Enqueue(PickupResource kind,int amount,IPlayerResources recipient,Vector3 anchor,float radius)
        {
            foreach(var p in pending)if(p.Kind==kind&&ReferenceEquals(p.Recipient,recipient)&&(p.Anchor-anchor).sqrMagnitude<.01f)
            {p.Amount=(int)System.Math.Min(int.MaxValue,(long)p.Amount+amount);return;}
            pending.Add(new Pending{Kind=kind,Amount=amount,Recipient=recipient,Anchor=anchor,Radius=radius});
        }
        internal void Collected(ResourcePickup pickup)
        {
            active.Remove(pickup);
            NavyEffectPool.Instance?.Play(pickup.Resource==PickupResource.Money?NavyEffectId.CoinCollected:NavyEffectId.ExpCollected,pickup.transform.position,scale:.3f);
            PickupCollected?.Invoke(pickup);
        }
        public void Clear()
        {foreach(var p in active)if(p!=null)Destroy(p.gameObject);active.Clear();pending.Clear();}
    }
}
