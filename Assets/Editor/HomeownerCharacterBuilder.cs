using DigitalTwin.VillaCamera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigitalTwin.VillaBuilder
{
    /// <summary>
    /// Công cụ Unity Editor tự động tạo hình nhân vật Chủ nhà đơn giản (cao 1.76m, tầm mắt 1.62m),
    /// lưu thành Prefab Assets/Prefabs/Homeowner_Character.prefab, đặt sẵn ngoài đường trước cổng (Z = -19.2m),
    /// gắn VillaAccessEntryController (tự mở cổng trượt & cửa chính) và cập nhật HUD Góc nhìn 1 / Góc nhìn 3.
    /// Tự động cài đặt 1 lần khi Unity mở dự án nếu Scene chưa có nhân vật Chủ nhà.
    /// Menu: Tools > Digital Twin > Setup Homeowner Character & Camera Views
    /// </summary>
    [InitializeOnLoad]
    public static class HomeownerCharacterBuilder
    {
        private const string MenuPath = "Tools/Digital Twin/Setup Homeowner Character & Camera Views";
        private const string CharacterName = HomeownerCharacterFactory.CharacterObjectName;
        private const string MaterialFolder = "Assets/Materials/Character";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string PrefabPath = "Assets/Prefabs/Homeowner_Character.prefab";
        private const string AutoSetupPrefKey = "BMS_Demo2_RemoveStair12WallHandrail_v12";

        static HomeownerCharacterBuilder()
        {
            if (EditorPrefs.GetBool(AutoSetupPrefKey, false)) return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
                if (EditorPrefs.GetBool(AutoSetupPrefKey, false)) return;

                // Tự động dựng lan can cầu thang, 4 cửa gỗ phòng ngủ & gara, công tắc giữa cầu thang & đèn phòng khách
                if (GameObject.Find("NeoclassicalVilla_3Floors") != null)
                {
                    SetupHomeownerAndViewsInternal(focusInSceneView: false);
                    EditorPrefs.SetBool(AutoSetupPrefKey, true);
                }
            };
        }

        [MenuItem(MenuPath, false, 25)]
        public static void SetupHomeownerAndViewsInScene()
        {
            EditorPrefs.SetBool(AutoSetupPrefKey, true);
            SetupHomeownerAndViewsInternal(focusInSceneView: true);
        }

        private static void SetupHomeownerAndViewsInternal(bool focusInSceneView)
        {
            if (Application.isBatchMode || GameObject.Find("NeoclassicalVilla_3Floors") == null)
            {
                const string sampleScenePath = "Assets/Scenes/SampleScene.unity";
                if (System.IO.File.Exists(sampleScenePath))
                {
                    EditorSceneManager.OpenScene(sampleScenePath, OpenSceneMode.Single);
                }
            }

            // Đảm bảo hiển thị đầy đủ 3 tầng + lan can cầu thang + cửa gỗ + toàn bộ công tắc & Tivi
            GameObject villaObj = GameObject.Find("NeoclassicalVilla_3Floors");
            if (villaObj != null)
            {
                VillaDoubleSwingGateBuilder.EnsureDoubleSwingGateAndSwitch(villaObj.transform, forceRebuild: true);
                VillaDoubleSwingGateBuilder.EnsureMainDoorHandleControl(villaObj.transform);
                VillaDoubleSwingGateBuilder.EnsureGarageRollupSwitches(villaObj.transform, forceRebuild: true);
                VillaBalconyAndWorshipBuilder.EnsureWorshipAndBalconyUpgrades(villaObj.transform, forceRebuildDoors: true);
                VillaStairsAndDoorsBuilder.EnsureStairRailingsAndWoodenDoors(villaObj.transform, forceRebuild: true);
                VillaLightingControlSystem.EnsureAllSwitchesAndStairLightsBuilt(villaObj.transform, forceRebuild: true);
                VillaTVAndRemoteBuilder.EnsureAllTVsAndRemotes(villaObj.transform, forceRebuild: true);

                VillaLightingControlSystem lightingCtrl = Object.FindFirstObjectByType<VillaLightingControlSystem>();
                if (lightingCtrl == null)
                {
                    lightingCtrl = Undo.AddComponent<VillaLightingControlSystem>(villaObj);
                }
                lightingCtrl.SetVillaRoot(villaObj.transform);
                EditorUtility.SetDirty(lightingCtrl);

                VillaWalkableHouseHelper.EnsureFullHouseVisible(villaObj.transform);
                VillaWalkableHouseHelper.EnsureWalkableStairwells(villaObj.transform);
                EditorUtility.SetDirty(villaObj);
            }

            HomeownerCharacterController homeowner = BuildOrReplaceHomeownerInScene();
            VillaAccessEntryController accessEntry = EnsureVillaAccessController(homeowner);

            // Đồng bộ Camera Digital Twin & HUD mới (có nút Góc nhìn 3 (TPS) / Góc nhìn 1 (FPS) / Prompt phím E)
            VillaCameraUISetup.SetupCameraAndUIInScene();

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                VillaDigitalTwinCameraController camCtrl = mainCam.GetComponent<VillaDigitalTwinCameraController>();
                if (camCtrl != null)
                {
                    camCtrl.SetLightweightDemoMode(false);
                    camCtrl.SetHomeownerReferences(homeowner, accessEntry);
                    EditorUtility.SetDirty(camCtrl);
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            if (focusInSceneView && homeowner != null)
            {
                Selection.activeGameObject = homeowner.gameObject;
                if (SceneView.lastActiveSceneView != null)
                {
                    SceneView.lastActiveSceneView.FrameSelected();
                }
            }

            Debug.Log("[HomeownerCharacterBuilder] Đã tạo nhân vật Chủ nhà (FPS + TPS) ngoài đường trước cổng, cập nhật HUD và lưu Prefab + Scene!");
        }

        public static HomeownerCharacterController BuildOrReplaceHomeownerInScene()
        {
            EnsureFolder("Assets/Materials");
            EnsureFolder(MaterialFolder);
            EnsureFolder(PrefabFolder);

            HomeownerCharacterFactory.CharacterMaterialSet mats = CreateOrLoadCharacterMaterials();

            // Xóa nhân vật cũ nếu đã tồn tại trong Scene để tránh trùng lặp
            GameObject existing = GameObject.Find(CharacterName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            HomeownerCharacterController controller = HomeownerCharacterFactory.BuildHomeownerGameObject(
                mats,
                HomeownerCharacterFactory.DefaultStreetSpawn,
                HomeownerCharacterFactory.DefaultStreetYaw);

            Undo.RegisterCreatedObjectUndo(controller.gameObject, "Create Homeowner Character");

            HomeownerCharacterAnimator animator = controller.GetComponent<HomeownerCharacterAnimator>();
            if (animator != null) EditorUtility.SetDirty(animator);
            EditorUtility.SetDirty(controller);

            // Lưu thành Prefab để dùng lại bền vững
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAssetAndConnect(controller.gameObject, PrefabPath, InteractionMode.UserAction);

            return controller;
        }

        private static VillaAccessEntryController EnsureVillaAccessController(HomeownerCharacterController homeowner)
        {
            GameObject villaObj = GameObject.Find("NeoclassicalVilla_3Floors");
            GameObject host = villaObj != null ? villaObj : homeowner.gameObject;

            VillaAccessEntryController accessCtrl = Object.FindFirstObjectByType<VillaAccessEntryController>();
            if (accessCtrl == null)
            {
                accessCtrl = Undo.AddComponent<VillaAccessEntryController>(host);
            }

            accessCtrl.SetReferences(villaObj != null ? villaObj.transform : null, homeowner.transform);
            EditorUtility.SetDirty(accessCtrl);
            return accessCtrl;
        }

        private static HomeownerCharacterFactory.CharacterMaterialSet CreateOrLoadCharacterMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            return new HomeownerCharacterFactory.CharacterMaterialSet
            {
                Skin = CreateUrpMat(lit, "Mat_Homeowner_Skin", HomeownerCharacterFactory.Hex("#E8BE9E"), 0.0f, 0.28f),
                Hair = CreateUrpMat(lit, "Mat_Homeowner_Hair", HomeownerCharacterFactory.Hex("#2C221E"), 0.0f, 0.22f),
                Jacket = CreateUrpMat(lit, "Mat_Homeowner_JacketNavy", HomeownerCharacterFactory.Hex("#243447"), 0.02f, 0.20f),
                JacketDark = CreateUrpMat(lit, "Mat_Homeowner_JacketLapel", HomeownerCharacterFactory.Hex("#1A2636"), 0.05f, 0.28f),
                Shirt = CreateUrpMat(lit, "Mat_Homeowner_ShirtWhite", HomeownerCharacterFactory.Hex("#F5F6F8"), 0.0f, 0.18f),
                Trousers = CreateUrpMat(lit, "Mat_Homeowner_TrousersKhaki", HomeownerCharacterFactory.Hex("#A9967E"), 0.0f, 0.16f),
                Shoes = CreateUrpMat(lit, "Mat_Homeowner_ShoesLeather", HomeownerCharacterFactory.Hex("#2E1D15"), 0.08f, 0.52f),
                GoldAccent = CreateUrpMat(lit, "Mat_Homeowner_GoldAccent", HomeownerCharacterFactory.Hex("#D4AF37"), 0.88f, 0.78f),
                DarkDetail = CreateUrpMat(lit, "Mat_Homeowner_EyeDetail", HomeownerCharacterFactory.Hex("#16191F"), 0.05f, 0.65f)
            };
        }

        private static Material CreateUrpMat(Shader shader, string matName, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int idx = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, idx);
            string child = folderPath.Substring(idx + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
