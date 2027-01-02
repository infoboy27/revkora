using System;
using System.Collections.Generic;
using Revkora.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Builds the provisional uGUI screens with brand tokens. Rects are normalized to the safe area.</summary>
    public static class UiFactory
    {
        public static RectTransform Canvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var safe = Child(go.transform, "SafeArea", new Rect(0, 0, 1, 1));
            var area = Screen.safeArea;
            if (Screen.width > 0 && Screen.height > 0 && area.width > 0)
            {
                safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
                safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            }
            return safe;
        }

        public static RectTransform Child(Transform parent, string name, Rect r)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = r.min;
            rt.anchorMax = r.max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Rect r, Color color)
        {
            var image = Child(parent, name, r).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite Art(string name) => Resources.Load<Sprite>("UI/" + name);

        /// <summary>The three weights of Inter in use. Real weights instead of TextMeshPro's artificial bold.</summary>
        public enum Weight { Regular, SemiBold, Bold }

        private static readonly TMP_FontAsset[] Fonts = new TMP_FontAsset[3];

        public static TMP_FontAsset Font(Weight weight)
        {
            int i = (int)weight;
            return Fonts[i] != null ? Fonts[i] : Fonts[i] = Resources.Load<TMP_FontAsset>($"Fonts/Inter-{weight} SDF");
        }

        /// <summary>Equal-width digits, so running numbers do not shake.</summary>
        public static string Digits(string number) => "<mspace=0.64em>" + number.Replace(".", "</mspace>.<mspace=0.64em>") + "</mspace>";

        /// <summary>Applies artwork from tools/art/build_ui.py and tools/blender/build_controls.py; stretchable shapes keep their corners.</summary>
        public static Image Skin(Image image, string sprite)
        {
            image.sprite = Art(sprite);
            if (image.sprite != null && image.sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>Panel with rounded corners and a thin light edge.</summary>
        public static Image Card(Transform parent, string name, Rect r)
        {
            var card = Skin(Panel(parent, name, r, Brand.Carbon), "card");
            Frame(card, 0.2f, "card_frame");
            return card;
        }

        private static void Frame(Image image, float alpha, string art = "frame")
        {
            var c = Brand.Ice;
            c.a = alpha;
            Skin(Panel(image.transform, "Frame", new Rect(0, 0, 1, 1), c), art);
        }

        public static TextMeshProUGUI Text(Transform parent, string name, Rect r, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
        {
            var t = Child(parent, name, r).gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = t.fontSizeMax = size;
            t.fontSizeMin = size * 0.6f;
            t.enableAutoSizing = true;
            t.color = color;
            t.alignment = align;
            bool bold = (style & FontStyles.Bold) != 0;
            t.font = Font(bold ? Weight.Bold : Weight.Regular);
            t.fontStyle = style & ~FontStyles.Bold;
            t.raycastTarget = false;
            return t;
        }

        private const float EdgeAlpha = 0.25f;

        /// <summary>Primary buttons use Carbon on Orange, per the brand contrast rule.</summary>
        public static TextMeshProUGUI Button(Transform parent, string name, Rect r, UnityAction onClick, bool primary = false)
        {
            var image = Panel(parent, name, r, primary ? Brand.Orange : Brand.Asphalt);
            Skin(image, "button");
            if (!primary) Frame(image, EdgeAlpha);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            var label = Text(image.transform, "Label", new Rect(0.06f, 0.08f, 0.88f, 0.84f), primary ? 38 : 28,
                primary ? Brand.Carbon : Brand.Ice, TextAlignmentOptions.Center);
            label.font = Font(primary ? Weight.Bold : Weight.SemiBold);
            return label;
        }

        /// <summary>Puts a square icon before the text of a button.</summary>
        public static Image Icon(TextMeshProUGUI label, string art, Color color)
        {
            var icon = Panel(label.transform.parent, "Icon", new Rect(0.07f, 0.2f, 0.18f, 0.6f), color);
            icon.sprite = Art("icon_" + art);
            icon.preserveAspect = true;
            label.rectTransform.anchorMin = new Vector2(0.28f, label.rectTransform.anchorMin.y);
            return icon;
        }

        /// <summary>One-line text field; on phones it opens the system keyboard.</summary>
        public static TMP_InputField Input(Transform parent, string name, Rect r, int limit)
        {
            var box = Skin(Panel(parent, name, r, Brand.Ice), "button");
            box.raycastTarget = true;
            // The field reads its references when enabled, so it is switched on last.
            box.gameObject.SetActive(false);
            var field = box.gameObject.AddComponent<TMP_InputField>();
            var view = Child(box.transform, "View", new Rect(0.04f, 0.08f, 0.92f, 0.84f));
            view.gameObject.AddComponent<RectMask2D>();
            field.textViewport = view;
            field.textComponent = Text(view, "Text", new Rect(0, 0, 1, 1), 64, Brand.Carbon, TextAlignmentOptions.Center, FontStyles.Bold);
            var ghost = Brand.Carbon;
            ghost.a = 0.35f;
            var placeholder = Text(view, "Placeholder", new Rect(0, 0, 1, 1), 64, ghost, TextAlignmentOptions.Center, FontStyles.Bold);
            placeholder.text = "REVKORA";
            field.placeholder = placeholder;
            field.characterLimit = limit;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.customCaretColor = true;
            field.caretColor = Brand.Orange;
            field.caretWidth = 4;
            box.gameObject.SetActive(true);
            return field;
        }

        /// <summary>A chosen option gets a full orange outline and orange text; the filled style is kept for the main action.</summary>
        public static void Select(TextMeshProUGUI label, bool on)
        {
            var edge = on ? Brand.Orange : Brand.Ice;
            edge.a = on ? 1 : EdgeAlpha;
            label.transform.parent.Find("Frame").GetComponent<Image>().color = edge;
            label.color = on ? Brand.Orange : Brand.Ice;
            label.font = Font(on ? Weight.Bold : Weight.SemiBold);
        }

        public static HoldButton Hold(Transform parent, string name, Rect r, string label,
            string art, Action<float, double> changed, bool progressive = false)
        {
            var image = Skin(Panel(parent, name, r, HoldButton.Idle), art);
            image.raycastTarget = true;
            // The artwork leaves a dark plate at the foot of each pedal; paddles carry their own symbol.
            if (label != null)
                Text(image.transform, "Label", new Rect(0.2f, 0.045f, 0.6f, progressive ? 0.13f : 0.21f), 27, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold).text = label;
            var hold = image.gameObject.AddComponent<HoldButton>();
            hold.Changed = changed;
            if (progressive)
            {
                var c = Brand.Orange;
                c.a = 0.5f;
                hold.Level = Skin(Panel(image.transform, "Level", new Rect(0, 0, 1, 1), c), art);
                hold.Level.type = Image.Type.Filled;
                hold.Level.fillMethod = Image.FillMethod.Vertical;
                hold.Level.fillAmount = 0;
                hold.Level.transform.SetAsFirstSibling();
            }
            return hold;
        }
    }

    /// <summary>On-screen pedal or button. With a Level image, height on the pedal sets how far it is pressed.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        /// <summary>Touching at or above this height is full travel.</summary>
        public const float FullTravelHeight = 0.75f;

        /// <summary>New value in [0, 1] and the device time of the change.</summary>
        public Action<float, double> Changed;
        public Image Level;
        /// <summary>A mouse has one pointer, so a click leaves this pedal pressed until the next click or Unlatch.</summary>
        public bool LatchesForMouse;
        private const int LatchId = int.MinValue;

        public bool Latched => _pointers.ContainsKey(LatchId);
        public void Unlatch() { if (_pointers.Remove(LatchId)) Push(Time.realtimeSinceStartupAsDouble); }

        private readonly Dictionary<int, float> _pointers = new Dictionary<int, float>();
        private float _value;
        private bool _highlighted;

        public static readonly Color Idle = new Color(1, 1, 1, 0.9f);

        public void Highlight(bool on)
        {
            _highlighted = on;
            Tint();
        }

        // Pressed controls darken, as if they had moved away from the player.
        private void Tint()
        {
            var c = _highlighted ? Color.Lerp(Color.white, Brand.Orange, 0.75f) : Idle;
            if (_value > 0) c = new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 1);
            GetComponent<Image>().color = c;
        }

        // Tracks each finger, so lifting one of two on the same pedal does not release it.
        public void OnPointerDown(PointerEventData e)
        {
            if (LatchesForMouse && e is ExtendedPointerEventData { pointerType: UIPointerType.MouseOrPen })
            {
                if (!_pointers.Remove(LatchId)) _pointers[LatchId] = 1;
                Push(EventTime(e, true));
                return;
            }
            _pointers[e.pointerId] = Travel(e);
            Push(EventTime(e, true));
        }

        public void OnPointerUp(PointerEventData e) { if (_pointers.Remove(e.pointerId)) Push(EventTime(e, false)); }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnDrag(PointerEventData e)
        {
            if (!_pointers.ContainsKey(e.pointerId)) return;
            _pointers[e.pointerId] = Travel(e);
            Push(EventTime(e, false));
        }

        // A call or notification can swallow the finger-up event and leave a pedal stuck.
        private void OnApplicationFocus(bool focused) { if (!focused) Release(); }
        private void OnApplicationPause(bool paused) { if (paused) Release(); }
        private void OnDisable() => Release();

        public void Release()
        {
            _pointers.Clear();
            Push(Time.realtimeSinceStartupAsDouble);
        }

        private float Travel(PointerEventData e)
        {
            if (Level == null) return 1;
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p)) return 1;
            return Mathf.Clamp((p.y - rt.rect.yMin) / rt.rect.height / FullTravelHeight, 0.05f, 1);
        }

        private void Push(double time)
        {
            float value = 0;
            foreach (float v in _pointers.Values) value = Mathf.Max(value, v);
            if (Mathf.Approximately(value, _value)) return;
            _value = value;
            if (Level != null) Level.fillAmount = value * FullTravelHeight;
            Tint();
            Changed?.Invoke(value, time);
        }

        private static double EventTime(PointerEventData e, bool press)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!(e is ExtendedPointerEventData x) || x.device == null) return now;
            if (press && x.device is Touchscreen screen)
                foreach (var touch in screen.touches)
                    if (touch.touchId.ReadValue() == x.touchId) return Math.Min(now, touch.startTime.ReadValue());
            return Math.Min(now, x.device.lastUpdateTime);
        }
    }
}
