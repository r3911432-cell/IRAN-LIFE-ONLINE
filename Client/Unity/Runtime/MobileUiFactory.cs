using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Small uGUI factory used by the prototype's generated Android controls.
    /// No art assets or scene-specific prefab is required for the first connection test.
    /// </summary>
    public static class MobileUiFactory
    {
        private static Font cachedFont;

        public static Canvas EnsureCanvas()
        {
            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            for (var i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    ConfigureCanvas(canvases[i]);
                    return canvases[i];
                }
            }

            var root = new GameObject("IRAN-LIFE-ONLINE Mobile Canvas");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            ConfigureCanvas(canvas);
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var root = new GameObject("IRAN-LIFE-ONLINE EventSystem");
            root.AddComponent<EventSystem>();
            root.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform CreatePanel(
            Transform parent,
            string name,
            Vector2 size,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 offset,
            Color color)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);

            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;

            root.GetComponent<Image>().color = color;
            return rect;
        }

        public static Text CreateText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            TextAnchor alignment,
            Vector2 size,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 offset,
            Color color)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Text));
            root.transform.SetParent(parent, false);

            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;

            var text = root.GetComponent<Text>();
            text.font = GetFont();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 size,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 offset,
            Action clicked,
            int fontSize = 28)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            root.transform.SetParent(parent, false);

            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;

            var image = root.GetComponent<Image>();
            image.color = new Color(0.13f, 0.19f, 0.25f, 0.96f);

            var button = root.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => clicked?.Invoke());

            CreateText(
                root.transform,
                name + " Label",
                label,
                fontSize,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                Color.white);

            var labelRect = root.transform.GetChild(0).GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 4f);
            labelRect.offsetMax = new Vector2(-8f, -4f);
            return button;
        }

        public static InputField CreateInputField(
            Transform parent,
            string name,
            string placeholderText,
            Vector2 size,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 offset,
            InputField.ContentType contentType = InputField.ContentType.Standard,
            int characterLimit = 128)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            root.transform.SetParent(parent, false);

            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;

            var image = root.GetComponent<Image>();
            image.color = new Color(0.94f, 0.95f, 0.96f, 1f);

            var input = root.GetComponent<InputField>();
            input.targetGraphic = image;
            input.contentType = contentType;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = characterLimit;

            var text = CreateText(
                root.transform,
                name + " Value",
                string.Empty,
                26,
                TextAnchor.MiddleLeft,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                new Color(0.08f, 0.10f, 0.12f, 1f));

            var textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 5f);
            textRect.offsetMax = new Vector2(-18f, -5f);

            var placeholder = CreateText(
                root.transform,
                name + " Placeholder",
                placeholderText,
                24,
                TextAnchor.MiddleLeft,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                new Color(0.38f, 0.42f, 0.46f, 0.85f));

            var placeholderRect = placeholder.GetComponent<RectTransform>();
            placeholderRect.anchorMin = Vector2.zero;
            placeholderRect.anchorMax = Vector2.one;
            placeholderRect.offsetMin = new Vector2(18f, 5f);
            placeholderRect.offsetMax = new Vector2(-18f, -5f);

            input.textComponent = text;
            input.placeholder = placeholder;
            input.ForceLabelUpdate();
            return input;
        }

        private static void ConfigureCanvas(Canvas canvas)
        {
            if (canvas.GetComponent<CanvasScaler>() == null)
            {
                var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }

            EnsureEventSystem();
        }

        private static Font GetFont()
        {
            if (cachedFont == null)
            {
                cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return cachedFont;
        }
    }
}