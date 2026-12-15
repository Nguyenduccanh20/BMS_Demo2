using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Dựng hệ thống Cổng 2 cánh tân cổ điển mở đẩy vào trong (DoubleSwingGate_System)
    /// thay thế cổng trượt cũ, đồng thời gắn bộ Nút Công Tắc thông minh 3D (SmartWallSwitch)
    /// lên Trụ cổng bên phải (hướng từ cổng nhìn vào nhà: GatePillar_Right tại X = +3.0, Z = -14.8).
    /// Hoạt động đồng nhất cả trong Editor và Runtime.
    /// </summary>
    public static class VillaDoubleSwingGateBuilder
    {
        public const string SwingGateGroupName = "DoubleSwingGate_System";
        public const string LeftLeafPivotName = "GateLeaf_Left_Pivot";
        public const string RightLeafPivotName = "GateLeaf_Right_Pivot";
        public const string OuterSwitchName = "GateSwitch_RightPillar_Outer";
        public const string InnerSwitchName = "GateSwitch_RightPillar_Inner";

        public const string MainDoorSwitchGroupName = "MainDoor_WallSwitches";
        public const string MainDoorOuterSwitchName = "MainDoorSwitch_Wall_Outer";
        public const string MainDoorInnerSwitchName = "MainDoorSwitch_Wall_Inner";

        public const string GarageSwitchGroupName = "GarageDoor_PushSwitches";
        public const string GarageOuterSwitchName = "GarageSwitch_Wall_Outer";
        public const string GarageInnerSwitchName = "GarageSwitch_Wall_Inner";

        public struct GateBuildResult
        {
            public Transform LeftLeafPivot;
            public Transform RightLeafPivot;
            public SmartWallSwitch OuterSwitch;
            public SmartWallSwitch InnerSwitch;
        }

        public struct GarageSwitchBuildResult
        {
            public Transform GarageRollupPivot;
            public SmartWallSwitch OuterSwitch;
            public SmartWallSwitch InnerSwitch;
        }

        public static GateBuildResult EnsureDoubleSwingGateAndSwitch(Transform villaRoot, bool forceRebuild = false)
        {
            GateBuildResult result = default;
            if (villaRoot == null) return result;

            Transform garden = villaRoot.Find("Environment_Garden");
            if (garden == null) return result;

            // Lấy lại vật liệu sắt mỹ thuật & đồng thau sẵn có của biệt thự để đồng bộ 100%
            Material ironMat = FindExistingMaterial(garden, "Mat_WroughtIron") ?? CreateUrpMat("Mat_SwingGate_Iron", Hex("#221C17"), 0.80f, 0.64f);
            Material brassMat = FindExistingMaterial(garden, "Mat_BrassGold") ?? CreateUrpMat("Mat_SwingGate_Brass", Hex("#C9A24B"), 0.88f, 0.78f);

            // Tắt hệ thống cổng trượt 1 cánh cũ để thay bằng cổng 2 cánh mở vào trong
            Transform oldSliding = garden.Find("AutomaticSlidingGate_System");
            if (oldSliding != null && oldSliding.gameObject.activeSelf)
            {
                oldSliding.gameObject.SetActive(false);
            }

            // 1. Dựng hoặc lấy lại Cổng 2 cánh mở đẩy vào trong
            Transform gateGroup = garden.Find(SwingGateGroupName);
            if (gateGroup != null && forceRebuild)
            {
                DestroyObj(gateGroup.gameObject);
                gateGroup = null;
            }

            if (gateGroup == null)
            {
                gateGroup = BuildDoubleSwingGate(garden, ironMat, brassMat);
            }

            result.LeftLeafPivot = gateGroup.Find(LeftLeafPivotName);
            result.RightLeafPivot = gateGroup.Find(RightLeafPivotName);

            // 2. Dựng hoặc lấy lại Nút công tắc gắn trên Trụ cổng phải (hướng từ ngoài cổng nhìn vào nhà: X = +3.0, Z = -14.8)
            Material housingMat = CreateUrpMat("Mat_Switch_HousingSlate", Hex("#1E242D"), 0.45f, 0.52f);
            Material buttonMat = CreateUrpMat("Mat_Switch_ButtonCap", Hex("#E9EDF2"), 0.15f, 0.72f);
            Material ledOffMat = CreateEmissiveUrpMat("Mat_Switch_LedAmber", Hex("#F56B29"), 2.4f);

            Transform outerSwitchTr = gateGroup.Find(OuterSwitchName);
            if (outerSwitchTr == null)
            {
                // Mặt ngoài trụ cổng phải hướng ra đường (-Z), áp sát phẳng mặt trụ (-15.125m), độ cao 1.24m vừa tầm tay chủ nhà
                outerSwitchTr = BuildWallSwitchBox(
                    gateGroup,
                    OuterSwitchName,
                    new Vector3(3.00f, 1.24f, -15.125f),
                    Quaternion.Euler(0f, 180f, 0f),
                    housingMat,
                    brassMat,
                    buttonMat,
                    ledOffMat
                );
            }

            Transform innerSwitchTr = gateGroup.Find(InnerSwitchName);
            if (innerSwitchTr == null)
            {
                // Nút phụ mặt trong trụ cổng phải (+Z), áp sát mặt trụ (-14.475m) để sau khi vào sân chủ nhà vẫn ấn đóng cổng được
                innerSwitchTr = BuildWallSwitchBox(
                    gateGroup,
                    InnerSwitchName,
                    new Vector3(3.00f, 1.24f, -14.475f),
                    Quaternion.identity,
                    housingMat,
                    brassMat,
                    buttonMat,
                    ledOffMat
                );
            }

            result.OuterSwitch = outerSwitchTr != null ? outerSwitchTr.GetComponent<SmartWallSwitch>() : null;
            result.InnerSwitch = innerSwitchTr != null ? innerSwitchTr.GetComponent<SmartWallSwitch>() : null;

            return result;
        }

        private static Transform BuildDoubleSwingGate(Transform garden, Material ironMat, Material brassMat)
        {
            Transform gateGroup = CreateGroup(garden, SwingGateGroupName, Vector3.zero, Quaternion.identity);

            // Hai trụ cổng nằm tại X = -3.0 và X = +3.0 (Z = -14.8, thân rộng 0.65m -> mép trong tại ±2.675m)
            // Đặt Pivot bản lề 2 cánh ngay sát mép trong trụ cổng tại X = ±2.65m, Z = -14.78m
            const float hingeX = 2.65f;
            const float gateZ = -14.78f;
            const float leafWidth = 2.63f; // 2 cánh gặp nhau khít ở giữa X = 0 (hở khe kỹ thuật 4cm)

            // Cánh trái: Pivot tại (-2.65, 0.04, -14.78), mở vào trong (+Z) bằng cách xoay Y = -95°
            Transform leftPivot = CreateGroup(gateGroup, LeftLeafPivotName, new Vector3(-hingeX, 0.04f, gateZ), Quaternion.identity);
            BuildSingleGateLeaf(leftPivot, leafWidth, dirX: +1, ironMat, brassMat);

            // Cánh phải: Pivot tại (+2.65, 0.04, -14.78), mở vào trong (+Z) bằng cách xoay Y = +95°
            Transform rightPivot = CreateGroup(gateGroup, RightLeafPivotName, new Vector3(+hingeX, 0.04f, gateZ), Quaternion.identity);
            BuildSingleGateLeaf(rightPivot, leafWidth, dirX: -1, ironMat, brassMat);

            return gateGroup;
        }

        private static void BuildSingleGateLeaf(Transform pivot, float leafWidth, int dirX, Material ironMat, Material brassMat)
        {
            const float outerH = 2.18f; // Chiều cao phía sát trụ cổng
            const float centerH = 2.52f; // Chiều cao uốn vòm nhẹ về giữa cổng tạo dáng Tân cổ điển sang trọng
            float midX = dirX * (leafWidth * 0.5f);

            // Collider chắn cổng (tự xoay theo cánh cổng khi 2 cánh đẩy mở vào trong)
            GameObject colObj = CreateBox(pivot, "Leaf_ColliderBounds", new Vector3(midX, outerH * 0.5f, 0f), new Vector3(leafWidth, outerH, 0.10f), ironMat, withCollider: true);
            MeshRenderer colMr = colObj.GetComponent<MeshRenderer>();
            if (colMr != null) colMr.enabled = false;

            // Khung bao thép hộp: đáy, ngang giữa, thanh đứng bản lề & thanh đứng giữa cổng
            CreateBox(pivot, "Frame_Bottom", new Vector3(midX, 0.08f, 0f), new Vector3(leafWidth, 0.14f, 0.075f), ironMat, false);
            CreateBox(pivot, "Frame_MidRail", new Vector3(midX, 0.72f, 0f), new Vector3(leafWidth, 0.07f, 0.068f), ironMat, false);
            CreateBox(pivot, "Frame_HingeStile", new Vector3(dirX * 0.045f, outerH * 0.5f, 0f), new Vector3(0.09f, outerH, 0.08f), ironMat, false);
            CreateBox(pivot, "Frame_MeetingStile", new Vector3(dirX * (leafWidth - 0.045f), centerH * 0.5f, 0f), new Vector3(0.09f, centerH, 0.08f), ironMat, false);

            // Tấm pano kín chân cánh + viền đồng trang trí
            CreateBox(pivot, "LowerPanel_Solid", new Vector3(midX, 0.40f, 0f), new Vector3(leafWidth - 0.16f, 0.56f, 0.032f), ironMat, false);
            CreateBox(pivot, "LowerPanel_BrassTrim", new Vector3(midX, 0.65f, 0f), new Vector3(leafWidth - 0.24f, 0.03f, 0.045f), brassMat, false);

            // Hai cụm bản lề đồng lớn gắn sát trụ cổng
            CreateCylinder(pivot, "Hinge_Lower", new Vector3(0f, 0.42f, 0f), 0.042f, 0.16f, brassMat);
            CreateCylinder(pivot, "Hinge_Upper", new Vector3(0f, 1.88f, 0f), 0.042f, 0.16f, brassMat);

            // Tay nắm đồng thau 2 mặt ở mép giữa cánh cổng
            float handleX = dirX * (leafWidth - 0.16f);
            CreateCylinder(pivot, "Handle_Outer", new Vector3(handleX, 1.18f, -0.075f), 0.020f, 0.36f, brassMat);
            CreateCylinder(pivot, "Handle_Inner", new Vector3(handleX, 1.18f, +0.075f), 0.020f, 0.36f, brassMat);

            // Huy hiệu bán nguyệt đồng vàng ở tâm cổng (2 cánh khép lại tạo thành huy hiệu đối xứng)
            CreateBox(pivot, "GoldCrest_Half", new Vector3(dirX * (leafWidth - 0.24f), 1.54f, 0f), new Vector3(0.36f, 0.46f, 0.055f), brassMat, false);

            // Các song sắt đứng + thanh vòm trên + mũi giáo đồng vàng uốn cong dần lên tâm cổng
            const int barCount = 11;
            Vector3 prevTop = new Vector3(dirX * 0.05f, outerH, 0f);

            for (int i = 1; i <= barCount; i++)
            {
                float frac = (float)i / (barCount + 1);
                float bx = dirX * (frac * leafWidth);
                // Đường cong vòm mượt tăng từ outerH lên centerH
                float archY = Mathf.Lerp(outerH, centerH, Mathf.Sin(frac * Mathf.PI * 0.5f));
                float barH = archY - 0.72f;

                CreateBox(pivot, $"GateBar_{i:00}", new Vector3(bx, 0.72f + barH * 0.5f, 0f), new Vector3(0.030f, barH, 0.030f), ironMat, false);
                CreateSphere(pivot, $"SpearTip_{i:00}", new Vector3(bx, archY + 0.07f, 0f), new Vector3(0.058f, 0.145f, 0.058f), brassMat);

                // Đoạn thanh vòm trên nối liền đầu song sắt
                Vector3 curTop = new Vector3(bx, archY, 0f);
                CreateStrutBetween(pivot, $"TopArchSeg_{i:00}", prevTop, curTop, 0.068f, ironMat);
                prevTop = curTop;
            }

            // Đoạn vòm cuối nối tới thanh đứng tâm cổng
            CreateStrutBetween(pivot, "TopArchSeg_End", prevTop, new Vector3(dirX * (leafWidth - 0.05f), centerH, 0f), 0.068f, ironMat);
        }

        /// <summary>
        /// Tạo hộp công tắc 3D gắn trụ/tường (mặt nút ấn hướng theo local +Z).
        /// </summary>
        public static Transform BuildWallSwitchBox(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Material housingMat,
            Material brassMat,
            Material buttonMat,
            Material ledMat,
            string deviceLabel = "Cổng 2 cánh",
            string openVerb = "Mở",
            string closeVerb = "Đóng")
        {
            Transform swRoot = CreateGroup(parent, name, localPos, localRot);

            // Hộp vỏ chống nước màu xám đen sang trọng (rộng 16cm x cao 24cm x dày 5.5cm)
            CreateBox(swRoot, "Switch_Housing", new Vector3(0f, 0f, 0.025f), new Vector3(0.16f, 0.24f, 0.052f), housingMat, withCollider: true);

            // Viền khung đồng thau nổi mặt trước
            CreateBox(swRoot, "Switch_Bezel", new Vector3(0f, 0f, 0.052f), new Vector3(0.142f, 0.222f, 0.010f), brassMat, false);
            CreateBox(swRoot, "Switch_FacePlate", new Vector3(0f, 0f, 0.056f), new Vector3(0.126f, 0.204f, 0.008f), housingMat, false);

            // Thanh đèn LED báo trạng thái phía trên (Cam = Đóng, Xanh ngọc = Mở)
            GameObject ledObj = CreateBox(swRoot, "Switch_StatusLED", new Vector3(0f, 0.068f, 0.062f), new Vector3(0.084f, 0.018f, 0.008f), ledMat, false);

            // Vòng sáng Halo quanh nút ấn giúp nhìn rõ ngay từ ngoài đường
            GameObject haloObj = CreateCylinder(swRoot, "Switch_ButtonHalo", new Vector3(0f, -0.022f, 0.060f), 0.044f, 0.008f, ledMat);
            haloObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Nút ấn vật lý nhô ra phía trước (sẽ thụt vào khi tay nhân vật chạm tới!)
            GameObject capObj = CreateCylinder(swRoot, "Switch_ButtonCap", new Vector3(0f, -0.022f, 0.072f), 0.036f, 0.024f, buttonMat);
            capObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Gắn component SmartWallSwitch
            SmartWallSwitch sw = swRoot.gameObject.AddComponent<SmartWallSwitch>();
            sw.WireVisuals(
                deviceLabel,
                openVerb,
                closeVerb,
                capObj.transform,
                ledObj.GetComponent<MeshRenderer>(),
                haloObj.GetComponent<MeshRenderer>(),
                radius: 2.85f
            );

            return swRoot;
        }

        /// <summary>
        /// Gỡ bỏ công tắc tường cửa chính cũ (nếu có) và gắn tương tác mở bằng chính Tay Cầm Đồng Thau 2 mặt trên Cửa chính 2 cánh (mở ra ngoài -Z).
        /// </summary>
        public static BalconyFrenchDoor EnsureMainDoorHandleControl(Transform villaRoot)
        {
            if (villaRoot == null) return null;

            Transform interactive = villaRoot.Find("Floor_01/Interactive_Devices");
            if (interactive == null) return null;

            // Xóa bộ công tắc tường cửa chính cũ (nếu còn sót trong Scene)
            Transform oldDoorSwitches = interactive.Find(MainDoorSwitchGroupName);
            if (oldDoorSwitches != null)
            {
                DestroyObj(oldDoorSwitches.gameObject);
            }

            Transform doorGroup = interactive.Find("MainDoubleDoor_Group");
            if (doorGroup == null) return null;

            Transform leftPivot = doorGroup.Find("MainDoor_Left");
            Transform rightPivot = doorGroup.Find("MainDoor_Right");
            if (leftPivot == null || rightPivot == null) return null;

            Transform innerHandle = rightPivot.Find("BrassHandle_Inner");
            Transform outerHandle = rightPivot.Find("BrassHandle_Outer");

            BalconyFrenchDoor doorCtrl = doorGroup.GetComponent<BalconyFrenchDoor>();
            if (doorCtrl == null)
            {
                doorCtrl = doorGroup.gameObject.AddComponent<BalconyFrenchDoor>();
            }

            // Cửa chính 2 cánh gỗ gụ mở đẩy RA NGOÀI (-Z), nắm trực tiếp tay cầm đồng thau 2 mặt (không gạt ngang)
            doorCtrl.WireDoor(
                label: "Cửa chính 2 cánh",
                leftLeaf: leftPivot,
                rightLeaf: rightPivot,
                innerHandle: innerHandle,
                outerHandle: outerHandle,
                angle: 92f,
                tiltHandleLever: false);

            return doorCtrl;
        }

        /// <summary>
        /// Dựng bộ nút công tắc nhấn (y hệt công tắc mở cổng ngoài trụ) để cuốn mở/đóng Cửa cuốn Gara ô tô:
        /// - Nút ngoài mặt tiền bên phải cửa gara: (7.55, 1.34, -5.63) hướng ra ngoài (-Z).
        /// - Nút phụ bên trong gara: (7.55, 1.34, -5.37) hướng vào trong (+Z).
        /// </summary>
        public static GarageSwitchBuildResult EnsureGarageRollupSwitches(Transform villaRoot, bool forceRebuild = false)
        {
            GarageSwitchBuildResult result = default;
            if (villaRoot == null) return result;

            Transform interactive = villaRoot.Find("Floor_01/Interactive_Devices");
            if (interactive == null) return result;

            result.GarageRollupPivot = interactive.Find("GarageDoor_System/GarageDoor_Rollup");

            Transform group = interactive.Find(GarageSwitchGroupName);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(interactive, GarageSwitchGroupName, Vector3.zero, Quaternion.identity);
            }

            Material brassMat = FindExistingMaterial(villaRoot, "Mat_BrassGold") ?? CreateUrpMat("Mat_GarageSwitch_Brass", Hex("#C9A24B"), 0.88f, 0.78f);
            Material housingMat = CreateUrpMat("Mat_GarageSwitch_HousingSlate", Hex("#1E242D"), 0.45f, 0.52f);
            Material buttonMat = CreateUrpMat("Mat_GarageSwitch_ButtonCap", Hex("#E9EDF2"), 0.15f, 0.72f);
            Material ledOffMat = CreateEmissiveUrpMat("Mat_GarageSwitch_LedAmber", Hex("#F56B29"), 2.4f);

            Transform outerTr = group.Find(GarageOuterSwitchName);
            if (outerTr == null)
            {
                outerTr = BuildWallSwitchBox(
                    group,
                    GarageOuterSwitchName,
                    new Vector3(7.55f, 1.34f, -5.63f),
                    Quaternion.Euler(0f, 180f, 0f),
                    housingMat,
                    brassMat,
                    buttonMat,
                    ledOffMat,
                    deviceLabel: "Cửa cuốn Gara",
                    openVerb: "Mở",
                    closeVerb: "Đóng");
            }

            Transform innerTr = group.Find(GarageInnerSwitchName);
            if (innerTr == null)
            {
                innerTr = BuildWallSwitchBox(
                    group,
                    GarageInnerSwitchName,
                    new Vector3(7.55f, 1.34f, -5.37f),
                    Quaternion.identity,
                    housingMat,
                    brassMat,
                    buttonMat,
                    ledOffMat,
                    deviceLabel: "Cửa cuốn Gara",
                    openVerb: "Mở",
                    closeVerb: "Đóng");
            }

            result.OuterSwitch = outerTr != null ? outerTr.GetComponent<SmartWallSwitch>() : null;
            result.InnerSwitch = innerTr != null ? innerTr.GetComponent<SmartWallSwitch>() : null;
            return result;
        }

        /// <summary>
        /// Tạo công tắc bập bênh ON / OFF gắn tường (mặt công tắc hướng theo local +Z).
        /// Có chữ nổi ON / OFF rõ ràng, cần gạt bập bênh nghiêng thật khi ấn và 2 đèn LED xanh (ON) / đỏ (OFF).
        /// </summary>
        public static Transform BuildOnOffRockerSwitchBox(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Material plateMat,
            Material brassMat,
            Material recessMat,
            Material paddleMat,
            Material onLedMat,
            Material offLedMat,
            string deviceLabel,
            string openVerb,
            string closeVerb)
        {
            Transform swRoot = CreateGroup(parent, name, localPos, localRot);

            // Đế ốp tường màu trắng kem tân cổ điển (rộng 14cm x cao 21cm x dày 2cm)
            CreateBox(swRoot, "Switch_WallPlate", new Vector3(0f, 0f, 0.010f), new Vector3(0.140f, 0.210f, 0.020f), plateMat, withCollider: true);
            // Viền đồng thau mảnh sang trọng
            CreateBox(swRoot, "Switch_GoldBezel", new Vector3(0f, 0f, 0.021f), new Vector3(0.126f, 0.196f, 0.006f), brassMat, false);
            // Khung hốc tối màu bên trong
            CreateBox(swRoot, "Switch_InnerRecess", new Vector3(0f, 0f, 0.023f), new Vector3(0.112f, 0.180f, 0.006f), recessMat, false);

            // Đèn báo ON (phía trên - Xanh ngọc khi ON) & đèn báo OFF (phía dưới - Đỏ cam khi OFF)
            GameObject onLedObj = CreateBox(swRoot, "LED_ON", new Vector3(0f, 0.072f, 0.028f), new Vector3(0.068f, 0.012f, 0.006f), onLedMat, false);
            GameObject offLedObj = CreateBox(swRoot, "LED_OFF", new Vector3(0f, -0.072f, 0.028f), new Vector3(0.068f, 0.012f, 0.006f), offLedMat, false);

            // Cần gạt bập bênh ON/OFF đặt giữa công tắc (xoay quanh trục X để lật ON / OFF)
            Transform rockerPivot = CreateGroup(swRoot, "Rocker_Pivot", new Vector3(0f, 0f, 0.027f), Quaternion.identity);
            CreateBox(rockerPivot, "Rocker_Paddle", new Vector3(0f, 0f, 0.011f), new Vector3(0.068f, 0.114f, 0.018f), paddleMat, false);
            CreateBox(rockerPivot, "Rocker_CenterGroove", new Vector3(0f, 0f, 0.021f), new Vector3(0.056f, 0.004f, 0.004f), recessMat, false);

            // Nhãn chữ "ON" ở nửa trên và "OFF" ở nửa dưới của cần gạt (xoay 180° Y để mặt chữ hướng ra ngoài +Z)
            CreateSwitchTextLabel(rockerPivot, "Label_ON", "ON", new Vector3(0f, 0.032f, 0.022f), Hex("#0F9D58"));
            CreateSwitchTextLabel(rockerPivot, "Label_OFF", "OFF", new Vector3(0f, -0.032f, 0.022f), Hex("#DC3545"));

            SmartWallSwitch sw = swRoot.gameObject.AddComponent<SmartWallSwitch>();
            sw.WireRockerOnOffVisuals(
                deviceLabel,
                openVerb,
                closeVerb,
                rockerPivot,
                onLedObj.GetComponent<MeshRenderer>(),
                offLedObj.GetComponent<MeshRenderer>(),
                radius: 2.55f
            );

            return swRoot;
        }

        private static void CreateSwitchTextLabel(Transform parent, string name, string text, Vector3 localPos, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = new Vector3(0.006f, 0.006f, 0.006f);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 36;
            tm.characterSize = 0.85f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
        }

        #region Geometry & Material Helpers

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

            if (mat != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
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

            if (mat != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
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

            if (mat != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return go;
        }

        private static void CreateStrutBetween(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.001f) return;

            GameObject go = CreateBox(parent, name, (a + b) * 0.5f, new Vector3(thickness, thickness, len + 0.02f), mat, false);
            go.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
        }

        private static Material FindExistingMaterial(Transform searchRoot, string nameContains)
        {
            MeshRenderer[] renderers = searchRoot.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;
                if (m != null && m.name.Contains(nameContains))
                {
                    return m;
                }
            }
            return null;
        }

        private static Material CreateUrpMat(string name, Color color, float metallic, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(lit) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static Material CreateEmissiveUrpMat(string name, Color color, float intensity)
        {
            Material mat = CreateUrpMat(name, color, 0.0f, 0.85f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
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
