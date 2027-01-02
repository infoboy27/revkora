using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Revkora.UI
{
    /// <summary>Effects that only stronger devices get: rich car paint, glow and floor reflections, which are sharper on Ultra.</summary>
    public sealed class SceneQuality : MonoBehaviour
    {
        public const string RichPaint = "_RVK_RICH_PAINT";
        [SerializeField] private Camera view;
        [SerializeField] private Volume glow;
        [SerializeField] private FloorMirror mirror;

        private void OnEnable()
        {
            QualitySettings.activeQualityLevelChanged += Changed;
            Apply();
        }

        private void OnDisable() => QualitySettings.activeQualityLevelChanged -= Changed;
        private void Changed(int from, int to) => Apply();

        private void Apply()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level >= 2) Shader.EnableKeyword(RichPaint);
            else Shader.DisableKeyword(RichPaint);
            glow.enabled = level >= 2;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = level >= 2;
            mirror.Divider = level >= 3 ? 2 : 4;
            mirror.enabled = level >= 2;
        }
    }
}
