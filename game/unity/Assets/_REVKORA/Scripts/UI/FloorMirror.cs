using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Revkora.UI
{
    /// <summary>Planar reflection: draws the scene again from below this floor, for the Mirror shader.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class FloorMirror : MonoBehaviour
    {
        private static readonly int MirrorTex = Shader.PropertyToID("_MirrorTex");
        /// <summary>The picture is this many times smaller than the screen.</summary>
        public int Divider { get; set; } = 2;
        private Camera _camera;
        private RenderTexture _picture;
        private Renderer _floor;

        private void OnEnable()
        {
            _floor = GetComponent<Renderer>();
            _floor.enabled = true;
            _camera = new GameObject("Mirror Camera", typeof(Camera)).GetComponent<Camera>();
            _camera.depth = -10;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            GL.invertCulling = false;
            if (_floor != null) _floor.enabled = false;
            if (_camera != null) Destroy(_camera.gameObject);
            if (_picture != null) _picture.Release();
            Destroy(_picture);
            _picture = null;
        }

        private void Begin(ScriptableRenderContext context, Camera camera) => GL.invertCulling = camera == _camera;
        private void End(ScriptableRenderContext context, Camera camera) => GL.invertCulling = false;

        private void LateUpdate()
        {
            var source = Camera.main;
            if (source == null) return;
            int width = Mathf.Max(64, Screen.width / Divider), height = Mathf.Max(64, Screen.height / Divider);
            if (_picture == null || _picture.width != width || _picture.height != height)
            {
                if (_picture != null) { _picture.Release(); Destroy(_picture); }
                _picture = new RenderTexture(width, height, GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormat.D24_UNorm_S8_UInt)
                { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, name = "Floor Mirror" };
                _camera.targetTexture = _picture;
                _floor.material.SetTexture(MirrorTex, _picture);
            }
            _camera.clearFlags = source.clearFlags;
            _camera.backgroundColor = source.backgroundColor;
            _camera.nearClipPlane = source.nearClipPlane;
            _camera.farClipPlane = source.farClipPlane;
            _camera.fieldOfView = source.fieldOfView;
            _camera.aspect = source.aspect;

            float y = transform.position.y;
            var at = source.transform.position;
            // The position also picks the detail level of the cars.
            _camera.transform.position = new Vector3(at.x, 2 * y - at.y, at.z);
            var flip = Matrix4x4.TRS(new Vector3(0, 2 * y, 0), Quaternion.identity, new Vector3(1, -1, 1));
            _camera.worldToCameraMatrix = source.worldToCameraMatrix * flip;
            // Everything under the floor is cut off by tilting the near plane onto it.
            var toCamera = _camera.worldToCameraMatrix;
            Vector3 point = toCamera.MultiplyPoint(new Vector3(0, y, 0)), normal = toCamera.MultiplyVector(Vector3.up).normalized;
            _camera.projectionMatrix = source.projectionMatrix;
            _camera.projectionMatrix = _camera.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
        }
    }
}
