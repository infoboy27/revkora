using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Revkora.Core;
using Revkora.Tuning;
using Revkora.UI;
using Revkora.Vehicles;
using TMPro;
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
    /// settings. Regenerate overwrites the three scenes, the car prefabs and project settings; balance assets are kept.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Root = "Assets/_REVKORA/";
        private static readonly (string folder, string id, string paint, float wheelRadius, float length)[] Cars =
        {
            ("KairoC1", "kairo_c1", "#B4BDC5", 0.3f, 3.93f), ("KairoR6", "kairo_r6", "#7E1017", 0.335f, 4.73f), ("VektorAster", "vektor_aster", "#1C4670", 0.32f, 4.56f)
        };
        /// <summary>Plate heights front and rear, then the middle of the door flag: height and distance ahead of the car's origin.</summary>
        private static readonly Dictionary<string, (float front, float rear, float flagY, float flagZ)> Dress = new Dictionary<string, (float, float, float, float)>
        {
            ["kairo_c1"] = (0.40f, 0.56f, 0.80f, 0.50f), ["kairo_r6"] = (0.52f, 0.688f, 0.77f, 0.20f), ["vektor_aster"] = (0.52f, 0.78f, 0.82f, 0.50f)
        };
        private const string SharedCarArt = Root + "Art/Vehicles/KairoC1/";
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
                "This overwrites the Boot, Garage and Strip scenes, the car prefabs and project settings.", "Overwrite", "Cancel")) return;
            Setup(true);
        }

        private static bool Exists(string path) => File.Exists(path);

        private static void Setup(bool overwrite)
        {
            ImportTextMeshPro();
            ConfigureSprites();
            ConfigureRendering(overwrite);
            if (overwrite || PlayerSettings.productName != "REVKORA") ConfigurePlayer();
            Directory.CreateDirectory(Root + "ScriptableObjects/Resources");
            foreach (var car in Cars)
            {
                string path = Root + $"Prefabs/{car.folder}.prefab";
                CreateVehicle(car.folder, car.id, overwrite || !Exists(path) ? BuildCarPrefab(car, path) : AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            CreateWheelCatalog();
            ConfigureFlags();
            var showroom = LoadOrCreate(Root + "ScriptableObjects/Resources/VehicleCatalog.asset", () => ScriptableObject.CreateInstance<VehicleCatalog>());
            showroom.vehicles = Cars.Select(c => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(Root + $"ScriptableObjects/{c.folder}.asset")).ToArray();
            EditorUtility.SetDirty(showroom);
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
            var levels = new[] { ("Low", 0.75f, 1, 0f), ("Medium", 1f, 2, 40f), ("High", 1f, 4, 80f), ("Ultra", 1f, 4, 80f) };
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
                // Weak phones pay for HDR in memory bandwidth, and only the glow of High and Ultra needs it.
                bool strong = name == "High" || name == "Ultra";
                urp.supportsHDR = strong;
                EditorUtility.SetDirty(urp);
                var cost = new SerializedObject(urp);
                cost.FindProperty("m_AdditionalLightsRenderingMode").intValue = strong ? 1 : 0;
                cost.FindProperty("m_MainLightShadowsSupported").boolValue = shadows > 0;
                cost.FindProperty("m_MainLightShadowmapResolution").intValue = name == "Ultra" ? 4096 : strong ? 2048 : 1024;
                cost.FindProperty("m_SoftShadowsSupported").boolValue = strong;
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
                q.FindPropertyRelative("maximumLODLevel").intValue = i >= 2 ? 0 : 1;
                q.FindPropertyRelative("lodBias").floatValue = new[] { 0.3f, 0.4f, 0.7f, 1.5f }[i];
                q.FindPropertyRelative("anisotropicTextures").intValue = i == 3 ? 2 : i == 2 ? 1 : 0;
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

            // Low and Medium load the car atlases at 1024 px; the scenery keeps its size on every level.
            if (!TextureMipmapLimitGroups.HasGroup(CarTextures)) TextureMipmapLimitGroups.CreateGroup(CarTextures);
            for (int i = 0; i < levels.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.SetTextureMipmapLimitSettings(CarTextures, new TextureMipmapLimitSettings
                { limitBiasMode = TextureMipmapLimitBiasMode.OffsetGlobalLimit, limitBias = i < 2 ? 1 : 0 });
            }
            QualitySettings.SetQualityLevel(2, false);
        }

        private const string CarTextures = "Cars";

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
            // The automatic graphics level reads GPU times.
            PlayerSettings.enableFrameTimingStats = true;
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

        private static GameObject BuildCarPrefab((string folder, string id, string paint, float wheelRadius, float length) car, string path)
        {
            string art = Root + $"Art/Vehicles/{car.folder}/", prefix = $"rvk_vehicle_{car.id}_", CarModel = art + $"rvk_vehicle_{car.id}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(CarModel);
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            // FBX drops metallic and emission strength, so the car uses project materials matched by name.
            var atlas = CarTexture(art + prefix + "atlas.png", TextureWrapMode.Clamp, 2048);
            var tire = CarTexture(SharedCarArt + "rvk_vehicle_kairo_c1_tire.png", TextureWrapMode.Repeat, 2048);
            // Paint and lamps use the atlas of their own car; the other materials are shared.
            CarMaterial(importer, art, "rvk_paint_silver", car.paint, 0.6f, 0.92f, 0, atlas);
            CarMaterial(importer, SharedCarArt, "rvk_trim_carbon", "#11151B", 0, 0.45f);
            CarMaterial(importer, SharedCarArt, "rvk_glass", "#8296A6", 0.9f, 0.97f);
            CarMaterial(importer, SharedCarArt, "rvk_rubber", "#FFFFFF", 0, 0.3f, 0, tire);
            CarMaterial(importer, SharedCarArt, "rvk_alloy", "#B4BBC2", 0.95f, 0.78f);
            CarMaterial(importer, art, "rvk_lamp_front", "#E6F0FA", 0, 0.9f, 2.2f, atlas);
            CarMaterial(importer, art, "rvk_lamp_rear", "#D0222A", 0, 0.92f, 0.8f, atlas);
            CarMaterial(importer, SharedCarArt, "rvk_accent", "#F97316", 0.2f, 0.6f);
            importer.SaveAndReimport();

            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CarModel));
            var root = new GameObject(car.folder, typeof(LODGroup), typeof(VehicleVisual));
            foreach (var mesh in source.GetComponentsInChildren<MeshRenderer>())
            {
                string id = mesh.name.Substring(prefix.Length, mesh.name.Length - prefix.Length - "_lod0".Length);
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
            AddGroundShadow(root.transform, car.length);
            AddPlatesAndFlags(root, car.id, car.wheelRadius, art);
            root.GetComponent<VehicleVisual>().WheelRadius = car.wheelRadius;
            root.GetComponent<VehicleVisual>().RebuildLods();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(source);
            return prefab;
        }

        /// <summary>Meshes from build_car.py --wheels, grouped by design, side and level of detail.</summary>
        private static void CreateWheelCatalog()
        {
            const string model = Root + "Art/Vehicles/Wheels/rvk_wheels.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var meshes = AssetDatabase.LoadAllAssetsAtPath(model).OfType<Mesh>().ToDictionary(m => m.name);
            Mesh[] Side(string id, string side) => Enumerable.Range(0, VehicleVisual.LodCount).Select(i => meshes[$"rvk_wheel_{id}_{side}_lod{i}"]).ToArray();
            var catalog = LoadOrCreate(Root + "ScriptableObjects/Resources/WheelCatalog.asset", () => ScriptableObject.CreateInstance<WheelCatalog>());
            catalog.styles = new[] { ("five", 400), ("ten", 400), ("trident", 600), ("turbine", 700), ("twin7", 900) }
                .Select(w => new WheelStyle { id = w.Item1, priceCredits = w.Item2, left = Side(w.Item1, "L"), right = Side(w.Item1, "R") }).ToArray();
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Flags are drawn by tools/art/build_flags.py. They stay readable because plates copy their pixels.</summary>
        private static void ConfigureFlags()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art/Flags" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.isReadable = importer.mipmapEnabled = importer.sRGBTexture = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        private static void AddPlatesAndFlags(GameObject root, string id, float wheelRadius, string art)
        {
            var dress = Dress[id];
            var plate = LoadOrCreate(SharedCarArt + "rvk_plate.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            plate.SetFloat("_Smoothness", 0.35f);
            var flag = LoadOrCreate(SharedCarArt + "rvk_flag.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            flag.SetFloat("_Smoothness", 0.6f);
            EditorUtility.SetDirty(plate);
            EditorUtility.SetDirty(flag);

            var body = root.GetComponentsInChildren<MeshFilter>().Where(f => f.name.EndsWith("_lod0") || f.name.EndsWith("_lod1"))
                .Where(f => { var s = f.GetComponentInParent<PartSlot>(); return s != null && !s.slotId.StartsWith("wheel_") && !s.slotId.StartsWith("brake_"); }).ToArray();
            var points = body.SelectMany(f => f.sharedMesh.vertices.Select(f.transform.TransformPoint)).ToArray();
            var plates = new List<Object>();
            var texts = new List<Object>();
            var size = new Vector2(0.42f, 0.138f);
            foreach (int end in new[] { 1, -1 })
            {
                float height = end > 0 ? dress.front : dress.rear;
                float reach = points.Where(p => Mathf.Abs(p.x) < size.x / 2 + 0.03f && Mathf.Abs(p.y - height) < size.y / 2 + 0.02f).Max(p => p.z * end);
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = end > 0 ? "plate_front" : "plate_rear";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(root.transform, false);
                quad.transform.localPosition = new Vector3(0, height, (reach + 0.008f) * end);
                quad.transform.localRotation = Quaternion.Euler(0, end > 0 ? 180 : 0, 0);
                quad.transform.localScale = new Vector3(size.x, size.y, 1);
                Backdrop(quad.GetComponent<MeshRenderer>(), plate);
                quad.GetComponent<MeshRenderer>().reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                plates.Add(quad.GetComponent<Renderer>());
                var text = new GameObject("plate_text").AddComponent<TextMeshPro>();
                text.transform.SetParent(root.transform, false);
                text.transform.localPosition = quad.transform.localPosition + new Vector3(0, 0, 0.003f * end);
                text.transform.localRotation = quad.transform.localRotation;
                text.rectTransform.sizeDelta = size;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0.1f;
                text.fontSizeMax = 1.6f;
                text.font = Inter(UiFactory.Weight.Bold);
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.color = Brand.Carbon;
                text.text = "REVKORA";
                texts.Add(text);
            }

            var flags = new List<Object>();
            var skins = body.Where(f => f.name.EndsWith("_lod0")).Select(f => { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; return c; }).ToArray();
            UnityEngine.Physics.SyncTransforms();
            foreach (int side in new[] { -1, 1 })
            {
                var decal = new GameObject(side < 0 ? "flag_left" : "flag_right", typeof(MeshFilter), typeof(MeshRenderer));
                decal.transform.SetParent(root.transform, false);
                string path = art + $"rvk_vehicle_{id}_{decal.name}.asset";
                var mesh = LoadOrCreate(path, () => new Mesh());
                Drape(mesh, skins, side, new Vector3(0, dress.flagY, dress.flagZ), new Vector2(0.27f, 0.18f));
                EditorUtility.SetDirty(mesh);
                decal.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = decal.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = flag;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                flags.Add(renderer);
            }
            foreach (var c in skins) Object.DestroyImmediate(c);

            var so = new SerializedObject(root.AddComponent<VehicleStyle>());
            foreach (var (field, values) in new[] { ("plates", plates), ("flags", flags), ("plateTexts", texts) })
            {
                var array = so.FindProperty(field);
                array.arraySize = values.Count;
                for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.FindProperty("wheelRadius").floatValue = wheelRadius;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Lays a small grid on the side of the body so a sticker follows its curves.</summary>
        private static void Drape(Mesh mesh, MeshCollider[] skins, int side, Vector3 centre, Vector2 size)
        {
            const int nx = 10, ny = 7;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float u = (float)i / nx, w = (float)j / ny;
                    // Seen from outside, left to right runs forwards on the right-hand side and backwards on the other.
                    var from = new Vector3(side * 2, centre.y + (w - 0.5f) * size.y, centre.z + (u - 0.5f) * size.x * side);
                    var ray = new Ray(from, Vector3.left * side);
                    var hits = skins.Select(c => (ok: c.Raycast(ray, out var h, 2), h)).Where(x => x.ok).OrderBy(x => x.h.distance).ToArray();
                    if (hits.Length == 0) throw new BuildFailedException($"No body behind the door flag at {from}");
                    v.Add(hits[0].h.point + hits[0].h.normal * 0.006f);
                    n.Add(hits[0].h.normal);
                    uv.Add(new Vector2(u, w));
                    if (i == nx || j == ny) continue;
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Textures multiply the material colour, so paint colours keep working. Low and Medium drop the largest size.</summary>
        private static Texture2D CarTexture(string path, TextureWrapMode wrap, int size)
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(path);
            texture.textureType = TextureImporterType.Default;
            texture.sRGBTexture = texture.mipmapEnabled = true;
            texture.alphaSource = TextureImporterAlphaSource.None;
            texture.wrapMode = wrap;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 4;
            texture.mipmapLimitGroupName = CarTextures;
            texture.maxTextureSize = size;
            foreach (var (platform, format) in new[] { ("Android", TextureImporterFormat.ETC2_RGB4), ("iPhone", TextureImporterFormat.ASTC_6x6) })
                texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = platform, overridden = true, maxTextureSize = size, format = format
                });
            texture.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void CarMaterial(ModelImporter importer, string folder, string name, string hex, float metallic, float smoothness, float emission = 0, Texture2D map = null)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            // Values always come from this table, so an edit here also reaches materials that already exist.
            var material = LoadOrCreate(folder + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            if (name.Contains("paint")) material.shader = Shader.Find("REVKORA/CarPaint");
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
        private static void AddGroundShadow(Transform car, float length)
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
            quad.transform.localScale = new Vector3(2.15f, length + 0.42f, 1);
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

        /// <summary>Fictional balance. Existing assets keep their values; only the prefab link is refreshed.</summary>
        private static void CreateVehicle(string folder, string id, GameObject prefab)
        {
            var car = LoadOrCreate(Root + $"ScriptableObjects/{folder}.asset", () =>
            {
                var k = ScriptableObject.CreateInstance<VehicleDefinition>();
                k.id = id;
                k.idleRpm = 900; k.launchRpm = 3000; k.redlineRpm = 6600; k.limiterRpm = 7000;
                k.stockTireGrip = 0.9f; k.slidingGripFactor = 0.8f; k.rollingResistance = 0.013f;
                if (id == "kairo_r6") KairoR6(k);
                else if (id == "vektor_aster") VektorAster(k);
                else KairoC1(k);
                return k;
            });
            if (car.prefab != null && car.prefab == prefab) return;
            car.prefab = prefab;
            EditorUtility.SetDirty(car);
        }

        private static void KairoC1(VehicleDefinition k)
        {
            k.displayName = "Kairo C1"; k.performanceClass = "C"; k.displacementLiters = 1.6f; k.massKg = 1080;
            k.layout = DriveLayout.FrontWheelDrive; k.drivenAxleLoad = 0.62f;
            // 137.8 N·m at 6200 rpm is 120 hp.
            k.torqueCurve = new[] { P(1000, 95), P(2000, 125), P(3000, 142), P(4300, 152), P(5000, 149),
                P(5600, 145), P(6200, 137.8f), P(6600, 122), P(7000, 100) };
            k.gearRatios = new[] { 3.45f, 1.95f, 1.36f, 1.05f, 0.85f }; k.finalDrive = 4.1f;
            k.drivetrainEfficiency = 0.88f; k.shiftDelaySeconds = 0.25f;
            k.wheelbaseM = 2.52f; k.cgHeightM = 0.52f; k.tireRadiusM = 0.3f; k.dragAreaM2 = 0.68f;
        }

        /// <summary>Naturally aspirated 3.8 L six with rear drive: about 290 hp at 6200 rpm.</summary>
        private static void KairoR6(VehicleDefinition k)
        {
            k.displayName = "Kairo R6"; k.performanceClass = "A"; k.displacementLiters = 3.8f; k.cylinders = 6; k.massKg = 1490; k.priceCredits = 6000;
            k.layout = DriveLayout.RearWheelDrive; k.drivenAxleLoad = 0.48f;
            k.torqueCurve = new[] { P(1000, 250), P(2000, 315), P(3000, 352), P(4200, 372), P(5000, 364),
                P(5600, 351), P(6200, 333), P(6600, 300), P(7000, 250) };
            k.gearRatios = new[] { 3.3f, 2.1f, 1.55f, 1.22f, 1f, 0.82f }; k.finalDrive = 3.5f;
            k.drivetrainEfficiency = 0.87f; k.shiftDelaySeconds = 0.24f; k.engineInertiaKgM2 = 0.32f;
            k.wheelbaseM = 2.72f; k.cgHeightM = 0.5f; k.tireRadiusM = 0.335f; k.dragAreaM2 = 0.69f; k.stockTireGrip = 0.95f;
        }

        /// <summary>Factory-turbo 2.0 L with all-wheel drive: about 240 hp, strong launch and heavy driveline.</summary>
        private static void VektorAster(VehicleDefinition k)
        {
            k.displayName = "Vektor Aster"; k.performanceClass = "B"; k.displacementLiters = 2; k.factoryTurbo = true; k.massKg = 1510; k.priceCredits = 7500;
            k.layout = DriveLayout.AllWheelDrive; k.drivenAxleLoad = 1;
            k.torqueCurve = new[] { P(1000, 150), P(2000, 265), P(2600, 325), P(3600, 335), P(4600, 325),
                P(5400, 303), P(6000, 285), P(6600, 245), P(7000, 200) };
            k.gearRatios = new[] { 3.4f, 2.05f, 1.45f, 1.12f, 0.92f, 0.76f }; k.finalDrive = 3.9f;
            k.drivetrainEfficiency = 0.83f; k.shiftDelaySeconds = 0.22f;
            k.wheelbaseM = 2.7f; k.cgHeightM = 0.53f; k.tireRadiusM = 0.32f; k.dragAreaM2 = 0.66f;
        }

        private static VehicleDefinition.TorquePoint P(float rpm, float torque) =>
            new VehicleDefinition.TorquePoint { rpm = rpm, torqueNm = torque };

        /// <summary>Provisional balance. Every part has a job: turbos lose low torque, traction limits power.</summary>
        private static void CreatePartCatalog()
        {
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

        /// <summary>Static distance-field font made once from the Inter files, so the builds carry only the characters in use.</summary>
        private static TMP_FontAsset Inter(UiFactory.Weight weight)
        {
            string path = Root + $"Art/Fonts/Resources/Fonts/Inter-{weight} SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            var source = AssetDatabase.LoadAssetAtPath<Font>(Root + $"Art/Fonts/Inter-{weight}.ttf");
            asset = TMP_FontAsset.CreateFontAsset(source, 60, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            var characters = string.Concat(Enumerable.Range(32, 95).Concat(Enumerable.Range(161, 95)).Where(c => c != 173).Select(c => (char)c)) + "–—‘’“”•…→■";
            if (!asset.TryAddCharacters(characters, out string missing)) Debug.LogWarning($"Inter {weight} lacks: {missing}");
            asset.name = $"Inter-{weight} SDF";
            asset.atlasTexture.name = asset.name + " Atlas";
            asset.material.name = asset.name + " Material";
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>Sprites from tools/blender/build_controls.py and tools/art/build_ui.py; square shapes stretch around their corners.</summary>
        private static void ImportControls()
        {
            foreach (UiFactory.Weight weight in System.Enum.GetValues(typeof(UiFactory.Weight))) Inter(weight);
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art/UI/Resources/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                bool stretches = new[] { "button", "card", "frame", "card_frame" }.Contains(Path.GetFileNameWithoutExtension(path));
                importer.spriteBorder = stretches ? Vector4.one * 26 : Vector4.zero;
                // Flat shapes are drawn at twice their size on the 1080-line canvas.
                importer.spritePixelsPerUnit = stretches ? 200 : 100;
                importer.SaveAndReimport();
            }
        }

        private static void BuildGarageScene()
        {
            // The car sits left of centre because the menu covers the right third.
            var scene = NewScene(Brand.Carbon, new Vector3(1.4f, 1.9f, 7.2f), new Vector3(-1.3f, 0.6f, 0), out var camera);
            Sun(new Vector3(48, 200, 0), 1.6f, new Color(1, 0.95f, 0.88f));
            Reflections(Root + "Art/Garage/rvk_garage_reflection.png");
            BuildWorkshop();
            BuildSceneQuality(camera, new Vector3(0, 0.002f, 0), new Vector2(4.9f, 4.9f), true, 0.6f, 0.6f, 30);
            var turntable = new GameObject("Turntable").transform;
            turntable.rotation = Quaternion.Euler(0, 35, 0);
            Wire(new GameObject("Garage").AddComponent<GarageController>(),
                ("turntable", turntable), ("dyno", BuildDynoBay()), ("banner", BuildBanner()), ("trophies", BuildTrophyShelf()), ("logo", Logo));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Garage));
        }

        /// <summary>Glow and floor reflection of the stronger levels; SceneQuality switches them.</summary>
        private static void BuildSceneQuality(Camera camera, Vector3 floor, Vector2 size, bool round, float strength, float blur, float fade)
        {
            var root = new GameObject("Scene Quality");
            root.SetActive(false);
            var profile = LoadOrCreate(Root + "Settings/Glow.asset", () => ScriptableObject.CreateInstance<VolumeProfile>());
            if (!profile.TryGet<Bloom>(out var bloom))
            {
                bloom = profile.Add<Bloom>();
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.4f);
            bloom.scatter.Override(0.55f);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);
            var glow = root.AddComponent<Volume>();
            glow.isGlobal = true;
            glow.sharedProfile = profile;
            glow.enabled = false;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Floor Mirror";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.SetPositionAndRotation(floor, Quaternion.Euler(90, 0, 0));
            quad.transform.localScale = new Vector3(size.x, size.y, 1);
            var material = LoadOrCreate(Root + $"Art/Shaders/M_Mirror{(round ? "Garage" : "Strip")}.mat", () => new Material(Shader.Find("REVKORA/Mirror")));
            material.SetFloat("_Strength", strength);
            material.SetFloat("_Blur", blur);
            material.SetFloat("_Fade", fade);
            material.SetFloat("_Round", round ? 1 : 0);
            EditorUtility.SetDirty(material);
            Backdrop(quad.GetComponent<MeshRenderer>(), material);
            quad.GetComponent<MeshRenderer>().enabled = false;
            var mirror = quad.AddComponent<FloorMirror>();
            mirror.enabled = false;
            Wire(root.AddComponent<SceneQuality>(), ("view", camera), ("glow", glow), ("mirror", mirror));
            root.SetActive(true);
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

        /// <summary>The player's flag on the back wall; the garage sets its texture and hides it without a flag.</summary>
        private static Renderer BuildBanner()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Flag Banner";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.position = new Vector3(0.1f, 3.2f, -4.86f);
            quad.transform.rotation = Quaternion.Euler(0, 180, 0);
            quad.transform.localScale = new Vector3(1.32f, 0.88f, 1);
            Backdrop(quad.GetComponent<MeshRenderer>(), LoadOrCreate(Root + "Art/Garage/M_Banner.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f));
                return m;
            }));
            return quad.GetComponent<Renderer>();
        }

        /// <summary>Trophy from tools/blender/build_trophy.py, standing on its base and facing +Z, with the tinted metal in the first slot.</summary>
        private static MeshRenderer NewTrophy(string name, Transform parent)
        {
            const string model = Root + "Art/Garage/rvk_trophy.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            CarMaterial(importer, Root + "Art/Garage/", "rvk_trophy_metal", "#FFB833", 0.6f, 0.8f, 0.3f);
            CarMaterial(importer, Root + "Art/Garage/", "rvk_trophy_accent", "#D6E4EF", 0.2f, 0.75f, 0.35f);
            CarMaterial(importer, Root + "Art/Garage/", "rvk_trophy_base", "#1A1F27", 0.2f, 0.8f);
            importer.SaveAndReimport();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(model).GetComponentInChildren<MeshRenderer>();
            if (!source.sharedMaterials[0].name.EndsWith("metal")) throw new BuildFailedException("The trophy metal must be the first material");
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>Six trophies on a wall shelf, left of the flag, tinted per category at run time.</summary>
        private static TrophyShelf BuildTrophyShelf()
        {
            var wood = LoadOrCreate(Root + "Art/Garage/M_TrophyShelf.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.19f));
                return m;
            });

            var shelf = new GameObject("Trophy Shelf").AddComponent<TrophyShelf>();
            shelf.transform.position = new Vector3(2.0f, 2.85f, -4.62f);
            Box(shelf.transform, "Board", new Vector3(0, -0.03f, 0), new Vector3(2.1f, 0.06f, 0.36f), wood);
            var cups = new List<Object>();
            for (int i = 0; i < 6; i++)
            {
                var renderer = NewTrophy("Trophy " + i, shelf.transform);
                var go = renderer.gameObject;
                // Newest first, from the flag outwards.
                go.transform.localPosition = new Vector3(-0.85f + i * 0.34f, 0, 0.02f);
                cups.Add(renderer);
            }
            var so = new SerializedObject(shelf);
            var array = so.FindProperty("trophies");
            array.arraySize = cups.Count;
            for (int i = 0; i < cups.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = cups[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return shelf;
        }

        /// <summary>Parts that only appear during a dyno run: straps and a second roller set for all-wheel drive.</summary>
        private static DynoBay BuildDynoBay()
        {
            const float floor = -0.1f, axle = 0.03f;
            var bay = new GameObject("Dyno Bay").transform;
            bay.position = new Vector3(4.15f, 0, -1f);
            var dark = Mat("M_Gantry", new Color(0.05f, 0.06f, 0.075f), 0.4f);
            var steel = Mat("M_Roller", new Color(0.5f, 0.54f, 0.58f), 0.55f);
            var accent = Mat("M_AccentOrange", Brand.Orange, 0.4f, 0.15f);
            var second = new GameObject("Second Rollers").transform;
            second.SetParent(bay, false);
            foreach (int side in new[] { -1, 1 })
            {
                Box(second, "Deck", new Vector3(0, floor + 0.11f, side * 0.62f), new Vector3(2.8f, 0.22f, 0.34f), dark);
                Box(second, "Edge", new Vector3(0, floor + 0.222f, side * 0.74f), new Vector3(2.8f, 0.006f, 0.08f), accent);
                foreach (float z in new[] { -0.24f, 0.24f })
                {
                    var roller = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    roller.name = "Roller";
                    Object.DestroyImmediate(roller.GetComponent<Collider>());
                    roller.transform.SetParent(second, false);
                    roller.transform.localPosition = new Vector3(side * 0.82f, axle, z);
                    roller.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    roller.transform.localScale = new Vector3(0.34f, 0.52f, 0.34f);
                    roller.GetComponent<Renderer>().sharedMaterial = steel;
                }
            }
            // Box marks its objects static, which would freeze a part that moves.
            foreach (var t in second.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            var straps = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                straps[i] = Box(bay, "Strap", Vector3.zero, Vector3.one, accent).transform;
                straps[i].gameObject.isStatic = false;
                straps[i].gameObject.SetActive(false);
            }
            second.gameObject.SetActive(false);
            var component = bay.gameObject.AddComponent<DynoBay>();
            Wire(component, ("secondRollers", second.gameObject));
            var so = new SerializedObject(component);
            so.FindProperty("floor").floatValue = floor;
            so.FindProperty("axle").floatValue = axle;
            so.FindProperty("straps").arraySize = 2;
            for (int i = 0; i < 2; i++) so.FindProperty("straps").GetArrayElementAtIndex(i).objectReferenceValue = straps[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return component;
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

        /// <summary>Light tree between the lanes: two columns of three ambers, green and red.</summary>
        private static StartTree BuildStartTree(Transform strip, Material body)
        {
            var root = new GameObject("Start Tree").transform;
            root.SetParent(strip, false);
            root.localPosition = new Vector3(0, 0, 8.5f);
            Box(root, "Base", new Vector3(0, 0.08f, 0), new Vector3(0.7f, 0.16f, 0.5f), body);
            Box(root, "Post", new Vector3(0, 0.55f, 0), new Vector3(0.14f, 0.9f, 0.14f), body);
            Box(root, "Head", new Vector3(0, 1.72f, 0), new Vector3(0.66f, 1.56f, 0.16f), body);
            root.localScale = Vector3.one * 1.65f;
            var lamp = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/UI/Resources/UI/lamp.png");
            var glow = LoadOrCreate(StripArt + "T_Glow.asset", () =>
            {
                var t = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2.4f)));
                    }
                t.Apply();
                return t;
            });
            Material Tinted(string name, Texture2D texture, Color color) => LoadOrCreate(StripArt + name + ".mat", () =>
            {
                var m = Transparent(texture);
                m.SetColor("_BaseColor", color);
                return m;
            });
            var amber = new Color(1, 0.62f, 0.12f);
            var green = new Color(0.25f, 1, 0.45f);
            var red = new Color(1, 0.22f, 0.2f);
            var off = Tinted("M_LampOff", lamp, new Color(0.16f, 0.18f, 0.21f));
            var lit = new[] { Tinted("M_LampAmber", lamp, amber), Tinted("M_LampGreen", lamp, green), Tinted("M_LampRed", lamp, red) };
            var halo = new[] { Tinted("M_GlowAmber", glow, amber), Tinted("M_GlowGreen", glow, green), Tinted("M_GlowRed", glow, red) };
            var lamps = new System.Collections.Generic.List<Object>();
            var glows = new System.Collections.Generic.List<Object>();
            Renderer Quad(Transform parent, string name, Vector3 at, float size, Material material)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = name;
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(parent, false);
                quad.transform.localPosition = at;
                quad.transform.localScale = Vector3.one * size;
                Backdrop(quad.GetComponent<MeshRenderer>(), material);
                return quad.GetComponent<Renderer>();
            }
            for (int lane = 0; lane < 2; lane++)
                for (int i = 0; i < StartTree.LampsPerLane; i++)
                {
                    var at = new Vector3(lane == 0 ? -0.17f : 0.17f, 2.32f - i * 0.3f, -0.09f);
                    lamps.Add(Quad(root, $"Lamp {lane} {i}", at, 0.3f, off));
                    var shine = Quad(root, $"Glow {lane} {i}", at + Vector3.back * 0.02f, 1.1f, halo[Mathf.Max(0, i - 2)]).gameObject;
                    shine.SetActive(false);
                    glows.Add(shine);
                }
            var tree = root.gameObject.AddComponent<StartTree>();
            Wire(tree, ("off", off));
            var so = new SerializedObject(tree);
            foreach (var (field, values) in new[] { ("lit", lit.Cast<Object>().ToList()), ("lamps", lamps), ("glows", glows) })
            {
                var array = so.FindProperty(field);
                array.arraySize = values.Count;
                for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return tree;
        }

        private static Celebration BuildCelebration()
        {
            var root = new GameObject("Celebration").AddComponent<Celebration>();
            var paper = LoadOrCreate(StripArt + "M_Confetti.mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetFloat("_Cull", (float)CullMode.Off);
                return m;
            });
            var go = new GameObject("Confetti", typeof(ParticleSystem));
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(-0.3f, 4.2f, 1.6f);
            var particles = go.GetComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = 0.045f;
            var colours = new Gradient { mode = GradientMode.Fixed };
            colours.SetKeys(new[] { new GradientColorKey(Brand.Orange, 0.4f), new GradientColorKey(Brand.Ice, 0.7f), new GradientColorKey(Brand.Green, 0.88f), new GradientColorKey(Brand.Red, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5.5f, 2.4f, 5);
            var turn = particles.rotationOverLifetime;
            turn.enabled = true;
            turn.separateAxes = true;
            turn.x = turn.y = new ParticleSystem.MinMaxCurve(-4, 4);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            renderer.sharedMaterial = paper;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var trophy = NewTrophy("Title Trophy", root.transform);
            trophy.transform.localPosition = new Vector3(1.5f, 0, 2.1f);
            trophy.transform.localScale = Vector3.one * 2.3f;
            var plaque = new GameObject("Plaque").AddComponent<TextMeshPro>();
            plaque.transform.SetParent(trophy.transform, false);
            // The front of the column leans back by 4.8 degrees.
            plaque.transform.localPosition = new Vector3(0, 0.165f, 0.0555f);
            plaque.transform.localRotation = Quaternion.Euler(4.8f, 180, 0);
            plaque.rectTransform.sizeDelta = new Vector2(0.165f, 0.13f);
            plaque.font = Inter(UiFactory.Weight.Bold);
            plaque.enableAutoSizing = true;
            plaque.fontSizeMin = 0.05f;
            plaque.fontSizeMax = 0.24f;
            plaque.alignment = TextAlignmentOptions.Center;
            plaque.color = Brand.Ice;
            trophy.gameObject.SetActive(false);
            Wire(root, ("confetti", particles), ("trophy", trophy), ("plaque", plaque));
            return root;
        }

        private static Renderer Board(Transform parent, string name, Vector3 centre, Quaternion rotation, Vector2 size, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = centre;
            quad.transform.localRotation = rotation;
            quad.transform.localScale = new Vector3(size.x, size.y, 1);
            Backdrop(quad.GetComponent<MeshRenderer>(), material);
            quad.isStatic = true;
            return quad.GetComponent<Renderer>();
        }

        private static void Lettering(Transform parent, string text, Vector3 centre, Vector2 size, Color color)
        {
            var label = new GameObject("Text " + text).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = centre;
            label.rectTransform.sizeDelta = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 1;
            label.fontSizeMax = 60;
            label.font = Inter(UiFactory.Weight.Bold);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = color;
            label.text = text;
        }

        /// <summary>Checkered line and gantry bands with lamps, so the finish reads from far away.</summary>
        private static void BuildFinish(Transform strip, Material gantry)
        {
            var checker = LoadOrCreate(StripArt + "T_Checker.asset", () =>
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                t.SetPixels(new[] { Color.white, new Color(0.02f, 0.02f, 0.025f), new Color(0.02f, 0.02f, 0.025f), Color.white });
                t.Apply();
                return t;
            });
            Material Checks(string name, float columns, float rows, float light) => LoadOrCreate(StripArt + name + ".mat", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetTexture("_BaseMap", checker);
                m.SetTextureScale("_BaseMap", new Vector2(columns / 2, rows / 2));
                m.SetColor("_BaseColor", new Color(light, light, light));
                return m;
            });
            Board(strip, "Finish Line", new Vector3(0, 0.014f, StripLength), Quaternion.Euler(90, 0, 0), new Vector2(10, 1.5f), Checks("M_CheckerLine", 20, 3, 0.62f));
            var band = Checks("M_CheckerBand", 32, 2, 0.9f);
            foreach (float y in new[] { 5.1f, 8.1f })
            {
                Box(strip, "Finish Band", new Vector3(0, y, StripLength), new Vector3(12.8f, 0.8f, 0.3f), gantry);
                Board(strip, "Finish Checks", new Vector3(0, y, StripLength - 0.16f), Quaternion.identity, new Vector2(12.8f, 0.8f), band);
            }
            var glow = AssetDatabase.LoadAssetAtPath<Material>(StripArt + "M_GlowAmber.mat");
            foreach (int side in new[] { -1, 1 })
                foreach (float y in new[] { 1.4f, 2.8f, 4.2f })
                    Board(strip, "Finish Lamp", new Vector3(side * 6.2f, y, StripLength - 0.25f), Quaternion.identity, Vector2.one * 1.1f, glow);
        }

        /// <summary>Metres left behind, on both sides; an orange foot marks half distance.</summary>
        private static void BuildDistanceSigns(Transform strip, Material body, Material accent)
        {
            foreach (var (metres, text) in new[] { (100f, "100"), (StripLength / 2, "1/2"), (300f, "300") })
                foreach (int side in new[] { -1, 1 })
                {
                    var sign = new GameObject($"Sign {text}").transform;
                    sign.SetParent(strip, false);
                    sign.localPosition = new Vector3(side * 6.3f, 0, metres);
                    Box(sign, "Post", new Vector3(0, 1.1f, 0.06f), new Vector3(0.14f, 2.2f, 0.1f), body);
                    Box(sign, "Panel", new Vector3(0, 2.75f, 0), new Vector3(1.9f, 1.15f, 0.1f), body);
                    Box(sign, "Stripe", new Vector3(0, 2.1f, 0), new Vector3(1.9f, 0.16f, 0.12f), accent);
                    Lettering(sign, text, new Vector3(0, 2.8f, -0.07f), new Vector2(1.7f, 0.95f), text == "1/2" ? Brand.Orange : Brand.Ice);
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
            BuildSceneQuality(camera, new Vector3(0, 0.014f, 330), new Vector2(11.2f, 700), false, 0.38f, 1, 70);
            Box(strip, "Start Line", new Vector3(0, 0.006f, 0), new Vector3(10, 0.012f, 0.3f), paint);
            BuildDistanceSigns(strip, gantry, accent);
            foreach (int side in new[] { -1, 1 })
                Box(strip, "Finish Post", new Vector3(side * 6.2f, 3.2f, StripLength), new Vector3(0.35f, 6.4f, 0.35f), barrier);
            Box(strip, "Finish Beam", new Vector3(0, 6.6f, StripLength), new Vector3(12.8f, 1.7f, 0.4f), gantry);
            Box(strip, "Finish Trim", new Vector3(0, 5.7f, StripLength), new Vector3(12.8f, 0.12f, 0.45f), accent);
            LogoQuad(new Vector3(0, 6.6f, StripLength - 0.25f), 0, 6);

            var tree = BuildStartTree(strip, gantry);
            BuildFinish(strip, gantry);
            var car = new GameObject("Car Anchor").transform;
            car.position = new Vector3(2.4f, 0, 0);
            Wire(new GameObject("Strip Controller").AddComponent<StripController>(),
                ("tree", tree), ("carAnchor", car), ("raceCamera", camera), ("celebration", BuildCelebration()));
            EditorSceneManager.SaveScene(scene, ScenePath(SceneNames.Strip));
        }
    }
}
