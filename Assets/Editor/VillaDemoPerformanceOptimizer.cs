using DigitalTwin.VillaCamera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigitalTwin.VillaBuilder
{
    /// <summary>
    /// Công cụ tối ưu hiệu năng cho dự án Demo Digital Twin:
    /// - Bật Chế Độ Test Nhẹ: Tắt tạm thời (SetActive(false) — không xóa mất dữ liệu) các bối cảnh nặng
    ///   như cây xanh 3D, bồn hoa, khu đô thị xung quanh, hàng rào rìa, tầng 2/3, mái, Reflection Probe và Global Volume
    ///   để tập trung mượt mà vào 4 thiết bị cần test: Cửa cổng, Cửa chính, Đèn và Tivi.
    /// - Khôi Phục Toàn Bộ Bối Cảnh: Bật lại toàn bộ biệt thự và ngoại cảnh chỉ với 1 click.
    /// </summary>
    public static class VillaDemoPerformanceOptimizer
    {
        private const string VillaName = "NeoclassicalVilla_3Floors";
        private const string MainScenePath = "Assets/Scenes/SampleScene.unity";
        private const string AutoApplyPrefKey = "BMS_Demo2_AutoLightMode4Devices_v1";

        // Không tự động ẩn Tầng 2/3/Mái/Cầu thang khi mở Editor nữa để nhân vật Chủ nhà luôn thấy trọn vẹn 3 tầng và đi cầu thang được.
        // Người dùng vẫn có thể bật/tắt thủ công qua menu Tools > Digital Twin > Demo Performance.

        // Danh sách các nhóm con bên trong Environment_Garden sẽ TẮT ở chế độ Test Nhẹ
        // (Giữ lại Street_Sidewalk & Street_AsphaltRoad để nhân vật Chủ nhà đứng được ngoài cổng)
        private static readonly string[] HeavyGardenPaths =
        {
            "Environment_Garden/Realistic_Trees_And_Plants",
            "Environment_Garden/FlowerBeds_And_Landscaping",
            "Environment_Garden/Garden_SprinklerSystem",
            "Environment_Garden/Neighborhood_Surroundings/Horizon_GroundMeadow"
        };

        // Danh sách các nhóm con không thuộc 4 thiết bị test bên trong Floor_01 sẽ TẮT ở chế độ Test Nhẹ
        private static readonly string[] HeavyFloor01Paths =
        {
            "Floor_01/Interactive_Devices/GarageDoor_System",
            "Floor_01/Interactive_Devices/Windows_And_Curtains",
            "Floor_01/Staircase_F1_To_F2",
            "Floor_01/Furniture_And_MEP/Kitchen_And_Dining",
            "Floor_01/Furniture_And_MEP/GrandLobby_Decor",
            "Floor_01/Furniture_And_MEP/HVAC_LivingRoom",
            "Floor_01/Furniture_And_MEP/HVAC_KitchenDining",
            "Floor_01/Furniture_And_MEP/MainElectricalPanel_MDB",
            "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/Armchair_North_Real",
            "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/Armchair_South_Real",
            "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/LivingRoom_PlantCorner",
            "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/CoffeeTable_DecorVase"
        };

        // Các tầng trên & mái sẽ TẮT tạm thời để dồn 100% tài nguyên test Tầng 1 + Cổng
        private static readonly string[] UpperFloorPaths =
        {
            "Floor_02",
            "Floor_03",
            "Roof_System"
        };

        [MenuItem("Tools/Digital Twin/Demo Performance/1. Bật Chế Độ Test Nhẹ (Cổng, Cửa Chính, Đèn, TV)", false, 40)]
        public static void EnableLightweight4DeviceMode()
        {
            EditorPrefs.SetBool(AutoApplyPrefKey, true);
            ApplyModeToActiveScene(lightweight: true, showDialog: true);
        }

        [MenuItem("Tools/Digital Twin/Demo Performance/2. Khôi Phục Toàn Bộ Bối Cảnh (Full Scene)", false, 41)]
        public static void RestoreFullScenery()
        {
            EditorPrefs.SetBool(AutoApplyPrefKey, true);
            ApplyModeToActiveScene(lightweight: false, showDialog: true);
        }

        /// <summary>
        /// Entry point cho Unity Batchmode (-executeMethod) để áp dụng chế độ nhẹ trực tiếp vào SampleScene.
        /// </summary>
        public static void ApplyLightweightModeBatch()
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            ApplyModeToActiveScene(lightweight: true, showDialog: false);
        }

        private static void ApplyModeToActiveScene(bool lightweight, bool showDialog)
        {
            GameObject villaObj = GameObject.Find(VillaName);
            if (villaObj == null)
            {
                Debug.LogError($"[VillaDemoPerformanceOptimizer] Không tìm thấy '{VillaName}' trong Scene hiện tại!");
                return;
            }

            Transform villa = villaObj.transform;
            int changedCount = 0;

            // 1. Tắt/Bật các nhóm cảnh quan nặng trong Environment_Garden
            foreach (string relPath in HeavyGardenPaths)
            {
                changedCount += SetRelativeActive(villa, relPath, !lightweight);
            }

            // 2. Trong Perimeter_Fence: ở chế độ nhẹ chỉ giữ lại 2 trụ cổng (GatePillar_Left & GatePillar_Right) cho Cửa cổng, tắt toàn bộ song rào xung quanh
            Transform fence = villa.Find("Environment_Garden/Perimeter_Fence");
            if (fence != null)
            {
                for (int i = 0; i < fence.childCount; i++)
                {
                    Transform child = fence.GetChild(i);
                    bool keepInLightMode = child.name == "GatePillar_Left" || child.name == "GatePillar_Right";
                    bool targetActive = !lightweight || keepInLightMode;
                    if (child.gameObject.activeSelf != targetActive)
                    {
                        Undo.RecordObject(child.gameObject, "Toggle Fence Detail");
                        child.gameObject.SetActive(targetActive);
                        changedCount++;
                    }
                }
            }

            // 3. Tắt/Bật các nội thất & thiết bị phụ không thuộc 4 thiết bị test ở Tầng 1
            // (Giữ nguyên: MainDoubleDoor_Group, Lighting, SmartTV_Living, TV_Console_Real, Sofa_3Seater_Real, CoffeeTable_Real, Floor_01/Structure)
            foreach (string relPath in HeavyFloor01Paths)
            {
                changedCount += SetRelativeActive(villa, relPath, !lightweight);
            }

            // 4. Đảm bảo chắc chắn 4 cụm thiết bị cần test luôn BẬT
            EnsureActive(villa, "Environment_Garden");
            EnsureActive(villa, "Environment_Garden/AutomaticSlidingGate_System");
            EnsureActive(villa, "Environment_Garden/Front_StoneCourtyard");
            EnsureActive(villa, "Environment_Garden/Lawn_Ground");
            EnsureActive(villa, "Environment_Garden/Garden_LampPosts");
            EnsureActive(villa, "Floor_01");
            EnsureActive(villa, "Floor_01/Structure");
            EnsureActive(villa, "Floor_01/Interactive_Devices");
            EnsureActive(villa, "Floor_01/Interactive_Devices/MainDoubleDoor_Group");
            EnsureActive(villa, "Floor_01/Lighting");
            EnsureActive(villa, "Floor_01/Lighting/RoomLights");
            EnsureActive(villa, "Floor_01/Lighting/WallSconces");
            EnsureActive(villa, "Floor_01/Furniture_And_MEP");
            EnsureActive(villa, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture");
            EnsureActive(villa, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/SmartTV_Living");

            // 5. Tắt/Bật các tầng trên & mái (Floor_02, Floor_03, Roof_System)
            foreach (string relPath in UpperFloorPaths)
            {
                changedCount += SetRelativeActive(villa, relPath, !lightweight);
            }

            // 6. Tối ưu ánh sáng Point Light: tắt đổ bóng realtime trên các đèn điểm để loại bỏ hiện tượng nghẽn Shadow Atlas gây giật lag
            Light[] allLights = villa.GetComponentsInChildren<Light>(true);
            foreach (Light l in allLights)
            {
                if (l.type != LightType.Point) continue;
                bool isHeroLight = l.name == "Light_Chandelier_Main" ||
                                   (l.transform.parent != null && l.transform.parent.name == "RoomLight_LivingRoom");
                LightShadows desiredShadow = lightweight ? LightShadows.None : (isHeroLight ? LightShadows.Soft : LightShadows.None);
                if (l.shadows != desiredShadow)
                {
                    Undo.RecordObject(l, "Optimize Point Light Shadows");
                    l.shadows = desiredShadow;
                    EditorUtility.SetDirty(l);
                }
            }

            // 7. Tắt/Bật các hiệu ứng GPU nặng cấp Scene (Villa_ReflectionProbe, Global Volume, Fog)
            ToggleSceneRootObject("Villa_ReflectionProbe", !lightweight);
            ToggleSceneRootObject("Global Volume", !lightweight);
            RenderSettings.fog = !lightweight;

            // 8. Đồng bộ trạng thái cho VillaDigitalTwinCameraController để khi Play không tự bật lại Tầng 2/3/Mái
            VillaDigitalTwinCameraController camCtrl = UnityEngine.Object.FindFirstObjectByType<VillaDigitalTwinCameraController>();
            if (camCtrl != null)
            {
                Undo.RecordObject(camCtrl, "Toggle Lightweight Demo Mode");
                camCtrl.SetLightweightDemoMode(lightweight);
                EditorUtility.SetDirty(camCtrl);
            }

            // Đưa Main Camera về góc nhìn bao quát 4 thiết bị (Cổng, Cửa chính, Đèn, TV phòng khách)
            Camera mainCam = Camera.main;
            if (mainCam != null && lightweight)
            {
                mainCam.transform.position = new Vector3(-6.2f, 11.8f, -19.2f);
                mainCam.transform.LookAt(new Vector3(-1.8f, 1.8f, -4.5f));
                EditorUtility.SetDirty(mainCam.transform);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            string statusMsg = lightweight
                ? $"[VillaDemoPerformanceOptimizer] ĐÃ BẬT CHẾ ĐỘ TEST NHẸ (đã ẩn {changedCount} nhóm bối cảnh nặng). Giữ nguyên 4 thiết bị: Cửa cổng, Cửa chính, Đèn và Tivi."
                : $"[VillaDemoPerformanceOptimizer] ĐÃ KHÔI PHỤC TOÀN BỘ BỐI CẢNH BIỆT THỰ ({changedCount} nhóm đã bật lại).";

            Debug.Log(statusMsg);

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Digital Twin Performance Mode", statusMsg, "OK");
            }
        }

        private static int SetRelativeActive(Transform root, string relPath, bool active)
        {
            Transform target = root.Find(relPath);
            if (target == null) return 0;
            if (target.gameObject.activeSelf == active) return 0;

            Undo.RecordObject(target.gameObject, "Toggle Demo Scenery");
            target.gameObject.SetActive(active);
            return 1;
        }

        private static void EnsureActive(Transform root, string relPath)
        {
            Transform target = root.Find(relPath);
            if (target != null && !target.gameObject.activeSelf)
            {
                Undo.RecordObject(target.gameObject, "Ensure Test Device Active");
                target.gameObject.SetActive(true);
            }
        }

        private static void ToggleSceneRootObject(string name, bool active)
        {
            // Tìm cả những GameObject đang bị tắt ở cấp root của Scene
            var scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == name)
                {
                    if (rootGo.activeSelf != active)
                    {
                        Undo.RecordObject(rootGo, "Toggle Scene Effect");
                        rootGo.SetActive(active);
                    }
                    break;
                }
            }
        }
    }
}
