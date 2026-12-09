using System.Collections.Generic;
using TMPro;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.UI;
using Unity.XR.CoreUtils;

namespace TowerDefence.Battlefield
{
    public sealed class SettingsBoardView : MonoBehaviour
    {
        public GamePanelController Panel;
        public Slider CombatVolume,AlertVolume,SeatedHeight,TextSize;
        public Button Contrast,PlainFont,Recenter,Restart,Quit;
        public TMP_FontAsset DefaultFont,SimpleFont;
        readonly Dictionary<TMP_Text,(float size,float min,float max,TMP_FontAsset font,bool rich,Color color)> texts=new Dictionary<TMP_Text,(float,float,float,TMP_FontAsset,bool,Color)>();
        readonly Dictionary<Image,Color> backgrounds=new Dictionary<Image,Color>();
        XROrigin origin;
        float originalHeight;
        bool initialized;
        public bool HighContrast {get;private set;}
        public bool SimpleText {get;private set;}
        public void Initialize()
        {
            if(initialized)return;initialized=true;
            origin=Panel.Interaction.PhysicalCamera.GetComponentInParent<XROrigin>();
            if(origin!=null)originalHeight=origin.CameraYOffset;
            CombatVolume.SetValueWithoutNotify(SharedAudioVolume.Combat);AlertVolume.SetValueWithoutNotify(SharedAudioVolume.Alerts);
            CombatVolume.onValueChanged.AddListener(v=>SharedAudioVolume.Set(false,v));AlertVolume.onValueChanged.AddListener(v=>SharedAudioVolume.Set(true,v));
            SeatedHeight.SetValueWithoutNotify(PlayerPrefs.GetFloat("Game.Height",PlayerPrefs.GetFloat("Army.Height",0)));SeatedHeight.onValueChanged.AddListener(SetHeight);SetHeight(SeatedHeight.value);
            TextSize.SetValueWithoutNotify(PlayerPrefs.GetFloat("Game.TextScale",1));TextSize.onValueChanged.AddListener(SetTextScale);
            HighContrast=PlayerPrefs.GetInt("Game.Contrast",PlayerPrefs.GetInt("Army.Contrast",0))!=0;
            SimpleText=PlayerPrefs.GetInt("Game.SimpleText",PlayerPrefs.GetInt("Army.SimpleText",0))!=0;
            Contrast.onClick.AddListener(()=>SetContrast(!HighContrast));PlainFont.onClick.AddListener(()=>SetPlainFont(!SimpleText));
            Recenter.onClick.AddListener(()=>{Panel.PositionNearPlayer();Panel.PlayToggleSound();});
            Restart.onClick.AddListener(()=>Confirm("Restart game?","• Begin again at faction selection.\n• This run's progress will reset.",()=>Panel.Session.Game.Restart()));
            Quit.onClick.AddListener(()=>Confirm("Quit game?","Leave this game and return to the headset home.",Application.Quit));
            RefreshStyle();
        }
        void Start()=>Initialize();
        void Confirm(string title,string body,UnityEngine.Events.UnityAction action)
        {
            var popup=Panel.Tutorials.ShowForGame("SellTower");
            popup.Present(title,body,"Confirm",()=>{Panel.Tutorials.ReleaseGameControl();action();},null,null,"Cancel",Panel.Tutorials.ReleaseGameControl);
        }
        public void SetHeight(float offset)
        {
            offset=Mathf.Clamp(offset,-.6f,.6f);PlayerPrefs.SetFloat("Game.Height",offset);
            // Change the tracking floor offset, leaving the grounded rig/capsule in place.
            if(origin!=null){origin.CameraYOffset=originalHeight+offset;if(origin.CurrentTrackingOriginMode==UnityEngine.XR.TrackingOriginModeFlags.Floor&&origin.CameraFloorOffsetObject!=null)
                origin.CameraFloorOffsetObject.transform.localPosition=Vector3.up*offset;}
        }
        public void SetContrast(bool value){HighContrast=value;PlayerPrefs.SetInt("Game.Contrast",value?1:0);RefreshStyle();}
        public void SetPlainFont(bool value){SimpleText=value;PlayerPrefs.SetInt("Game.SimpleText",value?1:0);RefreshStyle();}
        public void SetTextScale(float value){TextSize.SetValueWithoutNotify(Mathf.Clamp(value,1,1.22f));PlayerPrefs.SetFloat("Game.TextScale",TextSize.value);RefreshStyle();}
        public void RefreshStyle()
        {
            if(Panel==null)return;
            foreach(var text in Panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if(!texts.TryGetValue(text,out var original)){original=(text.fontSize,text.fontSizeMin,text.fontSizeMax,text.font,text.richText,text.color);texts[text]=original;}
                text.fontSize=original.size*TextSize.value;text.fontSizeMin=original.min*TextSize.value;text.fontSizeMax=original.max*TextSize.value;
                text.font=SimpleText&&SimpleFont!=null?SimpleFont:original.font;text.richText=original.rich;

            }
            foreach(var image in Panel.GetComponentsInChildren<Image>(true))
            {
                // Keep faction cards, map textures and semantic valid/error colors intact.
                if(image.GetComponent<Selectable>()!=null||image.sprite!=null||image.transform.IsChildOf(Panel.Tutorials.transform)&&image.GetComponentInParent<FactionSelectionView>()!=null)continue;
                if(!backgrounds.TryGetValue(image,out var original)){original=image.color;backgrounds[image]=original;}
                if(original.a>.7f&&original.r<.3f&&original.g<.3f&&original.b<.4f)image.color=HighContrast?new Color(.015f,.02f,.025f,original.a):original;
            }
            Contrast.GetComponentInChildren<TMP_Text>().text="High contrast: "+(HighContrast?"On":"Off");
            PlainFont.GetComponentInChildren<TMP_Text>().text="Plain font: "+(SimpleText?"On":"Off");
        }
    }
}
