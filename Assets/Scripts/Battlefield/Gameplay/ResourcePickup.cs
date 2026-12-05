using TMPro;
using TowerDefence.Shared;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public enum PickupResource { Money, Exp }
    public sealed class ResourcePickup : MonoBehaviour
    {
        public PickupResource Resource;
        public Transform Visual;
        public TMP_Text Label;
        public int Amount {get;private set;}
        public IPlayerResources Recipient {get;private set;}
        public NavyPickupManager Owner {get;private set;}
        public Vector3 SpawnAnchor {get;private set;}
        bool collected;
        float phase;
        Vector3 rest;
        public void Bind(NavyPickupManager owner,IPlayerResources recipient,int amount,Vector3 anchor)
        {
            Owner=owner;Recipient=recipient;SpawnAnchor=anchor;phase=Random.value*Mathf.PI*2;
            rest=Visual.localPosition;AddAmount(amount);
        }
        public void AddAmount(int amount)
        {Amount=(int)System.Math.Min(int.MaxValue,(long)Amount+Mathf.Max(0,amount));if(Label!=null)Label.text=$"+{Amount} {(Resource==PickupResource.Money?"MONEY":"EXP")}";}
        void Update()
        {
            if(Visual!=null){Visual.localPosition=rest+Vector3.up*(Mathf.Sin(Time.time*2+phase)*.07f);Visual.Rotate(0,55*Time.deltaTime,0,Space.Self);}
            if(Label!=null&&Owner!=null&&Owner.Viewer!=null)Label.transform.rotation=Quaternion.LookRotation(Label.transform.position-Owner.Viewer.transform.position);
        }
        public bool TryCollect()
        {
            if(collected||Owner==null||!Owner.CanCollect||Recipient==null||Amount<=0||
                Vector3.Distance(Owner.Viewer.transform.position,transform.position)>Owner.SelectReach)return false;
            collected=true;gameObject.SetActive(false);
            if(Resource==PickupResource.Money)Recipient.AddMoney(Amount);else Recipient.AddExp(Amount);
            Owner.Collected(this);Destroy(gameObject);return true;
        }
    }
}
