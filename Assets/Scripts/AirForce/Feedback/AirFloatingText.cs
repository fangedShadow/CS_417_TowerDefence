using TMPro;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // World-space text that faces the player, eases upward and fades: money, errors, confirmations.
    public sealed class AirFloatingText : MonoBehaviour
    {
        private TextMeshPro text;
        private Color color;
        private float age, lifetime, rise, sizeScale;
        private Vector3 origin;
        private static Camera viewer;

        public static AirFloatingText Spawn(Transform parent, string message, Vector3 position, Color color, float size = 1, float lifetime = 1.6f)
        {
            var go = new GameObject("FloatingText");
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var floating = go.AddComponent<AirFloatingText>();
            floating.text = go.AddComponent<TextMeshPro>();
            floating.text.text = message;
            floating.text.fontSize = 4;
            floating.text.alignment = TextAlignmentOptions.Center;
            floating.text.fontStyle = FontStyles.Bold;
            floating.text.outlineWidth = .2f;
            floating.text.outlineColor = new Color32(0, 0, 0, 220);
            floating.text.rectTransform.sizeDelta = new Vector2(12, 3);
            floating.text.textWrappingMode = TextWrappingModes.Normal;
            floating.color = color;
            floating.text.color = color;
            floating.origin = position;
            floating.lifetime = lifetime;
            floating.rise = .8f * size;
            floating.sizeScale = size;
            floating.Orient();
            return floating;
        }

        // A persistent label (used above the placement ghost).
        public static TextMeshPro CreateLabel(Transform parent, Vector3 localPosition)
        {
            var go = new GameObject("Label");
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var label = go.AddComponent<TextMeshPro>();
            label.fontSize = 3;
            label.alignment = TextAlignmentOptions.Center;
            label.outlineWidth = .2f;
            label.outlineColor = new Color32(0, 0, 0, 220);
            label.rectTransform.sizeDelta = new Vector2(10, 2);
            label.textWrappingMode = TextWrappingModes.Normal;
            go.AddComponent<AirBillboard>();
            return label;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = age / lifetime;
            if (t >= 1) { Destroy(gameObject); return; }
            float eased = 1 - (1 - t) * (1 - t);
            transform.position = origin + Vector3.up * rise * eased;
            var c = color; c.a = color.a * (t < .7f ? 1 : 1 - (t - .7f) / .3f);
            text.color = c;
            Orient();
        }

        private void Orient()
        {
            if (viewer == null) viewer = Camera.main;
            if (viewer == null) return;
            var away = transform.position - viewer.transform.position;
            if (away.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            float pop = age < .15f ? Mathf.Lerp(.6f, 1.1f, age / .15f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((age - .15f) / .2f));
            // Scale with distance so text reads the same size near or far.
            transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude * .09f, .12f, 4f) * sizeScale * pop;
        }
    }

    public sealed class AirBillboard : MonoBehaviour
    {
        private static Camera viewer;
        private void LateUpdate()
        {
            if (viewer == null) viewer = Camera.main;
            if (viewer == null) return;
            var away = transform.position - viewer.transform.position;
            if (away.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude * .08f, .3f, 4f);
        }
    }
}
