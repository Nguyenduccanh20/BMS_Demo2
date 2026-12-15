using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Đảm bảo toàn bộ biệt thự 3 tầng (Tầng 1, Tầng 2, Tầng 3, Mái, Cầu thang) luôn hiển thị đầy đủ
    /// và cầu thang thông suốt từ Tầng 1 -> Tầng 2 -> Tầng 3 (bổ sung chiếu tới tầng 2 & khoét lỗ cầu thang sàn tầng 3)
    /// để nhân vật Chủ nhà có thể đi bộ tự do lên tất cả các tầng.
    /// </summary>
    public static class VillaWalkableHouseHelper
    {
        private const string F2LandingName = "FloorSlab_F2_StairLanding";
        private const string F3CutoutGroupName = "FloorSlab_F3_WalkableCutout";

        /// <summary>
        /// Bật hiển thị đầy đủ cả 3 tầng, mái, 2 cầu thang và tối ưu bóng đèn phụ để chạy mượt không lag.
        /// </summary>
        public static void EnsureFullHouseVisible(Transform villaRoot)
        {
            if (villaRoot == null) return;

            SetPathActive(villaRoot, "Environment_Garden", true);
            SetPathActive(villaRoot, "Environment_Garden/Lawn_Ground", true);
            SetPathActive(villaRoot, "Environment_Garden/Front_StoneCourtyard", true);
            SetPathActive(villaRoot, "Environment_Garden/Perimeter_Fence", true);
            // Giữ cổng 2 cánh mới (DoubleSwingGate_System) luôn BẬT, tắt cổng trượt 1 cánh cũ nếu đã nâng cấp
            if (villaRoot.Find("Environment_Garden/" + VillaDoubleSwingGateBuilder.SwingGateGroupName) != null)
            {
                SetPathActive(villaRoot, "Environment_Garden/" + VillaDoubleSwingGateBuilder.SwingGateGroupName, true);
                SetPathActive(villaRoot, "Environment_Garden/AutomaticSlidingGate_System", false);
            }
            else
            {
                SetPathActive(villaRoot, "Environment_Garden/AutomaticSlidingGate_System", true);
            }
            SetPathActive(villaRoot, "Environment_Garden/FlowerBeds_And_Landscaping", true);
            SetPathActive(villaRoot, "Environment_Garden/Garden_LampPosts", true);
            SetPathActive(villaRoot, "Environment_Garden/Neighborhood_Surroundings", true);
            SetPathActive(villaRoot, "Environment_Garden/Neighborhood_Surroundings/Horizon_GroundMeadow", true);
            SetPathActive(villaRoot, "Environment_Garden/Neighborhood_Surroundings/Street_Sidewalk", true);
            SetPathActive(villaRoot, "Environment_Garden/Neighborhood_Surroundings/Street_AsphaltRoad", true);

            // Bật lại toàn bộ các đoạn hàng rào (nếu trước đó từng bị chế độ test nhẹ ẩn đi)
            Transform fence = villaRoot.Find("Environment_Garden/Perimeter_Fence");
            if (fence != null)
            {
                for (int i = 0; i < fence.childCount; i++)
                {
                    fence.GetChild(i).gameObject.SetActive(true);
                }
            }

            // Bật đầy đủ Tầng 1, cầu thang, nội thất & thiết bị
            SetPathActive(villaRoot, "Floor_01", true);
            SetPathActive(villaRoot, "Floor_01/Structure", true);
            SetPathActive(villaRoot, "Floor_01/Staircase_F1_To_F2", true);
            SetPathActive(villaRoot, "Floor_01/Interactive_Devices", true);
            SetPathActive(villaRoot, "Floor_01/Interactive_Devices/MainDoubleDoor_Group", true);
            SetPathActive(villaRoot, "Floor_01/Interactive_Devices/GarageDoor_System", true);
            SetPathActive(villaRoot, "Floor_01/Interactive_Devices/Windows_And_Curtains", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/Kitchen_And_Dining", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/GrandLobby_Decor", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/HVAC_LivingRoom", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/HVAC_KitchenDining", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/MainElectricalPanel_MDB", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/Armchair_North_Real", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/Armchair_South_Real", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/LivingRoom_PlantCorner", true);
            SetPathActive(villaRoot, "Floor_01/Furniture_And_MEP/LivingRoom_Furniture/CoffeeTable_DecorVase", true);
            SetPathActive(villaRoot, "Floor_01/Lighting", true);

            // Bật đầy đủ Tầng 2 (bao gồm cầu thang lên tầng 3), Tầng 3 và Hệ mái Nhật
            SetPathActive(villaRoot, "Floor_02", true);
            SetPathActive(villaRoot, "Floor_02/Staircase_F2_To_F3", true);
            SetPathActive(villaRoot, "Floor_03", true);
            SetPathActive(villaRoot, "Roof_System", true);

            // Tối ưu nhẹ bóng đèn điểm phụ để hiển thị trọn vẹn 3 tầng mà vẫn mượt FPS
            Light[] lights = villaRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Point)
                {
                    lights[i].shadows = LightShadows.None;
                }
            }
        }

        /// <summary>
        /// Đảm bảo 2 cầu thang thông suốt 100% lên Tầng 2 và Tầng 3:
        /// 1. Thêm bản sàn chiếu tới tầng 2 nối liền đỉnh Staircase_F1_To_F2 với hành lang Tầng 2 & chân Staircase_F2_To_F3.
        /// 2. Khoét ô thông tầng cầu thang trên FloorSlab_F3_Main để nhân vật đi từ Staircase_F2_To_F3 bước thẳng lên Tầng 3 không bị chạm trần.
        /// </summary>
        public static void EnsureWalkableStairwells(Transform villaRoot)
        {
            if (villaRoot == null) return;

            EnsureFloor02StairLanding(villaRoot);
            EnsureFloor03StairwellOpening(villaRoot);
        }

        private static void EnsureFloor02StairLanding(Transform villaRoot)
        {
            Transform f2Struct = villaRoot.Find("Floor_02/Structure");
            if (f2Struct == null) return;

            if (f2Struct.Find(F2LandingName) != null) return;

            Material marbleMat = null;
            Transform bridge = f2Struct.Find("FloorSlab_F2_MezzanineBridge");
            if (bridge != null)
            {
                MeshRenderer mr = bridge.GetComponent<MeshRenderer>();
                if (mr != null) marbleMat = mr.sharedMaterial;
            }

            // Nối kín khoảng trống giữa hành lang cầu (Z = +0.60) và đỉnh cầu thang Tầng 1->2 / chân cầu thang Tầng 2->3 (Z = +1.42)
            // X: -0.55 -> +2.80 (đồng thời nối thẳng tới cửa Phòng ngủ 2 tại X = +2.8, Z = +1.03)
            GameObject landing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            landing.name = F2LandingName;
            landing.transform.SetParent(f2Struct, false);
            landing.transform.localPosition = new Vector3(1.125f, 4.70f, 0.985f);
            landing.transform.localScale = new Vector3(3.35f, 0.20f, 0.87f);

            if (marbleMat != null)
            {
                landing.GetComponent<MeshRenderer>().sharedMaterial = marbleMat;
            }
        }

        private static void EnsureFloor03StairwellOpening(Transform villaRoot)
        {
            Transform f3Struct = villaRoot.Find("Floor_03/Structure");
            if (f3Struct == null) return;

            Transform oldSolidSlab = f3Struct.Find("FloorSlab_F3_Main");
            Material woodMat = null;
            if (oldSolidSlab != null)
            {
                MeshRenderer mr = oldSolidSlab.GetComponent<MeshRenderer>();
                if (mr != null) woodMat = mr.sharedMaterial;

                // Tắt bản sàn nguyên khối cũ (chắn kín đỉnh cầu thang) để thay bằng 3 mảng sàn có ô thông cầu thang chuẩn xác
                if (oldSolidSlab.gameObject.activeSelf)
                {
                    oldSolidSlab.gameObject.SetActive(false);
                }
            }

            if (f3Struct.Find(F3CutoutGroupName) != null) return;

            GameObject group = new GameObject(F3CutoutGroupName);
            group.transform.SetParent(f3Struct, false);
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Quaternion.identity;
            group.transform.localScale = Vector3.one;

            // Khoét đúng lỗ cầu thang Staircase_F2_To_F3: X từ -0.15 -> +2.45, Z từ +1.35 -> +5.50
            // 1. Mảng sàn trái: X = -8.0 -> -0.15 (rộng 7.85), Z = -5.5 -> +5.5 (dài 11.0)
            CreateSlabBox(group.transform, "FloorSlab_F3_Left", new Vector3(-4.075f, 8.50f, 0f), new Vector3(7.85f, 0.20f, 11.0f), woodMat);

            // 2. Mảng sàn phải: X = +2.45 -> +8.0 (rộng 5.55), Z = -5.5 -> +5.5 (dài 11.0)
            CreateSlabBox(group.transform, "FloorSlab_F3_Right", new Vector3(5.225f, 8.50f, 0f), new Vector3(5.55f, 0.20f, 11.0f), woodMat);

            // 3. Mảng sàn trước cầu thang (nơi bước ra khỏi đỉnh cầu thang lên Phòng thờ & hành lang):
            // X = -0.15 -> +2.45 (rộng 2.60), Z = -5.5 -> +1.35 (dài 6.85)
            CreateSlabBox(group.transform, "FloorSlab_F3_FrontBridge", new Vector3(1.15f, 8.50f, -2.075f), new Vector3(2.60f, 0.20f, 6.85f), woodMat);
        }

        private static void CreateSlabBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        private static void SetPathActive(Transform root, string relPath, bool active)
        {
            Transform t = root.Find(relPath);
            if (t != null && t.gameObject.activeSelf != active)
            {
                t.gameObject.SetActive(active);
            }
        }
    }
}
