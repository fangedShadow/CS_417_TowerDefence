using System;
using UnityEngine;

namespace TowerDefence.Shared
{
    // Apply the same channels to authored Navy effects and teammate combat audio.
    public sealed class SharedAudioVolume : MonoBehaviour
    {
        public static float Combat => PlayerPrefs.GetFloat("Game.Combat",PlayerPrefs.GetFloat("Army.Combat",.8f));
        public static float Alerts => PlayerPrefs.GetFloat("Game.Alerts",PlayerPrefs.GetFloat("Army.Alerts",.8f));
        static event Action Changed;
        AudioSource source;
        bool alerts;
        float original;
        public static void Set(bool alerts,float value)
        {PlayerPrefs.SetFloat(alerts?"Game.Alerts":"Game.Combat",Mathf.Clamp01(value));Changed?.Invoke();}
        public static void Apply(AudioSource source,bool alerts,float volume)
        {
            if(source==null)return;
            var binding=source.GetComponent<SharedAudioVolume>()??source.gameObject.AddComponent<SharedAudioVolume>();
            binding.source=source;binding.alerts=alerts;binding.original=volume;binding.Refresh();
        }
        void OnEnable()=>Changed+=Refresh;
        void OnDisable()=>Changed-=Refresh;
        void Refresh(){if(source!=null)source.volume=original*(alerts?Alerts:Combat);}
    }
}
