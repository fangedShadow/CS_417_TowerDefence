using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefence.AirForce
{
    // Flat circle drawn with a LineRenderer: attack/support ranges and EMP pulses.
    public sealed class AirRangeRing : MonoBehaviour
    {
        private const int Segments = 72;
        private LineRenderer line;

        public static AirRangeRing Create(Transform parent, Material material, Color color)
        {
            var go = new GameObject("RangeRing");
            go.layer = 2;
            go.transform.SetParent(parent, false);
            var ring = go.AddComponent<AirRangeRing>();
            ring.line = go.AddComponent<LineRenderer>();
            ring.line.sharedMaterial = material;
            ring.line.loop = true;
            ring.line.useWorldSpace = false;
            ring.line.positionCount = Segments;
            ring.line.widthMultiplier = .12f;
            ring.line.shadowCastingMode = ShadowCastingMode.Off;
            ring.line.receiveShadows = false;
            ring.SetColor(color);
            ring.SetRadius(1);
            return ring;
        }

        public void SetRadius(float radius)
        {
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius));
            }
        }

        public void SetColor(Color color) { line.startColor = line.endColor = color; }
        public void SetWidth(float width) { line.widthMultiplier = width; }
    }

    // Lines from a support/defense structure to every neighbour it is currently affecting.
    public sealed class AirAuraLinks : MonoBehaviour
    {
        private readonly List<LineRenderer> lines = new List<LineRenderer>();
        private readonly List<Transform> targets = new List<Transform>();
        private Material material;
        private Color color;

        public static AirAuraLinks Create(Transform owner, Material material, Color color)
        {
            var go = new GameObject("NeighbourLinks");
            go.layer = 2;
            go.transform.SetParent(owner, false);
            var links = go.AddComponent<AirAuraLinks>();
            links.material = material;
            links.color = color;
            return links;
        }

        public void Show(List<Transform> current)
        {
            targets.Clear();
            targets.AddRange(current);
            while (lines.Count < targets.Count)
            {
                var go = new GameObject("Link");
                go.layer = 2;
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.positionCount = 2;
                line.widthMultiplier = .07f;
                line.startColor = color;
                line.endColor = new Color(color.r, color.g, color.b, color.a * .25f);
                line.shadowCastingMode = ShadowCastingMode.Off;
                lines.Add(line);
            }
            for (int i = 0; i < lines.Count; i++) lines[i].enabled = i < targets.Count;
        }

        public void Clear()
        {
            targets.Clear();
            foreach (var line in lines) if (line != null) line.enabled = false;
        }

        private void LateUpdate()
        {
            float pulse = .06f + .03f * Mathf.Sin(Time.time * 6);
            for (int i = 0; i < targets.Count && i < lines.Count; i++)
            {
                if (targets[i] == null) { lines[i].enabled = false; continue; }
                lines[i].widthMultiplier = pulse;
                lines[i].SetPosition(0, transform.position);
                lines[i].SetPosition(1, targets[i].position);
            }
        }
    }

    // A camera-facing health bar made of three quads (track, health fill, shield fill).
    public sealed class AirWorldBar : MonoBehaviour
    {
        private Func<float> health, shield;
        private Transform fill, shieldFill;
        private Renderer fillRenderer;
        private MaterialPropertyBlock block;
        private float width;
        private bool hideWhenFull;
        private float shown = 1;
        private static Camera viewer;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");

        public static AirWorldBar Create(Transform parent, Vector3 localOffset, float barWidth, Material material,
            Func<float> healthFraction, Func<float> shieldFraction, bool hideWhenFull = false)
        {
            var go = new GameObject("HealthBar");
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            var bar = go.AddComponent<AirWorldBar>();
            bar.health = healthFraction;
            bar.shield = shieldFraction;
            bar.width = barWidth;
            bar.hideWhenFull = hideWhenFull;
            bar.block = new MaterialPropertyBlock();
            bar.Quad(go.transform, "Track", new Vector3(barWidth + .08f, .2f, 1), Vector3.forward * .01f, new Color(0, 0, 0, .75f), material);
            bar.fill = bar.Quad(go.transform, "Fill", new Vector3(barWidth, .14f, 1), Vector3.zero, new Color(.25f, .9f, .45f), material);
            bar.fillRenderer = bar.fill.GetComponent<Renderer>();
            if (shieldFraction != null)
                bar.shieldFill = bar.Quad(go.transform, "Shield", new Vector3(barWidth, .07f, 1), new Vector3(0, .16f, 0), new Color(.35f, .8f, 1f), material);
            return bar;
        }

        private Transform Quad(Transform parent, string name, Vector3 scale, Vector3 position, Color color, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.layer = 2;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = position;
            quad.transform.localScale = scale;
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Tint(r, color);
            return quad.transform;
        }

        private void Tint(Renderer r, Color color)
        {
            r.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            block.SetColor(LegacyColor, color);
            r.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            if (viewer == null) viewer = Camera.main;
            float h = health != null ? Mathf.Clamp01(health()) : 1;
            shown = Mathf.MoveTowards(shown, h, Time.deltaTime * 2);
            SetFill(fill, shown);
            Tint(fillRenderer, h <= .25f ? new Color(1f, .3f, .3f) : h <= .6f ? new Color(1f, .78f, .25f) : new Color(.25f, .9f, .45f));
            if (shieldFill != null)
            {
                float s = Mathf.Clamp01(shield());
                shieldFill.gameObject.SetActive(s > .001f);
                SetFill(shieldFill, s);
            }
            bool visible = !hideWhenFull || h < .999f;
            foreach (Transform child in transform) if (child != shieldFill) child.gameObject.SetActive(visible);
            if (viewer == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - viewer.transform.position, Vector3.up);
            // Grow with distance so bars stay readable across the battlefield in VR.
            float distance = Vector3.Distance(transform.position, viewer.transform.position);
            transform.localScale = Vector3.one * Mathf.Clamp(distance / 14f, .6f, 2.4f) / Mathf.Max(.01f, transform.parent.lossyScale.x);
        }

        private void SetFill(Transform bar, float fraction)
        {
            var scale = bar.localScale;
            scale.x = Mathf.Max(.0001f, width * fraction);
            bar.localScale = scale;
            var position = bar.localPosition;
            position.x = -width * .5f + scale.x * .5f;
            bar.localPosition = position;
        }
    }
}
