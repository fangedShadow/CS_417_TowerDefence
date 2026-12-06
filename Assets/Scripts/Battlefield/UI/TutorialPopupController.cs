using System;
using System.Collections;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.Battlefield
{
    public sealed class TutorialPopupController : MonoBehaviour
    {
        public Transform PopupAnchor;
        public Camera Viewer;
        [Range(1.5f,2)] public float OpenDistance=1.85f;
        public PopupView[] PopupPrefabs = Array.Empty<PopupView>();
        private PopupView current;
        private Coroutine startupAlignment;
        private readonly HashSet<string> seen = new HashSet<string>();
        private int helpIndex;
        private PopupView suspended;
        private bool managedBeforeHelp;
        public bool HelpOpen {get;private set;}
        public PopupView Current => current;
        public bool ManagedByGame { get; private set; }
        public void MarkSeen(string id)=>seen.Add(id);
        public PopupView ShowForGame(string id)
        { ManagedByGame=true;return Create(id); }
        public void ReleaseGameControl(){ManagedByGame=false;Close();}
        public void ShowNextTopic()
        {
            var panel=GetComponent<GamePanelController>();
            if(panel!=null&&panel.Session.PrimaryFaction!=TowerDefence.Shared.Faction.Navy&&panel.Session.FactionLessons!=null){panel.Session.FactionLessons.ShowHelp();return;}
            var definitions=new List<TutorialDefinition>();foreach(var prefab in PopupPrefabs)if(prefab.Definition!=null&&prefab.Definition.Id!="ChooseFaction")definitions.Add(prefab.Definition);
            ShowHelp(definitions.ConvertAll(d=>d.Title).ToArray(),definitions.ConvertAll(d=>string.Join("\n",d.Pages)).ToArray());
        }
        public void ShowHelp(string[] titles,string[] bodies)
        {
            if(HelpOpen||titles.Length==0)return;
            var previous=current;bool managed=ManagedByGame;current=null;
            var view=Create("CommanderMode");if(view==null){current=previous;return;}
            suspended=previous;if(suspended!=null)suspended.gameObject.SetActive(false);
            managedBeforeHelp=managed;ManagedByGame=true;HelpOpen=true;int page=0;
            void Draw(){view.Present("Help — "+titles[page],bodies[page],page+1<titles.Length?"Next tip":"Done",()=>{if(page+1<titles.Length){page++;Draw();}else EndHelp();},page>0?"Previous":null,page>0?(Action)(()=>{page--;Draw();}):null,"Close help",EndHelp);view.ExpandLesson();if(view.Progress!=null)view.Progress.text=(page+1)+" / "+titles.Length;GetComponent<GamePanelController>()?.Theme?.ApplyTo(view.transform);}
            Draw();
        }
        private void EndHelp()
        {
            if(current!=null){current.gameObject.SetActive(false);Destroy(current.gameObject);}
            current=suspended;suspended=null;HelpOpen=false;ManagedByGame=managedBeforeHelp;if(current!=null)current.gameObject.SetActive(true);
        }
        public PopupView Show(string id)
        { if(ManagedByGame)return null;return Create(id); }
        private PopupView Create(string id)
        {
            foreach (var prefab in PopupPrefabs)
            {
                if (prefab.Definition == null || prefab.Definition.Id != id) continue;
                Close();
                PositionForViewer();
                current = Instantiate(prefab, PopupAnchor, false); current.Bind(this);GetComponent<GamePanelController>()?.Theme?.ApplyTo(current.transform);return current;
            }
            return null;
        }
        private void PositionForViewer()
        {
            if(Viewer==null)return;
            var forward=Viewer.transform.forward;var eye=Viewer.transform.position;
            var origin=Viewer.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            if(origin!=null&&eye.y<origin.transform.position.y+.7f)eye.y=origin.transform.position.y+1.7f;
            PopupAnchor.SetPositionAndRotation(eye+forward*OpenDistance,Quaternion.LookRotation(forward));
        }
        public void FaceInitialSelectionWhenTracked()
        {
            if(startupAlignment!=null)StopCoroutine(startupAlignment);
            if(current!=null)startupAlignment=StartCoroutine(AlignInitialSelection(current));
        }
        private IEnumerator AlignInitialSelection(PopupView selection)
        {
            // Quest tracking can arrive after Start. Wait without moving the tracked camera
            // or continuously attaching the world-space popup to the player's head.
            bool headset=Application.platform==RuntimePlatform.Android||XRSettings.isDeviceActive||InputSystem.devices.Any(d=>d is XRHMD);
            if(headset)while(current==selection&&!InputSystem.devices.OfType<XRHMD>().Any(h=>h.isTracked.isPressed&&
                (h.trackingState.ReadValue()&(int)InputTrackingState.Rotation)!=0))yield return null;
            // Allow the tracked pose driver to apply the first valid pose.
            yield return null;yield return null;
            if(current==selection&&selection!=null)PositionForViewer();
            startupAlignment=null;
        }
        public bool ShowOnce(string id)
        {
            if (seen.Contains(id)) return false;
            if (Show(id) == null) return false;
            seen.Add(id); return true;
        }
        public void Close()
        {
            if(startupAlignment!=null){StopCoroutine(startupAlignment);startupAlignment=null;}
            if(suspended!=null){Destroy(suspended.gameObject);suspended=null;}HelpOpen=false;
            if (current != null) { current.gameObject.SetActive(false); Destroy(current.gameObject); }
            current = null;
        }
    }
}
