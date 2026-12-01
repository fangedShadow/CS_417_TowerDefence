using System;
using TMPro;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace TowerDefence.Battlefield
{
    // The same popup returns to its normal layout for tutorials, confirmations and game over.
    public sealed class FactionSelectionView : MonoBehaviour
    {
        public GameObject Cards;
        public Button Navy,Army,AirForce;
        public void Hide()
        {Cards.SetActive(false);GetComponent<PopupView>().Body.gameObject.SetActive(true);}
        public void Show(PlayableNavyGame game,bool unlock=false)
        {
            var popup=GetComponent<PopupView>();popup.Body.gameObject.SetActive(false);
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,650);
            popup.Next.gameObject.SetActive(false);popup.Back.gameObject.SetActive(false);popup.Close.gameObject.SetActive(false);
            Cards.SetActive(true);
            foreach(var item in new[]{(Faction.Navy,Navy,"NAVY","Ocean + Main Base","Naval defenses"),
                (Faction.Army,Army,"ARMY","Left + Centre Land","Ground defenses"),
                (Faction.Sky,AirForce,"AIR FORCE","Right + Centre Land","Aerial defenses")})
            {
                bool owned=game.Session.FactionActive(item.Item1);
                bool enabled=unlock?!owned:game.Regions.GameplayImplemented(item.Item1);
                string state=unlock?owned?"ALREADY OWNED":"UNLOCK REGION":enabled?"PLAY NAVY":"COMING SOON";
                string information=unlock&&item.Item1!=Faction.Navy?item.Item4+"\nTowers coming soon":item.Item4+"\n"+item.Item5;
                item.Item2.GetComponentInChildren<TMP_Text>().text=$"<size=30><b>{item.Item3}</b></size>\n\n{information}\n\n<b>{state}</b>";
                item.Item2.onClick.RemoveAllListeners();item.Item2.interactable=enabled;
                if(enabled)
                {
                    var faction=item.Item1;
                    item.Item2.onClick.AddListener(()=>{if(unlock)game.ChooseRegionUnlock(faction);else game.ChooseStartingFaction(faction);});
                }
            }
        }
    }
}
