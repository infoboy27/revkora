using Revkora.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Revkora.UI
{
    /// <summary>Round rev counter with the gear in the middle. Arcs are radial fills of one generated ring.</summary>
    public sealed class Tachometer : MonoBehaviour
    {
        private const float Sweep = 250, Start = (360 - Sweep) / 2;
        private static Sprite _ring, _thin, _disc;

        private Image _fill;
        private RectTransform _needle;
        private float _limiter, _redline;

        public TextMeshProUGUI Gear { get; private set; }
        public GameObject Band { get; private set; }

        public static Tachometer Create(Transform parent, Rect r, float redline, float limiter, Vector2 band)
        {
            // Square inside its area on every screen shape, so it never covers a neighbour.
            var root = UiFactory.Child(UiFactory.Child(parent, "TachometerArea", r), "Tachometer", new Rect(0, 0, 1, 1));
            var fit = root.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1;
            var t = root.gameObject.AddComponent<Tachometer>();
            t._limiter = limiter;
            t._redline = redline;
            t.Build(band);
            return t;
        }

        private void Build(Vector2 band)
        {
            _disc ??= Ring(0, 0.99f);
            _ring ??= Ring(0.80f, 0.93f);
            _thin ??= Ring(0.945f, 0.985f);
            var face = Brand.Carbon;
            face.a = 0.96f;
            Layer("Face", _disc, face);
            Arc("Track", _ring, Brand.Asphalt, 0, 1);
            _fill = Arc("RpmBar", _ring, Brand.Orange, 0, 0);
            var zone = Brand.Green;
            zone.a = 0.75f;
            Band = Arc("RevBand", _ring, zone, band.x / _limiter, band.y / _limiter).gameObject;
            Band.SetActive(false);
            Arc("Edge", _thin, Brand.Ice * new Color(1, 1, 1, 0.45f), 0, _redline / _limiter);
            Arc("Redline", _thin, Brand.Red, _redline / _limiter, 1);
            for (int k = 0; k <= Mathf.FloorToInt(_limiter / 1000); k++)
            {
                float turn = Angle(k * 1000 / _limiter) * Mathf.Deg2Rad;
                var at = new Vector2(0.5f - Mathf.Sin(turn) * 0.325f, 0.5f - Mathf.Cos(turn) * 0.325f);
                UiFactory.Text(transform, "N" + k, new Rect(at.x - 0.06f, at.y - 0.06f, 0.12f, 0.12f), 24, k * 1000 >= _redline - 300 ? Brand.Red : Brand.Ice,
                    TextAlignmentOptions.Center, FontStyles.Bold).text = k.ToString();
            }
            Gear = UiFactory.Text(transform, "Gear", new Rect(0.3f, 0.29f, 0.4f, 0.42f), 96, Brand.Orange, TextAlignmentOptions.Center, FontStyles.Bold);
            _needle = UiFactory.Child(transform, "Needle", new Rect(0, 0, 1, 1));
            UiFactory.Panel(_needle, "Tip", new Rect(0.488f, 0.035f, 0.024f, 0.175f), Color.white);
        }

        public void Show(float rpm)
        {
            float level = Mathf.Clamp01(rpm / _limiter);
            _fill.fillAmount = level * Sweep / 360;
            _fill.color = rpm >= _redline ? Brand.Red : Brand.Orange;
            _needle.localRotation = Quaternion.Euler(0, 0, -Angle(level));
        }

        /// <summary>Clockwise degrees from the bottom of the dial.</summary>
        private static float Angle(float level) => Start + Sweep * level;

        private Image Layer(string name, Sprite sprite, Color color)
        {
            var image = UiFactory.Panel(transform, name, new Rect(0, 0, 1, 1), color);
            image.sprite = sprite;
            return image;
        }

        private Image Arc(string name, Sprite sprite, Color color, float from, float to)
        {
            var image = Layer(name, sprite, color);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Bottom;
            image.fillClockwise = true;
            image.fillAmount = (to - from) * Sweep / 360;
            image.transform.localRotation = Quaternion.Euler(0, 0, -Angle(from));
            return image;
        }

        private static Sprite Ring(float inner, float outer)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude;
                    float a = Mathf.Clamp01(outer * size / 2 - d) * (inner > 0 ? Mathf.Clamp01(d - inner * size / 2) : 1);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one / 2);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
