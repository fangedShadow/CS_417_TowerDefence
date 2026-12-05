using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    public enum AirSound
    {
        GunshipShot, MissileLaunch, Interceptor, EnemyShot, EnemyMissile, Explosion, BigExplosion, Hit, ShieldHit,
        Coin, Spend, Build, Upgrade, Repair, Sell, Error, Click, WaveStart, WaveClear, BaseHit, Unlock, EmpPulse, Alarm
    }

    // Generates every air-faction sound effect procedurally at startup, so the faction
    // ships with audio without any imported sound files.
    public static class AirSynth
    {
        private const int Rate = 44100;
        private static readonly Dictionary<AirSound, AudioClip> Clips = new Dictionary<AirSound, AudioClip>();
        private static readonly System.Random noise = new System.Random(7);
        private static readonly float[] BuildNotes = { 523f, 659f, 784f, 1047f };
        private static readonly float[] UpgradeNotes = { 392f, 523f, 659f, 784f, 1047f, 1319f };
        private static readonly float[] UnlockNotes = { 659f, 784f, 988f, 1319f };

        public static AudioClip Get(AirSound sound)
        {
            if (!Clips.TryGetValue(sound, out var clip) || clip == null)
            {
                clip = Make(sound);
                Clips[sound] = clip;
            }
            return clip;
        }

        private delegate float Wave(float t, float duration);

        private static AudioClip Make(AirSound sound)
        {
            switch (sound)
            {
                case AirSound.GunshipShot: return Clip(sound, .09f, (t, d) => (Square(t, Mathf.Lerp(900, 300, t / d)) * .5f + Noise() * .5f) * Decay(t, d, 6) * .5f);
                case AirSound.MissileLaunch: return Clip(sound, .45f, (t, d) => (Noise() * .7f + Saw(t, Mathf.Lerp(200, 700, t / d)) * .3f) * Envelope(t, d, .03f) * .45f);
                case AirSound.Interceptor: return Clip(sound, .18f, (t, d) => Sine(t, Mathf.Lerp(1500, 3000, t / d)) * Decay(t, d, 4) * .35f);
                case AirSound.EnemyShot: return Clip(sound, .08f, (t, d) => (Square(t, Mathf.Lerp(500, 180, t / d)) * .4f + Noise() * .6f) * Decay(t, d, 5) * .35f);
                case AirSound.EnemyMissile: return Clip(sound, .35f, (t, d) => (Noise() * .6f + Sine(t, Mathf.Lerp(600, 250, t / d)) * .4f) * Envelope(t, d, .02f) * .35f);
                case AirSound.Explosion: return Clip(sound, .6f, (t, d) => (Noise() * .8f + Sine(t, 60) * .4f) * Decay(t, d, 5) * .7f);
                case AirSound.BigExplosion: return Clip(sound, 1.4f, (t, d) => (Noise() * .8f + Sine(t, 40) * .6f) * Decay(t, d, 3.5f) * .9f);
                case AirSound.Hit: return Clip(sound, .05f, (t, d) => Noise() * Decay(t, d, 8) * .35f);
                case AirSound.ShieldHit: return Clip(sound, .18f, (t, d) => (Sine(t, 1200) + Sine(t, 1830) * .5f) * Decay(t, d, 6) * .3f);
                case AirSound.Coin: return Clip(sound, .22f, (t, d) => Square(t, t < .07f ? 988 : 1319) * Decay(t, d, 3) * .25f);
                case AirSound.Spend: return Clip(sound, .16f, (t, d) => Square(t, t < .06f ? 784 : 523) * Decay(t, d, 3) * .22f);
                case AirSound.Build: return Clip(sound, .5f, (t, d) => Arpeggio(t, BuildNotes, d) * Decay(t, d, 2) * .35f);
                case AirSound.Upgrade: return Clip(sound, .7f, (t, d) => Arpeggio(t, UpgradeNotes, d) * Decay(t, d, 1.5f) * .35f);
                case AirSound.Repair: return Clip(sound, .5f, (t, d) => Sine(t, 660 + 80 * Mathf.Sin(t * 50)) * Envelope(t, d, .05f) * .3f);
                case AirSound.Sell: return Clip(sound, .4f, (t, d) => Square(t, t < .1f ? 1319 : t < .2f ? 1047 : 1568) * Decay(t, d, 2.5f) * .22f);
                case AirSound.Error: return Clip(sound, .3f, (t, d) => Square(t, t < .14f ? 220 : 165) * Envelope(t, d, .01f) * .3f);
                case AirSound.Click: return Clip(sound, .04f, (t, d) => Sine(t, 1800) * Decay(t, d, 10) * .25f);
                case AirSound.WaveStart: return Clip(sound, 1.2f, (t, d) => (Saw(t, 196) * .5f + Saw(t, 294) * .5f) * Envelope(t, d, .1f) * .3f);
                case AirSound.WaveClear: return Clip(sound, 1.3f, (t, d) => (Sine(t, 523) + Sine(t, 659) + Sine(t, 784) + (t > .3f ? Sine(t, 1047) : 0)) * Decay(t, d, 1.8f) * .18f);
                case AirSound.BaseHit: return Clip(sound, .7f, (t, d) => (Sine(t, 55) * .8f + Noise() * .4f) * Decay(t, d, 4) * .8f);
                case AirSound.Unlock: return Clip(sound, .9f, (t, d) => Arpeggio(t, UnlockNotes, d * .6f) * Decay(t, d, 1.6f) * .3f);
                case AirSound.EmpPulse: return Clip(sound, .6f, (t, d) => Sine(t, Mathf.Lerp(120, 40, t / d) + 30 * Sine(t, 30)) * Decay(t, d, 3) * .5f);
                default: return Clip(sound, .8f, (t, d) => Square(t, (int)(t * 6) % 2 == 0 ? 880 : 660) * Envelope(t, d, .02f) * .25f);
            }
        }

        private static AudioClip Clip(AirSound name, float duration, Wave wave)
        {
            int length = Mathf.Max(1, Mathf.RoundToInt(duration * Rate));
            var data = new float[length];
            for (int i = 0; i < length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, duration), -1, 1);
            var clip = AudioClip.Create("Air_" + name, length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float t, float f) => Mathf.Sin(2 * Mathf.PI * f * t);
        private static float Square(float t, float f) => Sine(t, f) >= 0 ? 1 : -1;
        private static float Saw(float t, float f) => 2 * (t * f - Mathf.Floor(t * f + .5f));
        private static float Noise() => (float)(noise.NextDouble() * 2 - 1);
        private static float Decay(float t, float d, float speed) => Mathf.Exp(-speed * t / d) * Mathf.Clamp01(t / .004f);
        private static float Envelope(float t, float d, float attack) => Mathf.Clamp01(t / attack) * Mathf.Clamp01((d - t) / (d * .3f));
        private static float Arpeggio(float t, float[] notes, float d)
        {
            int index = Mathf.Min(notes.Length - 1, (int)(t / (d / notes.Length)));
            return Square(t, notes[index]) * .6f + Sine(t, notes[index] * 2) * .4f;
        }
    }
}
