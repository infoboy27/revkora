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

        public static TextMeshProUGUI Text(Transform parent, string name, Rect r, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, FontStyles style = FontStyles.Normal)
        {
            var t = Child(parent, name, r).gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = t.fontSizeMax = size;
            t.fontSizeMin = size * 0.6f;
            t.enableAutoSizing = true;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Primary buttons use Carbon on Orange, per the brand contrast rule.</summary>
        public static TextMeshProUGUI Button(Transform parent, string name, Rect r, UnityAction onClick, bool primary = false)
        {
            var image = Panel(parent, name, r, primary ? Brand.Orange : Brand.Asphalt);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            return Text(image.transform, "Label", new Rect(0.06f, 0.08f, 0.88f, 0.84f), primary ? 40 : 30,
                primary ? Brand.Carbon : Brand.Ice, TextAlignmentOptions.Center, primary ? FontStyles.Bold : FontStyles.Normal);
        }

        public static HoldButton Hold(Transform parent, string name, Rect r, string label,
            Action<float, double> changed, bool progressive = false)
        {
            // A light wash stays visible over both the night scene and the barriers.
            var c = Brand.Ice;
            c.a = 0.2f;
            var image = Panel(parent, name, r, c);
            image.raycastTarget = true;
            Text(image.transform, "Label", new Rect(0.05f, 0.1f, 0.9f, 0.8f), 34, Brand.Ice, TextAlignmentOptions.Center, FontStyles.Bold).text = label;
            var hold = image.gameObject.AddComponent<HoldButton>();
            hold.Changed = changed;
            if (progressive)
            {
                c.a = 0.45f;
                hold.Level = Panel(image.transform, "Level", new Rect(0, 0, 1, 0), c);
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
        private readonly Dictionary<int, float> _pointers = new Dictionary<int, float>();
        private float _value;

        public void Highlight(bool on)
        {
            var c = on ? Brand.Orange : Brand.Ice;
            c.a = on ? 0.6f : 0.2f;
            GetComponent<Image>().color = c;
        }

        // Tracks each finger, so lifting one of two on the same pedal does not release it.
        public void OnPointerDown(PointerEventData e)
        {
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
            if (Level != null) Level.rectTransform.anchorMax = new Vector2(1, value * FullTravelHeight);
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
