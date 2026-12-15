using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// 1. Dựng hệ thống Lan can cầu thang Tân cổ điển (tay vịn gỗ gụ, trụ cái mũ đồng, con tiện sắt mỹ thuật)
    ///    cho cả 2 cầu thang (Staircase_F1_To_F2, Staircase_F2_To_F3), mở rộng mép chiếu nghỉ áp sát tường công tắc
    ///    và dựng lan can bảo vệ quanh ô thông cầu thang Tầng 3.
    /// 2. Dựng 4 bộ cửa gỗ 1 cánh (gỗ gụ + ô pano nổi + tay cầm gạt đồng thau 2 mặt, không tự động):
    ///    - Phòng ngủ Master (Tầng 2) & Phòng ngủ 2 (Tầng 2).
    ///    - Cửa thông nhà vào Gara (Tầng 1) & Cửa phụ sau Gara ra sân sau (Tầng 1), kèm bậc bước êm giữa cốt Gara 0.10m và 0.60m.
    /// </summary>
    public static class VillaStairsAndDoorsBuilder
    {
        private const string StairRailingName = "Neoclassical_StairRailing";
        private const string F3StairGuardName = "Stairwell_GuardRailing_F3";
        private const string F1GarageWoodDoorsGroup = "Garage_WoodenDoors_F1";
        private const string F2BedroomWoodDoorsGroup = "Bedroom_WoodenDoors_F2";
        private const string F3RoomWoodDoorsGroup = "Floor03_WoodenDoors";

        public static void EnsureStairRailingsAndWoodenDoors(Transform villaRoot, bool forceRebuild = false)
        {
            if (villaRoot == null) return;

            Material woodMat = FindExistingMat(villaRoot, "Mat_Wood_Mahogany") ?? MakeUrpMat("Mat_Door_Mahogany", Hex("#5C2C16"), 0.05f, 0.56f);
            Material ironMat = FindExistingMat(villaRoot, "Mat_WroughtIron") ?? MakeUrpMat("Mat_Rail_Iron", Hex("#221C17"), 0.80f, 0.64f);
            Material brassMat = FindExistingMat(villaRoot, "Mat_BrassGold") ?? MakeUrpMat("Mat_Door_Brass", Hex("#C9A24B"), 0.88f, 0.78f);
            Material marbleMat = FindExistingMat(villaRoot, "Mat_MarbleFloor") ?? MakeUrpMat("Mat_Stair_Marble", Hex("#EAE4D8"), 0.05f, 0.76f);
            Material stepStoneMat = FindExistingMat(villaRoot, "Mat_StonePlinth") ?? MakeUrpMat("Mat_Garage_StepStone", Hex("#6E6C68"), 0.05f, 0.42f);

            // 1. Lan can cầu thang Tầng 1->2, Tầng 2->3 (không lắp thanh tay vịn chéo áp tường) và lan can bảo vệ 2 bên lỗ cầu thang Tầng 3
            BuildRailingForStaircase(villaRoot.Find("Floor_01/Staircase_F1_To_F2"), totalRise: 4.20f, includeRightWallHandrail: false, woodMat, ironMat, brassMat, marbleMat, forceRebuild);
            BuildRailingForStaircase(villaRoot.Find("Floor_02/Staircase_F2_To_F3"), totalRise: 3.80f, includeRightWallHandrail: false, woodMat, ironMat, brassMat, marbleMat, forceRebuild);
            BuildFloor03StairwellGuardRailing(villaRoot.Find("Floor_03/Structure"), woodMat, ironMat, brassMat, forceRebuild);

            // 2. Cửa gỗ cho 2 Phòng ngủ (Tầng 2)
            BuildBedroomWoodenDoors(villaRoot.Find("Floor_02/Interactive_Devices"), woodMat, brassMat, forceRebuild);

            // 3. Cửa gỗ cho Phòng đọc sách/làm việc & Phòng giải trí (Tầng 3)
            BuildFloor03RoomWoodenDoors(villaRoot.Find("Floor_03/Interactive_Devices"), woodMat, brassMat, forceRebuild);

            // 4. 2 Cửa gỗ cho Gara ô tô (cửa thông nhà mở về phía Gara & cửa sau ra sân) + bậc bước nối cốt nền Gara
            BuildGarageWoodenDoors(villaRoot.Find("Floor_01/Interactive_Devices"), woodMat, brassMat, stepStoneMat, forceRebuild);
        }

        #region 1. Neoclassical Staircase Railings

        private static void BuildRailingForStaircase(
            Transform stairRoot,
            float totalRise,
            bool includeRightWallHandrail,
            Material woodMat,
            Material ironMat,
            Material brassMat,
            Material marbleMat,
            bool forceRebuild)
        {
            if (stairRoot == null) return;

            Transform existing = stairRoot.Find(StairRailingName);
            if (existing != null && forceRebuild)
            {
                DestroyObj(existing.gameObject);
                existing = null;
            }
            if (existing != null) return;

            Transform railGroup = CreateGroup(stairRoot, StairRailingName, Vector3.zero, Quaternion.identity);

            float landingY = totalRise * 0.5f;
            const float railH = 0.92f;

            // Nối kín khe hở 35cm bên phải chiếu nghỉ tới sát vách tường (X cục bộ +1.225 -> +1.57 = world X +2.72)
            // giúp nhân vật đứng trên chiếu nghỉ giơ tay bấm công tắc đèn cầu thang an toàn, không bị lọt khe
            CreateBox(railGroup, "Landing_RightWallExtension", new Vector3(1.40f, landingY - 0.09f, 1.75f), new Vector3(0.36f, 0.18f, 1.10f), marbleMat, withCollider: true);

            // --- A. LAN CAN BÊN TRÁI NHÁNH 1 (đi từ chân thang lên chiếu nghỉ, local X = -1.18) ---
            Vector3 f1BotL = new Vector3(-1.18f, 0.00f, -1.42f);
            Vector3 f1TopL = new Vector3(-1.18f, landingY, 1.24f);
            BuildNewelPost(railGroup, "Post_F1_BotLeft", f1BotL, railH + 0.08f, woodMat, brassMat);
            BuildNewelPost(railGroup, "Post_F1_LandLeft", f1TopL, railH + 0.08f, woodMat, brassMat);
            BuildSlopedRailingSpan(railGroup, "Rail_F1_OuterLeft", f1BotL, f1TopL, railH, 10, woodMat, ironMat, brassMat, withGuardCollider: true);

            // --- B. LAN CAN BẢO VỆ MÉP TRÁI CHIẾU NGHỈ (từ đỉnh nhánh 1 ra sát tường sau Z = +2.50) ---
            Vector3 landBackL = new Vector3(-1.18f, landingY, 2.48f);
            BuildNewelPost(railGroup, "Post_Land_BackLeft", landBackL, railH + 0.08f, woodMat, brassMat);
            BuildSlopedRailingSpan(railGroup, "Rail_Landing_Left", f1TopL, landBackL, railH, 5, woodMat, ironMat, brassMat, withGuardCollider: true);

            // --- C. LAN CAN GIỮA 2 NHÁNH CẦU THANG (Nhánh 1 lên chiếu nghỉ & Nhánh 2 lên tầng trên) ---
            Vector3 f1BotC = new Vector3(-0.05f, 0.00f, -1.42f);
            Vector3 f1TopC = new Vector3(-0.05f, landingY, 1.22f);
            BuildNewelPost(railGroup, "Post_F1_BotCenter", f1BotC, railH + 0.08f, woodMat, brassMat);
            BuildNewelPost(railGroup, "Post_Land_Center", new Vector3(0.00f, landingY, 1.22f), railH + 0.08f, woodMat, brassMat);
            BuildSlopedRailingSpan(railGroup, "Rail_F1_Center", f1BotC, f1TopC, railH, 10, woodMat, ironMat, brassMat, withGuardCollider: false);

            Vector3 f2BotC = new Vector3(+0.05f, landingY, 1.22f);
            Vector3 f2TopC = new Vector3(+0.05f, totalRise, -1.46f);
            BuildNewelPost(railGroup, "Post_F2_TopCenter", f2TopC, railH + 0.08f, woodMat, brassMat);
            BuildSlopedRailingSpan(railGroup, "Rail_F2_Center", f2BotC, f2TopC, railH, 10, woodMat, ironMat, brassMat, withGuardCollider: false);

            // --- D. TAY VỊN GỖ ÁP TƯỜNG BÊN PHẢI NHÁNH 2 (chỉ lắp ở Tầng 1->2 có vách tường; Tầng 2->3 không lắp để tránh đâm lên sàn Tầng 3) ---
            if (includeRightWallHandrail)
            {
                Vector3 f2BotWall = new Vector3(1.52f, landingY, 1.22f);
                Vector3 f2TopWall = new Vector3(1.52f, totalRise, -1.46f);
                BuildHandrailBarOnly(railGroup, "WallHandrail_F2_Right", f2BotWall + Vector3.up * railH, f2TopWall + Vector3.up * railH, woodMat);
            }
        }

        private static void BuildFloor03StairwellGuardRailing(Transform f3Struct, Material woodMat, Material ironMat, Material brassMat, bool forceRebuild)
        {
            if (f3Struct == null) return;

            Transform existing = f3Struct.Find(F3StairGuardName);
            if (existing != null && forceRebuild)
            {
                DestroyObj(existing.gameObject);
                existing = null;
            }
            if (existing != null) return;

            Transform guard = CreateGroup(f3Struct, F3StairGuardName, Vector3.zero, Quaternion.identity);
            const float y = 8.60f;
            const float railH = 0.94f;

            // 1. Hàng lan can ngang bên trái ô cầu thang (X = -0.15, Z = +1.35 -> +5.30) + đoạn chắn mép trước nhánh 1 (X = -0.15 -> +1.15)
            Vector3 pBackL = new Vector3(-0.15f, y, 5.30f);
            Vector3 pFrontL = new Vector3(-0.15f, y, 1.35f);
            Vector3 pFrontMid = new Vector3(1.15f, y, 1.35f);

            BuildNewelPost(guard, "GuardPost_F3_BackL", pBackL, railH + 0.08f, woodMat, brassMat);
            BuildNewelPost(guard, "GuardPost_F3_FrontL", pFrontL, railH + 0.08f, woodMat, brassMat);
            BuildNewelPost(guard, "GuardPost_F3_FrontMid", pFrontMid, railH + 0.08f, woodMat, brassMat);

            BuildSlopedRailingSpan(guard, "GuardRail_F3_SideLeft", pFrontL, pBackL, railH, 16, woodMat, ironMat, brassMat, withGuardCollider: true);
            BuildSlopedRailingSpan(guard, "GuardRail_F3_FrontLeft", pFrontL, pFrontMid, railH, 5, woodMat, ironMat, brassMat, withGuardCollider: true);

            // 2. Hàng lan can ngang bên phải ô cầu thang đối xứng hệt bên trái (X = +2.45, Z = +1.35 -> +5.30)
            // Giữ nguyên lối mở hoàn toàn ở X = +1.15 -> +2.45 (Z = +1.35) để bước thẳng từ đỉnh cầu thang lên sàn Tầng 3
            Vector3 pBackR = new Vector3(2.45f, y, 5.30f);
            Vector3 pFrontR = new Vector3(2.45f, y, 1.35f);

            BuildNewelPost(guard, "GuardPost_F3_BackR", pBackR, railH + 0.08f, woodMat, brassMat);
            BuildNewelPost(guard, "GuardPost_F3_FrontR", pFrontR, railH + 0.08f, woodMat, brassMat);

            BuildSlopedRailingSpan(guard, "GuardRail_F3_SideRight", pFrontR, pBackR, railH, 16, woodMat, ironMat, brassMat, withGuardCollider: true);
        }

        private static void BuildNewelPost(Transform parent, string name, Vector3 basePos, float height, Material woodMat, Material brassMat)
        {
            Transform p = CreateGroup(parent, name, basePos, Quaternion.identity);
            CreateBox(p, "Plinth", new Vector3(0f, 0.08f, 0f), new Vector3(0.135f, 0.16f, 0.135f), woodMat, false);
            CreateBox(p, "Shaft", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.105f, height, 0.105f), woodMat, false);
            CreateBox(p, "Cap", new Vector3(0f, height + 0.025f, 0f), new Vector3(0.135f, 0.05f, 0.135f), woodMat, false);
            CreateSphere(p, "BrassFinial", new Vector3(0f, height + 0.085f, 0f), new Vector3(0.082f, 0.095f, 0.082f), brassMat);
        }

        private static void BuildSlopedRailingSpan(
            Transform parent,
            string name,
            Vector3 startBase,
            Vector3 endBase,
            float railHeight,
            int balusterCount,
            Material woodMat,
            Material ironMat,
            Material brassMat,
            bool withGuardCollider)
        {
            Transform span = CreateGroup(parent, name, Vector3.zero, Quaternion.identity);

            Vector3 topA = startBase + Vector3.up * railHeight;
            Vector3 topB = endBase + Vector3.up * railHeight;
            Vector3 botA = startBase + Vector3.up * 0.12f;
            Vector3 botB = endBase + Vector3.up * 0.12f;

            // Tay vịn gỗ gụ trên cùng + thanh giằng sắt dưới
            BuildHandrailBarOnly(span, "Handrail_Wood", topA, topB, woodMat);
            BuildBeamBetween(span, "Stringer_IronBottom", botA, botB, 0.036f, 0.036f, ironMat);

            // Các con tiện sắt mỹ thuật đứng thẳng nối từ bậc thang lên tay vịn (kèm khuyên đồng thau giữa thanh)
            for (int i = 1; i <= balusterCount; i++)
            {
                float t = (float)i / (balusterCount + 1);
                Vector3 bPos = Vector3.Lerp(startBase, endBase, t);
                CreateBox(span, $"Baluster_{i:00}", bPos + Vector3.up * (railHeight * 0.5f), new Vector3(0.026f, railHeight - 0.06f, 0.026f), ironMat, false);
                if (i % 2 == 1)
                {
                    CreateSphere(span, $"Collar_{i:00}", bPos + Vector3.up * (railHeight * 0.52f), new Vector3(0.048f, 0.055f, 0.048f), brassMat);
                }
            }

            // Collider chắn an toàn dọc lan can
            if (withGuardCollider)
            {
                Vector3 mid = (startBase + endBase) * 0.5f + Vector3.up * (railHeight * 0.5f);
                Vector3 diff = endBase - startBase;
                float len = diff.magnitude;
                if (len > 0.05f)
                {
                    GameObject colGo = CreateBox(span, "Railing_GuardCollider", mid, new Vector3(0.08f, railHeight, len), ironMat, withCollider: true);
                    colGo.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
                    colGo.GetComponent<MeshRenderer>().enabled = false;
                }
            }
        }

        private static void BuildHandrailBarOnly(Transform parent, string name, Vector3 a, Vector3 b, Material woodMat)
        {
            BuildBeamBetween(parent, name, a, b, 0.072f, 0.058f, woodMat);
        }

        private static void BuildBeamBetween(Transform parent, string name, Vector3 a, Vector3 b, float width, float height, Material mat)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.01f) return;

            GameObject go = CreateBox(parent, name, (a + b) * 0.5f, new Vector3(width, height, len + 0.04f), mat, false);
            go.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
        }

        #endregion

        #region 2. Wooden Doors for Bedrooms & Garage (Handle-Only, No Auto-Open)

        private static void BuildBedroomWoodenDoors(Transform f2Interactive, Material woodMat, Material brassMat, bool forceRebuild)
        {
            if (f2Interactive == null) return;

            Transform group = f2Interactive.Find(F2BedroomWoodDoorsGroup);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(f2Interactive, F2BedroomWoodDoorsGroup, Vector3.zero, Quaternion.identity);
            }

            // 1. Cửa gỗ Phòng ngủ Master: tường X = -2.80, cửa Z = +0.53 .. +1.53 (tâm Z = +1.03), mở vào trong phòng Master (-X)
            if (group.Find("WoodDoor_F2_MasterBedroom") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F2_MasterBedroom",
                    label: "Cửa Phòng ngủ Master",
                    centerBottom: new Vector3(-2.80f, 4.80f, 1.03f),
                    doorRot: Quaternion.Euler(0f, -90f, 0f), // local +Z = -X (vào Phòng Master), local +X = +Z
                    openingWidth: 1.00f,
                    doorHeight: 2.25f,
                    wallThick: 0.18f,
                    hingeOnPositiveLocalX: true,  // Bản lề tại Z = +1.50, tay cầm ở Z = +0.62 (sát công tắc đèn Z = +0.15)
                    signedOpenAngle: +92f,        // Xoay +92° Y mở vào trong phòng Master (+local Z = -X)
                    woodMat,
                    brassMat);
            }

            // 2. Cửa gỗ Phòng ngủ 2: tường X = +2.80, cửa Z = +0.53 .. +1.53 (tâm Z = +1.03), mở vào trong Phòng ngủ 2 (+X)
            if (group.Find("WoodDoor_F2_Bedroom2") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F2_Bedroom2",
                    label: "Cửa Phòng ngủ 2",
                    centerBottom: new Vector3(+2.80f, 4.80f, 1.03f),
                    doorRot: Quaternion.Euler(0f, +90f, 0f), // local +Z = +X (vào Phòng ngủ 2), local +X = -Z
                    openingWidth: 1.00f,
                    doorHeight: 2.25f,
                    wallThick: 0.18f,
                    hingeOnPositiveLocalX: false, // Bản lề tại Z = +1.50 (-local X), tay cầm ở Z = +0.62 (+local X)
                    signedOpenAngle: -92f,        // Xoay -92° Y mở vào trong Phòng ngủ 2 (+local Z = +X)
                    woodMat,
                    brassMat);
            }
        }

        private static void BuildFloor03RoomWoodenDoors(Transform f3Interactive, Material woodMat, Material brassMat, bool forceRebuild)
        {
            if (f3Interactive == null) return;

            Transform group = f3Interactive.Find(F3RoomWoodDoorsGroup);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(f3Interactive, F3RoomWoodDoorsGroup, Vector3.zero, Quaternion.identity);
            }

            // 1. Cửa gỗ Phòng đọc sách / làm việc (Tầng 3): tường X = -4.10, cửa Z = +1.63 .. +2.63 (tâm Z = +2.13)
            // Bản lề tại Z = +2.58 (tránh kệ sách ở Z <= +2.00), mở đẩy vào trong Phòng đọc sách (-X)
            if (group.Find("WoodDoor_F3_StudyRoom") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F3_StudyRoom",
                    label: "Cửa Phòng đọc sách",
                    centerBottom: new Vector3(-4.10f, 8.60f, 2.13f),
                    doorRot: Quaternion.Euler(0f, -90f, 0f), // local +Z = -X (vào Phòng đọc sách), local +X = +Z
                    openingWidth: 1.00f,
                    doorHeight: 2.25f,
                    wallThick: 0.18f,
                    hingeOnPositiveLocalX: true,  // Bản lề tại Z = +2.58, mở vào trong tránh kệ sách & công tắc đèn Z = +3.00
                    signedOpenAngle: +92f,
                    woodMat,
                    brassMat);
            }

            // 2. Cửa gỗ Phòng giải trí (Tầng 3): tường X = +4.10, cửa Z = +1.63 .. +2.63 (tâm Z = +2.13)
            // Bản lề tại Z = +1.68, mở đẩy vào trong Phòng giải trí (+X), tay cầm gần công tắc đèn Z = +3.00
            if (group.Find("WoodDoor_F3_EntertainmentRoom") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F3_EntertainmentRoom",
                    label: "Cửa Phòng giải trí",
                    centerBottom: new Vector3(+4.10f, 8.60f, 2.13f),
                    doorRot: Quaternion.Euler(0f, +90f, 0f), // local +Z = +X (vào Phòng giải trí), local +X = -Z
                    openingWidth: 1.00f,
                    doorHeight: 2.25f,
                    wallThick: 0.18f,
                    hingeOnPositiveLocalX: true,  // Bản lề tại Z = +1.68 (+local X), mở vào trong (+X) thoáng hoàn toàn
                    signedOpenAngle: +92f,
                    woodMat,
                    brassMat);
            }
        }

        private static void BuildGarageWoodenDoors(Transform f1Interactive, Material woodMat, Material brassMat, Material stepStoneMat, bool forceRebuild)
        {
            if (f1Interactive == null) return;

            Transform group = f1Interactive.Find(F1GarageWoodDoorsGroup);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(f1Interactive, F1GarageWoodDoorsGroup, Vector3.zero, Quaternion.identity);
            }

            // 1. Cửa gỗ thông từ phòng khách/đại sảnh xuống Gara: tường X = +2.80, cửa Z = -0.32 .. +0.78 (tâm Z = +0.23, rộng 1.10m, nền 0.60m)
            // Mở đẩy VỀ PHÍA GARA (+X) phía trên các bậc bước (bậc cao nhất chỉ ở Y = 0.50m < đáy cửa 0.60m)
            if (group.Find("WoodDoor_F1_GarageInner") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F1_GarageInner",
                    label: "Cửa thông Gara ô tô",
                    centerBottom: new Vector3(+2.80f, 0.60f, 0.23f),
                    doorRot: Quaternion.Euler(0f, +90f, 0f), // local +Z = +X (mở VỀ PHÍA GARA), local +X = -Z
                    openingWidth: 1.10f,
                    doorHeight: 2.25f,
                    wallThick: 0.18f,
                    hingeOnPositiveLocalX: true,  // Bản lề tại Z = -0.29 (+local X), tay cầm phía Z = +0.68 gần công tắc Gara Z = +1.15
                    signedOpenAngle: +92f,        // Xoay +92° Y mở đẩy về phía Gara (+local Z = +X)
                    woodMat,
                    brassMat);

                // 2 bậc bước đá nối mượt cốt nền Gara (0.10m) lên cốt cửa (0.60m) ngay bên trong cửa thông Gara
                Transform stepsIn = CreateGroup(group, "GarageInnerDoor_Steps", Vector3.zero, Quaternion.identity);
                CreateBox(stepsIn, "Step_Upper", new Vector3(3.08f, 0.30f, 0.23f), new Vector3(0.40f, 0.40f, 1.16f), stepStoneMat, true);
                CreateBox(stepsIn, "Step_Lower", new Vector3(3.44f, 0.20f, 0.23f), new Vector3(0.34f, 0.20f, 1.16f), stepStoneMat, true);
            }

            // 2. Cửa gỗ phụ phía sau Gara ra sân sau: tường sau Z = +5.50, cửa X = +4.85 .. +5.95 (tâm X = +5.40, rộng 1.10m, nền 0.60m)
            if (group.Find("WoodDoor_F1_GarageRear") == null)
            {
                BuildSingleWoodenDoor(
                    group,
                    "WoodDoor_F1_GarageRear",
                    label: "Cửa sau Gara ô tô",
                    centerBottom: new Vector3(+5.40f, 0.60f, 5.50f),
                    doorRot: Quaternion.identity, // local +Z = +Z (mở đẩy ra sân sau)
                    openingWidth: 1.10f,
                    doorHeight: 2.25f,
                    wallThick: 0.28f,
                    hingeOnPositiveLocalX: false, // Bản lề bên trái X = +4.88, mở đẩy ra sân sau (+Z)
                    signedOpenAngle: -92f,
                    woodMat,
                    brassMat);

                // Bậc bước nối từ nền Gara (0.10m) lên cửa sau (0.60m) và bậc bước ngoài sân sau (0.00m -> 0.60m)
                Transform stepsRear = CreateGroup(group, "GarageRearDoor_Steps", Vector3.zero, Quaternion.identity);
                CreateBox(stepsRear, "InnerStep_Upper", new Vector3(5.40f, 0.30f, 5.18f), new Vector3(1.18f, 0.40f, 0.40f), stepStoneMat, true);
                CreateBox(stepsRear, "InnerStep_Lower", new Vector3(5.40f, 0.20f, 4.82f), new Vector3(1.18f, 0.20f, 0.34f), stepStoneMat, true);
                CreateBox(stepsRear, "OuterStep_Upper", new Vector3(5.40f, 0.24f, 5.84f), new Vector3(1.22f, 0.48f, 0.42f), stepStoneMat, true);
                CreateBox(stepsRear, "OuterStep_Lower", new Vector3(5.40f, 0.12f, 6.22f), new Vector3(1.22f, 0.24f, 0.36f), stepStoneMat, true);
            }
        }

        /// <summary>
        /// Dựng 1 bộ cửa gỗ gụ tân cổ điển (khung bao gỗ + cánh pano nổi + 2 bản lề đồng + tay cầm gạt đồng thau 2 mặt).
        /// </summary>
        private static void BuildSingleWoodenDoor(
            Transform parent,
            string name,
            string label,
            Vector3 centerBottom,
            Quaternion doorRot,
            float openingWidth,
            float doorHeight,
            float wallThick,
            bool hingeOnPositiveLocalX,
            float signedOpenAngle,
            Material woodMat,
            Material brassMat)
        {
            Transform root = CreateGroup(parent, name, centerBottom, doorRot);

            float frameT = 0.055f;
            float frameD = wallThick + 0.04f;
            float halfOpenW = openingWidth * 0.5f;
            float leafW = openingWidth - frameT * 2f - 0.01f;
            float leafH = doorHeight - frameT - 0.01f;

            // Khung bao cửa bằng gỗ gụ (không gắn collider cản lối đi qua khung)
            CreateBox(root, "DoorFrame_Left", new Vector3(-halfOpenW + frameT * 0.5f, doorHeight * 0.5f, 0f), new Vector3(frameT, doorHeight, frameD), woodMat, false);
            CreateBox(root, "DoorFrame_Right", new Vector3(+halfOpenW - frameT * 0.5f, doorHeight * 0.5f, 0f), new Vector3(frameT, doorHeight, frameD), woodMat, false);
            CreateBox(root, "DoorFrame_Top", new Vector3(0f, doorHeight - frameT * 0.5f, 0f), new Vector3(openingWidth + 0.06f, frameT, frameD), woodMat, false);

            // Pivot bản lề đặt sát mép khung cửa
            int dirX = hingeOnPositiveLocalX ? -1 : +1;
            float hingeX = hingeOnPositiveLocalX ? (halfOpenW - frameT) : -(halfOpenW - frameT);
            Transform leafPivot = CreateGroup(root, "DoorLeaf_Pivot", new Vector3(hingeX, 0f, 0f), Quaternion.identity);

            float cx = dirX * (leafW * 0.5f);

            // Thân cánh cửa gỗ gụ dày 5.2cm (có BoxCollider chắn cửa khi đóng, tự chuyển Trigger khi mở > 55%)
            CreateBox(leafPivot, "WoodPanel_Main", new Vector3(cx, leafH * 0.5f, 0f), new Vector3(leafW, leafH, 0.052f), woodMat, withCollider: true);

            // 2 ô pano nổi tân cổ điển 2 mặt tạo chiều sâu gỗ thật
            CreateBox(leafPivot, "CarvingPanel_Upper", new Vector3(cx, leafH * 0.68f, 0f), new Vector3(leafW - 0.24f, leafH * 0.34f, 0.072f), woodMat, false);
            CreateBox(leafPivot, "CarvingPanel_Lower", new Vector3(cx, leafH * 0.24f, 0f), new Vector3(leafW - 0.24f, leafH * 0.26f, 0.072f), woodMat, false);

            // 2 cụm bản lề đồng thau sát mép xoay
            CreateCylinder(leafPivot, "Hinge_Lower", new Vector3(0f, 0.36f, 0.028f), 0.014f, 0.10f, brassMat);
            CreateCylinder(leafPivot, "Hinge_Upper", new Vector3(0f, leafH - 0.34f, 0.028f), 0.014f, 0.10f, brassMat);

            // Cặp tay cầm gạt đồng thau 2 mặt (mặt +Z và mặt -Z) đặt đúng tầm tay 1.04m
            float handleX = dirX * (leafW - 0.10f);
            float handleY = 1.04f;
            float leverDirX = -dirX; // Thanh tay gạt hướng vào giữa thân cánh cửa

            Transform frontHandle = BuildWoodDoorLeverHandle(leafPivot, "Handle_Front", new Vector3(handleX, handleY, +0.028f), zSign: +1f, leverDirX, brassMat);
            Transform backHandle = BuildWoodDoorLeverHandle(leafPivot, "Handle_Back", new Vector3(handleX, handleY, -0.028f), zSign: -1f, leverDirX, brassMat);

            // Chiều xoay tay gạt đi xuống (-Y): nếu thanh gạt hướng +X thì xoay -35° Z, nếu hướng -X thì xoay +35° Z
            float leverSign = leverDirX > 0f ? -1f : +1f;

            SingleWoodDoor doorComp = root.gameObject.AddComponent<SingleWoodDoor>();
            doorComp.WireDoor(label, leafPivot, frontHandle, backHandle, signedOpenAngle, leverSign);
        }

        private static Transform BuildWoodDoorLeverHandle(Transform parent, string name, Vector3 localPos, float zSign, float leverDirX, Material brassMat)
        {
            Transform mount = CreateGroup(parent, name, localPos, Quaternion.identity);
            CreateBox(mount, "Escutcheon_Plate", new Vector3(0f, -0.02f, zSign * 0.006f), new Vector3(0.044f, 0.19f, 0.012f), brassMat, false);

            Transform leverPivot = CreateGroup(mount, "Lever_Pivot", new Vector3(0f, 0.02f, zSign * 0.012f), Quaternion.identity);
            CreateBox(leverPivot, "Lever_Neck", new Vector3(0f, 0f, zSign * 0.028f), new Vector3(0.022f, 0.022f, 0.054f), brassMat, false);
            CreateBox(leverPivot, "Lever_Grip", new Vector3(leverDirX * 0.068f, 0f, zSign * 0.056f), new Vector3(0.145f, 0.024f, 0.022f), brassMat, false);
            return leverPivot;
        }

        #endregion

        #region Helpers

        private static Transform CreateGroup(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) DestroyObj(col);
            }
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 localPos, float radius, float height, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateSphere(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Material FindExistingMat(Transform searchRoot, string nameContains)
        {
            MeshRenderer[] renderers = searchRoot.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;
                if (m != null && m.name.Contains(nameContains)) return m;
            }
            return null;
        }

        private static Material MakeUrpMat(string name, Color color, float metallic, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(lit) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static void DestroyObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        #endregion
    }
}
