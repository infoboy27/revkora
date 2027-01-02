using System;
using Revkora.Core;
using Revkora.Physics;
using UnityEngine;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Power and torque of the tuned car over a dimmer reference. Works on screen and on a world canvas.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DynoChart : MaskableGraphic
    {
        public const float MinRpm = 1000, MaxRpm = 7000;
        private const int Samples = 48;
        /// <summary>Scale for hp and N·m. Fixed per car, so an upgrade visibly raises the lines.</summary>
        public float Top { get; private set; } = 240;

        /// <summary>Leaves room above the stock curves for a full build.</summary>
        public void FitTo(TorqueCurve stock)
        {
            var (hp, nm) = stock.Peaks(MinRpm, MaxRpm);
            Top = Mathf.Ceil((float)Math.Max(hp, nm) * 1.5f / 120) * 120;
        }

        public float Thickness = 5;
        private TorqueCurve _reference, _current;
        private float _progress = 1;

        public void Show(TorqueCurve reference, TorqueCurve current)
        {
            _reference = reference;
            _current = current;
            SetVerticesDirty();
        }

        /// <summary>Share of the rev range already measured.</summary>
        public float Progress { get => _progress; set { _progress = Mathf.Clamp01(value); SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            var faint = Brand.Ice;
            faint.a = 0.13f;
            for (float v = 0; v < Top; v += Top / 4) Line(vh, At(r, 0, v), At(r, 1, v), 1.5f, faint);
            for (int rpm = (int)MinRpm; rpm <= MaxRpm; rpm += 1000)
            {
                float x = (rpm - MinRpm) / (MaxRpm - MinRpm);
                Line(vh, At(r, x, 0), At(r, x, Top), 1.5f, faint);
            }
            var before = Brand.Ice;
            before.a = 0.38f;
            if (_reference != null)
            {
                Curve(vh, r, _reference.Evaluate, before, Thickness * 0.5f, 1);
                Curve(vh, r, _reference.PowerHp, before, Thickness * 0.5f, 1);
            }
            if (_current == null) return;
            Curve(vh, r, _current.Evaluate, Brand.Ice, Thickness, _progress);
            Curve(vh, r, _current.PowerHp, Brand.Orange, Thickness, _progress);
        }

        private Vector2 At(Rect r, float x, float value) =>
            new Vector2(Mathf.Lerp(r.xMin, r.xMax, x), Mathf.Lerp(r.yMin, r.yMax, Mathf.Clamp01(value / Top)));

        private void Curve(VertexHelper vh, Rect r, Func<double, double> value, Color color, float width, float until)
        {
            var previous = Vector2.zero;
            for (int i = 0; i <= Samples; i++)
            {
                float x = until * i / Samples;
                var p = At(r, x, (float)value(Mathf.Lerp(MinRpm, MaxRpm, x)));
                if (i > 0) Line(vh, previous, p, width, color);
                previous = p;
            }
        }

        private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var d = (b - a).normalized * (width * 0.5f);
            var n = new Vector2(-d.y, d.x);
            // Slight overlap hides the joints between segments.
            a -= d * 0.5f;
            b += d * 0.5f;
            int i = vh.currentVertCount;
            foreach (var p in new[] { a - n, a + n, b + n, b - n }) vh.AddVert(p, color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
