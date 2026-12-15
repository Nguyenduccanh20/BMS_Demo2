using System;
using System.Collections.Generic;
using System.IO;
using DigitalTwin.VillaCamera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DigitalTwin.VillaBuilder
{
    /// <summary>
    /// Công cụ nâng cấp mô hình Biệt thự Tân cổ điển NeoclassicalVilla_3Floors lên chuẩn chân thực (Photorealistic):
    /// 1. Gán Texture PBR thật (Albedo + Normal Map + Roughness/AO) từ Poly Haven CC0 cho tường, mái ngói Nhật, sân đá, cẩm thạch, gỗ, cỏ.
    /// 2. Thiết lập Skybox HDRI bầu trời thật + ánh sáng nắng vàng + URP Global Volume (ACES Tonemapping + Bloom) + Reflection Probe.
    /// 3. Thay thế nội thất, đèn chùm pha lê, cây cối, bụi hoa sân vườn bằng các mô hình 3D thật (glTF PBR) căn kích thước và đặt sát mặt sàn/trần chuẩn xác.
    /// 4. Tự động gắn Collider cho mọi đồ vật mới (tương thích 100% chế độ Cắt lớp, Đi dạo, X-Ray và Double-Click Focus 2m) và cập nhật lại Prefab + Scene.
    /// Menu: Tools > Digital Twin > Upgrade Villa to Photorealistic Assets
    /// </summary>
    public static class VillaPhotorealismUpgrader
    {
        private const string MenuPath = "Tools/Digital Twin/Upgrade Villa to Photorealistic Assets";
        private const string VillaName = "NeoclassicalVilla_3Floors";
        private const string PrefabPath = "Assets/Prefabs/NeoclassicalVilla_3Floors.prefab";
        private const string MaterialsDir = "Assets/Materials/Villa";
        private const string ModelsDir = "Assets/DownloadedAssets/Models";
        private const string TexturesDir = "Assets/DownloadedAssets/Textures";
        private const string HdriDir = "Assets/DownloadedAssets/HDRI";

        [MenuItem(MenuPath, false, 30)]
        public static void UpgradeVillaToPhotorealistic()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Cấu hình Normal Map & nâng cấp vật liệu PBR URP...", 0.15f);
                ConfigureDownloadedTextures();
                UpgradeAllArchitecturalMaterials();

                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Thiết lập bầu trời HDRI, Ánh sáng nắng & Post-Processing URP...", 0.35f);
                SetupHdriSkyboxAndLighting();

                GameObject villa = GameObject.Find(VillaName);
                if (villa == null)
                {
                    Debug.LogError($"[VillaPhotorealismUpgrader] Không tìm thấy '{VillaName}' trong Scene!");
                    return;
                }

                // Ngắt liên kết Prefab tạm thời (nếu đang là Prefab Instance) để thay thế nội thất/cây cối thoải mái rồi lưu đè lại Prefab hoàn chỉnh
                if (PrefabUtility.IsPartOfPrefabInstance(villa))
                {
                    PrefabUtility.UnpackPrefabInstance(villa, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                }

                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Đặt cây xanh, hoa lá & bàn ghế sân vườn thật...", 0.55f);
                UpgradeGardenNatureAndOutdoor(villa.transform);

                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Nâng cấp nội thất Tầng 1 (Sofa, Bàn ăn, Đồng hồ cây, Cây nội thất)...", 0.70f);
                UpgradeFloor01Interior(villa.transform);

                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Nâng cấp Tầng 2 (Đèn chùm pha lê thật, Giường cổ điển, Tủ, Cây)...", 0.82f);
                UpgradeFloor02Interior(villa.transform);

                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Nâng cấp Tầng 3 (Bàn thờ chạm khắc, Bình đồng, Tủ sách, Phòng giải trí)...", 0.90f);
                UpgradeFloor03Interior(villa.transform);

                // Cập nhật lại tham chiếu Camera & X-Ray + lưu Prefab + lưu Scene
                EditorUtility.DisplayProgressBar("Photorealistic Villa Upgrader", "Lưu Prefab & Scene hoàn chỉnh...", 0.96f);
                RebindCameraController(villa.transform);

                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAssetAndConnect(villa, PrefabPath, InteractionMode.AutomatedAction);
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();

                Debug.Log("[VillaPhotorealismUpgrader] Nâng cấp thành công toàn bộ kiến trúc PBR, Skybox HDRI, cây cối và nội thất 3D thật!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VillaPhotorealismUpgrader] Lỗi nâng cấp: {ex}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        #region 1. PBR Textures & Architectural Materials

        private static void ConfigureDownloadedTextures()
        {
            if (!Directory.Exists(TexturesDir)) return;

            string[] files = Directory.GetFiles(TexturesDir, "*.*", SearchOption.AllDirectories);
            foreach (string file in files)
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string assetPath = file.Replace("\\", "/");
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;

                bool dirty = false;
                if (assetPath.Contains("_nor_gl"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }
                }
                else if (assetPath.Contains("_rough") || assetPath.Contains("_ao"))
                {
                    if (ti.sRGBTexture)
                    {
                        ti.sRGBTexture = false;
                        dirty = true;
                    }
                }

                if (ti.wrapMode != TextureWrapMode.Repeat)
                {
                    ti.wrapMode = TextureWrapMode.Repeat;
                    dirty = true;
                }

                if (ti.anisoLevel < 4)
                {
                    ti.anisoLevel = 4;
                    dirty = true;
                }

                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void UpgradeAllArchitecturalMaterials()
        {
            ApplyPbrTextureSet("Mat_WallExterior_Cream", "painted_plaster_wall", Hex("#FAF7F0"), new Vector2(3.5f, 3.5f), 0.30f, 0.0f, 0.22f);
            ApplyPbrTextureSet("Mat_WallInterior_WarmWhite", "painted_plaster_wall", Hex("#FDFBF7"), new Vector2(3.0f, 3.0f), 0.20f, 0.0f, 0.18f);
            ApplyPbrTextureSet("Mat_RoofTile_JapaneseSlate", "roof_slates_02", Hex("#2C3E57"), new Vector2(6.5f, 4.5f), 1.25f, 0.15f, 0.42f);
            ApplyPbrTextureSet("Mat_StonePaver_Courtyard", "concrete_pavers_02", Hex("#F8F7F4"), new Vector2(9.0f, 5.0f), 0.70f, 0.02f, 0.36f);
            ApplyPbrTextureSet("Mat_MarbleFloor_Cream", "marble_01", Hex("#FFFFFF"), new Vector2(4.0f, 4.0f), 0.20f, 0.05f, 0.85f);
            ApplyPbrTextureSet("Mat_WoodFloor_Oak", "herringbone_parquet", Hex("#E8D6BE"), new Vector2(5.0f, 4.0f), 0.50f, 0.02f, 0.54f);
            ApplyPbrTextureSet("Mat_Wood_Mahogany", "dark_wood", Hex("#9C5A38"), new Vector2(2.0f, 2.0f), 0.60f, 0.05f, 0.58f);
            ApplyPbrTextureSet("Mat_Garden_Grass", "leafy_grass", Hex("#9EC986"), new Vector2(12.0f, 12.0f), 0.80f, 0.0f, 0.14f);
            ApplyPbrTextureSet("Mat_StonePlinth_Granite", "granite_tile", Hex("#B8BCC0"), new Vector2(6.0f, 2.0f), 0.55f, 0.08f, 0.48f);
            ApplyPbrTextureSet("Mat_Concrete_Garage", "concrete_floor_02", Hex("#D2D6DC"), new Vector2(3.0f, 5.0f), 0.45f, 0.0f, 0.28f);
            ApplyPbrTextureSet("Mat_Curtain_Linen", "fabric_pattern_07", Hex("#FAF5EC"), new Vector2(3.0f, 4.0f), 0.35f, 0.0f, 0.12f);
        }

        private static void ApplyPbrTextureSet(string matName, string texFolderName, Color tint, Vector2 tiling, float bumpScale, float metallic, float smoothness)
        {
            string matPath = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;

            string folder = $"{TexturesDir}/{texFolderName}";
            Texture2D diff = LoadTextureByPrefix(folder, $"{texFolderName}_diff");
            Texture2D norm = LoadTextureByPrefix(folder, $"{texFolderName}_nor_gl");
            Texture2D ao = LoadTextureByPrefix(folder, $"{texFolderName}_ao");

            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", tiling);
            }

            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.65f);
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static Texture2D LoadTextureByPrefix(string folder, string prefix)
        {
            string[] exts = { ".jpg", ".png", ".jpeg" };
            foreach (string ext in exts)
            {
                Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{prefix}{ext}");
                if (t != null) return t;
            }
            return null;
        }

        #endregion

        #region 2. HDRI Skybox, Sunlight, URP Post-Processing & Reflection Probe

        private static void SetupHdriSkyboxAndLighting()
        {
            string hdriPath = $"{HdriDir}/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
            TextureImporter ti = AssetImporter.GetAtPath(hdriPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; dirty = true; }
                if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            Texture hdriTex = AssetDatabase.LoadAssetAtPath<Texture>(hdriPath);
            if (hdriTex != null)
            {
                string skyPath = $"{MaterialsDir}/Mat_Skybox_PureSkyHDRI.mat";
                Shader panoShader = Shader.Find("Skybox/Panoramic");
                if (panoShader != null)
                {
                    Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                    if (skyMat == null)
                    {
                        skyMat = new Material(panoShader);
                        AssetDatabase.CreateAsset(skyMat, skyPath);
                    }
                    else
                    {
                        skyMat.shader = panoShader;
                    }

                    skyMat.SetTexture("_MainTex", hdriTex);
                    skyMat.SetFloat("_Exposure", 1.08f);
                    skyMat.SetFloat("_Rotation", 42f);
                    skyMat.SetFloat("_Mapping", 1f); // Latitude Longitude Layout
                    EditorUtility.SetDirty(skyMat);

                    RenderSettings.skybox = skyMat;
                    RenderSettings.ambientMode = AmbientMode.Skybox;
                    RenderSettings.ambientIntensity = 1.05f;
                    RenderSettings.reflectionIntensity = 1.0f;
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.Linear;
                    RenderSettings.fogColor = new Color(0.76f, 0.84f, 0.93f, 1f);
                    RenderSettings.fogStartDistance = 65f;
                    RenderSettings.fogEndDistance = 240f;
                }
            }

            // Tinh chỉnh ánh sáng mặt trời (Directional Light) chiếu xiên tạo khối 3D rõ nét lên mặt tiền biệt thự
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(34f, -34f, 0f);
                    l.color = Hex("#FFF4E0");
                    l.intensity = 2.15f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.78f;
                    EditorUtility.SetDirty(l);
                    break;
                }
            }

            // Tạo Reflection Probe bao phủ biệt thự để kính, sàn đá marble và đồng phản chiếu bầu trời thật
            GameObject existingProbe = GameObject.Find("Villa_ReflectionProbe");
            if (existingProbe == null)
            {
                existingProbe = new GameObject("Villa_ReflectionProbe");
                existingProbe.transform.position = new Vector3(0f, 6.5f, -3.5f);
                ReflectionProbe rp = existingProbe.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.size = new Vector3(34f, 22f, 34f);
                rp.resolution = 256;
                rp.intensity = 0.95f;
            }

            // Tinh chỉnh URP Global Volume (ACES Filmic Tonemapping + Bloom mềm cho đèn vàng)
            Volume globalVol = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (globalVol != null && globalVol.sharedProfile != null)
            {
                VolumeProfile profile = globalVol.sharedProfile;

                if (!profile.TryGet(out Tonemapping tonemap))
                    tonemap = profile.Add<Tonemapping>(true);
                tonemap.active = true;
                tonemap.mode.overrideState = true;
                tonemap.mode.value = TonemappingMode.ACES;

                if (!profile.TryGet(out Bloom bloom))
                    bloom = profile.Add<Bloom>(true);
                bloom.active = true;
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 1.15f;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.35f;
                bloom.scatter.overrideState = true;
                bloom.scatter.value = 0.65f;

                if (!profile.TryGet(out ColorAdjustments colorAdj))
                    colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.active = true;
                colorAdj.contrast.overrideState = true;
                colorAdj.contrast.value = 8f;
                colorAdj.saturation.overrideState = true;
                colorAdj.saturation.value = 10f;

                EditorUtility.SetDirty(profile);
            }

            DynamicGI.UpdateEnvironment();
        }

        #endregion

        #region 3. Realistic 3D Models Placement (Garden, Floor 1, Floor 2, Floor 3)

        private static void UpgradeGardenNatureAndOutdoor(Transform villa)
        {
            Transform garden = villa.Find("Environment_Garden");
            if (garden == null) return;

            Transform oldBeds = garden.Find("FlowerBeds_And_Landscaping");
            if (oldBeds != null)
            {
                // Xóa các cây hình cầu & bụi hình cầu thô sơ cũ nhưng giữ lại bồn hoa xây viền trắng (Curb + Soil)
                for (int i = oldBeds.childCount - 1; i >= 0; i--)
                {
                    Transform child = oldBeds.GetChild(i);
                    if (child.name.StartsWith("GardenTree_"))
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                    else if (child.name.StartsWith("FlowerBed_"))
                    {
                        for (int j = child.childCount - 1; j >= 0; j--)
                        {
                            Transform sub = child.GetChild(j);
                            if (sub.name.StartsWith("Bush_") || sub.name.StartsWith("Bloom_"))
                            {
                                UnityEngine.Object.DestroyImmediate(sub.gameObject);
                            }
                        }
                    }
                }
            }

            Transform natureGroup = RecreateChildGroup(garden, "Realistic_Trees_And_Plants");

            // Cây xanh tán cao sang trọng (pachira_aquatica_01) ở 4 góc vườn & 2 bên hông biệt thự
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Pachira_FrontLeft", new Vector3(-10.2f, 0f, -12.6f), 4.6f, 20f);
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Pachira_FrontRight", new Vector3(10.2f, 0f, -12.6f), 4.5f, 145f);
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Pachira_BackLeft", new Vector3(-9.4f, 0f, 8.2f), 5.0f, 75f);
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Pachira_BackRight", new Vector3(9.4f, 0f, 8.2f), 4.8f, 230f);

            // Cây bụi tán rộng (wild_rooibos_bush + pachira) dọc 2 bên hông biệt thự
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Ornamental_MidLeft", new Vector3(-10.3f, 0f, -5.8f), 3.6f, 40f);
            PlaceModelByHeight(natureGroup, "pachira_aquatica_01", "Tree_Ornamental_MidRight", new Vector3(10.3f, 0f, -5.8f), 3.5f, 195f);
            PlaceModelByHeight(natureGroup, "wild_rooibos_bush", "Tree_Bush_SideLeft", new Vector3(-10.4f, 0f, 2.2f), 2.3f, 110f);
            PlaceModelByHeight(natureGroup, "wild_rooibos_bush", "Tree_Bush_SideRight", new Vector3(10.4f, 0f, 2.2f), 2.3f, 280f);

            // Bụi cây, dương xỉ & hoa thật trong các bồn hoa chân tường mặt tiền và dọc tường rào
            Vector3[] frontLeftShrubs =
            {
                new Vector3(-7.3f, 0.34f, -6.25f), new Vector3(-6.2f, 0.34f, -6.25f), new Vector3(-5.1f, 0.34f, -6.25f),
                new Vector3(1.55f, 0.34f, -6.15f), new Vector3(2.15f, 0.34f, -6.15f)
            };
            for (int i = 0; i < frontLeftShrubs.Length; i++)
            {
                string m = (i % 3 == 0) ? "shrub_01" : (i % 3 == 1 ? "shrub_02" : "fern_02");
                string flower = (i % 2 == 0) ? "flower_gazania" : "flower_ursinia";
                PlaceModelByHeight(natureGroup, m, $"Shrub_FrontBed_{i + 1:00}", frontLeftShrubs[i], 0.78f, i * 67f);
                PlaceModelByHeight(natureGroup, flower, $"Flower_FrontBed_{i + 1:00}", frontLeftShrubs[i] + new Vector3(0.22f, 0f, -0.22f), 0.36f, i * 45f);
            }

            // Hàng bụi cây & hoa rực rỡ dọc bồn hoa tường rào mặt trước
            for (int i = 0; i < 6; i++)
            {
                float xL = Mathf.Lerp(-10.2f, -4.9f, i / 5f);
                float xR = Mathf.Lerp(4.9f, 10.2f, i / 5f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "shrub_02" : "shrub_03", $"Shrub_FenceL_{i + 1}", new Vector3(xL, 0.34f, -14.0f), 0.72f, i * 53f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "flower_gazania" : "flower_ursinia", $"Flower_FenceL_{i + 1}", new Vector3(xL, 0.34f, -13.65f), 0.34f, i * 40f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "shrub_03" : "shrub_02", $"Shrub_FenceR_{i + 1}", new Vector3(xR, 0.34f, -14.0f), 0.72f, i * 61f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "flower_ursinia" : "flower_gazania", $"Flower_FenceR_{i + 1}", new Vector3(xR, 0.34f, -13.65f), 0.34f, i * 35f);
            }

            // Bụi cây & dương xỉ dọc 2 bồn hoa hông nhà
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(-4.2f, 4.2f, i / 5f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "shrub_01" : "fern_02", $"Shrub_SideL_{i + 1}", new Vector3(-10.8f, 0.34f, z), 0.80f, i * 71f);
                PlaceModelByHeight(natureGroup, i % 2 == 0 ? "fern_02" : "shrub_02", $"Shrub_SideR_{i + 1}", new Vector3(10.8f, 0.34f, z), 0.80f, i * 83f);
            }

            // Hai chậu cây cảnh đối xứng 2 bên cửa chính trên sảnh hiên
            PlaceModelByHeight(natureGroup, "potted_plant_01", "Portico_PottedPlant_Left", new Vector3(-2.65f, 0.60f, -6.25f), 1.25f, 15f);
            PlaceModelByHeight(natureGroup, "potted_plant_01", "Portico_PottedPlant_Right", new Vector3(2.65f, 0.60f, -6.25f), 1.25f, -15f);

            // Bộ bàn ghế sân vườn ngoài trời đặt trên sân hiên sau (Patio_Rear)
            PlaceModelByWidth(natureGroup, "outdoor_table_chair_set_01", "Patio_OutdoorLoungeSet", new Vector3(0f, 0.03f, 7.2f), 2.35f, 0f);

            // Nền cảnh quan khu đô thị xung quanh (Thảm cỏ chân trời + Vỉa hè + Đường nhựa trước cổng) để biệt thự gắn liền mặt đất
            BuildSurroundingLandscape(garden);
        }

        private static void BuildSurroundingLandscape(Transform garden)
        {
            Transform env = RecreateChildGroup(garden, "Neighborhood_Surroundings");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");

            // Mặt đất thảm cỏ rộng kéo dài ra chân trời
            Material horizonGrass = CreateOrUpdateSimpleMat("Mat_Horizon_Grass", lit, Hex("#6B9456"), 0.0f, 0.12f, "leafy_grass", new Vector2(55f, 55f));
            CreateEnvBox(env, "Horizon_GroundMeadow", new Vector3(0f, -0.20f, 0f), new Vector3(340f, 0.20f, 340f), horizonGrass, false);

            // Vỉa hè lát đá chạy dọc trước cổng biệt thự
            Material sidewalkMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_StonePaver_Courtyard.mat");
            CreateEnvBox(env, "Street_Sidewalk", new Vector3(0f, -0.05f, -16.1f), new Vector3(340f, 0.10f, 2.4f), sidewalkMat, true);

            // Đường nhựa khu biệt thự phía trước
            Material asphaltMat = CreateOrUpdateSimpleMat("Mat_Street_Asphalt", lit, Hex("#363A40"), 0.05f, 0.26f, "concrete_floor_02", new Vector2(45f, 3f));
            CreateEnvBox(env, "Street_AsphaltRoad", new Vector3(0f, -0.09f, -21.2f), new Vector3(340f, 0.08f, 8.0f), asphaltMat, true);

            // Vạch kẻ đường trắng đứt nét giữa lòng đường
            Material lineMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_WallTrim_White.mat");
            for (int i = -10; i <= 10; i++)
            {
                CreateEnvBox(env, $"RoadDash_{i + 11}", new Vector3(i * 6.0f, -0.045f, -21.2f), new Vector3(2.8f, 0.01f, 0.18f), lineMat, false);
            }
        }

        private static Material CreateOrUpdateSimpleMat(string matName, Shader shader, Color tint, float metallic, float smoothness, string texFolder, Vector2 tiling)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader != null ? shader : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            Texture2D diff = LoadTextureByPrefix($"{TexturesDir}/{texFolder}", $"{texFolder}_diff");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateEnvBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static void UpgradeFloor01Interior(Transform villa)
        {
            Transform f1 = villa.Find("Floor_01");
            if (f1 == null) return;

            Transform furn = f1.Find("Furniture_And_MEP");
            if (furn == null) return;

            // --- 1. PHÒNG KHÁCH: Thay Sofa, Ghế đơn, Bàn trà, Kệ TV thô bằng 3D thật (giữ SmartTV & Thảm) ---
            Transform living = furn.Find("LivingRoom_Furniture");
            if (living != null)
            {
                DestroyChildrenNamed(living, "Sofa_3Seater", "Sofa_Armchair_North", "Sofa_Armchair_South", "CoffeeTable", "TV_Console",
                    "Sofa_3Seater_Real", "Armchair_North_Real", "Armchair_South_Real", "CoffeeTable_Real", "TV_Console_Real", "LivingRoom_PlantCorner", "CoffeeTable_DecorVase");
                PlaceModelByWidth(living, "sofa_03", "Sofa_3Seater_Real", new Vector3(-6.75f, 0.60f, -2.0f), 2.30f, 90f);
                PlaceModelByWidth(living, "ArmChair_01", "Armchair_North_Real", new Vector3(-5.30f, 0.60f, -0.25f), 0.96f, 180f);
                PlaceModelByWidth(living, "ArmChair_01", "Armchair_South_Real", new Vector3(-5.30f, 0.60f, -3.75f), 0.96f, 0f);
                PlaceModelByWidth(living, "CoffeeTable_01", "CoffeeTable_Real", new Vector3(-5.30f, 0.60f, -2.0f), 1.35f, 90f);
                PlaceModelByWidth(living, "modern_wooden_cabinet", "TV_Console_Real", new Vector3(-3.38f, 0.60f, -2.0f), 2.00f, -90f);
                PlaceModelByHeight(living, "potted_plant_02", "LivingRoom_PlantCorner", new Vector3(-7.25f, 0.60f, -4.65f), 1.45f, 30f);
                PlaceModelByHeight(living, "brass_vase_01", "CoffeeTable_DecorVase", new Vector3(-5.30f, 1.08f, -2.0f), 0.34f, 0f);
            }

            // --- 2. PHÒNG ĂN: Thay bộ bàn ăn 6 ghế thô bằng bàn ăn + 6 ghế cổ điển thật ---
            Transform kitchen = furn.Find("Kitchen_And_Dining");
            if (kitchen != null)
            {
                DestroyChildrenNamed(kitchen, "DiningSet_6Chairs");
                Transform diningReal = RecreateChildGroup(kitchen, "DiningSet_Real");
                PlaceModelByWidth(diningReal, "wooden_table_02", "DiningTable_Real", new Vector3(-5.35f, 0.60f, 3.45f), 2.10f, 0f);
                for (int c = -1; c <= 1; c++)
                {
                    float cx = -5.35f + c * 0.68f;
                    PlaceModelByHeight(diningReal, "dining_chair_02", $"DiningChair_North_{c + 2}", new Vector3(cx, 0.60f, 4.18f), 0.96f, 180f);
                    PlaceModelByHeight(diningReal, "dining_chair_02", $"DiningChair_South_{c + 2}", new Vector3(cx, 0.60f, 2.72f), 0.96f, 0f);
                }
                PlaceModelByHeight(diningReal, "potted_plant_01", "DiningRoom_Plant", new Vector3(-7.35f, 0.60f, 4.75f), 1.25f, 45f);
            }

            // --- 3. ĐẠI SẢNH THÔNG TẦNG: Thêm Đồng hồ cây cổ điển & Cây cảnh nội thất ---
            Transform lobbyDecor = RecreateChildGroup(furn, "GrandLobby_Decor");
            PlaceModelByHeight(lobbyDecor, "vintage_grandfather_clock_01", "GrandfatherClock_Lobby", new Vector3(2.35f, 0.60f, -4.65f), 2.15f, -45f);
            PlaceModelByHeight(lobbyDecor, "potted_plant_02", "Lobby_Plant_Left", new Vector3(-2.30f, 0.60f, -4.75f), 1.45f, 20f);
        }

        private static void UpgradeFloor02Interior(Transform villa)
        {
            Transform f2 = villa.Find("Floor_02");
            if (f2 == null) return;

            // --- 1. ĐÈN CHÙM PHA LÊ ĐẠI SẢNH (Chandelier_Lobby): Thay khối đèn thô bằng Chandelier_03 thật (giữ nguyên Point Light URP!) ---
            Transform chandelier = f2.Find("Lighting/Chandelier_Lobby");
            if (chandelier != null)
            {
                for (int i = chandelier.childCount - 1; i >= 0; i--)
                {
                    Transform child = chandelier.GetChild(i);
                    // Giữ lại các nguồn sáng URP Point Light
                    if (child.GetComponent<Light>() == null)
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                }
                PlaceModelCeilingMounted(chandelier, "Chandelier_03", "Chandelier_CrystalModel", Vector3.zero, 2.55f, 0f);
            }

            Transform furn = f2.Find("Furniture_And_MEP");
            if (furn == null) return;

            // --- 2. PHÒNG NGỦ MASTER: Giường cổ điển chạm khắc + 2 tủ đầu giường + tủ quần áo cổ điển + cây ---
            Transform master = furn.Find("MasterBedroom_Furniture");
            if (master != null)
            {
                DestroyChildrenNamed(master, "Bed_MasterKing", "Wardrobe_Master", "Dresser_Master",
                    "Bed_Master_Real", "Nightstand_Master_N", "Nightstand_Master_S", "Wardrobe_Master_Real", "Master_ReadingChair", "Master_Plant");
                PlaceModelByWidth(master, "GothicBed_01", "Bed_Master_Real", new Vector3(-5.65f, 4.80f, -0.95f), 2.25f, 90f);
                PlaceModelByHeight(master, "side_table_01", "Nightstand_Master_N", new Vector3(-7.05f, 4.80f, 0.55f), 0.62f, 90f);
                PlaceModelByHeight(master, "side_table_01", "Nightstand_Master_S", new Vector3(-7.05f, 4.80f, -2.45f), 0.62f, 90f);
                PlaceModelByHeight(master, "vintage_cabinet_01", "Wardrobe_Master_Real", new Vector3(-5.40f, 4.80f, 1.85f), 2.10f, 180f);
                PlaceModelByWidth(master, "ArmChair_01", "Master_ReadingChair", new Vector3(-3.55f, 4.80f, -3.55f), 0.92f, -45f);
                PlaceModelByHeight(master, "potted_plant_01", "Master_Plant", new Vector3(-7.25f, 4.80f, -4.60f), 1.30f, 15f);
            }

            // --- 3. PHÒNG NGỦ 2: Giường cổ điển + tủ đầu giường + tủ quần áo + bàn làm việc ---
            Transform bed2 = furn.Find("Bedroom2_Furniture");
            if (bed2 != null)
            {
                DestroyChildrenNamed(bed2, "Bed_Queen", "Wardrobe_Bedroom2", "StudyDesk_Bedroom2",
                    "Bed_Guest_Real", "Nightstand_Bed2_N", "Nightstand_Bed2_S", "Wardrobe_Bed2_Real", "Bed2_Plant");
                PlaceModelByWidth(bed2, "GothicBed_01", "Bed_Guest_Real", new Vector3(5.65f, 4.80f, -0.95f), 2.10f, -90f);
                PlaceModelByHeight(bed2, "side_table_01", "Nightstand_Bed2_N", new Vector3(7.05f, 4.80f, 0.50f), 0.62f, -90f);
                PlaceModelByHeight(bed2, "side_table_01", "Nightstand_Bed2_S", new Vector3(7.05f, 4.80f, -2.40f), 0.62f, -90f);
                PlaceModelByHeight(bed2, "vintage_cabinet_01", "Wardrobe_Bed2_Real", new Vector3(5.40f, 4.80f, 1.85f), 2.05f, 180f);
                PlaceModelByHeight(bed2, "potted_plant_02", "Bed2_Plant", new Vector3(7.25f, 4.80f, -4.60f), 1.25f, -20f);
            }
        }

        private static void UpgradeFloor03Interior(Transform villa)
        {
            Transform f3 = villa.Find("Floor_03");
            if (f3 == null) return;

            Transform furn = f3.Find("Furniture_And_MEP");
            if (furn == null) return;

            // --- 1. PHÒNG THỜ (Phía trước 3 vòm cong): Bàn thờ gỗ chạm khắc cổ điển + bình đồng ---
            Transform worship = furn.Find("WorshipRoom_Furniture");
            if (worship != null)
            {
                DestroyChildrenNamed(worship, "Altar_Mahogany", "Altar_CarvedWood_Real", "Altar_BrassVase_Center", "Altar_BrassVase_Left", "Altar_BrassVase_Right", "Worship_Plant_Left", "Worship_Plant_Right");
                GameObject altar = PlaceModelByWidth(worship, "chinese_console_table", "Altar_CarvedWood_Real", new Vector3(0f, 8.60f, -0.05f), 2.25f, 0f);
                float altarTopY = altar != null ? GetHierarchyBounds(altar.transform).max.y : 9.75f;
                PlaceModelByHeight(worship, "brass_vase_01", "Altar_BrassVase_Center", new Vector3(0f, altarTopY, -0.05f), 0.42f, 0f);
                PlaceModelByHeight(worship, "brass_vase_01", "Altar_BrassVase_Left", new Vector3(-0.78f, altarTopY, -0.05f), 0.34f, 45f);
                PlaceModelByHeight(worship, "brass_vase_01", "Altar_BrassVase_Right", new Vector3(0.78f, altarTopY, -0.05f), 0.34f, -45f);
                PlaceModelByHeight(worship, "potted_plant_01", "Worship_Plant_Left", new Vector3(-3.35f, 8.60f, -0.35f), 1.35f, 20f);
                PlaceModelByHeight(worship, "potted_plant_01", "Worship_Plant_Right", new Vector3(3.35f, 8.60f, -0.35f), 1.35f, -20f);
            }

            // --- 2. PHÒNG LÀM VIỆC (Cánh trái): Bàn gỗ lớn + ghế bọc da + kệ sách cổ điển ---
            Transform study = furn.Find("StudyRoom_Furniture");
            if (study != null)
            {
                DestroyChildrenNamed(study, "ExecutiveDesk", "ExecutiveChair", "Bookcase_Wall", "ExecutiveDesk_Real", "ExecutiveChair_Real", "Bookcase_Real", "Study_Plant");
                PlaceModelByWidth(study, "wooden_table_02", "ExecutiveDesk_Real", new Vector3(-6.0f, 8.60f, -1.55f), 1.80f, 0f);
                PlaceModelByHeight(study, "dining_chair_02", "ExecutiveChair_Real", new Vector3(-6.0f, 8.60f, -0.75f), 0.98f, 180f);
                PlaceModelByHeight(study, "wooden_bookshelf_worn", "Bookcase_Real", new Vector3(-4.58f, 8.60f, 0.80f), 2.25f, -90f);
                PlaceModelByHeight(study, "potted_plant_02", "Study_Plant", new Vector3(-7.30f, 8.60f, -4.55f), 1.35f, 35f);
            }

            // --- 3. PHÒNG GIẢI TRÍ (Cánh phải): Sofa rộng + bàn trà + tủ media thật (giữ CinemaScreen) ---
            Transform ent = furn.Find("EntertainmentRoom_Furniture");
            if (ent != null)
            {
                DestroyChildrenNamed(ent, "LoungeSofa", "MediaConsole", "LoungeSofa_Real", "Lounge_CoffeeTable_Real", "MediaConsole_Real", "Entertainment_Plant");
                PlaceModelByWidth(ent, "sofa_03", "LoungeSofa_Real", new Vector3(6.75f, 8.60f, -1.0f), 2.30f, -90f);
                PlaceModelByWidth(ent, "CoffeeTable_01", "Lounge_CoffeeTable_Real", new Vector3(5.65f, 8.60f, -1.0f), 1.10f, 90f);
                PlaceModelByWidth(ent, "modern_wooden_cabinet", "MediaConsole_Real", new Vector3(4.65f, 8.60f, -1.0f), 1.95f, 90f);
                PlaceModelByHeight(ent, "potted_plant_01", "Entertainment_Plant", new Vector3(7.25f, 8.60f, -4.55f), 1.35f, -30f);
            }
        }

        #endregion

        #region Model Instantiation, Auto-Scale, Floor Alignment & Colliders

        private static GameObject PlaceModelByHeight(Transform parent, string modelId, string instanceName, Vector3 floorWorldPos, float targetHeight, float rotY)
        {
            return PlaceModelInternal(parent, modelId, instanceName, floorWorldPos, targetHeight, scaleByHeight: true, rotY, mountToCeiling: false);
        }

        private static GameObject PlaceModelByWidth(Transform parent, string modelId, string instanceName, Vector3 floorWorldPos, float targetWidth, float rotY)
        {
            return PlaceModelInternal(parent, modelId, instanceName, floorWorldPos, targetWidth, scaleByHeight: false, rotY, mountToCeiling: false);
        }

        private static GameObject PlaceModelCeilingMounted(Transform parent, string modelId, string instanceName, Vector3 localCeilingPos, float targetHeight, float rotY)
        {
            Vector3 worldPos = parent.TransformPoint(localCeilingPos);
            return PlaceModelInternal(parent, modelId, instanceName, worldPos, targetHeight, scaleByHeight: true, rotY, mountToCeiling: true);
        }

        private static GameObject PlaceModelInternal(Transform parent, string modelId, string instanceName, Vector3 targetWorldPos, float targetMetric, bool scaleByHeight, float rotY, bool mountToCeiling)
        {
            GameObject prefab = LoadGltfModelAsset(modelId);
            if (prefab == null)
            {
                Debug.LogWarning($"[VillaPhotorealismUpgrader] Không tìm thấy model '{modelId}' trong {ModelsDir}/{modelId}");
                return null;
            }

            // Tạo Wrapper sạch để căn tâm, scale và gắn BoxCollider phục vụ Double-Click Focus + Walkthrough
            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = targetWorldPos;
            wrapper.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, wrapper.transform);
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(prefab, wrapper.transform);
            }
            instance.name = modelId;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Bounds rawBounds = GetHierarchyBounds(instance.transform);
            if (rawBounds.size.sqrMagnitude > 0.0001f)
            {
                float currentMeasure = scaleByHeight
                    ? rawBounds.size.y
                    : Mathf.Max(rawBounds.size.x, rawBounds.size.z);

                if (currentMeasure > 0.001f)
                {
                    float uniformScale = targetMetric / currentMeasure;
                    instance.transform.localScale = Vector3.one * uniformScale;
                }

                // Tính lại Bounds sau khi scale để căn chân sát sàn (hoặc đỉnh sát trần) chính xác từng milimet
                Bounds scaledBounds = GetHierarchyBounds(instance.transform);
                Vector3 centerWorldOffset = new Vector3(
                    targetWorldPos.x - scaledBounds.center.x,
                    mountToCeiling ? (targetWorldPos.y - scaledBounds.max.y) : (targetWorldPos.y - scaledBounds.min.y),
                    targetWorldPos.z - scaledBounds.center.z
                );
                instance.transform.position += centerWorldOffset;

                // Gắn BoxCollider khớp khít kích thước thật để Double-Click Focus (2m) & va chạm Walkthrough chuẩn xác
                Bounds finalBounds = GetHierarchyBounds(instance.transform);
                BoxCollider bc = wrapper.AddComponent<BoxCollider>();
                bc.center = wrapper.transform.InverseTransformPoint(finalBounds.center);
                Vector3 localSize = wrapper.transform.InverseTransformVector(finalBounds.size);
                bc.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
            }

            return wrapper;
        }

        private static GameObject LoadGltfModelAsset(string modelId)
        {
            string folder = $"{ModelsDir}/{modelId}";
            if (!Directory.Exists(folder)) return null;

            string[] gltfs = Directory.GetFiles(folder, "*.gltf", SearchOption.TopDirectoryOnly);
            if (gltfs.Length == 0)
            {
                gltfs = Directory.GetFiles(folder, "*.glb", SearchOption.TopDirectoryOnly);
            }
            if (gltfs.Length == 0) return null;

            string assetPath = gltfs[0].Replace("\\", "/");
            return AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }

        private static Bounds GetHierarchyBounds(Transform t)
        {
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(t.position, Vector3.zero);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static Transform RecreateChildGroup(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void DestroyChildrenNamed(Transform parent, params string[] names)
        {
            HashSet<string> set = new HashSet<string>(names);
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform c = parent.GetChild(i);
                if (set.Contains(c.name))
                {
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
            }
        }

        private static void RebindCameraController(Transform villa)
        {
            VillaDigitalTwinCameraController ctrl = UnityEngine.Object.FindFirstObjectByType<VillaDigitalTwinCameraController>();
            if (ctrl == null) return;

            Material xrayMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_XRay_ExteriorTemplate.mat");
            ctrl.SetVillaReferences(
                villa,
                villa.Find("Environment_Garden")?.gameObject,
                villa.Find("Floor_01")?.gameObject,
                villa.Find("Floor_02")?.gameObject,
                villa.Find("Floor_03")?.gameObject,
                villa.Find("Roof_System")?.gameObject,
                xrayMat
            );
            EditorUtility.SetDirty(ctrl);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        #endregion
    }
}
