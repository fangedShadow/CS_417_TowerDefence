using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // One place for every confirmation and warning the player gets. Each event combines several
    // modalities: particles, spatial audio, floating text, controller haptics and colour.
    public sealed class AirFeedback : MonoBehaviour
    {
        [Range(0, 1)] public float Volume = .8f;
        [Min(4)] public int Voices = 24;

        private static readonly Color Gold = new Color(1f, .85f, .25f);
        private static readonly Color Spend = new Color(1f, .6f, .25f);
        private static readonly Color Good = new Color(.45f, 1f, .6f);
        private static readonly Color Bad = new Color(1f, .4f, .35f);
        private static readonly Color Info = new Color(.55f, .85f, 1f);

        public System.Action<AirSound,Vector3> CampaignUiSound;
        private AirGame game;
        private Transform textRoot, effectRoot;
        private readonly List<AudioSource> voices = new List<AudioSource>();
        private readonly Dictionary<AirSound, float> lastPlayed = new Dictionary<AirSound, float>();
        private int nextVoice;

        private void Awake()
        {
            game = GetComponent<AirGame>();
            textRoot = new GameObject("AirFloatingText").transform;
            textRoot.SetParent(transform, false);
            effectRoot = new GameObject("AirEffects").transform;
            effectRoot.SetParent(transform, false);
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("AirVoice" + i);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 4;
                source.maxDistance = 90;
                source.dopplerLevel = 0;
                voices.Add(source);
            }
        }

        // ---------- Building blocks ----------
        public void Sound(AirSound sound, Vector3 position, float volume = 1, bool spatial = true, float minInterval = .04f)
        {
            if(game.SharedCampaign&&(sound==AirSound.Click||sound==AirSound.Error)){CampaignUiSound?.Invoke(sound,position);return;}
            if(game.SharedCampaign&&(sound==AirSound.Build||sound==AirSound.Upgrade||sound==AirSound.Repair||sound==AirSound.Sell||sound==AirSound.Unlock||sound==AirSound.WaveClear))return;
            if (lastPlayed.TryGetValue(sound, out float last) && Time.unscaledTime - last < minInterval) return;
            lastPlayed[sound] = Time.unscaledTime;
            var source = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Count;
            source.transform.position = spatial ? position : ViewerPosition;
            source.spatialBlend = spatial ? 1 : 0;
            source.pitch = Random.Range(.94f, 1.06f);
            source.clip = AirSynth.Get(sound);
            TowerDefence.Shared.SharedAudioVolume.Apply(source,!spatial,Volume * volume);
            source.Play();
        }

        public void Effect(GameObject prefab, Vector3 position, float scale = 1)
        {
            if (prefab == null) return;
            var instance = Instantiate(prefab, position, Quaternion.identity, effectRoot);
            instance.transform.localScale = Vector3.one * scale;
            Destroy(instance, 4);
        }

        public void Text(string message, Vector3 position, Color color, float size = 1, float lifetime = 1.6f) =>
            AirFloatingText.Spawn(textRoot, message, position, color, size, lifetime);

        private static Vector3 ViewerPosition => Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        private static Vector3 InFrontOfViewer(float distance, float up = 0)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.up * 2;
            var forward = cam.transform.forward; forward.y = 0;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            return cam.transform.position + forward.normalized * distance + Vector3.up * up;
        }

        private Vector3 ErrorPoint(Vector3? where)
        {
            if (where.HasValue) return where.Value + Vector3.up * .6f;
            if (game.Input != null && game.Input.HasPointer) return game.Input.PointerPoint + Vector3.up * .4f;
            return InFrontOfViewer(2.2f, .1f);
        }

        // ---------- Player actions ----------
        public void Error(string message, Vector3? where = null)
        {
            Text(message, ErrorPoint(where), Bad, 1, 2.4f);
            Sound(AirSound.Error, ViewerPosition, .9f, false, .15f);
            AirHaptics.Pulse(true, .6f, .12f);
        }

        public void Confirm(string message, Vector3 where)
        {
            Text(message, where + Vector3.up * 1.2f, Good);
            Sound(AirSound.Click, where, 1, false);
            AirHaptics.Pulse(true, .25f, .05f);
        }

        public void Click()
        {
            Sound(AirSound.Click, ViewerPosition, .8f, false);
            AirHaptics.Pulse(true, .15f, .03f);
        }

        public void Built(AirTower tower, int cost)
        {
            var p = tower.transform.position;
            Effect(game.Config.BuildEffect, p, 1.2f);
            Sound(AirSound.Build, p, 1);
            Text("Built " + tower.Type.DisplayName, p + Vector3.up * 2.4f, Good);
            Text("-$" + cost, p + Vector3.up * 1.6f, Spend, .8f);
            AirHaptics.Pulse(true, .45f, .1f);
        }

        public void UpgradedTower(AirTower tower, int cost)
        {
            var p = tower.transform.position;
            Effect(game.Config.BuildEffect, p, 1.6f);
            Sound(AirSound.Upgrade, p, 1);
            Text(tower.Type.DisplayName + " -> Level " + tower.Level, p + Vector3.up * 2.6f, Info, 1.1f);
            Text("-$" + cost, p + Vector3.up * 1.8f, Spend, .8f);
            AirHaptics.Pulse(true, .55f, .15f);
        }

        public void RepairedTower(AirTower tower, int cost)
        {
            var p = tower.transform.position;
            Effect(game.Config.RepairEffect, p, 1.2f);
            Sound(AirSound.Repair, p, 1);
            Text("Repaired", p + Vector3.up * 2.4f, Good);
            Text("-$" + cost, p + Vector3.up * 1.6f, Spend, .8f);
            AirHaptics.Pulse(true, .35f, .12f);
        }

        public void SoldTower(AirTower tower, int value)
        {
            var p = tower.transform.position;
            Effect(game.Config.CoinEffect, p, 1.4f);
            Sound(AirSound.Sell, p, 1);
            Text("Sold +$" + value, p + Vector3.up * 2f, Gold, 1.1f);
            AirHaptics.Pulse(true, .4f, .1f);
        }

        public void Unlocked(AirTowerType type)
        {
            Text("NEW STRUCTURE UNLOCKED\n" + type.DisplayName, InFrontOfViewer(5, 1.2f), type.AccentColor, 1.3f, 3.2f);
            Sound(AirSound.Unlock, ViewerPosition, 1, false);
            AirHaptics.Both(.5f, .2f);
        }

        // ---------- Combat ----------
        public void Muzzle(Vector3 position, AirSound sound)
        {
            Effect(game.Config.MuzzleEffect, position, .7f);
            Sound(sound, position, .55f, true, sound == AirSound.GunshipShot ? .07f : .05f);
        }

        public void EnemyHit(Vector3 point, bool pierced)
        {
            Effect(game.Config.SparkEffect, point, pierced ? .9f : .7f);
            Sound(AirSound.Hit, point, .5f, true, .05f);
        }

        public void EnemyShot(Vector3 position) => Sound(AirSound.EnemyShot, position, .45f, true, .08f);
        public void EnemyMissileLaunch(Vector3 position) => Sound(AirSound.EnemyMissile, position, .6f, true, .12f);

        public void Explosion(Vector3 center, float radius, bool burning)
        {
            Effect(game.Config.ExplosionEffect, center, Mathf.Clamp(radius / 2.5f, .5f, 2.5f));
            if (burning) Effect(game.Config.SparkEffect, center, 1.4f);
            Sound(AirSound.Explosion, center, .8f, true, .06f);
        }

        public void ShieldHit(Vector3 point)
        {
            Effect(game.Config.ShieldEffect, point, .8f);
            Sound(AirSound.ShieldHit, point, .5f, true, .08f);
        }

        public void TowerHit(AirTower tower, Vector3 point)
        {
            Effect(game.Config.SparkEffect, point, .8f);
            Sound(AirSound.Hit, point, .7f, true, .06f);
            if (game.Build.Selected == tower) AirHaptics.Pulse(false, .3f, .05f);
        }

        public void Intercepted(Vector3 point)
        {
            Effect(game.Config.ShieldEffect, point, 1.1f);
            Sound(AirSound.Interceptor, point, .6f, true, .06f);
            Text("Intercepted", point + Vector3.up * .8f, Info, .6f, 1);
        }

        public void EmpPulse(Vector3 center, float radius)
        {
            Effect(game.Config.PulseEffect, center, radius / 5f);
            Sound(AirSound.EmpPulse, center, .7f, true, .3f);
        }

        public void EnemyDestroyed(AirEnemy enemy, int money, int exp)
        {
            var p = enemy.AimPoint;
            bool big = enemy.Kind == AirEnemyKind.SkyFortress || enemy.Kind == AirEnemyKind.HeavyBomber;
            Effect(big ? game.Config.BigExplosionEffect : game.Config.ExplosionEffect, p, big ? 1.6f : 1f);
            Effect(game.Config.CoinEffect, p, .7f);
            Sound(big ? AirSound.BigExplosion : AirSound.Explosion, p, 1, true, .05f);
            if(!game.SharedCampaign)Sound(AirSound.Coin, p, .5f, true, .08f);
            Text("+$" + money + "  +" + exp + " EXP", p + Vector3.up * .8f, Gold, big ? 1.3f : .8f, 1.3f);
            if (big) AirHaptics.Both(.6f, .25f);
        }

        public void TowerDestroyed(AirTower tower)
        {
            var p = tower.transform.position;
            Effect(game.Config.BigExplosionEffect, p, 1.3f);
            Sound(AirSound.BigExplosion, p, 1);
            Text(tower.DisplayName + " destroyed!", p + Vector3.up * 2.4f, Bad, 1.1f, 2.4f);
            AirHaptics.Both(.7f, .3f);
        }

        public void BaseHit(Vector3 point, float damage)
        {
            Effect(game.Config.BigExplosionEffect, point, 1.4f);
            Sound(AirSound.BaseHit, point, 1);
            Sound(AirSound.Alarm, ViewerPosition, .35f, false, 3f);
            Text("HQ HIT -" + Mathf.RoundToInt(damage), point + Vector3.up * 3, Bad, 1.4f, 2);
            AirHaptics.Both(.8f, .35f);
        }

        // ---------- Waves and game state ----------
        public void WaveStarted(int wave)
        {
            Text("WAVE " + wave + " INCOMING", InFrontOfViewer(6, 1.5f), Bad, 1.5f, 2.5f);
            Sound(AirSound.WaveStart, ViewerPosition, 1, false);
            AirHaptics.Both(.4f, .25f);
        }

        public void WaveCleared(int wave, int money, int exp)
        {
            Text("WAVE " + wave + " CLEARED\n+$" + money + "  +" + exp + " EXP", InFrontOfViewer(6, 1.5f), Gold, 1.5f, 3);
            Sound(AirSound.WaveClear, ViewerPosition, 1, false);
            AirHaptics.Both(.35f, .2f);
        }

        public void GameOver(Vector3 basePoint)
        {
            Effect(game.Config.BigExplosionEffect, basePoint, 3);
            Sound(AirSound.BigExplosion, basePoint, 1);
            AirHaptics.Both(1, .6f);
        }
    }
}
