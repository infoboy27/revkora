using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Revkora.Core;
using Revkora.Tuning;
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
            CreatePartCatalog();
            AssetDatabase.SaveAssets();
            if (overwrite || !Exists(ScenePath(SceneNames.Boot))) BuildBootScene();
            ImportControls();
            if (overwrite || !Exists(ScenePath(SceneNames.Garage))) BuildGarageScene();
            if (overwrite || !Exists(ScenePath(SceneNames.Strip))) BuildStripScene();
            if (overwrite || EditorBuildSettings.scenes.Length == 0) EditorBuildSettings.scenes = new[] { SceneNames.Boot, SceneNames.Garage, SceneNames.Strip }
                .Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("REVKORA_SETUP_OK");
        }

        // Opening a scene unloads unreferenced assets, so scene builders load these after NewScene.
        private static VehicleDefinition Kairo => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(Root + "ScriptableObjects/KairoC1.asset");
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
                // LOD0 models 3 mm shut lines, which alias into dots on phone screens; LOD1 draws them in the atlas.
                q.FindPropertyRelative("maximumLODLevel").intValue = levels[i].Item1 == "High" ? 0 : 1;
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
            var tire = CarTexture("tire", TextureWrapMode.Repeat, 2048);
            CarMaterial(importer, "rvk_paint_silver", "#B4BDC5", 0.75f, 0.9f, 0, atlas);
            CarMaterial(importer, "rvk_trim_carbon", "#11151B", 0, 0.35f);
            CarMaterial(importer, "rvk_glass", "#0B0F14", 0.1f, 0.95f);
            CarMaterial(importer, "rvk_rubber", "#FFFFFF", 0, 0.3f, 0, tire);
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
            // Values always come from this table, so an edit here also reaches materials that already exist.
            var material = LoadOrCreate(Root + $"Art/Vehicles/KairoC1/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetTexture("_BaseMap", map);
            if (emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                material.SetColor("_EmissionColor", color.linear * emission);
                material.SetTexture("_EmissionMap", map);
            }
            EditorUtility.SetDirty(material);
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
            var material = LoadOrCreate(Root + "Art/Vehicles/M_GroundShadow.mat", () => Transparent(texture));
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

        /// <summary>Car paint mirrors a Blender panorama of the scenery; Unity blurs its mipmaps for rougher surfaces.</summary>
        private static void Reflections(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureShape = TextureImporterShape.TextureCube;
            importer.sRGBTexture = importer.mipmapEnabled = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = 256;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
            settings.seamlessCubemap = true;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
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

        /// <summary>Provisional balance. Every part has a job: turbos lose low torque, traction limits power.</summary>
        private static void CreatePartCatalog()
        {
            Directory.CreateDirectory(Root + "ScriptableObjects/Resources");
            LoadOrCreate(Root + "ScriptableObjects/Resources/PartCatalog.asset", () =>
            {
                var c = ScriptableObject.CreateInstance<PartCatalog>();
                PartSpec Part(UpgradeSlot slot, int level, int price, string id = null) => new PartSpec
                    { id = id ?? $"{slot.ToString().ToLowerInvariant()}_{level}", slot = slot, level = level, priceCredits = price };
                PartSpec Torque(PartSpec p, float low, float high, float mass = 0) { p.torqueLow = low; p.torqueHigh = high; p.massKg = mass; return p; }
                PartSpec Gearbox(PartSpec p, float delay, float efficiency) { p.shiftDelayScale = delay; p.efficiencyBonus = efficiency; return p; }
                PartSpec Tire(PartSpec p, float grip) { p.tireGrip = grip; return p; }
                c.parts = new[]
                {
                    Torque(Part(UpgradeSlot.Engine, 1, 700), 1.04f, 1.05f), Torque(Part(UpgradeSlot.Engine, 2, 1500), 1.09f, 1.11f),
                    Torque(Part(UpgradeSlot.Intake, 1, 250), 1, 1.04f), Torque(Part(UpgradeSlot.Intake, 2, 550), 1, 1.07f),
                    Torque(Part(UpgradeSlot.Exhaust, 1, 300), 0.99f, 1.05f, -4), Torque(Part(UpgradeSlot.Exhaust, 2, 650), 0.97f, 1.09f, -9),
                    Torque(Part(UpgradeSlot.Turbo, 1, 1200), 0.97f, 1.18f, 12), Torque(Part(UpgradeSlot.Turbo, 2, 2400), 0.92f, 1.34f, 18),
                    Gearbox(Part(UpgradeSlot.Transmission, 1, 500), 0.72f, 0.01f), Gearbox(Part(UpgradeSlot.Transmission, 2, 1100), 0.48f, 0.02f),
                    Torque(Part(UpgradeSlot.Weight, 1, 400), 1, 1, -40), Torque(Part(UpgradeSlot.Weight, 2, 900), 1, 1, -90),
                    Tire(Part(UpgradeSlot.Tires, 1, 600, "tire_sport"), 1.05f), Tire(Part(UpgradeSlot.Tires, 2, 1100), 1.2f)
                };
                return c;
            });
        }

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

        /// <summary>Sprites from tools/blender/build_controls.py; square shapes stretch around their corners.</summary>
        private static void ImportControls()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art/UI/Resources/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                bool stretches = new[] { "button", "card", "frame" }.Contains(Path.GetFileNameWithoutExtension(path));
                importer.spriteBorder = stretches ? Vector4.one * 26 : Vector4.zero;
                importer.SaveAndReimport();
            }
        }

        private static void BuildGarageScene()
        {
            // The car sits left of centre because the menu covers the right third.
            var scene = NewScene(Brand.Carbon, new Vector3(1.4f, 1.9f, 7.2f), new Vector3(-1.3f, 0.6f, 0), out _);
            Sun(new Vector3(48, 200, 0), 1.6f, new Color(1, 0.95f, 0.88f));
            Reflections(Root + "Art/Garage/rvk_garage_reflection.png");
            BuildWorkshop();
            var turntable = new GameObject("Turntable").transform;
            turntable.rotation = Quaternion.Euler(0, 35, 0);
            Wire(new GameObject("Garage").AddComponent<GarageController>(),
                ("vehicle", Kairo), ("turntable", turntable), ("logo", Logo));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Garage));
        }

        /// <summary>Workshop from tools/blender/build_garage.py: three meshes whose unlit textures already contain the lighting.</summary>
        private static void BuildWorkshop()
        {
            const string folder = Root + "Art/Garage/";
            var room = (GameObject)PrefabUtility.InstantiatePrefab(SceneryModel(folder + "rvk_garage_workshop.fbx"));
            room.name = "Workshop";
            foreach (var renderer in room.GetComponentsInChildren<MeshRenderer>())
                Backdrop(renderer, Baked(folder + renderer.name + ".png"));

            LogoQuad(new Vector3(-2.75f, 3.2f, -4.87f), 180, 3.2f);
        }

        /// <summary>The approved logo on a sign. Mipmaps keep it clean at phone size.</summary>
        private static void LogoQuad(Vector3 position, float yaw, float width)
        {
            var logo = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Logo));
            if (!logo.mipmapEnabled) { logo.mipmapEnabled = true; logo.SaveAndReimport(); }
            var sign = LoadOrCreate(Root + "Art/Garage/M_GarageSign.mat", () =>
            {
                var m = Transparent(Logo.texture);
                m.SetColor("_BaseColor", Color.white);
                return m;
            });
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Sign Logo";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.position = position;
            quad.transform.rotation = Quaternion.Euler(0, yaw, 0);
            quad.transform.localScale = new Vector3(width, width * 540 / 2500, 1);
            Backdrop(quad.GetComponent<MeshRenderer>(), sign);
        }

        /// <summary>Unlit material for a texture that already holds surface and light.</summary>
        private static Material Baked(string path, int size = 2048, string shader = "Universal Render Pipeline/Unlit")
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(path);
            texture.sRGBTexture = texture.mipmapEnabled = true;
            texture.alphaSource = TextureImporterAlphaSource.None;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.wrapModeU = shader == SkyShader ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.wrapModeV = TextureWrapMode.Clamp;
            texture.anisoLevel = 4;
            texture.maxTextureSize = size;
            foreach (var (platform, format) in new[] { ("Android", TextureImporterFormat.ETC2_RGB4), ("iPhone", TextureImporterFormat.ASTC_6x6) })
                texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = platform, overridden = true, maxTextureSize = size, format = format });
            texture.SaveAndReimport();
            return LoadOrCreate(Path.ChangeExtension(path, ".mat"), () =>
                new Material(Shader.Find(shader)) { mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path) });
        }

        // Ignores fog, so the baked haze of the skyline survives at any distance.
        private const string SkyShader = "Sprites/Default";

        private static GameObject SceneryModel(string path)
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(path);
            model.importAnimation = model.importCameras = model.importLights = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void Backdrop(MeshRenderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Material Transparent(Texture2D texture)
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
        }

        private const string StripArt = Root + "Art/Strip/";

        /// <summary>Repeats the baked modules from tools/blender/build_strip.py along the track.</summary>
        private static void BuildStripScenery(Transform strip)
        {
            var kit = SceneryModel(StripArt + "rvk_strip_kit.fbx");
            foreach (var (part, spacing, count, size) in new[] { ("road", 50, 14, 4096), ("verge", 50, 14, 2048), ("yard", 150, 5, 2048), ("sky", 0, 1, 4096) })
            {
                var material = Baked(StripArt + "rvk_strip_" + part + ".png", size, part == "sky" ? SkyShader : "Universal Render Pipeline/Unlit");
                if (part == "sky") material.renderQueue = (int)RenderQueue.GeometryLast;
                var source = kit.GetComponentsInChildren<MeshFilter>().Single(f => f.name.EndsWith(part)).gameObject;
                for (int i = 0; i < count; i++)
                {
                    var holder = new GameObject(part + " " + i).transform;
                    holder.SetParent(strip, false);
                    holder.localPosition = new Vector3(0, 0, i * spacing);
                    Backdrop(Object.Instantiate(source, holder, false).GetComponent<MeshRenderer>(), material);
                }
            }
        }

        private static void BuildStripScene()
        {
            // Linear values shared with tools/blender/build_strip.py, so the ground fades into the skyline.
            var scene = NewScene(new Color(.0035f, .005f, .0095f).gamma, new Vector3(5, 2, -6), Vector3.up, out var camera);
            camera.farClipPlane = 1600;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.030f, .040f, .062f).gamma;
            RenderSettings.fogStartDistance = 90;
            RenderSettings.fogEndDistance = 520;
            Sun(new Vector3(42, -60, 0), 1.3f, new Color(0.86f, 0.92f, 1));
            Reflections(StripArt + "rvk_strip_reflection.png");
            var paint = Mat("M_TrackPaint", Brand.Ice, 0.2f);
            var barrier = Mat("M_Barrier", new Color(0.5f, 0.54f, 0.58f), 0.2f);
            var accent = Mat("M_AccentOrange", Brand.Orange, 0.4f, 0.15f);
            var gantry = Mat("M_Gantry", new Color(0.05f, 0.06f, 0.075f), 0.4f);

            // Z = 0 is the start line for the car's origin; the finish is exactly 402.336 m ahead.
            var strip = new GameObject("Strip").transform;
            BuildStripScenery(strip);
            Box(strip, "Start Line", new Vector3(0, 0.006f, 0), new Vector3(10, 0.012f, 0.3f), paint);
            Box(strip, "Finish Line", new Vector3(0, 0.006f, StripLength), new Vector3(10, 0.012f, 0.6f), accent);
            foreach (int side in new[] { -1, 1 })
                Box(strip, "Finish Post", new Vector3(side * 6.2f, 3.2f, StripLength), new Vector3(0.35f, 6.4f, 0.35f), barrier);
            Box(strip, "Finish Beam", new Vector3(0, 6.6f, StripLength), new Vector3(12.8f, 1.7f, 0.4f), gantry);
            Box(strip, "Finish Trim", new Vector3(0, 5.7f, StripLength), new Vector3(12.8f, 0.12f, 0.45f), accent);
            LogoQuad(new Vector3(0, 6.6f, StripLength - 0.25f), 0, 6);

            var car = new GameObject("Car Anchor").transform;
            car.position = new Vector3(2.4f, 0, 0);
            Wire(new GameObject("Strip Controller").AddComponent<StripController>(),
                ("vehicle", Kairo), ("carAnchor", car), ("raceCamera", camera));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Strip));
        }
    }
}
