using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Revkora.Vehicles
{
    public enum PaintFinish { Metallic, Gloss, Matte }

    /// <summary>Cosmetic choices for one car. Null or empty keeps what the car came with.</summary>
    public struct CarLook
    {
        public Color? Paint, Rims;
        public PaintFinish Finish;
        public WheelStyle Wheels;
        public string Plate;
        public Texture2D Flag;
    }

    /// <summary>Applies paint, wheels, plate and flag to one car instance. Presentation only: never changes times.</summary>
    public sealed class VehicleStyle : MonoBehaviour
    {
        private const int PlateWidth = 256, PlateHeight = 84, StripWidth = 74;

        [SerializeField] private Renderer[] plates, flags;
        [SerializeField] private TextMeshPro[] plateTexts;
        [SerializeField] private float wheelRadius = WheelCatalog.DrawnRadius;

        private readonly Dictionary<Material, Material> _own = new Dictionary<Material, Material>();
        private readonly List<(MeshFilter filter, Mesh mesh, Vector3 scale, int level, bool left)> _wheels = new List<(MeshFilter, Mesh, Vector3, int, bool)>();
        private Texture2D _plate;

        public Color PaintColor { get; private set; }
        public string PlateText => plateTexts[0].text;
        public bool FlagShown => flags[0].gameObject.activeSelf;

        private void Awake()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var slot = r.GetComponentInParent<PartSlot>(true);
                bool wheel = slot != null && slot.slotId.StartsWith("wheel_");
                if (wheel && r.TryGetComponent(out MeshFilter filter))
                    _wheels.Add((filter, filter.sharedMesh, r.transform.localScale, r.name[r.name.Length - 1] - '0', slot.slotId.EndsWith("L")));
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    // The alloy is shared with grilles and brakes; only wheels take the rim colour.
                    if (m == null || !(m.name.Contains("paint") || wheel && m.name.Contains("alloy") || m.name.Contains("plate") || m.name.Contains("flag"))) continue;
                    if (!_own.TryGetValue(m, out var copy)) _own[m] = copy = new Material(m) { name = m.name };
                    materials[i] = copy;
                    changed = true;
                }
                if (changed) r.sharedMaterials = materials;
            }
            Apply(default);
        }

        private void OnDestroy()
        {
            foreach (var m in _own.Values) Destroy(m);
            if (_plate != null) Destroy(_plate);
        }

        public void Apply(CarLook look)
        {
            foreach (var pair in _own)
            {
                var (stock, mine) = (pair.Key, pair.Value);
                if (stock.name.Contains("paint"))
                {
                    PaintColor = look.Paint ?? stock.GetColor("_BaseColor");
                    mine.SetColor("_BaseColor", PaintColor);
                    mine.SetFloat("_Metallic", look.Finish == PaintFinish.Gloss ? 0.05f : look.Finish == PaintFinish.Matte ? 0.25f : stock.GetFloat("_Metallic"));
                    mine.SetFloat("_Smoothness", look.Finish == PaintFinish.Gloss ? 0.96f : look.Finish == PaintFinish.Matte ? 0.38f : stock.GetFloat("_Smoothness"));
                    // Only the rich paint of High and Ultra reads these: coat, flakes and the smoothness of the colour below the coat.
                    mine.SetFloat("_ClearCoatMask", look.Finish == PaintFinish.Matte ? 0 : 1);
                    mine.SetFloat("_DetailAlbedoMapScale", look.Finish == PaintFinish.Metallic ? 1 : 0);
                    mine.SetFloat("_DetailNormalMapScale", look.Finish == PaintFinish.Matte ? 0.38f : look.Finish == PaintFinish.Metallic ? 0.84f : 0.9f);
                }
                else if (stock.name.Contains("alloy")) mine.SetColor("_BaseColor", look.Rims ?? stock.GetColor("_BaseColor"));
                else if (stock.name.Contains("flag")) mine.SetTexture("_BaseMap", look.Flag);
                else if (stock.name.Contains("plate")) mine.SetTexture("_BaseMap", DrawPlate(look.Flag));
            }
            foreach (var (filter, mesh, scale, level, left) in _wheels)
            {
                filter.sharedMesh = look.Wheels == null ? mesh : (left ? look.Wheels.left : look.Wheels.right)[level];
                filter.transform.localScale = look.Wheels == null ? scale : scale * (wheelRadius / WheelCatalog.DrawnRadius);
            }
            foreach (var f in flags) f.gameObject.SetActive(look.Flag != null);
            foreach (var text in plateTexts)
            {
                text.text = string.IsNullOrEmpty(look.Plate) ? "REVKORA" : look.Plate;
                var size = text.rectTransform.sizeDelta;
                float strip = look.Flag != null ? (float)StripWidth / PlateWidth : 0;
                text.margin = new Vector4(size.x * (strip + 0.03f), 0, size.x * 0.03f, 0);
            }
        }

        /// <summary>Light plate with a dark edge; with a flag, a dark strip on the left carries it.</summary>
        private Texture2D DrawPlate(Texture2D flag)
        {
            if (_plate == null) _plate = new Texture2D(PlateWidth, PlateHeight, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            Color32 paper = new Color32(232, 236, 240, 255), ink = new Color32(17, 21, 27, 255), strip = new Color32(32, 40, 51, 255);
            var pixels = new Color32[PlateWidth * PlateHeight];
            const int flagWidth = StripWidth - 14, flagHeight = flagWidth * 2 / 3, flagX = 8, flagY = (PlateHeight - flagHeight) / 2;
            for (int y = 0; y < PlateHeight; y++)
                for (int x = 0; x < PlateWidth; x++)
                {
                    bool edge = Mathf.Min(x, PlateWidth - 1 - x, Mathf.Min(y, PlateHeight - 1 - y)) < 3;
                    var c = edge ? ink : flag != null && x < StripWidth ? strip : paper;
                    if (flag != null && x >= flagX && x < flagX + flagWidth && y >= flagY && y < flagY + flagHeight)
                        c = flag.GetPixelBilinear((x - flagX + 0.5f) / flagWidth, (y - flagY + 0.5f) / flagHeight, 1);
                    pixels[y * PlateWidth + x] = c;
                }
            _plate.SetPixels32(pixels);
            _plate.Apply();
            return _plate;
        }
    }
}
