using System.Collections;
using TMPro;
using TowerDefence.Battlefield;
using TowerDefence.Shared;
using UnityEngine;
using UnityEngine.Audio;

namespace TowerDefence.Army
{
    public sealed class ArmyFeedback : MonoBehaviour
    {
        public ArmyDefenseGame Game;
        public AudioMixer Mixer;
        public AudioMixerGroup CombatGroup, InterfaceGroup;
        public Font Font;
        public TMP_FontAsset WorldFont;
        public float TextScale = 1;
        public string LastAlert { get; private set; }
        private AudioClip positive, warning, hit;
        private bool baseCritical;
        private float lastHit;
        private void Start()
        {
            positive = Tone(660, .15f); warning = Tone(180, .25f); hit = Tone(90, .07f);
            Game.Notice += Notice;
            Game.Construction.Completed += Constructed;
            Game.Spawner.Spawned += Spawned;
            Game.Spawner.Objective.Health.Changed += BaseChanged;
            ArmyProjectile.Impacted += Impact;
        }
        public void Volume(string parameter, float value)
        {
            if (Mixer != null) Mixer.SetFloat(parameter, value <= .001f ? -80 : Mathf.Log10(value) * 20);
        }
        private void BaseChanged()
        {
            var health = Game.Spawner.Objective.Health;
            if (!baseCritical && health.IsAlive && health.CurrentHealth / health.MaxHealth <= .3f)
            { baseCritical = true; Notice("Base critical — stop the next breach", health.transform.position, false); }
        }
        private void Constructed(ConstructionAction action, PlacedStructure structure, ConstructionDefinition definition, Vector3 position)
        {
            if (structure == null || !structure.Alive || action == ConstructionAction.Repaired) return;
            var watch = structure.GetComponent<ArmyHealthWatch>();
            if (watch == null) watch = structure.gameObject.AddComponent<ArmyHealthWatch>();
            watch.Bind(this, structure.Runtime.Health, definition.DisplayName);
            var station = structure.GetComponent<ArmyFieldStation>();
            float nextHealCue = 0;
            if (station != null) station.Healed += tower =>
            {
                if (Time.time < nextHealCue) return;
                nextHealCue = Time.time + 6;
                Notice("Repairs +" + station.HealingAmount, tower.transform.position, true);
            };
            var depot = structure.GetComponent<ArmySupplyDepot>();
            if (depot != null) depot.Produced += cash => Notice("Supply income +" + cash, depot.transform.position, true);
        }
        private void Spawned(GroundEnemy enemy)
        {
            var watch = enemy.gameObject.AddComponent<ArmyEnemyWatch>(); watch.Bind(this, enemy);
        }
        private void Impact(Vector3 point, bool hostile)
        {
            if (Time.unscaledTime - lastHit < .08f) return;
            lastHit = Time.unscaledTime;
            Burst(point, hostile ? new Color(1, .25f, .08f) : new Color(1, .75f, .2f), 7);
            Sound(point, hit, CombatGroup, .22f);
        }
        public void Notice(string message, Vector3 position, bool good)
        {
            LastAlert = message;
            Sound(position, good ? positive : warning, InterfaceGroup, .4f);
            Burst(position + Vector3.up, good ? Color.cyan : new Color(1, .25f, .1f), 16);
            StartCoroutine(FloatText(message, position + Vector3.up * 2, good));
        }
        private IEnumerator FloatText(string message, Vector3 point, bool good)
        {
            var go = new GameObject("Army feedback"); go.transform.SetParent(transform, false); go.transform.position = point;
            var text = go.AddComponent<TextMeshPro>(); text.text = message; text.font = WorldFont;
            text.fontSize = 6 * TextScale; text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(30, 5);
            text.color = good ? Color.cyan : Color.yellow;
            var camera = GetComponent<ArmyCommandBoard>()?.ActiveWorldCamera ?? GetComponent<ArmyDefenseView>()?.Viewer;
            for (float time = 0; time < 1.8f; time += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(time / 1.8f);
                go.transform.position = point + Vector3.up * (1 - (1 - progress) * (1 - progress)) * 1.5f;
                if (camera != null) go.transform.rotation = camera.transform.rotation;
                text.color = new Color(text.color.r, text.color.g, text.color.b, 1 - progress);
                yield return null;
            }
            Destroy(go);
        }
        private void Burst(Vector3 point, Color color, int count)
        {
            var go = new GameObject("Army impact"); go.transform.SetParent(transform, false); go.transform.position = point;
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.loop = false; main.duration = .3f; main.startLifetime = .35f;
            main.startSpeed = 2; main.startSize = .15f; main.startColor = color;
            var emission = particles.emission; emission.enabled = false;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ArmyEffectsMaterial.Value;
            particles.Emit(count); Destroy(go, 1);
        }
        private void Sound(Vector3 point, AudioClip clip, AudioMixerGroup group, float volume)
        {
            var board = GetComponent<ArmyCommandBoard>(); if (board != null) point = board.SoundPosition(point);
            var go = new GameObject("Army sound"); go.transform.SetParent(transform, false); go.transform.position = point;
            var source = go.AddComponent<AudioSource>(); source.clip = clip; source.outputAudioMixerGroup = group;
            source.spatialBlend = .8f; source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 1; source.maxDistance = 250; source.volume = volume;
            source.Play(); Destroy(go, clip.length + .1f);
        }
        private static AudioClip Tone(float frequency, float duration)
        {
            const int rate = 22050;
            var data = new float[Mathf.CeilToInt(rate * duration)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(2 * Mathf.PI * frequency * i / rate) * (1f - i / (float)data.Length) * .4f;
            var clip = AudioClip.Create("Army synthesized cue", data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        private void OnDestroy()
        {
            ArmyProjectile.Impacted -= Impact;
            if (Game != null)
            {
                Game.Notice -= Notice;
                if (Game.Construction != null) Game.Construction.Completed -= Constructed;
                if (Game.Spawner != null) { Game.Spawner.Spawned -= Spawned; if (Game.Spawner.Objective != null) Game.Spawner.Objective.Health.Changed -= BaseChanged; }
            }
            foreach (var clip in new[] { positive, warning, hit }) if (clip != null) Destroy(clip);
        }
    }
    internal static class ArmyEffectsMaterial
    {
        private static Material value;
        public static Material Value => value != null ? value : value = new Material(Shader.Find("Sprites/Default"));
    }
    public sealed class ArmyHealthWatch : MonoBehaviour
    {
        private ArmyFeedback feedback; private CombatHealth health; private string label; private bool critical;
        public void Bind(ArmyFeedback owner, CombatHealth value, string name)
        {
            if (health != null) return;
            feedback = owner; health = value; label = name; health.Changed += Changed; health.Died += Died;
        }
        private void Changed()
        {
            if (health.CurrentHealth / health.MaxHealth > .5f) critical = false;
            if (health.IsAlive && !critical && health.CurrentHealth / health.MaxHealth <= .25f)
            { critical = true; feedback.Notice(label + " critical — repair it", transform.position, false); }
        }
        private void Died() { if (feedback != null) feedback.Notice(label + " lost", transform.position, false); }
        private void OnDestroy() { if (health != null) { health.Changed -= Changed; health.Died -= Died; } }
    }
    public sealed class ArmyEnemyWatch : MonoBehaviour
    {
        private ArmyFeedback feedback; private GroundEnemy enemy; private bool danger, slowed;
        public void Bind(ArmyFeedback owner, GroundEnemy value) { feedback = owner; enemy = value; }
        private void Update()
        {
            if (enemy == null || !enemy.Runtime.IsAlive || !enemy.FollowingPath) return;
            if (!danger && enemy.RemainingDistance < 15)
            { danger = true; feedback.Notice("Enemy approaching base", transform.position, false); }
            bool current = enemy.Runtime.Effects.SlowRemaining > 0;
            if (slowed && !current) feedback.Notice("Enemy recovered speed", transform.position, false);
            slowed = current;
        }
    }
}
