using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlpineRush
{
    public static class UiFactory
    {
        public static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.09f, 0.82f);
        public static readonly Color Card = new Color(0.07f, 0.09f, 0.13f, 0.94f);
        public static readonly Color Ink = new Color(0.93f, 0.95f, 0.97f, 1f);
        public static readonly Color Accent = new Color(1f, 0.78f, 0.18f, 1f);
        public static readonly Color Cyan = new Color(0.35f, 0.9f, 1f, 1f);

        static Font font;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("Fonts/Rajdhani-Bold");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Canvas CreateOverlay(string name, int sortOrder)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        public static Text CreateText(Transform parent, string content, int size, TextAnchor align, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static RectTransform Panel(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        public static Button CreateButton(Transform parent, string label, Vector2 size, UnityEngine.Events.UnityAction onClick, bool primary = false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            Color face = primary ? Accent : new Color(0.14f, 0.18f, 0.24f, 1f);
            Color ink = primary ? new Color(0.12f, 0.08f, 0.02f, 1f) : Color.white;
            image.color = face;
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = face;
            colors.highlightedColor = primary ? new Color(1f, 0.88f, 0.4f, 1f) : new Color(0.2f, 0.62f, 0.78f, 1f);
            colors.pressedColor = new Color(0.95f, 0.48f, 0.08f, 1f);
            colors.selectedColor = primary ? new Color(1f, 0.84f, 0.28f, 1f) : new Color(0.95f, 0.62f, 0.12f, 1f);
            colors.disabledColor = new Color(0.2f, 0.2f, 0.22f, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.targetGraphic = image;
            if (!primary)
            {
                var stripe = new GameObject("Accent");
                stripe.transform.SetParent(go.transform, false);
                var stripeImage = stripe.AddComponent<Image>();
                stripeImage.color = Accent;
                stripeImage.raycastTarget = false;
                var stripeRect = stripe.GetComponent<RectTransform>();
                stripeRect.anchorMin = new Vector2(0f, 0f);
                stripeRect.anchorMax = new Vector2(0f, 1f);
                stripeRect.pivot = new Vector2(0f, 0.5f);
                stripeRect.sizeDelta = new Vector2(8f, 0f);
                stripeRect.anchoredPosition = Vector2.zero;
            }
            var nav = button.navigation;
            nav.mode = Navigation.Mode.Automatic;
            button.navigation = nav;
            if (onClick != null) button.onClick.AddListener(onClick);
            go.AddComponent<ButtonFeedback>();
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            var text = CreateText(go.transform, label, 32, TextAnchor.MiddleCenter, ink);
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            return button;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }

    public class ButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        Vector3 baseScale;
        bool over;

        void Awake()
        {
            baseScale = transform.localScale;
        }

        void Update()
        {
            float target = over ? 1.04f : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 12f * Time.unscaledDeltaTime);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            over = true;
            Sfx.Play(Sfx.Tone(740f, 0.04f, 0.18f), 0.35f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            over = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            Sfx.Play(Sfx.Tone(520f, 0.06f, 0.28f), 0.45f);
            transform.localScale = baseScale * 0.96f;
        }
    }
}
