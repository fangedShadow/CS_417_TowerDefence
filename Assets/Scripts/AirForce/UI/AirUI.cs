using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TowerDefence.AirForce
{
    // Small helpers that build uGUI in code. Every air panel lives inside a fixed-size "frame";
    // in VR the canvas is world-space (hand menu / floating popup), on desktop it is an overlay.
    public static class AirUI
    {
        public static readonly Color PanelColor = new Color(.06f, .09f, .14f, .94f);
        public static readonly Color RowColor = new Color(.11f, .16f, .23f, .95f);
        public static readonly Color ButtonColor = new Color(.16f, .42f, .7f, 1f);
        public static readonly Color ButtonDisabled = new Color(.25f, .28f, .32f, 1f);
        public static readonly Color ButtonWarning = new Color(.55f, .16f, .18f, 1f);
        public static readonly Color Accent = new Color(.45f, .82f, 1f);

        public sealed class Surface
        {
            public Canvas Canvas;
            public RectTransform Frame;
            public Vector2 Size;
            public float WorldScale;
        }

        public static Surface CreateSurface(string name, Transform parent, Vector2 size, float worldScale, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3;
            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var frame = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(go.transform, false);
            frame.sizeDelta = size;
            var surface = new Surface { Canvas = canvas, Frame = frame, Size = size, WorldScale = worldScale };
            SetWorldMode(surface, true);
            return surface;
        }

        // World mode for VR; overlay mode for desktop testing.
        public static void SetWorldMode(Surface surface, bool world, Vector2? overlayAnchor = null)
        {
            var canvas = surface.Canvas;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var rect = canvas.GetComponent<RectTransform>();
            if (world)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = Camera.main;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                rect.sizeDelta = surface.Size;
                rect.localScale = Vector3.one * surface.WorldScale;
                rect.pivot = new Vector2(.5f, .5f);
                surface.Frame.anchorMin = surface.Frame.anchorMax = surface.Frame.pivot = new Vector2(.5f, .5f);
                surface.Frame.anchoredPosition = Vector2.zero;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1;
                var anchor = overlayAnchor ?? new Vector2(.5f, .5f);
                surface.Frame.anchorMin = surface.Frame.anchorMax = surface.Frame.pivot = anchor;
                surface.Frame.anchoredPosition = new Vector2(anchor.x > .6f ? -24 : anchor.x < .4f ? 24 : 0, 0);
            }
            surface.Frame.localScale = Vector3.one;
        }

        public static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        // Top-left based placement inside a parent rect, in pixels.
        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Image Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Image Fill(Transform parent, Color color)
        {
            var rect = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Stretch(rect);
            rect.SetAsFirstSibling();
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float width, float height,
            float size = 24, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, Color? color = null)
        {
            var rect = Rect(parent, "Text", x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = align;
            label.color = color ?? Color.white;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = true;
            return label;
        }

        public static Button Button(Transform parent, string text, float x, float y, float width, float height, UnityAction onClick, float size = 22)
        {
            var image = Panel(parent, "Button " + text, x, y, width, height, ButtonColor);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1);
            colors.pressedColor = new Color(.75f, .75f, .75f, 1);
            colors.selectedColor = Color.white;
            colors.fadeDuration = .06f;
            button.colors = colors;
            var label = Label(image.transform, text, 0, 0, width, height, size, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            label.margin = new Vector4(6, 2, 6, 2);
            if (onClick != null) button.onClick.AddListener(onClick);
            return button;
        }

        public static void SetButton(Button button, string text, Color color)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = text;
            if (button.targetGraphic is Image image) image.color = color;
        }

        // A horizontal progress bar (health, wave progress).
        public static Image Bar(Transform parent, float x, float y, float width, float height, Color fill, out Image track)
        {
            track = Panel(parent, "BarTrack", x, y, width, height, new Color(0, 0, 0, .6f));
            var bar = Panel(track.transform, "BarFill", 0, 0, width, height, fill);
            bar.rectTransform.anchorMin = new Vector2(0, 0);
            bar.rectTransform.anchorMax = new Vector2(1, 1);
            bar.rectTransform.pivot = new Vector2(0, .5f);
            bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
            return bar;
        }

        public static void SetBar(Image bar, float fraction)
        {
            bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
            bar.rectTransform.offsetMax = Vector2.zero;
        }

        public static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);
        public static string Money(int value) => "$" + value;
        public static string Pct(float fraction) => Mathf.RoundToInt(fraction * 100) + "%";
        public static string Signed(float value, string unit = "") => (value >= 0 ? "+" : "") + value.ToString("0.#") + unit;
        public static Action Nothing => () => { };
    }
}
