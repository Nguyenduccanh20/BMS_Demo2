using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigitalTwin.VillaBuilder
{
    /// <summary>
    /// Công cụ Unity Editor tự động dựng mô hình 3D Biệt thự Tân cổ điển 3 tầng mái Nhật có sân vườn,
    /// tối ưu sẵn cấu trúc Hierarchy phân tầng (Floor Cutaway), Pivot Point chuẩn cho thiết bị chuyển động,
    /// hệ thống đèn URP + Emission, nội thất & MEP, vật liệu PBR chuẩn URP và xuất thành Prefab hoàn chỉnh.
    /// Menu: Tools > Digital Twin > Build Neoclassical Villa 3D
    /// </summary>
    public static class NeoclassicalVillaBuilder
    {
        #region Constants & Paths

        private const string MenuPath = "Tools/Digital Twin/Build Neoclassical Villa 3D";
        private const string RootName = "NeoclassicalVilla_3Floors";
        private const string MaterialFolder = "Assets/Materials/Villa";
        private const string MeshFolder = "Assets/Meshes/Villa";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string PrefabPath = "Assets/Prefabs/NeoclassicalVilla_3Floors.prefab";

        // Kích thước kiến trúc chuẩn (đơn vị: mét)
        private const float HouseWidth = 16.0f;       // X: -8.0 -> +8.0
        private const float HouseDepth = 11.0f;       // Z: -5.5 -> +5.5
        private const float HalfW = HouseWidth * 0.5f;
        private const float HalfD = HouseDepth * 0.5f;
        private const float WallT = 0.26f;            // Độ dày tường bao
        private const float InnerWallT = 0.16f;       // Độ dày tường ngăn phòng

        // Cao độ các tầng (Cắt lớp 3 tầng chuẩn xác không chồng lấn)
        private const float PlinthH = 0.60f;          // Cốt nền tầng 1 cao hơn sân 0.60m (tam cấp)
        private const float F1_FloorY = 0.60f;
        private const float F1_TopY = 4.60f;          // Tầng 1 cao 4.0m
        private const float F2_SlabY = 4.60f;
        private const float F2_FloorY = 4.80f;        // Sàn tầng 2 dày 0.20m
        private const float F2_TopY = 8.40f;          // Tầng 2 cao 3.6m thông thủy
        private const float F3_SlabY = 8.40f;
        private const float F3_FloorY = 8.60f;        // Sàn tầng 3 dày 0.20m
        private const float F3_TopY = 12.20f;         // Tầng 3 cao 3.6m thông thủy

        // Sảnh chính phía trước (Front Portico hướng -Z)
        private const float PorticoHalfW = 4.2f;      // X: -4.2 -> +4.2
        private const float PorticoFrontZ = -8.2f;    // Đưa ra 2.7m so với tường mặt tiền (-5.5)
        private const float GarageFloorY = 0.10f;     // Nền gara hạ cốt để ô tô ra vào

        // Khuôn viên sân vườn
        private const float PlotHalfW = 12.0f;        // Rộng 24m
        private const float PlotFrontZ = -15.0f;      // Sân trước sâu 9.5m
        private const float PlotBackZ = 10.5f;        // Sân sau sâu 5.0m

        #endregion

        #region Cached Assets (Materials & Procedural Meshes)

        private class VillaAssets
        {
            // Vật liệu PBR chuẩn URP
            public Material WallExterior;
            public Material WallTrim;
            public Material WallInterior;
            public Material RoofTile;
            public Material Glass;
            public Material GlassFrosted;
            public Material WoodMahogany;
            public Material WoodFloor;
            public Material WroughtIron;
            public Material BrassGold;
            public Material LightWarmEmissive;
            public Material CrystalEmissive;
            public Material StonePaver;
            public Material StonePlinth;
            public Material MarbleFloor;
            public Material ConcreteGarage;
            public Material Grass;
            public Material Foliage;
            public Material FlowerAccent;
            public Material Soil;
            public Material GarageShutter;
            public Material CurtainFabric;
            public Material SofaFabric;
            public Material BedLinen;
            public Material ApplianceWhite;
            public Material DarkGranite;
            public Material ElectricalPanel;
            public Material LedGreen;
            public Material LedRed;
            public Material RugCarpet;
            public Material ScreenDark;

            // Mesh thủ tục đã lưu ra Asset để Prefab không bị Missing Mesh
            public Mesh BalusterMesh;
            public Mesh ScrollMesh;
            public Mesh ArchFrameMesh;
            public Mesh ArchGlassMesh;
            public Mesh ArchSpandrelMesh;
            public Mesh MainRoofMesh;
            public Mesh MainRoofUpperMesh;
            public Mesh PorticoRoofMesh;
        }

        private struct WallOpening
        {
            public float CenterOffset; // Tọa độ tâm lỗ mở tính dọc theo tường (từ đầu đoạn)
            public float BottomOffset; // Độ cao mép dưới lỗ mở tính từ đáy tường
            public float Width;
            public float Height;

            public WallOpening(float centerOffset, float bottomOffset, float width, float height)
            {
                CenterOffset = centerOffset;
                BottomOffset = bottomOffset;
                Width = width;
                Height = height;
            }
        }

        #endregion

        #region Menu Entry Point

        [MenuItem(MenuPath, false, 10)]
        public static void BuildNeoclassicalVilla()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Khởi tạo thư mục & Vật liệu PBR URP...", 0.10f);

                EnsureFolder(MaterialFolder);
                EnsureFolder(MeshFolder);
                EnsureFolder(PrefabFolder);

                VillaAssets assets = CreateOrLoadAssets();

                // Xóa instance cũ cùng tên trong Scene nếu đã tồn tại để tránh trùng lặp
                GameObject existing = GameObject.Find(RootName);
                if (existing != null)
                {
                    Undo.DestroyObjectImmediate(existing);
                }

                // Tạo gốc biệt thự tại (0, 0, 0)
                GameObject root = new GameObject(RootName);
                root.transform.position = Vector3.zero;
                root.transform.rotation = Quaternion.identity;
                Undo.RegisterCreatedObjectUndo(root, "Build Neoclassical Villa 3D");

                // 1. Sân vườn & ngoại cảnh
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Dựng Environment_Garden (Sân, Hàng rào, Cổng trượt, Đèn, Tưới cây)...", 0.25f);
                BuildEnvironmentGarden(root.transform, assets);

                // 2. Tầng 1
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Dựng Floor_01 (Đại sảnh, Phòng khách, Bếp, Gara, Cửa chính, Nội thất)...", 0.45f);
                BuildFloor01(root.transform, assets);

                // 3. Tầng 2
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Dựng Floor_02 (Thông tầng, 2 Phòng ngủ, Ban công sắt nghệ thuật, Đèn chùm)...", 0.65f);
                BuildFloor02(root.transform, assets);

                // 4. Tầng 3
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Dựng Floor_03 (Phòng thờ 3 vòm cong, Lan can lục bình, Phòng làm việc)...", 0.80f);
                BuildFloor03(root.transform, assets);

                // 5. Hệ mái Nhật
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Dựng Roof_System (Mái Nhật 4 dốc xanh than & Chóp thu lôi)...", 0.90f);
                BuildRoofSystem(root.transform, assets);

                // Lưu Asset & Xuất Prefab hoàn chỉnh
                EditorUtility.DisplayProgressBar("Digital Twin Villa Builder", "Đang lưu Prefab hoàn chỉnh...", 0.96f);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.UserAction);

                Selection.activeGameObject = root;
                if (SceneView.lastActiveSceneView != null)
                {
                    SceneView.lastActiveSceneView.FrameSelected();
                }

                Debug.Log($"[NeoclassicalVillaBuilder] Dựng thành công Biệt thự Tân cổ điển 3 tầng tại (0,0,0) và lưu Prefab tại: {PrefabPath}");
                EditorUtility.DisplayDialog(
                    "Digital Twin Villa Builder",
                    "Đã dựng hoàn tất mô hình Biệt thự Tân cổ điển 3 tầng mái Nhật!\n\n" +
                    "• Hierarchy phân tách 5 lớp cắt tầng độc lập.\n" +
                    "• Đã gắn sẵn Collider, Pivot cửa/rèm/cổng/gara & Đèn URP.\n" +
                    $"• Vật liệu URP: {MaterialFolder}\n" +
                    $"• Prefab đã lưu: {PrefabPath}",
                    "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NeoclassicalVillaBuilder] Lỗi khi dựng biệt thự: {ex}");
                EditorUtility.DisplayDialog("Lỗi dựng biệt thự", ex.Message, "Đóng");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        #endregion

        #region Material Library (URP PBR) & Procedural Meshes

        private static VillaAssets CreateOrLoadAssets()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
                Debug.LogWarning("[NeoclassicalVillaBuilder] Không tìm thấy shader 'Universal Render Pipeline/Lit', chuyển sang Standard.");
            }

            VillaAssets a = new VillaAssets
            {
                // Vật liệu yêu cầu chính
                WallExterior = CreateUrpMaterial(urpLit, "Mat_WallExterior_Cream", Hex("#F5F2EB"), 0.0f, 0.24f),
                WallTrim = CreateUrpMaterial(urpLit, "Mat_WallTrim_White", Hex("#FFFFFF"), 0.0f, 0.38f),
                WallInterior = CreateUrpMaterial(urpLit, "Mat_WallInterior_WarmWhite", Hex("#F7F4EE"), 0.0f, 0.20f),
                RoofTile = CreateUrpMaterial(urpLit, "Mat_RoofTile_JapaneseSlate", Hex("#1E293B"), 0.12f, 0.36f),
                Glass = CreateUrpGlassMaterial(urpLit, "Mat_WindowGlass_Reflective", new Color(0.78f, 0.90f, 0.98f, 0.28f), 0.15f, 0.95f),
                GlassFrosted = CreateUrpGlassMaterial(urpLit, "Mat_Glass_Frosted", new Color(0.88f, 0.93f, 0.96f, 0.55f), 0.05f, 0.65f),
                WoodMahogany = CreateUrpMaterial(urpLit, "Mat_Wood_Mahogany", Hex("#5C2C16"), 0.05f, 0.56f),
                WoodFloor = CreateUrpMaterial(urpLit, "Mat_WoodFloor_Oak", Hex("#8B5E3C"), 0.02f, 0.48f),
                WroughtIron = CreateUrpMaterial(urpLit, "Mat_WroughtIron_BronzeBlack", Hex("#221C17"), 0.80f, 0.64f),
                BrassGold = CreateUrpMaterial(urpLit, "Mat_BrassGold", Hex("#C9A24B"), 0.88f, 0.78f),
                LightWarmEmissive = CreateUrpEmissiveMaterial(urpLit, "Mat_LightWarm_Emissive", Hex("#FFF4D2"), Hex("#FFD27D"), 3.2f, 0.0f, 0.85f),
                CrystalEmissive = CreateUrpEmissiveMaterial(urpLit, "Mat_Crystal_Emissive", Hex("#FFF9E6"), Hex("#FFD27D"), 2.4f, 0.1f, 0.98f),

                // Vật liệu sân vườn, sàn, nội thất & thiết bị cơ điện
                StonePaver = CreateUrpMaterial(urpLit, "Mat_StonePaver_Courtyard", Hex("#C7C3BA"), 0.02f, 0.28f),
                StonePlinth = CreateUrpMaterial(urpLit, "Mat_StonePlinth_Granite", Hex("#6E6C68"), 0.05f, 0.42f),
                MarbleFloor = CreateUrpMaterial(urpLit, "Mat_MarbleFloor_Cream", Hex("#EAE4D8"), 0.05f, 0.76f),
                ConcreteGarage = CreateUrpMaterial(urpLit, "Mat_Concrete_Garage", Hex("#8A8D91"), 0.0f, 0.22f),
                Grass = CreateUrpMaterial(urpLit, "Mat_Garden_Grass", Hex("#4E7A3E"), 0.0f, 0.12f),
                Foliage = CreateUrpMaterial(urpLit, "Mat_Garden_Foliage", Hex("#2F5D2A"), 0.0f, 0.18f),
                FlowerAccent = CreateUrpMaterial(urpLit, "Mat_Garden_Flower", Hex("#D95B72"), 0.0f, 0.25f),
                Soil = CreateUrpMaterial(urpLit, "Mat_Garden_Soil", Hex("#4B3626"), 0.0f, 0.08f),
                GarageShutter = CreateUrpMaterial(urpLit, "Mat_GarageShutter_Alum", Hex("#B8BDC4"), 0.55f, 0.52f),
                CurtainFabric = CreateUrpMaterial(urpLit, "Mat_Curtain_Linen", Hex("#E8DFD1"), 0.0f, 0.10f),
                SofaFabric = CreateUrpMaterial(urpLit, "Mat_Sofa_Beige", Hex("#CFC5B4"), 0.0f, 0.14f),
                BedLinen = CreateUrpMaterial(urpLit, "Mat_Bed_LinenWhite", Hex("#F2EFE9"), 0.0f, 0.12f),
                ApplianceWhite = CreateUrpMaterial(urpLit, "Mat_Appliance_White", Hex("#F0F2F5"), 0.10f, 0.72f),
                DarkGranite = CreateUrpMaterial(urpLit, "Mat_Granite_Dark", Hex("#2C2F34"), 0.12f, 0.74f),
                ElectricalPanel = CreateUrpMaterial(urpLit, "Mat_ElectricalPanel_Grey", Hex("#CBD2D9"), 0.45f, 0.48f),
                LedGreen = CreateUrpEmissiveMaterial(urpLit, "Mat_LED_Green", Hex("#22C55E"), Hex("#22C55E"), 2.8f, 0.0f, 0.9f),
                LedRed = CreateUrpEmissiveMaterial(urpLit, "Mat_LED_Red", Hex("#EF4444"), Hex("#EF4444"), 2.8f, 0.0f, 0.9f),
                RugCarpet = CreateUrpMaterial(urpLit, "Mat_Rug_Neoclassical", Hex("#9E7B56"), 0.0f, 0.08f),
                ScreenDark = CreateUrpMaterial(urpLit, "Mat_Screen_TV", Hex("#111317"), 0.15f, 0.90f),
            };

            // Tạo & lưu các Mesh thủ tục ra thư mục Assets/Meshes/Villa để Prefab bền vững 100%
            a.BalusterMesh = SaveMeshAsset(CreateBalusterMesh(0.82f, 14), "Mesh_Baluster_LucBinh");
            a.ScrollMesh = SaveMeshAsset(CreateWroughtScrollMesh(0.38f, 0.74f, 0.025f), "Mesh_WroughtIron_Scroll");
            a.ArchFrameMesh = SaveMeshAsset(CreateArchRingMesh(0.80f, 0.96f, 0.34f, 20), "Mesh_ArchFrame_F3");
            a.ArchGlassMesh = SaveMeshAsset(CreateArchDiscMesh(0.80f, 0.04f, 20), "Mesh_ArchGlass_F3");
            a.ArchSpandrelMesh = SaveMeshAsset(CreateArchSpandrelMesh(1.60f, 0.80f, WallT, 20), "Mesh_ArchSpandrel_F3");

            // Mái Nhật 4 dốc (2 tầng mái giật cấp tinh tế + mái sảnh trước)
            a.MainRoofMesh = SaveMeshAsset(CreateHipRoofMesh(18.2f, 13.2f, 2.85f, 5.2f), "Mesh_JapaneseRoof_Main");
            a.MainRoofUpperMesh = SaveMeshAsset(CreateHipRoofMesh(11.6f, 7.6f, 1.55f, 4.0f), "Mesh_JapaneseRoof_Upper");
            a.PorticoRoofMesh = SaveMeshAsset(CreateHipRoofMesh(9.8f, 5.0f, 1.85f, 4.4f), "Mesh_JapaneseRoof_Portico");

            return a;
        }

        private static Material CreateUrpMaterial(Shader shader, string matName, Color baseColor, float metallic, float smoothness)
        {
            string path = $"{MaterialFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            mat.renderQueue = -1;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateUrpGlassMaterial(Shader shader, string matName, Color baseColor, float metallic, float smoothness)
        {
            string path = $"{MaterialFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateUrpEmissiveMaterial(Shader shader, string matName, Color baseColor, Color emissionColor, float intensity, float metallic, float smoothness)
        {
            Material mat = CreateUrpMaterial(shader, matName, baseColor, metallic, smoothness);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string assetName)
        {
            string path = $"{MeshFolder}/{assetName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            mesh.name = assetName;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        #endregion

        #region 1. Environment_Garden

        private static void BuildEnvironmentGarden(Transform root, VillaAssets a)
        {
            Transform garden = CreateGroup(root, "Environment_Garden");

            // 1. Thảm cỏ nền phủ toàn khuôn viên
            Transform lawnGroup = CreateGroup(garden, "Lawn_Ground");
            float plotW = PlotHalfW * 2f;
            float plotD = PlotBackZ - PlotFrontZ;
            float plotCenterZ = (PlotFrontZ + PlotBackZ) * 0.5f;
            CreateBox(lawnGroup, "Grass_Base", new Vector3(0f, -0.05f, plotCenterZ), new Vector3(plotW, 0.10f, plotD), a.Grass);

            // 2. Sân trước lát đá + lối xe vào Gara
            Transform courtyard = CreateGroup(garden, "Front_StoneCourtyard");
            // Mảng sân lát đá chính phía trước nhà
            CreateBox(courtyard, "Courtyard_MainSlab", new Vector3(0f, 0.015f, -10.35f), new Vector3(18.6f, 0.03f, 8.7f), a.StonePaver);
            // Đường viền đá granite quanh sân trước
            CreateBox(courtyard, "Courtyard_BorderLeft", new Vector3(-9.35f, 0.025f, -10.35f), new Vector3(0.18f, 0.05f, 8.8f), a.StonePlinth);
            CreateBox(courtyard, "Courtyard_BorderRight", new Vector3(9.35f, 0.025f, -10.35f), new Vector3(0.18f, 0.05f, 8.8f), a.StonePlinth);
            // Đường dạo đá vòng quanh 2 bên hông nhà
            CreateBox(courtyard, "Walkway_Left", new Vector3(-9.0f, 0.012f, 0.0f), new Vector3(1.5f, 0.024f, 12.2f), a.StonePaver);
            CreateBox(courtyard, "Walkway_Right", new Vector3(9.0f, 0.012f, 0.0f), new Vector3(1.5f, 0.024f, 12.2f), a.StonePaver);
            // Sân hiên sau nhỏ
            CreateBox(courtyard, "Patio_Rear", new Vector3(0f, 0.015f, 7.2f), new Vector3(10.0f, 0.03f, 3.2f), a.StonePaver);

            // Đường ron lát gạch trang trí trên sân trước
            for (int i = -4; i <= 4; i++)
            {
                CreateBox(courtyard, $"PaverJoint_X_{i}", new Vector3(i * 2.0f, 0.032f, -10.35f), new Vector3(0.03f, 0.004f, 8.6f), a.StonePlinth, false);
            }
            for (int j = 0; j < 4; j++)
            {
                CreateBox(courtyard, $"PaverJoint_Z_{j}", new Vector3(0f, 0.032f, -13.6f + j * 2.2f), new Vector3(18.4f, 0.004f, 0.03f), a.StonePlinth, false);
            }

            // 3. Hàng rào Tân cổ điển bao quanh 4 mặt (chừa khoảng mở cho cổng trượt chính)
            BuildPerimeterFence(garden, a);

            // 4. Cổng trượt tự động (Đặt đúng Pivot để trượt ngang dọc trục X)
            BuildAutomaticSlidingGate(garden, a);

            // 5. Bồn hoa chân tường & cây xanh cảnh quan
            BuildFlowerBedsAndTrees(garden, a);

            // 6. Trụ đèn sân vườn (có URP Light + Emission)
            BuildGardenLampPosts(garden, a);

            // 7. Hệ thống vòi tưới cây tự động
            BuildSprinklerSystem(garden, a);
        }

        private static void BuildPerimeterFence(Transform parent, VillaAssets a)
        {
            Transform fence = CreateGroup(parent, "Perimeter_Fence");
            float fenceZFront = -14.8f;
            float fenceZBack = 10.3f;
            float fenceXLeft = -11.8f;
            float fenceXRight = 11.8f;

            // Hai trụ cổng chính hoành tráng tại X = -2.9 và X = +2.9 (khoảng thông thủy cổng 5.4m)
            BuildFencePillar(fence, "GatePillar_Left", new Vector3(-3.0f, 0f, fenceZFront), 0.65f, 2.95f, a, true);
            BuildFencePillar(fence, "GatePillar_Right", new Vector3(3.0f, 0f, fenceZFront), 0.65f, 2.95f, a, true);

            // Đoạn hàng rào mặt trước bên trái (-11.8 -> -3.3) và bên phải (+3.3 -> +11.8)
            BuildFenceSpanX(fence, "FrontFence_Left1", -11.8f, -7.5f, fenceZFront, a);
            BuildFenceSpanX(fence, "FrontFence_Left2", -7.5f, -3.3f, fenceZFront, a);
            BuildFenceSpanX(fence, "FrontFence_Right1", 3.3f, 7.5f, fenceZFront, a);
            BuildFenceSpanX(fence, "FrontFence_Right2", 7.5f, 11.8f, fenceZFront, a);

            // Các trụ góc và trụ phụ mặt trước
            BuildFencePillar(fence, "Pillar_FL_Corner", new Vector3(fenceXLeft, 0f, fenceZFront), 0.45f, 2.4f, a, false);
            BuildFencePillar(fence, "Pillar_FL_Mid", new Vector3(-7.5f, 0f, fenceZFront), 0.42f, 2.35f, a, false);
            BuildFencePillar(fence, "Pillar_FR_Mid", new Vector3(7.5f, 0f, fenceZFront), 0.42f, 2.35f, a, false);
            BuildFencePillar(fence, "Pillar_FR_Corner", new Vector3(fenceXRight, 0f, fenceZFront), 0.45f, 2.4f, a, false);

            // Hàng rào 2 bên hông và phía sau (tường xây thấp + song sắt)
            int sideBays = 6;
            float stepZ = (fenceZBack - fenceZFront) / sideBays;
            for (int i = 0; i < sideBays; i++)
            {
                float z0 = fenceZFront + i * stepZ;
                float z1 = z0 + stepZ;
                BuildFenceSpanZ(fence, $"LeftFence_{i + 1}", z0, z1, fenceXLeft, a);
                BuildFenceSpanZ(fence, $"RightFence_{i + 1}", z0, z1, fenceXRight, a);
                BuildFencePillar(fence, $"Pillar_L_{i + 1}", new Vector3(fenceXLeft, 0f, z1), 0.40f, 2.3f, a, false);
                BuildFencePillar(fence, $"Pillar_R_{i + 1}", new Vector3(fenceXRight, 0f, z1), 0.40f, 2.3f, a, false);
            }

            // Hàng rào phía sau
            int backBays = 5;
            float stepX = (fenceXRight - fenceXLeft) / backBays;
            for (int i = 0; i < backBays; i++)
            {
                float x0 = fenceXLeft + i * stepX;
                float x1 = x0 + stepX;
                BuildFenceSpanX(fence, $"BackFence_{i + 1}", x0, x1, fenceZBack, a);
                if (i < backBays - 1)
                {
                    BuildFencePillar(fence, $"Pillar_B_{i + 1}", new Vector3(x1, 0f, fenceZBack), 0.40f, 2.3f, a, false);
                }
            }
        }

        private static void BuildFencePillar(Transform parent, string name, Vector3 basePos, float width, float height, VillaAssets a, bool withGateLamp)
        {
            Transform p = CreateGroup(parent, name, basePos);
            CreateBox(p, "BasePlinth", new Vector3(0f, 0.25f, 0f), new Vector3(width + 0.14f, 0.50f, width + 0.14f), a.StonePlinth);
            CreateBox(p, "Shaft", new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, width), a.WallExterior);
            CreateBox(p, "CapMolding", new Vector3(0f, height + 0.06f, 0f), new Vector3(width + 0.16f, 0.12f, width + 0.16f), a.WallTrim);
            CreateBox(p, "CapTop", new Vector3(0f, height + 0.16f, 0f), new Vector3(width * 0.85f, 0.08f, width * 0.85f), a.WallTrim);

            if (withGateLamp)
            {
                Transform lamp = CreateGroup(p, "GatePillarLamp", new Vector3(0f, height + 0.20f, 0f));
                CreateBox(lamp, "LampBase", new Vector3(0f, 0.06f, 0f), new Vector3(0.24f, 0.12f, 0.24f), a.WroughtIron);
                CreateBox(lamp, "LampGlass", new Vector3(0f, 0.28f, 0f), new Vector3(0.22f, 0.34f, 0.22f), a.LightWarmEmissive);
                CreateBox(lamp, "LampRoof", new Vector3(0f, 0.49f, 0f), new Vector3(0.32f, 0.08f, 0.32f), a.WroughtIron);
                AddPointLight(lamp, "GateLampLight", new Vector3(0f, 0.30f, 0f), Hex("#FFD27D"), 3.5f, 8.0f, false);
            }
        }

        private static void BuildFenceSpanX(Transform parent, string name, float x0, float x1, float z, VillaAssets a)
        {
            float len = Mathf.Abs(x1 - x0);
            float midX = (x0 + x1) * 0.5f;
            Transform span = CreateGroup(parent, name);
            CreateBox(span, "LowWall", new Vector3(midX, 0.45f, z), new Vector3(len, 0.90f, 0.22f), a.WallExterior);
            CreateBox(span, "WallCoping", new Vector3(midX, 0.93f, z), new Vector3(len, 0.06f, 0.28f), a.WallTrim);
            CreateBox(span, "RailBottom", new Vector3(midX, 1.05f, z), new Vector3(len, 0.04f, 0.04f), a.WroughtIron);
            CreateBox(span, "RailTop", new Vector3(midX, 2.05f, z), new Vector3(len, 0.04f, 0.04f), a.WroughtIron);

            int bars = Mathf.Max(4, Mathf.FloorToInt(len / 0.20f));
            for (int i = 1; i < bars; i++)
            {
                float bx = Mathf.Lerp(x0, x1, (float)i / bars);
                CreateBox(span, $"Bar_{i}", new Vector3(bx, 1.58f, z), new Vector3(0.025f, 1.10f, 0.025f), a.WroughtIron, false);
            }
        }

        private static void BuildFenceSpanZ(Transform parent, string name, float z0, float z1, float x, VillaAssets a)
        {
            float len = Mathf.Abs(z1 - z0);
            float midZ = (z0 + z1) * 0.5f;
            Transform span = CreateGroup(parent, name);
            CreateBox(span, "LowWall", new Vector3(x, 0.45f, midZ), new Vector3(0.22f, 0.90f, len), a.WallExterior);
            CreateBox(span, "WallCoping", new Vector3(x, 0.93f, midZ), new Vector3(0.28f, 0.06f, len), a.WallTrim);
            CreateBox(span, "RailBottom", new Vector3(x, 1.05f, midZ), new Vector3(0.04f, 0.04f, len), a.WroughtIron);
            CreateBox(span, "RailTop", new Vector3(x, 2.05f, midZ), new Vector3(0.04f, 0.04f, len), a.WroughtIron);

            int bars = Mathf.Max(4, Mathf.FloorToInt(len / 0.24f));
            for (int i = 1; i < bars; i++)
            {
                float bz = Mathf.Lerp(z0, z1, (float)i / bars);
                CreateBox(span, $"Bar_{i}", new Vector3(x, 1.58f, bz), new Vector3(0.025f, 1.10f, 0.025f), a.WroughtIron, false);
            }
        }

        /// <summary>
        /// Cổng trượt tự động: Pivot đặt chính xác tại mép trái sát ray trượt (-2.68, 0, -14.62)
        /// Khi trượt mở chỉ cần dịch SlidingGate_Pivot.localPosition.x sang trái (-5.2m) để ẩn sau tường rào.
        /// </summary>
        private static void BuildAutomaticSlidingGate(Transform parent, VillaAssets a)
        {
            Transform gateSystem = CreateGroup(parent, "AutomaticSlidingGate_System");

            // Ray trượt thép dưới nền + Motor trượt
            CreateBox(gateSystem, "SlidingGate_FloorTrack", new Vector3(-2.6f, 0.02f, -14.58f), new Vector3(11.2f, 0.04f, 0.08f), a.WroughtIron);
            CreateBox(gateSystem, "SlidingGate_MotorUnit", new Vector3(-3.35f, 0.22f, -14.32f), new Vector3(0.40f, 0.44f, 0.30f), a.DarkGranite);
            CreateBox(gateSystem, "Motor_StatusLED", new Vector3(-3.35f, 0.45f, -14.32f), new Vector3(0.06f, 0.06f, 0.06f), a.LedGreen, false);

            // Pivot của cánh cổng trượt (tách riêng 100% để gắn script trượt ngang trục X)
            float gateWidth = 5.36f;
            float gateHeight = 2.35f;
            Transform gatePivot = CreateGroup(gateSystem, "SlidingGate_Pivot", new Vector3(-2.68f, 0.04f, -14.58f));

            // Khung bao cổng (tính từ x = 0 -> gateWidth trong không gian cục bộ của Pivot)
            CreateBox(gatePivot, "Gate_ColliderBounds", new Vector3(gateWidth * 0.5f, gateHeight * 0.5f, 0f), new Vector3(gateWidth, gateHeight, 0.08f), a.WroughtIron, true, false);
            CreateBox(gatePivot, "Frame_Bottom", new Vector3(gateWidth * 0.5f, 0.08f, 0f), new Vector3(gateWidth, 0.14f, 0.08f), a.WroughtIron);
            CreateBox(gatePivot, "Frame_Top", new Vector3(gateWidth * 0.5f, gateHeight - 0.06f, 0f), new Vector3(gateWidth, 0.10f, 0.08f), a.WroughtIron);
            CreateBox(gatePivot, "Frame_Mid", new Vector3(gateWidth * 0.5f, 0.72f, 0f), new Vector3(gateWidth, 0.06f, 0.07f), a.WroughtIron);
            CreateBox(gatePivot, "Frame_Left", new Vector3(0.05f, gateHeight * 0.5f, 0f), new Vector3(0.10f, gateHeight, 0.08f), a.WroughtIron);
            CreateBox(gatePivot, "Frame_Right", new Vector3(gateWidth - 0.05f, gateHeight * 0.5f, 0f), new Vector3(0.10f, gateHeight, 0.08f), a.WroughtIron);
            CreateBox(gatePivot, "Frame_CenterPost", new Vector3(gateWidth * 0.5f, gateHeight * 0.5f, 0f), new Vector3(0.10f, gateHeight, 0.08f), a.WroughtIron);

            // Tấm pano kín phần chân cổng & hoa văn nhũ đồng tân cổ điển
            CreateBox(gatePivot, "LowerPanel_Solid", new Vector3(gateWidth * 0.5f, 0.40f, 0f), new Vector3(gateWidth - 0.16f, 0.56f, 0.03f), a.WroughtIron, false);
            CreateBox(gatePivot, "GoldCrest_Center", new Vector3(gateWidth * 0.5f, 1.55f, 0f), new Vector3(0.55f, 0.55f, 0.06f), a.BrassGold, false);

            // Thanh song sắt đứng + mũi giáo vàng trên đỉnh
            int barCount = 24;
            for (int i = 1; i < barCount; i++)
            {
                float bx = (gateWidth / barCount) * i;
                CreateBox(gatePivot, $"GateBar_{i}", new Vector3(bx, 1.52f, 0f), new Vector3(0.03f, 1.56f, 0.03f), a.WroughtIron, false);
                CreateSphere(gatePivot, $"SpearTip_{i}", new Vector3(bx, gateHeight + 0.06f, 0f), new Vector3(0.06f, 0.14f, 0.06f), a.BrassGold, false);
            }
        }

        private static void BuildFlowerBedsAndTrees(Transform parent, VillaAssets a)
        {
            Transform beds = CreateGroup(parent, "FlowerBeds_And_Landscaping");

            // Bồn hoa chân tường mặt tiền (bên trái & bên phải sảnh chính)
            BuildFlowerBed(beds, "FlowerBed_FrontLeft", new Vector3(-6.2f, 0f, -6.25f), 3.4f, 1.1f, a);
            BuildFlowerBed(beds, "FlowerBed_FrontRight", new Vector3(1.8f, 0f, -6.15f), 1.5f, 0.9f, a);
            // Bồn hoa dọc tường rào mặt trước
            BuildFlowerBed(beds, "FlowerBed_FenceLeft", new Vector3(-7.6f, 0f, -14.0f), 6.2f, 1.0f, a);
            BuildFlowerBed(beds, "FlowerBed_FenceRight", new Vector3(7.6f, 0f, -14.0f), 6.2f, 1.0f, a);
            // Bồn hoa chân tường 2 bên hông
            BuildFlowerBed(beds, "FlowerBed_SideLeft", new Vector3(-10.8f, 0f, 0.0f), 1.4f, 10.0f, a);
            BuildFlowerBed(beds, "FlowerBed_SideRight", new Vector3(10.8f, 0f, 0.0f), 1.4f, 10.0f, a);

            // Cây cảnh tán tròn trang trí 4 góc vườn
            Vector3[] treePositions =
            {
                new Vector3(-10.4f, 0f, -12.8f),
                new Vector3(10.4f, 0f, -12.8f),
                new Vector3(-10.3f, 0f, -6.2f),
                new Vector3(10.3f, 0f, -6.2f),
                new Vector3(-9.5f, 0f, 8.2f),
                new Vector3(9.5f, 0f, 8.2f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                BuildOrnamentalTree(beds, $"GardenTree_{i + 1:00}", treePositions[i], a);
            }
        }

        private static void BuildFlowerBed(Transform parent, string name, Vector3 pos, float w, float d, VillaAssets a)
        {
            Transform bed = CreateGroup(parent, name, pos);
            CreateBox(bed, "Curb", new Vector3(0f, 0.18f, 0f), new Vector3(w, 0.36f, d), a.WallTrim);
            CreateBox(bed, "Soil", new Vector3(0f, 0.33f, 0f), new Vector3(w - 0.18f, 0.08f, d - 0.18f), a.Soil, false);

            int countX = Mathf.Max(1, Mathf.FloorToInt(w / 0.85f));
            int countZ = Mathf.Max(1, Mathf.FloorToInt(d / 0.85f));
            for (int ix = 0; ix < countX; ix++)
            {
                for (int iz = 0; iz < countZ; iz++)
                {
                    float fx = countX == 1 ? 0f : Mathf.Lerp(-(w * 0.36f), w * 0.36f, (float)ix / (countX - 1));
                    float fz = countZ == 1 ? 0f : Mathf.Lerp(-(d * 0.36f), d * 0.36f, (float)iz / (countZ - 1));
                    CreateSphere(bed, $"Bush_{ix}_{iz}", new Vector3(fx, 0.56f, fz), new Vector3(0.58f, 0.44f, 0.58f), a.Foliage, false);
                    CreateSphere(bed, $"Bloom_{ix}_{iz}", new Vector3(fx, 0.76f, fz), new Vector3(0.20f, 0.14f, 0.20f), a.FlowerAccent, false);
                }
            }
        }

        private static void BuildOrnamentalTree(Transform parent, string name, Vector3 pos, VillaAssets a)
        {
            Transform tree = CreateGroup(parent, name, pos);
            CreateCylinder(tree, "Trunk", new Vector3(0f, 1.15f, 0f), 0.14f, 2.3f, a.WoodMahogany);
            CreateSphere(tree, "Canopy_Main", new Vector3(0f, 2.85f, 0f), new Vector3(2.1f, 1.85f, 2.1f), a.Foliage);
            CreateSphere(tree, "Canopy_Top", new Vector3(0.25f, 3.65f, -0.15f), new Vector3(1.35f, 1.15f, 1.35f), a.Foliage, false);
        }

        private static void BuildGardenLampPosts(Transform parent, VillaAssets a)
        {
            Transform lamps = CreateGroup(parent, "Garden_LampPosts");
            Vector3[] positions =
            {
                new Vector3(-3.8f, 0f, -12.6f),
                new Vector3(3.8f, 0f, -12.6f),
                new Vector3(-3.8f, 0f, -9.8f),
                new Vector3(3.8f, 0f, -9.8f),
                new Vector3(-9.4f, 0f, -9.5f),
                new Vector3(9.4f, 0f, -9.5f),
                new Vector3(-8.0f, 0f, 8.0f),
                new Vector3(8.0f, 0f, 8.0f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                Transform post = CreateGroup(lamps, $"GardenLamp_{i + 1:00}", positions[i]);
                CreateCylinder(post, "Pedestal", new Vector3(0f, 0.20f, 0f), 0.14f, 0.40f, a.WroughtIron);
                CreateCylinder(post, "Pole", new Vector3(0f, 1.25f, 0f), 0.055f, 2.10f, a.WroughtIron);
                CreateBox(post, "LanternFrame", new Vector3(0f, 2.42f, 0f), new Vector3(0.24f, 0.34f, 0.24f), a.LightWarmEmissive);
                CreateBox(post, "LanternCap", new Vector3(0f, 2.63f, 0f), new Vector3(0.32f, 0.08f, 0.32f), a.WroughtIron);
                AddPointLight(post, "Light_GardenLamp", new Vector3(0f, 2.45f, 0f), Hex("#FFD27D"), 2.6f, 7.5f, false);
            }
        }

        private static void BuildSprinklerSystem(Transform parent, VillaAssets a)
        {
            Transform sprinklers = CreateGroup(parent, "Garden_SprinklerSystem");
            Vector3[] points =
            {
                new Vector3(-10.5f, 0f, -10.5f),
                new Vector3(10.5f, 0f, -10.5f),
                new Vector3(-10.5f, 0f, -2.5f),
                new Vector3(10.5f, 0f, -2.5f),
                new Vector3(-10.5f, 0f, 5.5f),
                new Vector3(10.5f, 0f, 5.5f),
                new Vector3(-4.5f, 0f, 8.6f),
                new Vector3(4.5f, 0f, 8.6f)
            };

            for (int i = 0; i < points.Length; i++)
            {
                Transform sp = CreateGroup(sprinklers, $"Sprinkler_{i + 1:00}", points[i]);
                CreateCylinder(sp, "ValveBase", new Vector3(0f, 0.05f, 0f), 0.07f, 0.10f, a.DarkGranite);
                CreateCylinder(sp, "PopUpRiser", new Vector3(0f, 0.16f, 0f), 0.025f, 0.18f, a.BrassGold);
                CreateSphere(sp, "NozzleHead", new Vector3(0f, 0.26f, 0f), new Vector3(0.07f, 0.05f, 0.07f), a.BrassGold, false);
            }
        }

        #endregion

        #region 2. Floor_01

        private static void BuildFloor01(Transform root, VillaAssets a)
        {
            Transform f1 = CreateGroup(root, "Floor_01");

            // 1. Nền móng tam cấp + sàn các phòng
            Transform structure = CreateGroup(f1, "Structure");
            // Khối móng nhà chính (bên trái & trung tâm từ X = -8.0 đến +2.8)
            CreateBox(structure, "Foundation_Main", new Vector3(-2.6f, PlinthH * 0.5f, 0f), new Vector3(10.8f, PlinthH, HouseDepth), a.StonePlinth);
            CreateBox(structure, "FloorSlab_MainMarble", new Vector3(-2.6f, F1_FloorY - 0.02f, 0f), new Vector3(10.6f, 0.04f, HouseDepth - 0.2f), a.MarbleFloor);

            // Sàn Gara ô tô bên phải (X = +2.8 -> +8.0, hạ cốt Y = 0.10m + ram dốc vào)
            CreateBox(structure, "FloorSlab_Garage", new Vector3(5.4f, GarageFloorY * 0.5f, 0f), new Vector3(5.2f, GarageFloorY, HouseDepth), a.ConcreteGarage);
            CreateBox(structure, "Garage_DrivewayRamp", new Vector3(5.4f, 0.04f, -5.85f), new Vector3(3.8f, 0.08f, 0.70f), a.ConcreteGarage);

            // Sàn hiên sảnh chính & 5 bậc tam cấp dẫn lên đại sảnh
            CreateBox(structure, "Portico_FloorBase", new Vector3(0f, PlinthH * 0.5f, -6.85f), new Vector3(PorticoHalfW * 2f, PlinthH, 2.7f), a.StonePlinth);
            CreateBox(structure, "Portico_MarbleTop", new Vector3(0f, F1_FloorY - 0.015f, -6.85f), new Vector3(PorticoHalfW * 2f - 0.1f, 0.03f, 2.6f), a.MarbleFloor);
            BuildEntranceSteps(structure, a);

            // 4 cột trụ tròn lớn cao 2 tầng (Phần thân dưới thuộc Floor_01: Y = 0.60 -> 4.60 để cắt lớp chuẩn)
            BuildPorticoColumnsLower(structure, a);

            // 2. Tường bao ngoài tầng 1 (tự động đục lỗ cửa chính, cửa sổ, cửa cuốn gara)
            Transform extWalls = CreateGroup(structure, "ExteriorWalls");

            // Tường mặt tiền trái + giữa (X: -8.0 -> +2.8, dài 10.8m, Y: 0.6 -> 4.6)
            var frontMainOpenings = new List<WallOpening>
            {
                new WallOpening(2.6f, 0.80f, 2.40f, 2.20f), // Cửa sổ phòng khách (tâm X = -5.4)
                new WallOpening(6.0f, 0.55f, 0.80f, 2.35f), // Ô cửa kính lấy sáng trái đại sảnh (X = -2.0)
                new WallOpening(8.0f, 0.00f, 2.20f, 2.85f), // CỬA CHÍNH 2 CÁNH (tâm X = 0.0)
                new WallOpening(10.0f, 0.55f, 0.80f, 2.35f) // Ô cửa kính lấy sáng phải đại sảnh (X = +2.0)
            };
            CreateWallAlongX(extWalls, "Wall_Front_Main", -8.0f, 2.8f, -HalfD, F1_FloorY, F1_TopY - F1_FloorY, WallT, a.WallExterior, frontMainOpenings);

            // Tường mặt tiền Gara (X: +2.8 -> +8.0, dài 5.2m, Y: 0.1 -> 4.6)
            var frontGarageOpenings = new List<WallOpening>
            {
                new WallOpening(2.6f, 0.00f, 3.60f, 2.75f) // CỬA CUỐN GARA (tâm X = +5.4, cao đến Y = 2.85)
            };
            CreateWallAlongX(extWalls, "Wall_Front_Garage", 2.8f, 8.0f, -HalfD, GarageFloorY, F1_TopY - GarageFloorY, WallT, a.WallExterior, frontGarageOpenings);

            // Tường hông trái (X = -8.0, Z: -5.5 -> +5.5, dài 11m)
            var leftF1Openings = new List<WallOpening>
            {
                new WallOpening(3.3f, 0.80f, 2.00f, 2.15f), // Cửa sổ phòng khách (Z = -2.2)
                new WallOpening(8.1f, 0.80f, 2.00f, 2.15f)  // Cửa sổ phòng bếp + ăn (Z = +2.6)
            };
            CreateWallAlongZ(extWalls, "Wall_Left", -HalfD, HalfD, -HalfW, F1_FloorY, F1_TopY - F1_FloorY, WallT, a.WallExterior, leftF1Openings);

            // Tường hông phải Gara (X = +8.0, Z: -5.5 -> +5.5, Y: 0.1 -> 4.6)
            var rightF1Openings = new List<WallOpening>
            {
                new WallOpening(3.5f, 1.50f, 1.80f, 1.50f),
                new WallOpening(8.0f, 1.50f, 1.80f, 1.50f)
            };
            CreateWallAlongZ(extWalls, "Wall_Right_Garage", -HalfD, HalfD, HalfW, GarageFloorY, F1_TopY - GarageFloorY, WallT, a.WallExterior, rightF1Openings);

            // Tường mặt sau (Z = +5.5, X: -8.0 -> +8.0, dài 16m)
            var backF1Openings = new List<WallOpening>
            {
                new WallOpening(3.0f, 0.80f, 2.20f, 2.10f), // Cửa sổ bàn ăn (X = -5.0)
                new WallOpening(6.4f, 1.05f, 1.80f, 1.65f), // Cửa sổ khu bếp (X = -1.6)
                new WallOpening(13.4f, 0.00f, 1.10f, 2.25f) // Cửa phụ sau gara (X = +5.4)
            };
            CreateWallAlongX(extWalls, "Wall_Back", -HalfW, HalfW, HalfD, F1_FloorY, F1_TopY - F1_FloorY, WallT, a.WallExterior, backF1Openings);
            // Bệ chân tường sau khu Gara (bịt kín cốt chênh từ 0.10m đến 0.60m)
            CreateBox(extWalls, "Wall_Back_GaragePlinth", new Vector3(5.4f, (F1_FloorY + GarageFloorY) * 0.5f, HalfD), new Vector3(5.2f, F1_FloorY - GarageFloorY, WallT), a.StonePlinth);

            // Phào chỉ chân tường & chỉ phân tầng mặt ngoài
            BuildFloorCorniceTrim(structure, "Trim_F1_Top", F1_TopY - 0.06f, a.WallTrim);

            // 3. Vách ngăn phòng bên trong tầng 1
            Transform partitions = CreateGroup(structure, "InteriorPartitions");
            // Vách ngăn giữa Gara (+2.8) với Đại sảnh & Cầu thang (có cửa thông phòng)
            var garagePartitionOpenings = new List<WallOpening>
            {
                new WallOpening(5.6f, 0.0f, 1.10f, 2.25f) // Cửa đi từ gara vào nhà
            };
            CreateWallAlongZ(partitions, "Partition_GarageWall", -HalfD + 0.13f, HalfD - 0.13f, 2.8f, F1_FloorY, F1_TopY - F1_FloorY, InnerWallT, a.WallInterior, garagePartitionOpenings);
            // Vách lửng trang trí ngăn phòng khách (-X) và khu bếp ăn (+Z)
            CreateWallAlongX(partitions, "Partition_LivingKitchen", -HalfW + 0.13f, -2.8f, 1.5f, F1_FloorY, F1_TopY - F1_FloorY, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(2.6f, 0.0f, 2.2f, 2.8f) }); // Cổng vòm mở thông sang phòng ăn

            // 4. Các đối tượng chuyển động tầng 1 (Đặt đúng Pivot Point 100%)
            Transform interactive = CreateGroup(f1, "Interactive_Devices");
            BuildMainDoubleDoor(interactive, a);     // MainDoor_Left & MainDoor_Right (Pivot mép bản lề)
            BuildGarageRollupDoor(interactive, a);   // GarageDoor_Rollup (Pivot cạnh trên cùng)

            // Cửa sổ kính khung trắng & Rèm tự động tầng 1
            Transform windows = CreateGroup(interactive, "Windows_And_Curtains");
            CreateWindowWithCurtains(windows, "Window_F1_LivingFront", new Vector3(-5.4f, F1_FloorY + 0.80f, -HalfD), 2.40f, 2.20f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F1_LobbySideL", new Vector3(-2.0f, F1_FloorY + 0.55f, -HalfD), 0.80f, 2.35f, 0f, a, false);
            CreateWindowWithCurtains(windows, "Window_F1_LobbySideR", new Vector3(2.0f, F1_FloorY + 0.55f, -HalfD), 0.80f, 2.35f, 0f, a, false);
            CreateWindowWithCurtains(windows, "Window_F1_LivingLeft", new Vector3(-HalfW, F1_FloorY + 0.80f, -2.2f), 2.00f, 2.15f, 90f, a);
            CreateWindowWithCurtains(windows, "Window_F1_DiningLeft", new Vector3(-HalfW, F1_FloorY + 0.80f, 2.6f), 2.00f, 2.15f, 90f, a);
            CreateWindowWithCurtains(windows, "Window_F1_DiningBack", new Vector3(-5.0f, F1_FloorY + 0.80f, HalfD), 2.20f, 2.10f, 180f, a);
            CreateWindowWithCurtains(windows, "Window_F1_KitchenBack", new Vector3(-1.6f, F1_FloorY + 1.05f, HalfD), 1.80f, 1.65f, 180f, a);
            CreateWindowWithCurtains(windows, "Window_F1_GarageR1", new Vector3(HalfW, GarageFloorY + 1.50f, -2.0f), 1.80f, 1.50f, -90f, a, false);
            CreateWindowWithCurtains(windows, "Window_F1_GarageR2", new Vector3(HalfW, GarageFloorY + 1.50f, 2.5f), 1.80f, 1.50f, -90f, a, false);

            // 5. Cầu thang lên tầng 2
            BuildUStaircase(f1, "Staircase_F1_To_F2", new Vector3(1.15f, F1_FloorY, 2.8f), F2_FloorY - F1_FloorY, a);

            // 6. Nội thất & Cơ điện tầng 1 (Sofa, Bếp + Hút mùi, Bàn ăn, HVAC, Tủ điện tổng)
            BuildFloor01FurnitureAndMEP(f1, a);

            // 7. Hệ thống đèn tầng 1 (WallSconces & RoomLights)
            BuildFloor01Lighting(f1, a);
        }

        private static void BuildEntranceSteps(Transform parent, VillaAssets a)
        {
            Transform steps = CreateGroup(parent, "Entrance_Steps");
            int count = 5;
            float stepH = PlinthH / count;
            float stepD = 0.36f;
            for (int i = 0; i < count; i++)
            {
                float w = 4.6f + i * 0.20f;
                float y = PlinthH - (i + 0.5f) * stepH;
                float z = PorticoFrontZ - (i + 0.5f) * stepD;
                CreateBox(steps, $"Step_{i + 1}", new Vector3(0f, y, z), new Vector3(w, stepH, stepD), a.StonePlinth);
            }
            // Hai má bậc tam cấp ốp đá sang trọng
            CreateBox(steps, "StepCheek_Left", new Vector3(-2.75f, 0.34f, PorticoFrontZ - 0.90f), new Vector3(0.32f, 0.68f, 1.85f), a.WallTrim);
            CreateBox(steps, "StepCheek_Right", new Vector3(2.75f, 0.34f, PorticoFrontZ - 0.90f), new Vector3(0.32f, 0.68f, 1.85f), a.WallTrim);
        }

        private static void BuildPorticoColumnsLower(Transform parent, VillaAssets a)
        {
            Transform cols = CreateGroup(parent, "Portico_Columns_Lower");
            float[] xs = { -3.6f, -1.5f, 1.5f, 3.6f };
            float z = PorticoFrontZ + 0.42f;
            float lowerH = F1_TopY - F1_FloorY;

            for (int i = 0; i < xs.Length; i++)
            {
                Transform col = CreateGroup(cols, $"PorticoColumn_Lower_{i + 1}", new Vector3(xs[i], F1_FloorY, z));
                // Chân đế vuông + gờ chỉ tròn (Pedestal & Torus)
                CreateBox(col, "Pedestal_Plinth", new Vector3(0f, 0.35f, 0f), new Vector3(0.76f, 0.70f, 0.76f), a.WallTrim);
                CreateBox(col, "Pedestal_Cap", new Vector3(0f, 0.75f, 0f), new Vector3(0.84f, 0.10f, 0.84f), a.WallTrim);
                CreateCylinder(col, "TorusBase", new Vector3(0f, 0.88f, 0f), 0.34f, 0.16f, a.WallTrim);
                // Thân trụ tròn lớn kéo liên tục lên sát mép sàn tầng 2
                float shaftH = lowerH - 0.96f;
                CreateCylinder(col, "ColumnShaft_Lower", new Vector3(0f, 0.96f + shaftH * 0.5f, 0f), 0.27f, shaftH, a.WallTrim);
            }
        }

        /// <summary>
        /// Cửa chính 2 cánh gỗ gụ lớn:
        /// MainDoor_Left đặt Pivot tại (-1.10, 0.60, -5.50), xoay Y = -90° để mở vào trong.
        /// MainDoor_Right đặt Pivot tại (+1.10, 0.60, -5.50), xoay Y = +90° để mở vào trong.
        /// </summary>
        private static void BuildMainDoubleDoor(Transform parent, VillaAssets a)
        {
            Transform doorGroup = CreateGroup(parent, "MainDoubleDoor_Group");
            float doorTotalW = 2.20f;
            float doorH = 2.85f;
            float leafW = doorTotalW * 0.5f - 0.01f;

            // Khung bao cửa gỗ
            CreateBox(doorGroup, "DoorFrame_Left", new Vector3(-doorTotalW * 0.5f - 0.05f, F1_FloorY + doorH * 0.5f, -HalfD), new Vector3(0.10f, doorH, WallT + 0.06f), a.WoodMahogany);
            CreateBox(doorGroup, "DoorFrame_Right", new Vector3(doorTotalW * 0.5f + 0.05f, F1_FloorY + doorH * 0.5f, -HalfD), new Vector3(0.10f, doorH, WallT + 0.06f), a.WoodMahogany);
            CreateBox(doorGroup, "DoorFrame_Top", new Vector3(0f, F1_FloorY + doorH + 0.06f, -HalfD), new Vector3(doorTotalW + 0.24f, 0.14f, WallT + 0.08f), a.WoodMahogany);
            // Phào trang trí đỉnh cửa chính
            CreateBox(doorGroup, "DoorPediment", new Vector3(0f, F1_FloorY + doorH + 0.24f, -HalfD - 0.12f), new Vector3(doorTotalW + 0.55f, 0.16f, 0.26f), a.WallTrim);

            // Cánh trái — Pivot ở mép bản lề ngoài cùng bên trái (-1.10)
            Transform leftPivot = CreateGroup(doorGroup, "MainDoor_Left", new Vector3(-doorTotalW * 0.5f, F1_FloorY, -HalfD));
            BuildMahoganyDoorLeaf(leftPivot, leafW, doorH, +1, a);

            // Cánh phải — Pivot ở mép bản lề ngoài cùng bên phải (+1.10)
            Transform rightPivot = CreateGroup(doorGroup, "MainDoor_Right", new Vector3(doorTotalW * 0.5f, F1_FloorY, -HalfD));
            BuildMahoganyDoorLeaf(rightPivot, leafW, doorH, -1, a);
        }

        private static void BuildMahoganyDoorLeaf(Transform pivot, float leafW, float doorH, int dirX, VillaAssets a)
        {
            float cx = dirX * (leafW * 0.5f);
            CreateBox(pivot, "DoorPanel_Main", new Vector3(cx, doorH * 0.5f, 0f), new Vector3(leafW, doorH - 0.02f, 0.07f), a.WoodMahogany);
            // 2 ô pano nổi tân cổ điển mặt ngoài và mặt trong
            CreateBox(pivot, "PanelCarving_Upper", new Vector3(cx, doorH * 0.68f, 0f), new Vector3(leafW - 0.28f, doorH * 0.36f, 0.10f), a.WoodMahogany, false);
            CreateBox(pivot, "PanelCarving_Lower", new Vector3(cx, doorH * 0.24f, 0f), new Vector3(leafW - 0.28f, doorH * 0.28f, 0.10f), a.WoodMahogany, false);
            // Tay nắm đồng thau dài sang trọng (gần mép khóa ở đầu xa pivot)
            float handleX = dirX * (leafW - 0.14f);
            CreateCylinder(pivot, "BrassHandle_Outer", new Vector3(handleX, 1.18f, -0.07f), 0.022f, 0.42f, a.BrassGold, false);
            CreateCylinder(pivot, "BrassHandle_Inner", new Vector3(handleX, 1.18f, 0.07f), 0.022f, 0.42f, a.BrassGold, false);
        }

        /// <summary>
        /// Cửa cuốn Gara: Pivot đặt chính xác ở cạnh trên cùng (+5.4, 2.85, -5.5).
        /// Thu phóng localScale.y từ 1.0 -> 0.05 để mô phỏng cửa cuốn lên/xuống mượt mà.
        /// </summary>
        private static void BuildGarageRollupDoor(Transform parent, VillaAssets a)
        {
            Transform garageDoorGroup = CreateGroup(parent, "GarageDoor_System");
            float gx = 5.4f;
            float w = 3.60f;
            float h = 2.75f;
            float topY = GarageFloorY + h;

            // Hộp kỹ thuật lô cuốn + ray dẫn hướng 2 bên
            CreateBox(garageDoorGroup, "GarageDoor_RollerBox", new Vector3(gx, topY + 0.18f, -HalfD + 0.12f), new Vector3(w + 0.24f, 0.36f, 0.36f), a.GarageShutter);
            CreateBox(garageDoorGroup, "GarageDoor_TrackLeft", new Vector3(gx - w * 0.5f - 0.04f, GarageFloorY + h * 0.5f, -HalfD), new Vector3(0.08f, h, 0.12f), a.WroughtIron);
            CreateBox(garageDoorGroup, "GarageDoor_TrackRight", new Vector3(gx + w * 0.5f + 0.04f, GarageFloorY + h * 0.5f, -HalfD), new Vector3(0.08f, h, 0.12f), a.WroughtIron);

            // Pivot đặt đúng cạnh trên cùng của cửa cuốn
            Transform rollupPivot = CreateGroup(garageDoorGroup, "GarageDoor_Rollup", new Vector3(gx, topY, -HalfD));
            CreateBox(rollupPivot, "Shutter_MainPlate", new Vector3(0f, -h * 0.5f, 0f), new Vector3(w, h, 0.05f), a.GarageShutter);

            // Các nan ngang của cửa cuốn
            int slats = 14;
            float slatStep = h / slats;
            for (int i = 0; i < slats; i++)
            {
                float sy = -(i + 0.5f) * slatStep;
                CreateBox(rollupPivot, $"SlatLine_{i + 1:00}", new Vector3(0f, sy, -0.028f), new Vector3(w - 0.04f, 0.018f, 0.012f), a.DarkGranite, false);
            }
        }

        private static void BuildFloor01FurnitureAndMEP(Transform parent, VillaAssets a)
        {
            Transform furn = CreateGroup(parent, "Furniture_And_MEP");

            // --- PHÒNG KHÁCH (X: -7.6 .. -3.0, Z: -5.0 .. +1.2) ---
            Transform living = CreateGroup(furn, "LivingRoom_Furniture");
            CreateBox(living, "Living_Rug", new Vector3(-5.3f, F1_FloorY + 0.01f, -2.0f), new Vector3(3.4f, 0.02f, 3.0f), a.RugCarpet, false);
            // Bộ Sofa tân cổ điển (Ghế dài 3 chỗ + 2 ghế đơn + Bàn trà mặt đá)
            BuildSofa(living, "Sofa_3Seater", new Vector3(-6.7f, F1_FloorY, -2.0f), 2.4f, 0.90f, 90f, a);
            BuildSofa(living, "Sofa_Armchair_North", new Vector3(-5.3f, F1_FloorY, -0.2f), 1.05f, 0.85f, 180f, a);
            BuildSofa(living, "Sofa_Armchair_South", new Vector3(-5.3f, F1_FloorY, -3.7f), 1.05f, 0.85f, 0f, a);
            // Bàn trà
            Transform table = CreateGroup(living, "CoffeeTable", new Vector3(-5.3f, F1_FloorY, -2.0f));
            CreateBox(table, "TableTop", new Vector3(0f, 0.44f, 0f), new Vector3(1.10f, 0.06f, 1.50f), a.MarbleFloor);
            CreateBox(table, "TableBase", new Vector3(0f, 0.21f, 0f), new Vector3(0.85f, 0.42f, 1.25f), a.WoodMahogany);
            // Kệ TV + Smart TV
            CreateBox(living, "TV_Console", new Vector3(-3.35f, F1_FloorY + 0.28f, -2.0f), new Vector3(0.50f, 0.56f, 2.20f), a.WoodMahogany);
            CreateBox(living, "SmartTV_Living", new Vector3(-3.28f, F1_FloorY + 1.25f, -2.0f), new Vector3(0.06f, 0.95f, 1.68f), a.ScreenDark);
            // Điều hòa treo tường phòng khách
            CreateHVACUnit(furn, "HVAC_LivingRoom", new Vector3(-7.75f, F1_FloorY + 3.25f, -0.5f), 90f, a);

            // --- BẾP + BÀN ĂN (X: -7.6 .. -0.6, Z: +1.8 .. +5.2) ---
            Transform kitchen = CreateGroup(furn, "Kitchen_And_Dining");
            // Hệ tủ bếp chữ L sát tường sau (Z = +5.0)
            CreateBox(kitchen, "KitchenCabinet_LowerBack", new Vector3(-2.3f, F1_FloorY + 0.43f, 4.95f), new Vector3(3.4f, 0.86f, 0.65f), a.WallTrim);
            CreateBox(kitchen, "KitchenCounter_Granite", new Vector3(-2.3f, F1_FloorY + 0.88f, 4.95f), new Vector3(3.45f, 0.05f, 0.70f), a.DarkGranite);
            CreateBox(kitchen, "KitchenCabinet_Upper", new Vector3(-3.1f, F1_FloorY + 2.35f, 5.10f), new Vector3(1.6f, 0.80f, 0.36f), a.WallTrim);
            CreateBox(kitchen, "InductionHob", new Vector3(-1.6f, F1_FloorY + 0.915f, 4.95f), new Vector3(0.75f, 0.02f, 0.50f), a.ScreenDark);
            CreateBox(kitchen, "Refrigerator_SideBySide", new Vector3(-0.25f, F1_FloorY + 0.95f, 4.92f), new Vector3(0.92f, 1.90f, 0.72f), a.GarageShutter);

            // Máy hút mùi bếp (RangeHood_Kitchen)
            Transform hood = CreateGroup(kitchen, "RangeHood_Kitchen", new Vector3(-1.6f, F1_FloorY + 1.85f, 4.95f));
            CreateBox(hood, "Hood_Canopy", new Vector3(0f, 0f, 0f), new Vector3(0.90f, 0.16f, 0.55f), a.GarageShutter);
            CreateBox(hood, "Hood_Chimney", new Vector3(0f, 0.65f, 0.12f), new Vector3(0.32f, 1.15f, 0.30f), a.GarageShutter);
            CreateBox(hood, "Hood_LightStrip", new Vector3(0f, -0.09f, 0.05f), new Vector3(0.65f, 0.02f, 0.08f), a.LightWarmEmissive, false);

            // Bộ bàn ăn 6 ghế
            Transform dining = CreateGroup(kitchen, "DiningSet_6Chairs", new Vector3(-5.4f, F1_FloorY, 3.45f));
            CreateBox(dining, "DiningTable_Top", new Vector3(0f, 0.76f, 0f), new Vector3(2.10f, 0.07f, 1.05f), a.MarbleFloor);
            CreateBox(dining, "DiningTable_Leg1", new Vector3(-0.75f, 0.37f, 0f), new Vector3(0.18f, 0.74f, 0.55f), a.WoodMahogany);
            CreateBox(dining, "DiningTable_Leg2", new Vector3(0.75f, 0.37f, 0f), new Vector3(0.18f, 0.74f, 0.55f), a.WoodMahogany);
            for (int c = -1; c <= 1; c++)
            {
                BuildChair(dining, $"DiningChair_N_{c + 2}", new Vector3(c * 0.68f, 0f, 0.72f), 180f, a);
                BuildChair(dining, $"DiningChair_S_{c + 2}", new Vector3(c * 0.68f, 0f, -0.72f), 0f, a);
            }
            CreateHVACUnit(furn, "HVAC_KitchenDining", new Vector3(-7.75f, F1_FloorY + 3.25f, 4.2f), 90f, a);

            // --- TỦ ĐIỆN TỔNG TẦNG 1 (Gắn tường kỹ thuật trong Gara) ---
            Transform mdb = CreateGroup(furn, "MainElectricalPanel_MDB", new Vector3(2.96f, GarageFloorY + 1.45f, -3.2f));
            CreateBox(mdb, "CabinetBody", new Vector3(0.10f, 0f, 0f), new Vector3(0.22f, 0.95f, 0.72f), a.ElectricalPanel);
            CreateBox(mdb, "CabinetDoor", new Vector3(0.22f, 0f, 0f), new Vector3(0.03f, 0.88f, 0.66f), a.ElectricalPanel);
            CreateBox(mdb, "MainBreakerHandle", new Vector3(0.25f, 0.10f, 0.22f), new Vector3(0.04f, 0.14f, 0.04f), a.DarkGranite, false);
            CreateBox(mdb, "Indicator_PowerOK", new Vector3(0.25f, 0.32f, -0.18f), new Vector3(0.02f, 0.05f, 0.05f), a.LedGreen, false);
            CreateBox(mdb, "Indicator_Alert", new Vector3(0.25f, 0.32f, -0.06f), new Vector3(0.02f, 0.05f, 0.05f), a.LedRed, false);
        }

        private static void BuildFloor01Lighting(Transform parent, VillaAssets a)
        {
            Transform lighting = CreateGroup(parent, "Lighting");

            // Đèn tường cổ điển (WallSconces) gắn trên 4 cột trụ & tường mặt tiền tầng 1
            Transform sconces = CreateGroup(lighting, "WallSconces");
            CreateWallSconce(sconces, "WallSconce_F1_Col1", new Vector3(-3.6f, F1_FloorY + 2.35f, PorticoFrontZ + 0.15f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_Col2", new Vector3(-1.5f, F1_FloorY + 2.35f, PorticoFrontZ + 0.15f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_Col3", new Vector3(1.5f, F1_FloorY + 2.35f, PorticoFrontZ + 0.15f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_Col4", new Vector3(3.6f, F1_FloorY + 2.35f, PorticoFrontZ + 0.15f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_DoorL", new Vector3(-1.42f, F1_FloorY + 2.35f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_DoorR", new Vector3(1.42f, F1_FloorY + 2.35f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_GarageL", new Vector3(3.25f, F1_FloorY + 2.10f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F1_GarageR", new Vector3(7.55f, F1_FloorY + 2.10f, -HalfD - 0.13f), 180f, a);

            // Đèn trần từng phòng (RoomLights)
            Transform roomLights = CreateGroup(lighting, "RoomLights");
            CreateCeilingLight(roomLights, "RoomLight_LivingRoom", new Vector3(-5.3f, F1_TopY - 0.04f, -2.0f), 0.70f, 5.5f, 10.0f, a, true);
            CreateCeilingLight(roomLights, "RoomLight_Kitchen", new Vector3(-2.0f, F1_TopY - 0.04f, 3.6f), 0.55f, 4.5f, 8.5f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_Dining", new Vector3(-5.4f, F1_TopY - 0.04f, 3.5f), 0.60f, 4.5f, 8.5f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_Garage", new Vector3(5.4f, F1_TopY - 0.04f, 0.0f), 0.65f, 5.0f, 10.0f, a, false);
        }

        #endregion

        #region 3. Floor_02

        private static void BuildFloor02(Transform root, VillaAssets a)
        {
            Transform f2 = CreateGroup(root, "Floor_02");
            Transform structure = CreateGroup(f2, "Structure");

            // 1. Sàn tầng 2 CHỪA KHOẢNG THÔNG TẦNG (Atrium Void: X: -2.8 -> +2.8, Z: -5.3 -> -0.5)
            // Cánh trái (Phòng ngủ Master: X = -8.0 -> -2.8)
            CreateBox(structure, "FloorSlab_F2_LeftWing", new Vector3(-5.4f, F2_SlabY + 0.10f, 0f), new Vector3(5.2f, 0.20f, HouseDepth), a.WoodFloor);
            // Cánh phải (Phòng ngủ 2: X = +2.8 -> +8.0)
            CreateBox(structure, "FloorSlab_F2_RightWing", new Vector3(5.4f, F2_SlabY + 0.10f, 0f), new Vector3(5.2f, 0.20f, HouseDepth), a.WoodFloor);
            // Hành lang sau nhìn xuống đại sảnh thông tầng (X = -2.8 -> +2.8, Z = -0.5 -> +5.5, chừa ô cầu thang)
            CreateBox(structure, "FloorSlab_F2_MezzanineRear", new Vector3(-1.65f, F2_SlabY + 0.10f, 2.5f), new Vector3(2.3f, 0.20f, 6.0f), a.MarbleFloor);
            CreateBox(structure, "FloorSlab_F2_MezzanineBridge", new Vector3(0.0f, F2_SlabY + 0.10f, 0.05f), new Vector3(5.6f, 0.20f, 1.1f), a.MarbleFloor);
            // Ban công trước tầng 2 (nằm giữa 4 cột trụ lớn + 2 ban công phụ 2 bên cánh)
            CreateBox(structure, "BalconySlab_F2_Center", new Vector3(0f, F2_SlabY + 0.10f, -6.50f), new Vector3(7.8f, 0.20f, 2.0f), a.MarbleFloor);
            CreateBox(structure, "BalconySlab_F2_Left", new Vector3(-5.4f, F2_SlabY + 0.10f, -6.10f), new Vector3(3.0f, 0.20f, 1.2f), a.MarbleFloor);
            CreateBox(structure, "BalconySlab_F2_Right", new Vector3(5.4f, F2_SlabY + 0.10f, -6.10f), new Vector3(3.0f, 0.20f, 1.2f), a.MarbleFloor);

            // Lan can hành lang tầng 2 nhìn xuống đại sảnh thông tầng (sắt nghệ thuật + tay vịn gỗ)
            Transform atriumRail = CreateGroup(structure, "Atrium_GalleryRailing");
            CreateWroughtIronRailing(atriumRail, "AtriumRail_Center", new Vector3(-2.75f, F2_FloorY, -0.52f), new Vector3(2.75f, F2_FloorY, -0.52f), 0.92f, a);
            CreateWroughtIronRailing(atriumRail, "AtriumRail_Left", new Vector3(-2.75f, F2_FloorY, -5.25f), new Vector3(-2.75f, F2_FloorY, -0.52f), 0.92f, a);
            CreateWroughtIronRailing(atriumRail, "AtriumRail_Right", new Vector3(2.75f, F2_FloorY, -5.25f), new Vector3(2.75f, F2_FloorY, -0.52f), 0.92f, a);

            // 2. 4 Cột trụ tròn lớn cao 2 tầng (Phần thân trên + Đầu cột + Dầm sảnh thuộc Floor_02)
            BuildPorticoColumnsUpper(structure, a);

            // 3. Lan can ban công tầng 2 dùng HOA VĂN SẮT NGHỆ THUẬT đen nhũ đồng (Metallic 0.8)
            Transform balconies = CreateGroup(structure, "Balcony_WroughtIronRailings");
            // Lan can ban công chính nối giữa các cột lớn
            CreateWroughtIronRailing(balconies, "BalconyRail_F2_CenterMid", new Vector3(-1.20f, F2_FloorY, -7.42f), new Vector3(1.20f, F2_FloorY, -7.42f), 0.95f, a);
            CreateWroughtIronRailing(balconies, "BalconyRail_F2_CenterL", new Vector3(-3.30f, F2_FloorY, -7.42f), new Vector3(-1.80f, F2_FloorY, -7.42f), 0.95f, a);
            CreateWroughtIronRailing(balconies, "BalconyRail_F2_CenterR", new Vector3(1.80f, F2_FloorY, -7.42f), new Vector3(3.30f, F2_FloorY, -7.42f), 0.95f, a);
            CreateWroughtIronRailing(balconies, "BalconyRail_F2_SideL", new Vector3(-3.82f, F2_FloorY, -5.50f), new Vector3(-3.82f, F2_FloorY, -7.42f), 0.95f, a);
            CreateWroughtIronRailing(balconies, "BalconyRail_F2_SideR", new Vector3(3.82f, F2_FloorY, -5.50f), new Vector3(3.82f, F2_FloorY, -7.42f), 0.95f, a);
            // Lan can 2 ban công cánh trái & phải
            BuildUShapedIronBalcony(balconies, "BalconyRail_F2_WingLeft", -6.85f, -3.95f, -5.50f, -6.65f, F2_FloorY, a);
            BuildUShapedIronBalcony(balconies, "BalconyRail_F2_WingRight", 3.95f, 6.85f, -5.50f, -6.65f, F2_FloorY, a);

            // 4. Tường bao ngoài tầng 2
            Transform extWalls = CreateGroup(structure, "ExteriorWalls");
            float f2H = F2_TopY - F2_FloorY;
            var frontF2Openings = new List<WallOpening>
            {
                new WallOpening(2.6f, 0.0f, 2.20f, 2.65f),  // Cửa ban công phòng ngủ Master (X = -5.4)
                new WallOpening(5.9f, 0.65f, 0.90f, 2.00f), // Cửa sổ trái thông tầng (X = -2.1)
                new WallOpening(8.0f, 0.0f, 2.20f, 2.65f),  // Cửa kính lớn ra ban công chính (X = 0.0)
                new WallOpening(10.1f, 0.65f, 0.90f, 2.00f),// Cửa sổ phải thông tầng (X = +2.1)
                new WallOpening(13.4f, 0.0f, 2.20f, 2.65f)  // Cửa ban công phòng ngủ 2 (X = +5.4)
            };
            CreateWallAlongX(extWalls, "Wall_Front_F2", -HalfW, HalfW, -HalfD, F2_FloorY, f2H, WallT, a.WallExterior, frontF2Openings);

            var sideF2Openings = new List<WallOpening>
            {
                new WallOpening(3.3f, 0.75f, 1.90f, 1.95f),
                new WallOpening(8.1f, 1.10f, 1.20f, 1.40f)
            };
            CreateWallAlongZ(extWalls, "Wall_Left_F2", -HalfD, HalfD, -HalfW, F2_FloorY, f2H, WallT, a.WallExterior, sideF2Openings);
            CreateWallAlongZ(extWalls, "Wall_Right_F2", -HalfD, HalfD, HalfW, F2_FloorY, f2H, WallT, a.WallExterior, sideF2Openings);

            var backF2Openings = new List<WallOpening>
            {
                new WallOpening(2.4f, 1.15f, 1.20f, 1.35f), // WC Master
                new WallOpening(9.0f, 0.45f, 1.80f, 2.50f), // Cửa sổ cầu thang
                new WallOpening(13.6f, 1.15f, 1.20f, 1.35f) // WC Ngủ 2
            };
            CreateWallAlongX(extWalls, "Wall_Back_F2", -HalfW, HalfW, HalfD, F2_FloorY, f2H, WallT, a.WallExterior, backF2Openings);

            // Phào chỉ phân tầng giữa tầng 2 và tầng 3
            BuildFloorCorniceTrim(structure, "Trim_F2_Top", F2_TopY - 0.06f, a.WallTrim);

            // 5. Vách ngăn 2 Phòng ngủ khép kín (Master Bedroom & Bedroom 2)
            Transform partitions = CreateGroup(structure, "InteriorPartitions");
            // Vách phòng ngủ Master (X = -2.8)
            CreateWallAlongZ(partitions, "Partition_MasterWall", -HalfD + 0.13f, HalfD - 0.13f, -2.8f, F2_FloorY, f2H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(6.4f, 0.0f, 1.00f, 2.25f) });
            // Vách WC khép kín phòng Master (Z = +2.3)
            CreateWallAlongX(partitions, "Partition_MasterBath", -HalfW + 0.13f, -2.8f, 2.3f, F2_FloorY, f2H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(3.9f, 0.0f, 0.85f, 2.15f) });

            // Vách phòng ngủ 2 (X = +2.8)
            CreateWallAlongZ(partitions, "Partition_Bedroom2Wall", -HalfD + 0.13f, HalfD - 0.13f, 2.8f, F2_FloorY, f2H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(6.4f, 0.0f, 1.00f, 2.25f) });
            // Vách WC khép kín phòng ngủ 2 (Z = +2.3)
            CreateWallAlongX(partitions, "Partition_Bedroom2Bath", 2.8f, HalfW - 0.13f, 2.3f, F2_FloorY, f2H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(1.1f, 0.0f, 0.85f, 2.15f) });

            // 6. Cửa sổ kính khung trắng & Rèm tự động tầng 2
            Transform interactive = CreateGroup(f2, "Interactive_Devices");
            Transform windows = CreateGroup(interactive, "Windows_And_Curtains");
            CreateWindowWithCurtains(windows, "Window_F2_MasterFront", new Vector3(-5.4f, F2_FloorY, -HalfD), 2.20f, 2.65f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F2_AtriumCenter", new Vector3(0f, F2_FloorY, -HalfD), 2.20f, 2.65f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F2_AtriumSideL", new Vector3(-2.1f, F2_FloorY + 0.65f, -HalfD), 0.90f, 2.00f, 0f, a, false);
            CreateWindowWithCurtains(windows, "Window_F2_AtriumSideR", new Vector3(2.1f, F2_FloorY + 0.65f, -HalfD), 0.90f, 2.00f, 0f, a, false);
            CreateWindowWithCurtains(windows, "Window_F2_Bedroom2Front", new Vector3(5.4f, F2_FloorY, -HalfD), 2.20f, 2.65f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F2_MasterLeft", new Vector3(-HalfW, F2_FloorY + 0.75f, -2.2f), 1.90f, 1.95f, 90f, a);
            CreateWindowWithCurtains(windows, "Window_F2_Bedroom2Right", new Vector3(HalfW, F2_FloorY + 0.75f, -2.2f), 1.90f, 1.95f, -90f, a);
            CreateWindowWithCurtains(windows, "Window_F2_StairBack", new Vector3(1.0f, F2_FloorY + 0.45f, HalfD), 1.80f, 2.50f, 180f, a);

            // 7. Cầu thang lên tầng 3
            BuildUStaircase(f2, "Staircase_F2_To_F3", new Vector3(1.15f, F2_FloorY, 2.8f), F3_FloorY - F2_FloorY, a);

            // 8. Nội thất & Điều hòa tầng 2
            BuildFloor02FurnitureAndMEP(f2, a);

            // 9. Hệ thống đèn tầng 2 (ĐÈN CHÙM PHA LÊ ĐẠI SẢNH + WallSconces + RoomLights)
            BuildFloor02Lighting(f2, a);
        }

        private static void BuildPorticoColumnsUpper(Transform parent, VillaAssets a)
        {
            Transform cols = CreateGroup(parent, "Portico_Columns_Upper");
            float[] xs = { -3.6f, -1.5f, 1.5f, 3.6f };
            float z = PorticoFrontZ + 0.42f;
            float upperH = F2_TopY - F2_SlabY;

            for (int i = 0; i < xs.Length; i++)
            {
                Transform col = CreateGroup(cols, $"PorticoColumn_Upper_{i + 1}", new Vector3(xs[i], F2_SlabY, z));
                float shaftH = upperH - 0.56f;
                CreateCylinder(col, "ColumnShaft_Upper", new Vector3(0f, shaftH * 0.5f, 0f), 0.27f, shaftH, a.WallTrim);
                // Đầu cột Tân cổ điển (Necking + Echinus + Abacus)
                CreateCylinder(col, "Capital_Ring", new Vector3(0f, shaftH + 0.06f, 0f), 0.33f, 0.12f, a.WallTrim);
                CreateCylinder(col, "Capital_Bell", new Vector3(0f, shaftH + 0.24f, 0f), 0.38f, 0.24f, a.WallTrim);
                CreateBox(col, "Capital_Abacus", new Vector3(0f, shaftH + 0.46f, 0f), new Vector3(0.86f, 0.20f, 0.86f), a.WallTrim);
            }

            // Hệ dầm đỡ tầng 3 bắc ngang qua 4 đầu cột (Entablature)
            CreateBox(cols, "Portico_EntablatureFront", new Vector3(0f, F2_TopY - 0.16f, PorticoFrontZ + 0.42f), new Vector3(PorticoHalfW * 2f, 0.34f, 0.72f), a.WallTrim);
            CreateBox(cols, "Portico_EntablatureLeft", new Vector3(-PorticoHalfW + 0.36f, F2_TopY - 0.16f, -6.65f), new Vector3(0.72f, 0.34f, 2.4f), a.WallTrim);
            CreateBox(cols, "Portico_EntablatureRight", new Vector3(PorticoHalfW - 0.36f, F2_TopY - 0.16f, -6.65f), new Vector3(0.72f, 0.34f, 2.4f), a.WallTrim);
        }

        private static void BuildFloor02FurnitureAndMEP(Transform parent, VillaAssets a)
        {
            Transform furn = CreateGroup(parent, "Furniture_And_MEP");

            // Phòng ngủ Master (trái)
            Transform master = CreateGroup(furn, "MasterBedroom_Furniture");
            BuildBed(master, "Bed_MasterKing", new Vector3(-5.5f, F2_FloorY, -0.9f), 2.0f, 2.2f, 90f, a);
            CreateBox(master, "Wardrobe_Master", new Vector3(-5.4f, F2_FloorY + 1.15f, 1.90f), new Vector3(2.8f, 2.30f, 0.62f), a.WoodMahogany);
            CreateBox(master, "Dresser_Master", new Vector3(-3.3f, F2_FloorY + 0.40f, -1.6f), new Vector3(0.50f, 0.80f, 1.40f), a.WoodMahogany);
            BuildBathroomFixtures(master, "MasterBathroom", new Vector3(-6.4f, F2_FloorY, 4.0f), a);
            CreateHVACUnit(furn, "HVAC_MasterBedroom", new Vector3(-7.75f, F2_FloorY + 3.05f, -0.5f), 90f, a);

            // Phòng ngủ phụ (phải)
            Transform bed2 = CreateGroup(furn, "Bedroom2_Furniture");
            BuildBed(bed2, "Bed_Queen", new Vector3(5.5f, F2_FloorY, -0.9f), 1.8f, 2.1f, -90f, a);
            CreateBox(bed2, "Wardrobe_Bedroom2", new Vector3(5.4f, F2_FloorY + 1.15f, 1.90f), new Vector3(2.6f, 2.30f, 0.62f), a.WoodMahogany);
            CreateBox(bed2, "StudyDesk_Bedroom2", new Vector3(3.3f, F2_FloorY + 0.38f, -1.6f), new Vector3(0.55f, 0.76f, 1.30f), a.WoodMahogany);
            BuildBathroomFixtures(bed2, "Bedroom2Bathroom", new Vector3(6.4f, F2_FloorY, 4.0f), a);
            CreateHVACUnit(furn, "HVAC_Bedroom2", new Vector3(7.75f, F2_FloorY + 3.05f, -0.5f), -90f, a);
        }

        private static void BuildFloor02Lighting(Transform parent, VillaAssets a)
        {
            Transform lighting = CreateGroup(parent, "Lighting");

            // ĐÈN CHÙM PHA LÊ LỚN TREO TRẦN TẦNG 2 CHIẾU XUỐNG ĐẠI SẢNH THÔNG TẦNG
            BuildChandelierLobby(lighting, new Vector3(0f, F2_TopY, -2.9f), a);

            // Đèn tường cổ điển tầng 2
            Transform sconces = CreateGroup(lighting, "WallSconces");
            CreateWallSconce(sconces, "WallSconce_F2_CenterL", new Vector3(-1.45f, F2_FloorY + 2.05f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F2_CenterR", new Vector3(1.45f, F2_FloorY + 2.05f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F2_LeftWing", new Vector3(-7.0f, F2_FloorY + 2.05f, -HalfD - 0.13f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F2_RightWing", new Vector3(7.0f, F2_FloorY + 2.05f, -HalfD - 0.13f), 180f, a);

            // Đèn trần từng phòng tầng 2
            Transform roomLights = CreateGroup(lighting, "RoomLights");
            CreateCeilingLight(roomLights, "RoomLight_MasterBedroom", new Vector3(-5.4f, F2_TopY - 0.04f, -1.2f), 0.65f, 5.0f, 9.5f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_Bedroom2", new Vector3(5.4f, F2_TopY - 0.04f, -1.2f), 0.65f, 5.0f, 9.5f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_F2_Gallery", new Vector3(0f, F2_TopY - 0.04f, 0.2f), 0.50f, 3.8f, 7.5f, a, false);
        }

        private static void BuildChandelierLobby(Transform parent, Vector3 ceilingPos, VillaAssets a)
        {
            Transform ch = CreateGroup(parent, "Chandelier_Lobby", ceilingPos);

            // Mâm ốp trần & xích treo đồng mạ vàng
            CreateCylinder(ch, "CeilingMedallion", new Vector3(0f, -0.04f, 0f), 0.36f, 0.08f, a.BrassGold);
            CreateCylinder(ch, "DropChain", new Vector3(0f, -0.85f, 0f), 0.03f, 1.60f, a.BrassGold);
            CreateCylinder(ch, "CentralColumn", new Vector3(0f, -2.00f, 0f), 0.07f, 1.05f, a.BrassGold);

            // 3 tầng vòng pha lê phát sáng đồng tâm
            float[] ringY = { -1.55f, -2.05f, -2.48f };
            float[] ringR = { 0.85f, 0.62f, 0.34f };
            int[] bulbs = { 10, 8, 5 };

            for (int tier = 0; tier < 3; tier++)
            {
                CreateCylinder(ch, $"CrystalRing_{tier + 1}", new Vector3(0f, ringY[tier], 0f), ringR[tier], 0.06f, a.BrassGold, false);
                for (int b = 0; b < bulbs[tier]; b++)
                {
                    float ang = (Mathf.PI * 2f / bulbs[tier]) * b;
                    float bx = Mathf.Cos(ang) * ringR[tier];
                    float bz = Mathf.Sin(ang) * ringR[tier];
                    CreateCylinder(ch, $"CandleBulb_{tier}_{b}", new Vector3(bx, ringY[tier] + 0.12f, bz), 0.032f, 0.16f, a.LightWarmEmissive, false);
                    CreateSphere(ch, $"CrystalDrop_{tier}_{b}", new Vector3(bx, ringY[tier] - 0.14f, bz), new Vector3(0.08f, 0.20f, 0.08f), a.CrystalEmissive, false);
                }
            }

            // Quả cầu pha lê trung tâm cuối đèn chùm
            CreateSphere(ch, "CrystalFinial_Bottom", new Vector3(0f, -2.76f, 0f), new Vector3(0.24f, 0.28f, 0.24f), a.CrystalEmissive);

            // Nguồn sáng URP chính chiếu rọi toàn bộ đại sảnh thông tầng 2 tầng
            AddPointLight(ch, "Light_Chandelier_Main", new Vector3(0f, -2.15f, 0f), Hex("#FFD27D"), 14.0f, 15.0f, true);
            AddPointLight(ch, "Light_Chandelier_Fill", new Vector3(0f, -3.60f, 0f), Hex("#FFD27D"), 6.5f, 11.0f, false);
        }

        #endregion

        #region 4. Floor_03

        private static void BuildFloor03(Transform root, VillaAssets a)
        {
            Transform f3 = CreateGroup(root, "Floor_03");
            Transform structure = CreateGroup(f3, "Structure");

            // 1. Sàn tầng 3 & ban công rộng phía trước trên nóc sảnh chính
            CreateBox(structure, "FloorSlab_F3_Main", new Vector3(0f, F3_SlabY + 0.10f, 0f), new Vector3(HouseWidth, 0.20f, HouseDepth), a.WoodFloor);
            CreateBox(structure, "BalconySlab_F3_Front", new Vector3(0f, F3_SlabY + 0.10f, -6.85f), new Vector3(PorticoHalfW * 2f, 0.20f, 2.7f), a.MarbleFloor);

            // 2. Ban công tầng 3 dùng LAN CAN CON TIỆN LỤC BÌNH (Neoclassical Turned Balusters)
            Transform balusters = CreateGroup(structure, "Balcony_BalusterRailings");
            CreateBalusterRailing(balusters, "BalusterRail_F3_FrontL", new Vector3(-4.02f, F3_FloorY, PorticoFrontZ + 0.18f), new Vector3(-1.50f, F3_FloorY, PorticoFrontZ + 0.18f), a);
            CreateBalusterRailing(balusters, "BalusterRail_F3_FrontMid", new Vector3(-1.50f, F3_FloorY, PorticoFrontZ + 0.18f), new Vector3(1.50f, F3_FloorY, PorticoFrontZ + 0.18f), a);
            CreateBalusterRailing(balusters, "BalusterRail_F3_FrontR", new Vector3(1.50f, F3_FloorY, PorticoFrontZ + 0.18f), new Vector3(4.02f, F3_FloorY, PorticoFrontZ + 0.18f), a);
            CreateBalusterRailing(balusters, "BalusterRail_F3_SideL", new Vector3(-4.02f, F3_FloorY, -5.50f), new Vector3(-4.02f, F3_FloorY, PorticoFrontZ + 0.18f), a);
            CreateBalusterRailing(balusters, "BalusterRail_F3_SideR", new Vector3(4.02f, F3_FloorY, -5.50f), new Vector3(4.02f, F3_FloorY, PorticoFrontZ + 0.18f), a);

            // 4 trụ cột vuông/tròn tầng 3 đỡ mái Nhật sảnh trước
            float[] colXs = { -3.85f, -1.50f, 1.50f, 3.85f };
            for (int i = 0; i < colXs.Length; i++)
            {
                Transform c = CreateGroup(structure, $"PorticoColumn_F3_{i + 1}", new Vector3(colXs[i], F3_FloorY, PorticoFrontZ + 0.35f));
                CreateBox(c, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(0.56f, 0.50f, 0.56f), a.WallTrim);
                CreateCylinder(c, "Shaft", new Vector3(0f, 1.85f, 0f), 0.21f, 2.75f, a.WallTrim);
                CreateBox(c, "Capital", new Vector3(0f, 3.40f, 0f), new Vector3(0.62f, 0.36f, 0.62f), a.WallTrim);
            }
            // Dầm vòm đỡ mái sảnh tầng 3
            CreateBox(structure, "PorticoBeam_F3_Front", new Vector3(0f, F3_TopY - 0.16f, PorticoFrontZ + 0.35f), new Vector3(PorticoHalfW * 2f, 0.32f, 0.56f), a.WallTrim);

            // 3. Tường bao tầng 3 VỚI 3 VÒM CONG ĐẶC TRƯNG PHÒNG THỜ PHÍA TRƯỚC
            Transform extWalls = CreateGroup(structure, "ExteriorWalls");
            float f3H = F3_TopY - F3_FloorY;

            // Tường mặt tiền tầng 3 chừa 3 ô vòm cong (tâm X = -2.4, 0.0, +2.4) + 2 cửa sổ 2 bên cánh
            var frontF3Openings = new List<WallOpening>
            {
                new WallOpening(2.0f, 0.70f, 1.80f, 1.95f), // Phòng làm việc (X = -6.0)
                new WallOpening(5.6f, 0.00f, 1.60f, 2.70f), // Vòm cong 1 (X = -2.4, cửa cao 1.9 + bán kính vòm 0.8 = 2.7)
                new WallOpening(8.0f, 0.00f, 1.60f, 2.70f), // Vòm cong 2 (X = 0.0)
                new WallOpening(10.4f, 0.00f, 1.60f, 2.70f),// Vòm cong 3 (X = +2.4)
                new WallOpening(14.0f, 0.70f, 1.80f, 1.95f) // Phòng giải trí (X = +6.0)
            };
            CreateWallAlongX(extWalls, "Wall_Front_F3", -HalfW, HalfW, -HalfD, F3_FloorY, f3H, WallT, a.WallExterior, frontF3Openings);

            // Dựng chi tiết 3 VÒM CONG TÂN CỔ ĐIỂN (khung vòm nổi, đá đỉnh vòm keystone, spandrel tường cong, kính vòm bán nguyệt)
            Transform arches = CreateGroup(structure, "FrontFacade_ThreeArches");
            float[] archXs = { -2.4f, 0.0f, 2.4f };
            for (int i = 0; i < archXs.Length; i++)
            {
                BuildNeoclassicalArchDoor(arches, $"WorshipArch_{i + 1}", new Vector3(archXs[i], F3_FloorY, -HalfD), 1.60f, 1.90f, 0.80f, a);
            }

            // Tường hông trái, phải và mặt sau tầng 3
            var sideF3Openings = new List<WallOpening>
            {
                new WallOpening(3.3f, 0.75f, 1.80f, 1.90f),
                new WallOpening(8.1f, 0.75f, 1.80f, 1.90f)
            };
            CreateWallAlongZ(extWalls, "Wall_Left_F3", -HalfD, HalfD, -HalfW, F3_FloorY, f3H, WallT, a.WallExterior, sideF3Openings);
            CreateWallAlongZ(extWalls, "Wall_Right_F3", -HalfD, HalfD, HalfW, F3_FloorY, f3H, WallT, a.WallExterior, sideF3Openings);

            var backF3Openings = new List<WallOpening>
            {
                new WallOpening(2.4f, 0.75f, 1.80f, 1.90f),
                new WallOpening(8.0f, 0.75f, 1.80f, 1.90f),
                new WallOpening(13.6f, 0.75f, 1.80f, 1.90f)
            };
            CreateWallAlongX(extWalls, "Wall_Back_F3", -HalfW, HalfW, HalfD, F3_FloorY, f3H, WallT, a.WallExterior, backF3Openings);

            // Phào chỉ mái đỉnh tầng 3
            BuildFloorCorniceTrim(structure, "Trim_F3_Crown", F3_TopY - 0.08f, a.WallTrim);

            // 4. Vách ngăn Phòng thờ phía trước, Phòng làm việc (trái), Phòng giải trí (phải)
            Transform partitions = CreateGroup(structure, "InteriorPartitions");
            CreateWallAlongZ(partitions, "Partition_StudyWall", -HalfD + 0.13f, HalfD - 0.13f, -4.1f, F3_FloorY, f3H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(7.5f, 0.0f, 1.00f, 2.25f) });
            CreateWallAlongZ(partitions, "Partition_EntertainmentWall", -HalfD + 0.13f, HalfD - 0.13f, 4.1f, F3_FloorY, f3H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(7.5f, 0.0f, 1.00f, 2.25f) });
            CreateWallAlongX(partitions, "Partition_WorshipRear", -4.1f, 4.1f, 0.6f, F3_FloorY, f3H, InnerWallT, a.WallInterior,
                new List<WallOpening> { new WallOpening(4.1f, 0.0f, 2.00f, 2.50f) });

            // 5. Cửa sổ kính khung trắng & Rèm tự động tầng 3
            Transform interactive = CreateGroup(f3, "Interactive_Devices");
            Transform windows = CreateGroup(interactive, "Windows_And_Curtains");
            CreateWindowWithCurtains(windows, "Window_F3_StudyFront", new Vector3(-6.0f, F3_FloorY + 0.70f, -HalfD), 1.80f, 1.95f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F3_EntertainmentFront", new Vector3(6.0f, F3_FloorY + 0.70f, -HalfD), 1.80f, 1.95f, 0f, a);
            CreateWindowWithCurtains(windows, "Window_F3_StudyLeft1", new Vector3(-HalfW, F3_FloorY + 0.75f, -2.2f), 1.80f, 1.90f, 90f, a);
            CreateWindowWithCurtains(windows, "Window_F3_StudyLeft2", new Vector3(-HalfW, F3_FloorY + 0.75f, 2.6f), 1.80f, 1.90f, 90f, a);
            CreateWindowWithCurtains(windows, "Window_F3_EntertainRight1", new Vector3(HalfW, F3_FloorY + 0.75f, -2.2f), 1.80f, 1.90f, -90f, a);
            CreateWindowWithCurtains(windows, "Window_F3_EntertainRight2", new Vector3(HalfW, F3_FloorY + 0.75f, 2.6f), 1.80f, 1.90f, -90f, a);
            CreateWindowWithCurtains(windows, "Window_F3_BackLeft", new Vector3(-5.6f, F3_FloorY + 0.75f, HalfD), 1.80f, 1.90f, 180f, a);
            CreateWindowWithCurtains(windows, "Window_F3_BackCenter", new Vector3(0.0f, F3_FloorY + 0.75f, HalfD), 1.80f, 1.90f, 180f, a);
            CreateWindowWithCurtains(windows, "Window_F3_BackRight", new Vector3(5.6f, F3_FloorY + 0.75f, HalfD), 1.80f, 1.90f, 180f, a);

            // Rèm tự động riêng cho 3 cửa vòm phòng thờ
            CreateCurtainPairOnly(windows, "Curtains_F3_Arch1", new Vector3(-2.4f, F3_FloorY, -HalfD + 0.22f), 1.65f, 2.65f, 0f, a);
            CreateCurtainPairOnly(windows, "Curtains_F3_Arch2", new Vector3(0.0f, F3_FloorY, -HalfD + 0.22f), 1.65f, 2.65f, 0f, a);
            CreateCurtainPairOnly(windows, "Curtains_F3_Arch3", new Vector3(2.4f, F3_FloorY, -HalfD + 0.22f), 1.65f, 2.65f, 0f, a);

            // 6. Nội thất & Điều hòa tầng 3
            BuildFloor03FurnitureAndMEP(f3, a);

            // 7. Đèn tầng 3 (WallSconces & RoomLights)
            BuildFloor03Lighting(f3, a);
        }

        private static void BuildNeoclassicalArchDoor(Transform parent, string name, Vector3 baseCenter, float w, float rectH, float archR, VillaAssets a)
        {
            Transform arch = CreateGroup(parent, name, baseCenter);

            // Mảng tường góc trên vòm (Spandrel) bịt kín khoảng trống vuông quanh cung vòm
            CreateCustomMesh(arch, "Arch_SpandrelWall", new Vector3(0f, rectH, 0f), Quaternion.identity, Vector3.one, a.ArchSpandrelMesh, a.WallExterior, true);
            // Khung phào chỉ vòm cong nhô ra mặt tiền
            CreateCustomMesh(arch, "Arch_MoldFrame", new Vector3(0f, rectH, -0.02f), Quaternion.identity, Vector3.one, a.ArchFrameMesh, a.WallTrim, false);
            // Đá đỉnh vòm (Keystone)
            CreateBox(arch, "Arch_Keystone", new Vector3(0f, rectH + archR + 0.08f, -0.14f), new Vector3(0.24f, 0.30f, 0.22f), a.WallTrim, false);
            // Kính bán nguyệt phía trên vòm
            CreateCustomMesh(arch, "Arch_TransomGlass", new Vector3(0f, rectH, 0f), Quaternion.identity, Vector3.one, a.ArchGlassMesh, a.Glass, false);

            // Khung cửa kính trắng phần chữ nhật bên dưới vòm
            CreateBox(arch, "Frame_Left", new Vector3(-w * 0.5f + 0.04f, rectH * 0.5f, 0f), new Vector3(0.08f, rectH, 0.14f), a.WallTrim);
            CreateBox(arch, "Frame_Right", new Vector3(w * 0.5f - 0.04f, rectH * 0.5f, 0f), new Vector3(0.08f, rectH, 0.14f), a.WallTrim);
            CreateBox(arch, "Frame_TransomBar", new Vector3(0f, rectH, 0f), new Vector3(w, 0.08f, 0.14f), a.WallTrim);
            CreateBox(arch, "Frame_CenterMullion", new Vector3(0f, rectH * 0.5f, 0f), new Vector3(0.06f, rectH, 0.10f), a.WallTrim);
            CreateBox(arch, "DoorGlass_Pane", new Vector3(0f, rectH * 0.5f, 0f), new Vector3(w - 0.14f, rectH - 0.08f, 0.03f), a.Glass);
        }

        private static void BuildFloor03FurnitureAndMEP(Transform parent, VillaAssets a)
        {
            Transform furn = CreateGroup(parent, "Furniture_And_MEP");

            // Phòng thờ phía trước (X: -4.0 .. +4.0, Z: -5.2 .. +0.5)
            Transform worship = CreateGroup(furn, "WorshipRoom_Furniture");
            CreateBox(worship, "Worship_Rug", new Vector3(0f, F3_FloorY + 0.01f, -2.1f), new Vector3(3.2f, 0.02f, 2.2f), a.RugCarpet, false);
            Transform altar = CreateGroup(worship, "Altar_Mahogany", new Vector3(0f, F3_FloorY, -0.05f));
            CreateBox(altar, "Altar_TableTop", new Vector3(0f, 1.24f, 0f), new Vector3(2.15f, 0.08f, 0.96f), a.WoodMahogany);
            CreateBox(altar, "Altar_FrontApron", new Vector3(0f, 1.02f, -0.42f), new Vector3(1.98f, 0.36f, 0.08f), a.WoodMahogany);
            CreateBox(altar, "Altar_LegFL", new Vector3(-0.94f, 0.60f, -0.38f), new Vector3(0.14f, 1.20f, 0.14f), a.WoodMahogany);
            CreateBox(altar, "Altar_LegFR", new Vector3(0.94f, 0.60f, -0.38f), new Vector3(0.14f, 1.20f, 0.14f), a.WoodMahogany);
            CreateBox(altar, "Altar_LegBL", new Vector3(-0.94f, 0.60f, 0.38f), new Vector3(0.14f, 1.20f, 0.14f), a.WoodMahogany);
            CreateBox(altar, "Altar_LegBR", new Vector3(0.94f, 0.60f, 0.38f), new Vector3(0.14f, 1.20f, 0.14f), a.WoodMahogany);
            CreateCylinder(altar, "IncenseBurner_Brass", new Vector3(0f, 1.40f, -0.10f), 0.13f, 0.24f, a.BrassGold);
            CreateCylinder(altar, "LampAltar_Left", new Vector3(-0.75f, 1.45f, -0.05f), 0.06f, 0.34f, a.LightWarmEmissive, false);
            CreateCylinder(altar, "LampAltar_Right", new Vector3(0.75f, 1.45f, -0.05f), 0.06f, 0.34f, a.LightWarmEmissive, false);
            CreateHVACUnit(furn, "HVAC_WorshipRoom", new Vector3(-3.90f, F3_FloorY + 3.05f, -2.4f), 90f, a);

            // Phòng làm việc bên trái (X: -7.8 .. -4.2)
            Transform study = CreateGroup(furn, "StudyRoom_Furniture");
            CreateBox(study, "ExecutiveDesk", new Vector3(-6.0f, F3_FloorY + 0.38f, -1.6f), new Vector3(1.85f, 0.76f, 0.90f), a.WoodMahogany);
            BuildChair(study, "ExecutiveChair", new Vector3(-6.0f, F3_FloorY, -0.75f), 180f, a);
            CreateBox(study, "Bookcase_Wall", new Vector3(-4.48f, F3_FloorY + 1.25f, 0.5f), new Vector3(0.45f, 2.50f, 3.00f), a.WoodMahogany);
            CreateHVACUnit(furn, "HVAC_StudyRoom", new Vector3(-7.75f, F3_FloorY + 3.05f, 0.0f), 90f, a);

            // Phòng giải trí bên phải (X: +4.2 .. +7.8)
            Transform ent = CreateGroup(furn, "EntertainmentRoom_Furniture");
            BuildSofa(ent, "LoungeSofa", new Vector3(6.8f, F3_FloorY, -1.0f), 2.4f, 0.90f, -90f, a);
            CreateBox(ent, "MediaConsole", new Vector3(4.55f, F3_FloorY + 0.28f, -1.0f), new Vector3(0.45f, 0.56f, 2.00f), a.WoodMahogany);
            CreateBox(ent, "CinemaScreen", new Vector3(4.42f, F3_FloorY + 1.35f, -1.0f), new Vector3(0.06f, 1.10f, 1.95f), a.ScreenDark);
            CreateHVACUnit(furn, "HVAC_EntertainmentRoom", new Vector3(7.75f, F3_FloorY + 3.05f, 0.0f), -90f, a);
        }

        private static void BuildFloor03Lighting(Transform parent, VillaAssets a)
        {
            Transform lighting = CreateGroup(parent, "Lighting");

            // Đèn tường cổ điển tầng 3
            Transform sconces = CreateGroup(lighting, "WallSconces");
            CreateWallSconce(sconces, "WallSconce_F3_Col1", new Vector3(-3.85f, F3_FloorY + 2.15f, PorticoFrontZ + 0.14f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F3_Col2", new Vector3(-1.50f, F3_FloorY + 2.15f, PorticoFrontZ + 0.14f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F3_Col3", new Vector3(1.50f, F3_FloorY + 2.15f, PorticoFrontZ + 0.14f), 180f, a);
            CreateWallSconce(sconces, "WallSconce_F3_Col4", new Vector3(3.85f, F3_FloorY + 2.15f, PorticoFrontZ + 0.14f), 180f, a);

            // Đèn trần các phòng tầng 3
            Transform roomLights = CreateGroup(lighting, "RoomLights");
            CreateCeilingLight(roomLights, "RoomLight_WorshipRoom", new Vector3(0f, F3_TopY - 0.04f, -2.4f), 0.72f, 5.5f, 10.0f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_StudyRoom", new Vector3(-6.0f, F3_TopY - 0.04f, -0.5f), 0.58f, 4.5f, 8.5f, a, false);
            CreateCeilingLight(roomLights, "RoomLight_EntertainmentRoom", new Vector3(6.0f, F3_TopY - 0.04f, -0.5f), 0.58f, 4.5f, 8.5f, a, false);
        }

        #endregion

        #region 5. Roof_System (Mái Nhật 4 Dốc + Chóp Thu Lôi)

        private static void BuildRoofSystem(Transform root, VillaAssets a)
        {
            Transform roof = CreateGroup(root, "Roof_System");

            // 1. Trần tầng 3 & diềm mái vươn rộng (Soffit + Fascia)
            CreateBox(roof, "RoofCeiling_Slab", new Vector3(0f, F3_TopY + 0.12f, 0f), new Vector3(HouseWidth + 0.4f, 0.24f, HouseDepth + 0.4f), a.WallTrim);
            CreateBox(roof, "RoofEaves_SoffitMain", new Vector3(0f, F3_TopY + 0.22f, 0f), new Vector3(18.0f, 0.12f, 13.0f), a.WallTrim);
            CreateBox(roof, "RoofEaves_SoffitPortico", new Vector3(0f, F3_TopY + 0.20f, -6.9f), new Vector3(9.6f, 0.12f, 4.8f), a.WallTrim);

            // 2. Khối mái Nhật 4 dốc chính (2 lớp giật cấp sang trọng lợp ngói xanh than #1E293B)
            CreateCustomMesh(roof, "JapaneseRoof_MainLower", new Vector3(0f, F3_TopY + 0.24f, 0f), Quaternion.identity, Vector3.one, a.MainRoofMesh, a.RoofTile, true);
            CreateCustomMesh(roof, "JapaneseRoof_MainUpper", new Vector3(0f, F3_TopY + 2.45f, 0f), Quaternion.identity, Vector3.one, a.MainRoofUpperMesh, a.RoofTile, true);

            // Thanh ngói bò sống nóc trên đỉnh mái Nhật
            float ridgePeakY = F3_TopY + 2.45f + 1.55f; // Y = 16.20m
            CreateBox(roof, "RidgeCap_MainTop", new Vector3(0f, ridgePeakY + 0.05f, 0f), new Vector3(4.20f, 0.14f, 0.24f), a.RoofTile);
            // Đầu hồi trang trí 2 đầu sống nóc
            CreateSphere(roof, "RidgeFinial_Left", new Vector3(-2.12f, ridgePeakY + 0.10f, 0f), new Vector3(0.22f, 0.26f, 0.22f), a.RoofTile, false);
            CreateSphere(roof, "RidgeFinial_Right", new Vector3(2.12f, ridgePeakY + 0.10f, 0f), new Vector3(0.22f, 0.26f, 0.22f), a.RoofTile, false);

            // 3. Mái Nhật phụ che ban công 3 vòm phía trước
            CreateCustomMesh(roof, "JapaneseRoof_FrontPortico", new Vector3(0f, F3_TopY + 0.22f, -6.9f), Quaternion.identity, Vector3.one, a.PorticoRoofMesh, a.RoofTile, true);
            CreateBox(roof, "RidgeCap_Portico", new Vector3(0f, F3_TopY + 2.10f, -6.9f), new Vector3(4.50f, 0.12f, 0.22f), a.RoofTile);

            // 4. Chóp thu lôi trên đỉnh mái (LightningRod_Finial)
            Transform rod = CreateGroup(roof, "LightningRod_Finial", new Vector3(0f, ridgePeakY + 0.10f, 0f));
            CreateCylinder(rod, "BaseMount", new Vector3(0f, 0.12f, 0f), 0.14f, 0.24f, a.BrassGold);
            CreateCylinder(rod, "Mast", new Vector3(0f, 0.95f, 0f), 0.025f, 1.70f, a.BrassGold);
            CreateSphere(rod, "Orb_Lower", new Vector3(0f, 0.55f, 0f), new Vector3(0.18f, 0.18f, 0.18f), a.BrassGold, false);
            CreateSphere(rod, "Orb_Upper", new Vector3(0f, 1.25f, 0f), new Vector3(0.12f, 0.12f, 0.12f), a.BrassGold, false);
            CreateCylinder(rod, "TipSpike", new Vector3(0f, 1.95f, 0f), 0.012f, 0.36f, a.BrassGold, false);

            // 5. Đèn rọi diềm mái ngoại thất (Eaves Soffit Lights)
            Transform eavesLights = CreateGroup(roof, "Eaves_SoffitLights");
            float[] ex = { -7.2f, -3.6f, 0f, 3.6f, 7.2f };
            for (int i = 0; i < ex.Length; i++)
            {
                float lz = Mathf.Abs(ex[i]) <= 4.0f ? -8.65f : -6.15f;
                CreateCylinder(eavesLights, $"EavesSpot_{i + 1}", new Vector3(ex[i], F3_TopY + 0.14f, lz), 0.09f, 0.04f, a.LightWarmEmissive, false);
            }
        }

        #endregion

        #region Reusable Architectural & Interactive Builders

        /// <summary>
        /// Tạo cửa sổ kính khung trắng + rèm tự động 2 bên (Curtain_Left, Curtain_Right đặt Pivot đúng mép cửa sổ).
        /// Để đóng/mở rèm: thay đổi localScale.x của Curtain_Left và Curtain_Right từ 1.0 (đóng) -> 0.18 (mở gọn về 2 bên).
        /// </summary>
        private static void CreateWindowWithCurtains(Transform parent, string name, Vector3 bottomCenter, float w, float h, float rotY, VillaAssets a, bool includeCurtains = true)
        {
            Transform win = CreateGroup(parent, name, bottomCenter, Quaternion.Euler(0f, rotY, 0f));

            // Khung bao cửa sổ màu trắng
            float frameT = 0.07f;
            float frameD = 0.15f;
            CreateBox(win, "Frame_Bottom", new Vector3(0f, frameT * 0.5f, 0f), new Vector3(w, frameT, frameD + 0.06f), a.WallTrim);
            CreateBox(win, "Frame_Top", new Vector3(0f, h - frameT * 0.5f, 0f), new Vector3(w, frameT, frameD), a.WallTrim);
            CreateBox(win, "Frame_Left", new Vector3(-w * 0.5f + frameT * 0.5f, h * 0.5f, 0f), new Vector3(frameT, h, frameD), a.WallTrim);
            CreateBox(win, "Frame_Right", new Vector3(w * 0.5f - frameT * 0.5f, h * 0.5f, 0f), new Vector3(frameT, h, frameD), a.WallTrim);

            // Đố kính chia ô tân cổ điển
            if (w >= 1.4f)
            {
                CreateBox(win, "Mullion_CenterV", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.05f, h - frameT * 2f, 0.08f), a.WallTrim, false);
            }
            CreateBox(win, "Mullion_UpperH", new Vector3(0f, h * 0.72f, 0f), new Vector3(w - frameT * 2f, 0.045f, 0.08f), a.WallTrim, false);

            // Tấm kính phản chiếu trong suốt
            CreateBox(win, "Window_Glass", new Vector3(0f, h * 0.5f, 0f), new Vector3(w - frameT * 2f, h - frameT * 2f, 0.025f), a.Glass);

            // Rèm tự động phía bên trong phòng (+Z cục bộ hướng vào trong nhà)
            if (includeCurtains)
            {
                CreateCurtainPairOnly(win, "AutoCurtains", new Vector3(0f, 0f, 0.22f), w + 0.24f, h + 0.15f, 0f, a);
            }
        }

        private static void CreateCurtainPairOnly(Transform parent, string name, Vector3 localBottomCenter, float spanW, float h, float rotY, VillaAssets a)
        {
            Transform group = CreateGroup(parent, name, localBottomCenter, Quaternion.Euler(0f, rotY, 0f));
            // Thanh treo rèm tự động
            CreateCylinder(group, "CurtainRail", new Vector3(0f, h, 0f), 0.02f, spanW + 0.16f, a.BrassGold, Quaternion.Euler(0f, 0f, 90f));

            float halfSpan = spanW * 0.5f;
            float panelW = halfSpan - 0.02f;
            int pleats = 4;
            float pleatW = panelW / pleats;

            // Curtain_Left: Pivot tại mép TRÁI (-halfSpan, h, 0) -> scale.x thu gọn về bên trái
            Transform cLeft = CreateGroup(group, "Curtain_Left", new Vector3(-halfSpan, h, 0f));
            for (int i = 0; i < pleats; i++)
            {
                float px = (i + 0.5f) * pleatW;
                float pz = (i % 2 == 0) ? 0.025f : -0.025f;
                CreateBox(cLeft, $"Pleat_L_{i + 1}", new Vector3(px, -h * 0.5f, pz), new Vector3(pleatW * 0.96f, h - 0.04f, 0.04f), a.CurtainFabric, i == 0);
            }

            // Curtain_Right: Pivot tại mép PHẢI (+halfSpan, h, 0) -> scale.x thu gọn về bên phải
            Transform cRight = CreateGroup(group, "Curtain_Right", new Vector3(halfSpan, h, 0f));
            for (int i = 0; i < pleats; i++)
            {
                float px = -(i + 0.5f) * pleatW;
                float pz = (i % 2 == 0) ? 0.025f : -0.025f;
                CreateBox(cRight, $"Pleat_R_{i + 1}", new Vector3(px, -h * 0.5f, pz), new Vector3(pleatW * 0.96f, h - 0.04f, 0.04f), a.CurtainFabric, i == 0);
            }
        }

        private static void CreateWroughtIronRailing(Transform parent, string name, Vector3 start, Vector3 end, float height, VillaAssets a)
        {
            Vector3 diff = end - start;
            float len = diff.magnitude;
            if (len < 0.05f) return;

            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, diff.normalized), Vector3.up);
            Transform rail = CreateGroup(parent, name, (start + end) * 0.5f, rot);

            // Thanh tay vịn trên & thanh giằng dưới
            CreateBox(rail, "Handrail_Top", new Vector3(0f, height, 0f), new Vector3(len, 0.06f, 0.07f), a.WroughtIron);
            CreateBox(rail, "Rail_Bottom", new Vector3(0f, 0.08f, 0f), new Vector3(len, 0.04f, 0.04f), a.WroughtIron);
            CreateBox(rail, "Post_Left", new Vector3(-len * 0.5f + 0.03f, height * 0.5f, 0f), new Vector3(0.06f, height, 0.06f), a.WroughtIron);
            CreateBox(rail, "Post_Right", new Vector3(len * 0.5f - 0.03f, height * 0.5f, 0f), new Vector3(0.06f, height, 0.06f), a.WroughtIron);

            // Hoa văn uốn cong sắt nghệ thuật lặp đều dọc lan can
            int units = Mathf.Max(2, Mathf.FloorToInt(len / 0.42f));
            float step = len / units;
            for (int i = 0; i < units; i++)
            {
                float x = -len * 0.5f + (i + 0.5f) * step;
                CreateCustomMesh(rail, $"IronScroll_{i + 1}", new Vector3(x, 0.10f, 0f), Quaternion.identity, Vector3.one, a.ScrollMesh, a.WroughtIron, false);
                CreateBox(rail, $"Bar_{i + 1}", new Vector3(x + step * 0.5f, height * 0.5f, 0f), new Vector3(0.022f, height - 0.10f, 0.022f), a.WroughtIron, false);
            }
        }

        private static void BuildUShapedIronBalcony(Transform parent, string name, float xMin, float xMax, float zBack, float zFront, float y, VillaAssets a)
        {
            Transform g = CreateGroup(parent, name);
            CreateWroughtIronRailing(g, "Front", new Vector3(xMin, y, zFront), new Vector3(xMax, y, zFront), 0.95f, a);
            CreateWroughtIronRailing(g, "Left", new Vector3(xMin, y, zBack), new Vector3(xMin, y, zFront), 0.95f, a);
            CreateWroughtIronRailing(g, "Right", new Vector3(xMax, y, zBack), new Vector3(xMax, y, zFront), 0.95f, a);
        }

        private static void CreateBalusterRailing(Transform parent, string name, Vector3 start, Vector3 end, VillaAssets a)
        {
            Vector3 diff = end - start;
            float len = diff.magnitude;
            if (len < 0.05f) return;

            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, diff.normalized), Vector3.up);
            Transform rail = CreateGroup(parent, name, (start + end) * 0.5f, rot);

            // Đế dưới + Tay vịn bê tông đúc phía trên
            CreateBox(rail, "Plinth_Bottom", new Vector3(0f, 0.08f, 0f), new Vector3(len, 0.16f, 0.24f), a.WallTrim);
            CreateBox(rail, "Handrail_Top", new Vector3(0f, 1.02f, 0f), new Vector3(len, 0.12f, 0.26f), a.WallTrim);
            CreateBox(rail, "EndPedestal_L", new Vector3(-len * 0.5f + 0.14f, 0.55f, 0f), new Vector3(0.28f, 1.10f, 0.28f), a.WallTrim);
            CreateBox(rail, "EndPedestal_R", new Vector3(len * 0.5f - 0.14f, 0.55f, 0f), new Vector3(0.28f, 1.10f, 0.28f), a.WallTrim);

            // Con tiện lục bình xoay tiện tròn 3D
            int count = Mathf.Max(2, Mathf.FloorToInt((len - 0.45f) / 0.24f));
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (float)i / (count - 1);
                float bx = Mathf.Lerp(-len * 0.5f + 0.36f, len * 0.5f - 0.36f, t);
                CreateCustomMesh(rail, $"Baluster_{i + 1:00}", new Vector3(bx, 0.15f, 0f), Quaternion.identity, Vector3.one, a.BalusterMesh, a.WallTrim, false);
            }
        }

        private static void BuildUStaircase(Transform parent, string name, Vector3 centerBase, float totalRise, VillaAssets a)
        {
            Transform stair = CreateGroup(parent, name, centerBase);
            int halfSteps = 10;
            float stepH = totalRise / (halfSteps * 2f);
            float runD = 0.28f;
            float flightW = 1.15f;

            // Nhánh 1 đi lên chiếu nghỉ (X = -0.62, Z đi từ -1.3 -> +1.5)
            for (int i = 0; i < halfSteps; i++)
            {
                float y = (i + 0.5f) * stepH;
                float z = -1.30f + i * runD;
                CreateBox(stair, $"Step_Flight1_{i + 1:00}", new Vector3(-0.62f, y, z), new Vector3(flightW, stepH, runD), a.MarbleFloor);
            }

            // Chiếu nghỉ giữa tầng
            float landingY = halfSteps * stepH;
            CreateBox(stair, "Landing_Mid", new Vector3(0f, landingY - 0.09f, 1.75f), new Vector3(2.45f, 0.18f, 1.10f), a.MarbleFloor);

            // Nhánh 2 đi ngược về phía trước lên sàn tầng trên (X = +0.62, Z đi từ +1.2 -> -1.6)
            for (int i = 0; i < halfSteps; i++)
            {
                float y = landingY + (i + 0.5f) * stepH;
                float z = 1.15f - i * runD;
                CreateBox(stair, $"Step_Flight2_{i + 1:00}", new Vector3(0.62f, y, z), new Vector3(flightW, stepH, runD), a.MarbleFloor);
            }

            // Tay vịn gỗ & trụ cầu thang dọc giữa
            CreateBox(stair, "StairRail_CenterPost", new Vector3(0f, totalRise * 0.5f + 0.45f, -1.25f), new Vector3(0.10f, totalRise + 0.9f, 0.10f), a.WoodMahogany);
        }

        private static void BuildFloorCorniceTrim(Transform parent, string name, float y, Material trimMat)
        {
            Transform trim = CreateGroup(parent, name);
            float t = 0.14f;
            float proj = 0.18f;
            CreateBox(trim, "Cornice_Front", new Vector3(0f, y, -HalfD - proj * 0.5f), new Vector3(HouseWidth + proj * 2f, t, proj), trimMat, false);
            CreateBox(trim, "Cornice_Back", new Vector3(0f, y, HalfD + proj * 0.5f), new Vector3(HouseWidth + proj * 2f, t, proj), trimMat, false);
            CreateBox(trim, "Cornice_Left", new Vector3(-HalfW - proj * 0.5f, y, 0f), new Vector3(proj, t, HouseDepth), trimMat, false);
            CreateBox(trim, "Cornice_Right", new Vector3(HalfW + proj * 0.5f, y, 0f), new Vector3(proj, t, HouseDepth), trimMat, false);
        }

        private static void CreateWallSconce(Transform parent, string name, Vector3 pos, float rotY, VillaAssets a)
        {
            Transform sc = CreateGroup(parent, name, pos, Quaternion.Euler(0f, rotY, 0f));
            CreateBox(sc, "Backplate", new Vector3(0f, 0f, 0.02f), new Vector3(0.12f, 0.24f, 0.04f), a.WroughtIron, false);
            CreateBox(sc, "Arm", new Vector3(0f, -0.02f, 0.10f), new Vector3(0.04f, 0.04f, 0.14f), a.BrassGold, false);
            CreateSphere(sc, "GlassGlobe", new Vector3(0f, 0.08f, 0.15f), new Vector3(0.15f, 0.20f, 0.15f), a.LightWarmEmissive, false);
            AddPointLight(sc, "Light_Sconce", new Vector3(0f, 0.10f, 0.24f), Hex("#FFD27D"), 2.2f, 6.0f, false);
        }

        private static void CreateCeilingLight(Transform parent, string name, Vector3 pos, float diameter, float intensity, float range, VillaAssets a, bool shadows)
        {
            Transform cl = CreateGroup(parent, name, pos);
            CreateCylinder(cl, "TrimRing", new Vector3(0f, 0f, 0f), diameter * 0.5f + 0.04f, 0.05f, a.BrassGold, false);
            CreateCylinder(cl, "Diffuser", new Vector3(0f, -0.03f, 0f), diameter * 0.5f, 0.04f, a.LightWarmEmissive, false);
            AddPointLight(cl, "Light_Room", new Vector3(0f, -0.25f, 0f), Hex("#FFD27D"), intensity, range, shadows);
        }

        private static void CreateHVACUnit(Transform parent, string name, Vector3 pos, float rotY, VillaAssets a)
        {
            Transform ac = CreateGroup(parent, name, pos, Quaternion.Euler(0f, rotY, 0f));
            CreateBox(ac, "IndoorUnit_Body", new Vector3(0f, 0f, 0.11f), new Vector3(1.02f, 0.30f, 0.22f), a.ApplianceWhite);
            CreateBox(ac, "AirVane_Louver", new Vector3(0f, -0.10f, 0.22f), new Vector3(0.88f, 0.05f, 0.03f), a.DarkGranite, false);
            CreateBox(ac, "Status_LED", new Vector3(0.38f, 0.02f, 0.225f), new Vector3(0.06f, 0.025f, 0.01f), a.LedGreen, false);
        }

        private static void BuildSofa(Transform parent, string name, Vector3 pos, float w, float d, float rotY, VillaAssets a)
        {
            Transform s = CreateGroup(parent, name, pos, Quaternion.Euler(0f, rotY, 0f));
            CreateBox(s, "SeatBase", new Vector3(0f, 0.22f, 0f), new Vector3(w, 0.34f, d), a.SofaFabric);
            CreateBox(s, "Backrest", new Vector3(0f, 0.58f, -d * 0.38f), new Vector3(w, 0.52f, d * 0.24f), a.SofaFabric);
            CreateBox(s, "Arm_Left", new Vector3(-w * 0.44f, 0.44f, 0f), new Vector3(w * 0.12f, 0.36f, d), a.SofaFabric);
            CreateBox(s, "Arm_Right", new Vector3(w * 0.44f, 0.44f, 0f), new Vector3(w * 0.12f, 0.36f, d), a.SofaFabric);
            CreateBox(s, "WoodTrim", new Vector3(0f, 0.04f, 0f), new Vector3(w + 0.04f, 0.08f, d + 0.04f), a.WoodMahogany, false);
        }

        private static void BuildChair(Transform parent, string name, Vector3 pos, float rotY, VillaAssets a)
        {
            Transform c = CreateGroup(parent, name, pos, Quaternion.Euler(0f, rotY, 0f));
            CreateBox(c, "Seat", new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.07f, 0.46f), a.SofaFabric);
            CreateBox(c, "Back", new Vector3(0f, 0.78f, -0.20f), new Vector3(0.44f, 0.60f, 0.06f), a.WoodMahogany);
            CreateBox(c, "Legs", new Vector3(0f, 0.22f, 0f), new Vector3(0.40f, 0.44f, 0.40f), a.WoodMahogany, false);
        }

        private static void BuildBed(Transform parent, string name, Vector3 pos, float w, float len, float rotY, VillaAssets a)
        {
            Transform b = CreateGroup(parent, name, pos, Quaternion.Euler(0f, rotY, 0f));
            CreateBox(b, "BedFrame", new Vector3(0f, 0.18f, 0f), new Vector3(w + 0.12f, 0.30f, len + 0.12f), a.WoodMahogany);
            CreateBox(b, "Mattress", new Vector3(0f, 0.42f, 0f), new Vector3(w, 0.26f, len), a.BedLinen);
            CreateBox(b, "Headboard", new Vector3(0f, 0.78f, -len * 0.5f - 0.04f), new Vector3(w + 0.20f, 1.20f, 0.12f), a.WoodMahogany);
            CreateBox(b, "Pillow_L", new Vector3(-w * 0.24f, 0.60f, -len * 0.34f), new Vector3(0.60f, 0.14f, 0.40f), a.BedLinen, false);
            CreateBox(b, "Pillow_R", new Vector3(w * 0.24f, 0.60f, -len * 0.34f), new Vector3(0.60f, 0.14f, 0.40f), a.BedLinen, false);
            CreateBox(b, "DuvetThrow", new Vector3(0f, 0.56f, len * 0.18f), new Vector3(w + 0.04f, 0.06f, len * 0.52f), a.SofaFabric, false);
            // 2 Tủ đầu giường
            CreateBox(b, "Nightstand_L", new Vector3(-w * 0.5f - 0.38f, 0.28f, -len * 0.36f), new Vector3(0.50f, 0.56f, 0.46f), a.WoodMahogany);
            CreateBox(b, "Nightstand_R", new Vector3(w * 0.5f + 0.38f, 0.28f, -len * 0.36f), new Vector3(0.50f, 0.56f, 0.46f), a.WoodMahogany);
        }

        private static void BuildBathroomFixtures(Transform parent, string name, Vector3 pos, VillaAssets a)
        {
            Transform bath = CreateGroup(parent, name, pos);
            CreateBox(bath, "VanityCabinet", new Vector3(0f, 0.42f, 0.95f), new Vector3(1.10f, 0.84f, 0.52f), a.WallTrim);
            CreateBox(bath, "ShowerGlass", new Vector3(-0.75f, 1.05f, -0.35f), new Vector3(0.04f, 2.10f, 1.15f), a.GlassFrosted);
            CreateBox(bath, "Toilet", new Vector3(0.85f, 0.26f, 0.65f), new Vector3(0.42f, 0.52f, 0.64f), a.ApplianceWhite);
        }

        #endregion

        #region Smart Wall Slicing (Zero Z-Fighting & Clean Colliders)

        private static void CreateWallAlongX(Transform parent, string name, float x0, float x1, float z, float baseY, float height, float thickness, Material mat, List<WallOpening> openings)
        {
            float len = Mathf.Abs(x1 - x0);
            Transform wallGroup = CreateGroup(parent, name, new Vector3(Mathf.Min(x0, x1), baseY, z));
            SliceWallSegments(wallGroup, len, height, thickness, mat, openings, false);
        }

        private static void CreateWallAlongZ(Transform parent, string name, float z0, float z1, float x, float baseY, float height, float thickness, Material mat, List<WallOpening> openings)
        {
            float len = Mathf.Abs(z1 - z0);
            Transform wallGroup = CreateGroup(parent, name, new Vector3(x, baseY, Mathf.Min(z0, z1)));
            SliceWallSegments(wallGroup, len, height, thickness, mat, openings, true);
        }

        /// <summary>
        /// Tự động cắt mảng tường thành các trụ đứng, tường bậu cửa sổ và lanh tô trên cửa
        /// giúp tường sạch đẹp không bị chồng lấn mặt phẳng (Z-fighting) và có Collider chuẩn.
        /// </summary>
        private static void SliceWallSegments(Transform group, float totalLen, float totalH, float thickness, Material mat, List<WallOpening> openings, bool alongZ)
        {
            if (openings == null || openings.Count == 0)
            {
                PlaceWallPiece(group, "Solid", 0f, totalLen, 0f, totalH, thickness, mat, alongZ);
                return;
            }

            openings.Sort((a, b) => a.CenterOffset.CompareTo(b.CenterOffset));
            float cursor = 0f;

            for (int i = 0; i < openings.Count; i++)
            {
                WallOpening op = openings[i];
                float opStart = Mathf.Clamp(op.CenterOffset - op.Width * 0.5f, 0f, totalLen);
                float opEnd = Mathf.Clamp(op.CenterOffset + op.Width * 0.5f, 0f, totalLen);
                float opBot = Mathf.Clamp(op.BottomOffset, 0f, totalH);
                float opTop = Mathf.Clamp(op.BottomOffset + op.Height, 0f, totalH);

                if (opStart - cursor > 0.01f)
                {
                    PlaceWallPiece(group, $"Pier_{i}", cursor, opStart, 0f, totalH, thickness, mat, alongZ);
                }

                if (opBot > 0.01f)
                {
                    PlaceWallPiece(group, $"Sill_{i}", opStart, opEnd, 0f, opBot, thickness, mat, alongZ);
                }

                if (totalH - opTop > 0.01f)
                {
                    PlaceWallPiece(group, $"Lintel_{i}", opStart, opEnd, opTop, totalH, thickness, mat, alongZ);
                }

                cursor = Mathf.Max(cursor, opEnd);
            }

            if (totalLen - cursor > 0.01f)
            {
                PlaceWallPiece(group, "Pier_End", cursor, totalLen, 0f, totalH, thickness, mat, alongZ);
            }
        }

        private static void PlaceWallPiece(Transform parent, string name, float s0, float s1, float y0, float y1, float thick, Material mat, bool alongZ)
        {
            float segLen = s1 - s0;
            float segH = y1 - y0;
            if (segLen < 0.01f || segH < 0.01f) return;

            float midS = (s0 + s1) * 0.5f;
            float midY = (y0 + y1) * 0.5f;
            Vector3 pos = alongZ ? new Vector3(0f, midY, midS) : new Vector3(midS, midY, 0f);
            Vector3 size = alongZ ? new Vector3(thick, segH, segLen) : new Vector3(segLen, segH, thick);
            CreateBox(parent, name, pos, size, mat);
        }

        #endregion

        #region Procedural Mesh Generators (Japanese Roof, Balusters, Arches, Scrolls)

        /// <summary>
        /// Tạo Mesh Mái Nhật 4 dốc (Hip Roof) chuẩn hình học với mặt phẳng tách biệt (flat shaded crisp edges)
        /// và UV mapping đều để vật liệu ngói hiển thị sắc nét.
        /// </summary>
        private static Mesh CreateHipRoofMesh(float width, float depth, float height, float ridgeLength)
        {
            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            float hr = Mathf.Min(ridgeLength * 0.5f, hw - 0.5f);

            // 4 đỉnh chân mái + 2 đỉnh sống nóc
            Vector3 fl = new Vector3(-hw, 0f, -hd);
            Vector3 fr = new Vector3(hw, 0f, -hd);
            Vector3 br = new Vector3(hw, 0f, hd);
            Vector3 bl = new Vector3(-hw, 0f, hd);
            Vector3 rl = new Vector3(-hr, height, 0f);
            Vector3 rr = new Vector3(hr, height, 0f);

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            // 4 mặt mái nghiêng + mặt đáy đóng kín (đảm bảo pháp tuyến hướng ra ngoài theo quy ước Unity)
            AddQuad(verts, uvs, tris, fl, rl, rr, fr); // Dốc trước (-Z)
            AddQuad(verts, uvs, tris, br, rr, rl, bl); // Dốc sau (+Z)
            AddTri(verts, uvs, tris, bl, rl, fl);      // Dốc trái (-X)
            AddTri(verts, uvs, tris, fr, rr, br);      // Dốc phải (+X)
            AddQuad(verts, uvs, tris, fl, fr, br, bl); // Mặt đáy (-Y)

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo Mesh con tiện lục bình (Lathe / Surface of Revolution) đặc trưng kiến trúc Tân cổ điển.
        /// </summary>
        private static Mesh CreateBalusterMesh(float height, int segments)
        {
            // Profile (tỷ lệ chiều cao 0..1, bán kính mét)
            Vector2[] profile =
            {
                new Vector2(0.00f, 0.068f),
                new Vector2(0.10f, 0.068f),
                new Vector2(0.14f, 0.048f),
                new Vector2(0.24f, 0.072f), // Bầu lục bình dưới
                new Vector2(0.36f, 0.076f),
                new Vector2(0.50f, 0.050f), // Eo thắt
                new Vector2(0.64f, 0.036f),
                new Vector2(0.76f, 0.048f), // Cổ lục bình
                new Vector2(0.86f, 0.042f),
                new Vector2(0.92f, 0.066f),
                new Vector2(1.00f, 0.066f)
            };

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            int rings = profile.Length;
            for (int r = 0; r < rings; r++)
            {
                float y = profile[r].x * height;
                float rad = profile[r].y;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float ang = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
                    uvs.Add(new Vector2(u, profile[r].x));
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;

                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo Mesh hoa văn uốn chữ S bằng sắt nghệ thuật cho ban công tầng 2.
        /// </summary>
        private static Mesh CreateWroughtScrollMesh(float width, float height, float thickness)
        {
            int samples = 18;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            Vector3[] pts = new Vector3[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / (samples - 1);
                float x = Mathf.Sin(t * Mathf.PI * 2f) * (width * 0.40f);
                float y = t * height;
                pts[i] = new Vector3(x, y, 0f);
            }

            float halfT = thickness * 0.5f;
            for (int i = 0; i < samples - 1; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                Vector3 dir = (b - a).normalized;
                Vector3 perp = new Vector3(-dir.y, dir.x, 0f) * halfT;
                Vector3 zOff = new Vector3(0f, 0f, halfT);

                // Tạo thanh hộp nhỏ nối 2 điểm liên tiếp (pháp tuyến hướng ra ngoài chuẩn Unity)
                AddQuad(verts, uvs, tris, a + perp - zOff, b + perp - zOff, b - perp - zOff, a - perp - zOff);
                AddQuad(verts, uvs, tris, a - perp + zOff, b - perp + zOff, b + perp + zOff, a + perp + zOff);
                AddQuad(verts, uvs, tris, a + perp + zOff, b + perp + zOff, b + perp - zOff, a + perp - zOff);
                AddQuad(verts, uvs, tris, a - perp - zOff, b - perp - zOff, b - perp + zOff, a - perp + zOff);
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo khung phào chỉ vòm bán nguyệt (Archivolt) cho 3 vòm cong tầng 3.
        /// </summary>
        private static Mesh CreateArchRingMesh(float innerR, float outerR, float depth, int segments)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float hz = depth * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments;
                float a1 = Mathf.PI * (i + 1) / segments;

                Vector3 in0F = new Vector3(Mathf.Cos(a0) * innerR, Mathf.Sin(a0) * innerR, -hz);
                Vector3 out0F = new Vector3(Mathf.Cos(a0) * outerR, Mathf.Sin(a0) * outerR, -hz);
                Vector3 out1F = new Vector3(Mathf.Cos(a1) * outerR, Mathf.Sin(a1) * outerR, -hz);
                Vector3 in1F = new Vector3(Mathf.Cos(a1) * innerR, Mathf.Sin(a1) * innerR, -hz);

                Vector3 in0B = new Vector3(in0F.x, in0F.y, hz);
                Vector3 out0B = new Vector3(out0F.x, out0F.y, hz);
                Vector3 out1B = new Vector3(out1F.x, out1F.y, hz);
                Vector3 in1B = new Vector3(in1F.x, in1F.y, hz);

                AddQuad(verts, uvs, tris, in0F, in1F, out1F, out0F);   // Mặt trước (-Z)
                AddQuad(verts, uvs, tris, out0B, out1B, in1B, in0B);   // Mặt sau (+Z)
                AddQuad(verts, uvs, tris, out0F, out1F, out1B, out0B); // Viền ngoài
                AddQuad(verts, uvs, tris, in0B, in1B, in1F, in0F);     // Viền trong
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo tấm kính bán nguyệt lắp vừa khít bên trong vòm cong tầng 3.
        /// </summary>
        private static Mesh CreateArchDiscMesh(float radius, float thickness, int segments)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float hz = thickness * 0.5f;
            Vector3 cF = new Vector3(0f, 0f, -hz);
            Vector3 cB = new Vector3(0f, 0f, hz);

            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments;
                float a1 = Mathf.PI * (i + 1) / segments;
                Vector3 p0F = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, -hz);
                Vector3 p1F = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, -hz);
                Vector3 p0B = new Vector3(p0F.x, p0F.y, hz);
                Vector3 p1B = new Vector3(p1F.x, p1F.y, hz);

                AddTri(verts, uvs, tris, cF, p1F, p0F);
                AddTri(verts, uvs, tris, cB, p0B, p1B);
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Tạo mảng tường góc trên vòm (Spandrel) giúp hình chữ nhật lỗ tường ôm khít đường cong bán nguyệt.
        /// </summary>
        private static Mesh CreateArchSpandrelMesh(float width, float radius, float thickness, int segments)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float hw = width * 0.5f;
            float hz = thickness * 0.5f;

            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments;
                float a1 = Mathf.PI * (i + 1) / segments;
                float midA = (a0 + a1) * 0.5f;

                Vector3 cornerF = midA < Mathf.PI * 0.5f ? new Vector3(hw, radius, -hz) : new Vector3(-hw, radius, -hz);
                Vector3 cornerB = new Vector3(cornerF.x, cornerF.y, hz);

                Vector3 p0F = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, -hz);
                Vector3 p1F = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, -hz);
                Vector3 p0B = new Vector3(p0F.x, p0F.y, hz);
                Vector3 p1B = new Vector3(p1F.x, p1F.y, hz);

                AddTri(verts, uvs, tris, p0F, p1F, cornerF);
                AddTri(verts, uvs, tris, p1B, p0B, cornerB);
                AddQuad(verts, uvs, tris, p0B, p1B, p1F, p0F);
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTri(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 v0, Vector3 v1, Vector3 v2)
        {
            int idx = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            int idx = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        #endregion

        #region Primitive & Utility Helpers

        private static Transform CreateGroup(Transform parent, string name, Vector3 localPos = default, Quaternion? localRot = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            return go.transform;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool withCollider = true, bool visibleRenderer = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.enabled = visibleRenderer;
            }

            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 localPos, float radius, float height, Material mat, Quaternion? localRot = null)
        {
            return CreateCylinder(parent, name, localPos, radius, height, mat, true, localRot);
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 localPos, float radius, float height, Material mat, bool withCollider, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;

            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static GameObject CreateSphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;

            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static GameObject CreateCustomMesh(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Mesh mesh, Material mat, bool withCollider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            if (withCollider)
            {
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }

            return go;
        }

        private static Light AddPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range, bool softShadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = softShadows ? LightShadows.Soft : LightShadows.None;
            return light;
        }

        private static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                return c;
            }
            return Color.white;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        #endregion
    }
}
