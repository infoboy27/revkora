using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Revkora.Core;
using Revkora.UI;
using Revkora.Vehicles;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Revkora.Editor
{
    /// <summary>
    /// Reproducible project bootstrap. Run creates only what is missing and never touches existing scenes, prefab or
    /// settings. Regenerate overwrites the three scenes, the Kairo prefab and project settings; balance assets are kept.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Root = "Assets/_REVKORA/";
        private const string CarModel = Root + "Art/Vehicles/KairoC1/rvk_vehicle_kairo_c1.fbx";
        private const string CarPrefab = Root + "Prefabs/KairoC1.prefab";
        private const string PartPrefix = "rvk_vehicle_kairo_c1_";
        private const float StripLength = 402.336f;

        [MenuItem("REVKORA/Import TextMeshPro Essentials")]
        public static void ImportTextMeshPro()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            string package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            // The public API imports on a later editor tick, which never comes in a batch run.
            var now = typeof(AssetDatabase).GetMethod("ImportPackageImmediately", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (now == null || !(bool)now.Invoke(null, new object[] { package }))
                throw new BuildFailedException("Import Window > TextMeshPro > Import TMP Essential Resources manually.");
            AssetDatabase.Refresh();
        }

        [MenuItem("REVKORA/Setup Project (create missing)")]
        public static void Run() => Setup(false);

        [MenuItem("REVKORA/Regenerate Scenes and Prefab (overwrites)")]
        public static void Regenerate()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("REVKORA",
                "This overwrites the Boot, Garage and Strip scenes, the Kairo prefab and project settings.", "Overwrite", "Cancel")) return;
            Setup(true);
        }

        private static bool Exists(string path) => File.Exists(path);

        private static void Setup(bool overwrite)
        {
            ImportTextMeshPro();
            ConfigureSprites();
            ConfigureRendering(overwrite);
            if (overwrite || PlayerSettings.productName != "REVKORA") ConfigurePlayer();
            var prefab = overwrite || !Exists(CarPrefab) ? BuildCarPrefab() : AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefab);
            CreateKairo(prefab);
            CreateSportTire();
            AssetDatabase.SaveAssets();
            if (overwrite || !Exists(ScenePath(SceneNames.Boot))) BuildBootScene();
            if (overwrite || !Exists(ScenePath(SceneNames.Garage))) BuildGarageScene();
            if (overwrite || !Exists(ScenePath(SceneNames.Strip))) BuildStripScene();
            if (overwrite || EditorBuildSettings.scenes.Length == 0) EditorBuildSettings.scenes = new[] { SceneNames.Boot, SceneNames.Garage, SceneNames.Strip }
                .Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("REVKORA_SETUP_OK");
        }

        // Opening a scene unloads unreferenced assets, so scene builders load these after NewScene.
        private static VehicleDefinition Kairo => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(Root + "ScriptableObjects/KairoC1.asset");
        private static TireDefinition SportTire => AssetDatabase.LoadAssetAtPath<TireDefinition>(Root + "ScriptableObjects/TireSport.asset");
        private static Sprite Logo => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Branding/revkora-logo-primary-2500.png");

        private static string ScenePath(string name) => Root + "Scenes/" + name + ".unity";

        private static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void ConfigureSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Branding" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (importer.textureType == TextureImporterType.Sprite) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureRendering(bool overwrite)
        {
            var levels = new[] { ("Low", 0.75f, 1, 0f), ("Medium", 1f, 2, 40f), ("High", 1f, 4, 80f) };
            var assets = new List<UniversalRenderPipelineAsset>();
            foreach (var (name, scale, msaa, shadows) in levels)
            {
                bool create = overwrite || !Exists(Root + $"Settings/URP_{name}.asset");
                var renderer = LoadOrCreate(Root + $"Settings/URP_{name}_Renderer.asset", () =>
                {
                    var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                    ResourceReloader(data);
                    return data;
                });
                var urp = LoadOrCreate(Root + $"Settings/URP_{name}.asset", () => UniversalRenderPipelineAsset.Create(renderer));
                assets.Add(urp);
                var slot = new SerializedObject(urp);
                var data = slot.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0);
                if (data.objectReferenceValue == null)
                {
                    data.objectReferenceValue = renderer;
                    slot.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!create) continue;
                urp.renderScale = scale;
                urp.msaaSampleCount = msaa;
                urp.shadowDistance = shadows;
                // Only High targets desktop. Phones pay for HDR in memory bandwidth and the scenes have one light.
                urp.supportsHDR = name == "High";
                EditorUtility.SetDirty(urp);
                var cost = new SerializedObject(urp);
                cost.FindProperty("m_AdditionalLightsRenderingMode").intValue = name == "High" ? 1 : 0;
                cost.FindProperty("m_MainLightShadowsSupported").boolValue = shadows > 0;
                cost.FindProperty("m_MainLightShadowmapResolution").intValue = name == "High" ? 2048 : 1024;
                cost.ApplyModifiedPropertiesWithoutUndo();
                var direct = new SerializedObject(renderer);
                direct.FindProperty("m_IntermediateTextureMode").intValue = 0;
                direct.ApplyModifiedPropertiesWithoutUndo();
            }
            if (overwrite || GraphicsSettings.defaultRenderPipeline == null) GraphicsSettings.defaultRenderPipeline = assets[1];

            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var list = quality.FindProperty("m_QualitySettings");
            bool configured = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                var q = list.GetArrayElementAtIndex(i);
                int level = System.Array.FindIndex(levels, l => l.Item1 == q.FindPropertyRelative("name").stringValue);
                var pipeline = q.FindPropertyRelative("customRenderPipeline");
                if (level < 0) continue;
                // Unity's default levels can share these names, but only ours have a pipeline or a lost reference to one.
                configured |= pipeline.objectReferenceValue != null;
                if (pipeline.objectReferenceValue == null) pipeline.objectReferenceValue = assets[level];
            }
            if (configured && !overwrite)
            {
                quality.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
            list.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                var q = list.GetArrayElementAtIndex(i);
                q.FindPropertyRelative("name").stringValue = levels[i].Item1;
                q.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                q.FindPropertyRelative("vSyncCount").intValue = 1;
                // Low halves render resolution already; halving the single car atlas too would smear the shut lines.
                q.FindPropertyRelative("globalTextureMipmapLimit").intValue = 0;
                q.FindPropertyRelative("excludedTargetPlatforms").arraySize = 0;
            }
            quality.FindProperty("m_CurrentQuality").intValue = 2;
            var defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
            {
                var pair = defaults.GetArrayElementAtIndex(i);
                string platform = pair.FindPropertyRelative("first").stringValue;
                pair.FindPropertyRelative("second").intValue = platform == "Android" || platform == "iPhone" ? 1 : 2;
            }
            quality.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ResourceReloader(UniversalRendererData data) =>
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");

        private static void ConfigurePlayer()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
            PlayerSettings.companyName = "REVKORA";
            PlayerSettings.productName = "REVKORA";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
                PlayerSettings.SetApplicationIdentifier(target, "com.revkora.prototype");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            // Entry-level phones still ship 32-bit Android, so both are needed.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.SplashScreen.backgroundColor = Brand.Carbon;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Branding/revkora-app-icon-1024.png");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            // 1 = Input System package only.
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("activeInputHandler").intValue = 1;
            player.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BuildCarPrefab()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(CarModel);
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            // FBX drops metallic and emission strength, so the car uses project materials matched by name.
            var atlas = CarTexture("atlas", TextureWrapMode.Clamp, 2048);
            var tire = CarTexture("tire", TextureWrapMode.Repeat, 256);
            CarMaterial(importer, "rvk_paint_silver", "#9AA3AB", 0.75f, 0.72f, 0, atlas);
            CarMaterial(importer, "rvk_trim_carbon", "#11151B", 0, 0.35f);
            CarMaterial(importer, "rvk_glass", "#0B0F14", 0.1f, 0.95f);
            CarMaterial(importer, "rvk_rubber", "#2B2E32", 0, 0.15f, 0, tire);
            CarMaterial(importer, "rvk_alloy", "#A7AFB6", 0.9f, 0.7f);
            CarMaterial(importer, "rvk_lamp_front", "#D6E4EF", 0, 0.8f, 1.4f, atlas);
            CarMaterial(importer, "rvk_lamp_rear", "#C2272B", 0, 0.8f, 0.55f, atlas);
            CarMaterial(importer, "rvk_accent", "#F97316", 0.2f, 0.6f);
            importer.SaveAndReimport();

            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CarModel));
            var root = new GameObject("KairoC1", typeof(LODGroup), typeof(VehicleVisual));
            foreach (var mesh in source.GetComponentsInChildren<MeshRenderer>())
            {
                string id = mesh.name.Substring(PartPrefix.Length, mesh.name.Length - PartPrefix.Length - "_lod0".Length);
                var slot = root.transform.Find(id);
                if (slot == null)
                {
                    slot = new GameObject(id).transform;
                    slot.SetParent(root.transform, false);
                    slot.position = mesh.transform.position;
                    slot.gameObject.AddComponent<PartSlot>().slotId = id;
                }
                mesh.transform.SetParent(slot, true);
            }
            AddGroundShadow(root.transform);
            root.GetComponent<VehicleVisual>().RebuildLods();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPrefab);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(source);
            return prefab;
        }

        /// <summary>Textures multiply the material colour, so paint colours keep working. Phones get at most 1024 px.</summary>
        private static Texture2D CarTexture(string name, TextureWrapMode wrap, int size)
        {
            string path = Root + $"Art/Vehicles/KairoC1/{PartPrefix}{name}.png";
            var texture = (TextureImporter)AssetImporter.GetAtPath(path);
            texture.textureType = TextureImporterType.Default;
            texture.sRGBTexture = texture.mipmapEnabled = true;
            texture.alphaSource = TextureImporterAlphaSource.None;
            texture.wrapMode = wrap;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            texture.maxTextureSize = size;
            foreach (var (platform, format) in new[] { ("Android", TextureImporterFormat.ETC2_RGB4), ("iPhone", TextureImporterFormat.ASTC_6x6) })
                texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = platform, overridden = true, maxTextureSize = Mathf.Min(size, 1024), format = format
                });
            texture.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void CarMaterial(ModelImporter importer, string name, string hex, float metallic, float smoothness, float emission = 0, Texture2D map = null)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            var material = LoadOrCreate(Root + $"Art/Vehicles/KairoC1/{name}.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                if (emission > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetColor("_EmissionColor", color.linear * emission);
                }
                return m;
            });
            if (map != null && material.GetTexture("_BaseMap") == null)
            {
                material.SetTexture("_BaseMap", map);
                if (emission > 0) material.SetTexture("_EmissionMap", map);
                EditorUtility.SetDirty(material);
            }
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
        }

        /// <summary>Soft contact shadow: grounds the car on quality levels without real-time shadows.</summary>
        private static void AddGroundShadow(Transform car)
        {
            const int w = 64, h = 128;
            var texture = LoadOrCreate(Root + "Art/Vehicles/T_GroundShadow.asset", () =>
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = Mathf.Abs((x + 0.5f) / w * 2 - 1), v = Mathf.Abs((y + 0.5f) / h * 2 - 1);
                        float edge = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.62f, 1, u)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.78f, 1, v));
                        t.SetPixel(x, y, new Color(0, 0, 0, edge * 0.78f));
                    }
                t.Apply();
                return t;
            });
            var material = LoadOrCreate(Root + "Art/Vehicles/M_GroundShadow.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetFloat("_Surface", 1);
                m.SetFloat("_ZWrite", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetTexture("_BaseMap", texture);
                return m;
            });
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ground_shadow";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(car, false);
            quad.transform.localPosition = new Vector3(0, 0.02f, 0.085f);
            quad.transform.localRotation = Quaternion.Euler(90, 0, 0);
            quad.transform.localScale = new Vector3(2.15f, 4.35f, 1);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Painted environment for reflections, blurred per mip; cheaper than probes and original by construction.</summary>
        private static void Reflections(string name, System.Func<Vector3, float, Color> sky)
        {
            const int size = 64;
            var cube = LoadOrCreate(Root + $"Art/{name}.asset", () =>
            {
                var c = new Cubemap(size, TextureFormat.RGBA32, true);
                for (int mip = 0; mip < c.mipmapCount; mip++)
                {
                    int n = Mathf.Max(1, size >> mip);
                    float blur = Mathf.Lerp(0.03f, 0.9f, mip / (float)(c.mipmapCount - 1));
                    foreach (var face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
                    {
                        var pixels = new Color[n * n];
                        for (int y = 0; y < n; y++)
                            for (int x = 0; x < n; x++)
                            {
                                float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                                var d = face switch
                                {
                                    CubemapFace.PositiveX => new Vector3(1, -v, -u),
                                    CubemapFace.NegativeX => new Vector3(-1, -v, u),
                                    CubemapFace.PositiveY => new Vector3(u, 1, v),
                                    CubemapFace.NegativeY => new Vector3(u, -1, -v),
                                    CubemapFace.PositiveZ => new Vector3(u, -v, 1),
                                    _ => new Vector3(-u, -v, -1)
                                };
                                pixels[y * n + x] = sky(d.normalized, blur);
                            }
                        c.SetPixels(pixels, face, mip);
                    }
                }
                c.Apply(false);
                return c;
            });
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
        }

        /// <summary>1 inside |value| &lt; half, fading over blur.</summary>
        private static float Band(float value, float half, float blur) =>
            Mathf.SmoothStep(1, 0, Mathf.InverseLerp(half - blur * 0.5f, half + blur, Mathf.Abs(value)));

        private static Color GarageSky(Vector3 d, float blur)
        {
            var c = Color.Lerp(new Color(0.12f, 0.13f, 0.15f), new Color(0.30f, 0.33f, 0.37f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.3f - blur, 0.25f + blur, d.y)));
            if (d.y <= 0.05f) return c;
            // Ceiling plane with three long light panels.
            float x = d.x / d.y, z = d.z / d.y, panels = 0;
            foreach (float row in new[] { -1.3f, 0, 1.3f }) panels += Band(x - row, 0.2f, blur) * Band(z, 2.6f, blur * 2);
            return Color.Lerp(c, new Color(1, 0.98f, 0.95f), Mathf.Clamp01(panels) * Mathf.Clamp01(d.y * 4));
        }

        private static Color NightSky(Vector3 d, float blur)
        {
            var c = Color.Lerp(new Color(0.10f, 0.12f, 0.15f), new Color(0.13f, 0.18f, 0.26f), Mathf.InverseLerp(-blur, blur, d.y));
            c += new Color(0.34f, 0.38f, 0.44f) * Band(d.y - 0.06f, 0.05f, blur * 0.6f) * 0.7f;
            if (d.y <= 0.05f || d.x >= 0) return c;
            // Row of floodlights along the left side of the strip.
            float z = d.z / -d.x, lamp = Band(d.y / -d.x - 0.75f, 0.10f, blur * 0.5f) * Band(Mathf.Repeat(z + 1, 2) - 1, 0.35f, blur);
            return Color.Lerp(c, new Color(0.92f, 0.96f, 1), lamp * 0.9f);
        }

        private static void CreateKairo(GameObject prefab)
        {
            var kairo = LoadOrCreate(Root + "ScriptableObjects/KairoC1.asset", () =>
            {
                var k = ScriptableObject.CreateInstance<VehicleDefinition>();
                k.id = "kairo_c1"; k.displayName = "Kairo C1"; k.performanceClass = "C";
                k.displacementLiters = 1.6f; k.massKg = 1080; k.layout = DriveLayout.FrontWheelDrive;
                // Fictional balance curve; 137.8 N·m at 6200 rpm is 120 hp.
                k.torqueCurve = new[] { P(1000, 95), P(2000, 125), P(3000, 142), P(4300, 152), P(5000, 149),
                    P(5600, 145), P(6200, 137.8f), P(6600, 122), P(7000, 100) };
                k.idleRpm = 900; k.launchRpm = 3000; k.redlineRpm = 6600; k.limiterRpm = 7000;
                k.gearRatios = new[] { 3.45f, 1.95f, 1.36f, 1.05f, 0.85f }; k.finalDrive = 4.1f;
                k.drivetrainEfficiency = 0.88f; k.shiftDelaySeconds = 0.25f;
                k.wheelbaseM = 2.52f; k.cgHeightM = 0.52f; k.tireRadiusM = 0.3f; k.drivenAxleLoad = 0.62f;
                k.stockTireGrip = 0.9f; k.slidingGripFactor = 0.8f; k.dragAreaM2 = 0.68f; k.rollingResistance = 0.013f;
                return k;
            });
            if (kairo.prefab != null && kairo.prefab == prefab) return;
            kairo.prefab = prefab;
            EditorUtility.SetDirty(kairo);
        }

        private static VehicleDefinition.TorquePoint P(float rpm, float torque) =>
            new VehicleDefinition.TorquePoint { rpm = rpm, torqueNm = torque };

        private static TireDefinition CreateSportTire() => LoadOrCreate(Root + "ScriptableObjects/TireSport.asset", () =>
        {
            var t = ScriptableObject.CreateInstance<TireDefinition>();
            t.id = "tire_sport"; t.grip = 1.05f; t.priceCredits = 600;
            return t;
        });

        private static Scene NewScene(Color background, Vector3 cameraPosition, Vector3 lookAt, out Camera camera)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.fieldOfView = 45;
            camera.farClipPlane = 600;
            camera.transform.position = cameraPosition;
            camera.transform.LookAt(lookAt);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.38f, 0.44f);
            RenderSettings.skybox = null;
            return scene;
        }

        private static void Sun(Vector3 euler, float intensity, Color color)
        {
            var light = new GameObject("Key Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(euler);
        }

        private static Material Mat(string name, Color color, float smoothness, float emission = 0)
        {
            return LoadOrCreate(Root + $"Art/{name}.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                if (emission > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetColor("_EmissionColor", color * emission);
                }
                return m;
            });
        }

        private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        private static void Wire(Object target, params (string field, Object value)[] references)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in references)
            {
                if (value == null) throw new BuildFailedException($"{target.GetType().Name}.{field} has no asset");
                so.FindProperty(field).objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBootScene()
        {
            var scene = NewScene(Brand.Carbon, Vector3.back, Vector3.zero, out _);
            Wire(new GameObject("Boot").AddComponent<BootController>(), ("logo", Logo));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Boot));
        }

        private static void BuildGarageScene()
        {
            // The car sits left of centre because the menu covers the right third.
            var scene = NewScene(Brand.Carbon, new Vector3(1.4f, 1.9f, 7.2f), new Vector3(-1.3f, 0.6f, 0), out _);
            Sun(new Vector3(48, 200, 0), 1.6f, new Color(1, 0.95f, 0.88f));
            Reflections("T_GarageReflections", GarageSky);
            var concrete = Mat("M_Concrete", new Color(0.22f, 0.25f, 0.29f), 0.35f);
            var wall = Mat("M_Wall", Brand.Asphalt, 0.2f);
            var accent = Mat("M_AccentOrange", Brand.Orange, 0.4f, 0.15f);
            var steel = Mat("M_Steel", new Color(0.45f, 0.49f, 0.53f), 0.6f);
            var room = new GameObject("Workshop").transform;
            Box(room, "Floor", new Vector3(0, -0.15f, 0), new Vector3(30, 0.1f, 20), concrete);
            Box(room, "BackWall", new Vector3(0, 2.9f, -5), new Vector3(30, 6, 0.2f), wall);
            Box(room, "AccentStrip", new Vector3(0, 3.1f, -4.88f), new Vector3(30, 0.07f, 0.05f), accent);
            Box(room, "Workbench", new Vector3(3.6f, 0.45f, -4.3f), new Vector3(3, 0.9f, 0.9f), steel);
            for (int i = 0; i < 3; i++)
                Box(room, "Cabinet" + i, new Vector3(-5.4f + i * 1.15f, 0.9f, -4.4f), new Vector3(1.05f, 1.9f, 0.8f), i == 1 ? accent : steel);
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platform.name = "Platform";
            platform.transform.SetParent(room, false);
            platform.transform.localPosition = new Vector3(0, -0.05f, 0);
            platform.transform.localScale = new Vector3(5, 0.05f, 5);
            platform.GetComponent<Renderer>().sharedMaterial = steel;
            var turntable = new GameObject("Turntable").transform;
            turntable.rotation = Quaternion.Euler(0, 35, 0);
            Wire(new GameObject("Garage").AddComponent<GarageController>(),
                ("vehicle", Kairo), ("sportTire", SportTire), ("turntable", turntable), ("logo", Logo));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Garage));
        }

        private static void BuildStripScene()
        {
            var scene = NewScene(new Color(0.045f, 0.06f, 0.085f), new Vector3(5, 2, -6), Vector3.up, out var camera);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = camera.backgroundColor;
            RenderSettings.fogStartDistance = 90;
            RenderSettings.fogEndDistance = 420;
            Sun(new Vector3(42, -60, 0), 1.3f, new Color(0.86f, 0.92f, 1));
            Reflections("T_StripReflections", NightSky);
            var asphalt = Mat("M_Asphalt", new Color(0.13f, 0.15f, 0.18f), 0.25f);
            var ground = Mat("M_Ground", new Color(0.09f, 0.12f, 0.11f), 0.05f);
            var paint = Mat("M_TrackPaint", Brand.Ice, 0.2f);
            var barrier = Mat("M_Barrier", new Color(0.5f, 0.54f, 0.58f), 0.2f);
            var accent = Mat("M_AccentOrange", Brand.Orange, 0.4f, 0.15f);
            var lamp = Mat("M_Floodlight", Brand.Ice, 0.5f, 3);

            // Z = 0 is the start line for the car's origin; the finish is exactly 402.336 m ahead.
            var strip = new GameObject("Strip").transform;
            Box(strip, "Ground", new Vector3(0, -0.2f, 250), new Vector3(160, 0.1f, 640), ground);
            Box(strip, "Racing Surface", new Vector3(0, -0.05f, 250), new Vector3(10, 0.1f, 600), asphalt);
            Box(strip, "Centre Line", new Vector3(0, 0.005f, 250), new Vector3(0.12f, 0.01f, 600), paint);
            Box(strip, "Start Line", new Vector3(0, 0.006f, 0), new Vector3(10, 0.012f, 0.3f), paint);
            Box(strip, "Finish Line", new Vector3(0, 0.006f, StripLength), new Vector3(10, 0.012f, 0.6f), accent);
            foreach (int side in new[] { -1, 1 })
            {
                Box(strip, "Barrier", new Vector3(side * 5.4f, 0.35f, 250), new Vector3(0.3f, 0.7f, 600), barrier);
                Box(strip, "Finish Post", new Vector3(side * 5.9f, 3, StripLength), new Vector3(0.35f, 6, 0.35f), barrier);
            }
            Box(strip, "Finish Beam", new Vector3(0, 6, StripLength), new Vector3(12.1f, 0.5f, 0.35f), accent);
            for (int z = 0; z <= 450; z += 50)
            {
                Box(strip, "Light Pole", new Vector3(-8, 4, z), new Vector3(0.2f, 8, 0.2f), barrier);
                Box(strip, "Floodlight", new Vector3(-7.6f, 8, z), new Vector3(1, 0.35f, 0.7f), lamp);
                Box(strip, "Distance Marker", new Vector3(-5.2f, 0.8f, z), new Vector3(0.1f, 0.35f, 1.2f), accent);
            }
            for (int i = 0; i < 9; i++)
                Box(strip, "Industrial Block", new Vector3(-32 - i % 3 * 7, 3 + i % 4 * 1.6f, 15 + i * 52), new Vector3(14, 6 + i % 4 * 3.2f, 26), ground);

            var car = new GameObject("Car Anchor").transform;
            car.position = new Vector3(2.4f, 0, 0);
            Wire(new GameObject("Strip Controller").AddComponent<StripController>(),
                ("vehicle", Kairo), ("sportTire", SportTire), ("carAnchor", car), ("raceCamera", camera));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Strip));
        }
    }
}
