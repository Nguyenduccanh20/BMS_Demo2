using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// 1. Đẩy bàn thờ Phòng thờ (Altar_CarvedWood_Real / Altar_Mahogany cùng 3 lọ đồng) tiến lên phía trước (-Z = -3.45m)
    ///    để mở thông hoàn toàn lối cửa ra vào Phòng thờ (Z = +0.60m), vẫn chừa lối đi rộng rãi ra cả 3 cửa ban công.
    /// 2. Nâng cấp các cửa ra ban công (3 cửa vòm Phòng thờ Tầng 3 + 2 cửa ban công Phòng ngủ Master & Phòng ngủ 2 ở Tầng 2)
    ///    thành cửa 2 cánh kính khung trắng mở đẩy RA BÊN NGOÀI (-Z), có tay cầm gạt đồng thau 2 mặt (trong/ngoài),
    ///    hoàn toàn KHÔNG tự động — chỉ mở/đóng khi Chủ nhà giơ tay nắm tay cầm (phím E).
    /// </summary>
    public static class VillaBalconyAndWorshipBuilder
    {
        private const string F3BalconyDoorsGroup = "BalconyDoors_F3_Worship";
        private const string F2BalconyDoorsGroup = "BalconyDoors_F2_Bedrooms";

        // Tọa độ mới của bàn thờ (đẩy sâu lên phía trước cách cửa vào 3.5m và cách cửa ban công 1.45m)
        private const float TargetAltarZ = -3.45f;
        private const float TargetRugZ = -1.75f;

        public static void EnsureWorshipAndBalconyUpgrades(Transform villaRoot, bool forceRebuildDoors = false)
        {
            if (villaRoot == null) return;

            RepositionWorshipAltarForward(villaRoot);
            EnsureFloor03WorshipBalconyDoors(villaRoot, forceRebuildDoors);
            EnsureFloor02BedroomBalconyDoors(villaRoot, forceRebuildDoors);
        }

        /// <summary>
        /// Đẩy bàn thờ & các vật phẩm trên bàn thờ tiến lên phía trước (Z = -3.45m) để không chắn cửa vào Phòng thờ.
        /// </summary>
        public static void RepositionWorshipAltarForward(Transform villaRoot)
        {
            Transform worship = villaRoot.Find("Floor_03/Furniture_And_MEP/WorshipRoom_Furniture");
            if (worship == null) return;

            string[] altarParts =
            {
                "Altar_CarvedWood_Real",
                "Altar_Mahogany",
                "Altar_BrassVase_Center",
                "Altar_BrassVase_Left",
                "Altar_BrassVase_Right"
            };

            for (int i = 0; i < altarParts.Length; i++)
            {
                Transform part = worship.Find(altarParts[i]);
                if (part == null) continue;

                Vector3 lp = part.localPosition;
                if (lp.z > -2.5f)
                {
                    lp.z = TargetAltarZ;
                    part.localPosition = lp;
                }
            }

            // Đặt lại thảm Phòng thờ đẹp mắt ngay trước bàn thờ, giữa khoảng trống lối vào
            Transform rug = worship.Find("Worship_Rug");
            if (rug != null)
            {
                Vector3 rp = rug.localPosition;
                rp.z = TargetRugZ;
                rug.localPosition = rp;
            }
        }

        /// <summary>
        /// Nâng cấp 3 cửa vòm Phòng thờ Tầng 3 thành 3 bộ cửa ban công 2 cánh mở đẩy ra ngoài, có tay cầm đồng thau.
        /// </summary>
        private static void EnsureFloor03WorshipBalconyDoors(Transform villaRoot, bool forceRebuild)
        {
            Transform f3 = villaRoot.Find("Floor_03");
            if (f3 == null) return;

            Transform interactive = f3.Find("Interactive_Devices");
            Transform arches = f3.Find("Structure/FrontFacade_ThreeArches");
            Transform windows = f3.Find("Interactive_Devices/Windows_And_Curtains");
            if (interactive == null) return;

            Material frameMat = FindExistingMat(villaRoot, "Mat_WallTrim") ?? MakeUrpMat("Mat_BalconyFrame_White", Hex("#FFFFFF"), 0.0f, 0.38f);
            Material glassMat = FindExistingMat(villaRoot, "Mat_WindowGlass") ?? MakeGlassMat("Mat_BalconyGlass_Clear");
            Material brassMat = FindExistingMat(villaRoot, "Mat_BrassGold") ?? MakeUrpMat("Mat_BalconyHandle_Brass", Hex("#C9A24B"), 0.88f, 0.78f);

            Transform group = interactive.Find(F3BalconyDoorsGroup);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(interactive, F3BalconyDoorsGroup, Vector3.zero, Quaternion.identity);
            }

            float[] archXs = { -2.4f, 0.0f, 2.4f };
            string[] doorNames = { "BalconyDoor_F3_WorshipLeft", "BalconyDoor_F3_WorshipCenter", "BalconyDoor_F3_WorshipRight" };
            string[] labels = { "Cửa ban công Phòng thờ (Trái)", "Cửa ban công Phòng thờ (Giữa)", "Cửa ban công Phòng thờ (Phải)" };

            for (int i = 0; i < archXs.Length; i++)
            {
                // 1. Tắt tấm kính tĩnh & thanh đố giữa của ô vòm cũ để thay bằng 2 cánh cửa mở thật
                //    Đồng thời gỡ Collider trên thanh ngang Frame_TransomBar (cao chỉ 1.86m dễ đụng đầu CharacterController) & Arch_SpandrelWall
                if (arches != null)
                {
                    Transform arch = arches.Find($"WorshipArch_{i + 1}");
                    if (arch != null)
                    {
                        DisableChild(arch, "DoorGlass_Pane");
                        DisableChild(arch, "Frame_CenterMullion");
                        RemoveColliderOnChild(arch, "Frame_TransomBar");
                        RemoveColliderOnChild(arch, "Arch_SpandrelWall");
                        RemoveColliderOnChild(arch, "Frame_Left");
                        RemoveColliderOnChild(arch, "Frame_Right");
                    }
                }

                // 2. Vén gọn rèm 2 bên để không che tay cầm cửa và không cản lối bước ra ban công
                if (windows != null)
                {
                    OpenCurtainPairNeatly(windows.Find($"Curtains_F3_Arch{i + 1}"));
                }

                // 3. Dựng bộ cửa 2 cánh mở đẩy ra ngoài (-Z) có tay cầm đồng thau 2 mặt
                if (group.Find(doorNames[i]) == null)
                {
                    BuildOutwardFrenchBalconyDoor(
                        group,
                        doorNames[i],
                        labels[i],
                        new Vector3(archXs[i], 8.60f, -5.50f),
                        openingWidth: 1.44f,
                        doorHeight: 1.86f,
                        frameMat,
                        glassMat,
                        brassMat);
                }
            }
        }

        /// <summary>
        /// Nâng cấp 2 cửa ban công Phòng ngủ Master & Phòng ngủ 2 (Tầng 2) thành cửa 2 cánh mở ra ngoài có tay cầm.
        /// </summary>
        private static void EnsureFloor02BedroomBalconyDoors(Transform villaRoot, bool forceRebuild)
        {
            Transform f2 = villaRoot.Find("Floor_02");
            if (f2 == null) return;

            Transform interactive = f2.Find("Interactive_Devices");
            Transform windows = f2.Find("Interactive_Devices/Windows_And_Curtains");
            if (interactive == null) return;

            Material frameMat = FindExistingMat(villaRoot, "Mat_WallTrim") ?? MakeUrpMat("Mat_BalconyFrame_White", Hex("#FFFFFF"), 0.0f, 0.38f);
            Material glassMat = FindExistingMat(villaRoot, "Mat_WindowGlass") ?? MakeGlassMat("Mat_BalconyGlass_Clear");
            Material brassMat = FindExistingMat(villaRoot, "Mat_BrassGold") ?? MakeUrpMat("Mat_BalconyHandle_Brass", Hex("#C9A24B"), 0.88f, 0.78f);

            Transform group = interactive.Find(F2BalconyDoorsGroup);
            if (group != null && forceRebuild)
            {
                DestroyObj(group.gameObject);
                group = null;
            }
            if (group == null)
            {
                group = CreateGroup(interactive, F2BalconyDoorsGroup, Vector3.zero, Quaternion.identity);
            }

            (string winName, string doorName, string label, float xPos)[] f2Doors =
            {
                ("Window_F2_MasterFront", "BalconyDoor_F2_Master", "Cửa ban công Phòng ngủ Master", -5.4f),
                ("Window_F2_Bedroom2Front", "BalconyDoor_F2_Bedroom2", "Cửa ban công Phòng ngủ 2", +5.4f)
            };

            for (int i = 0; i < f2Doors.Length; i++)
            {
                var item = f2Doors[i];
                if (windows != null)
                {
                    Transform win = windows.Find(item.winName);
                    if (win != null)
                    {
                        DisableChild(win, "Window_Glass");
                        DisableChild(win, "Mullion_CenterV");
                        DisableChild(win, "Mullion_UpperH");
                        DisableChild(win, "Frame_Bottom");
                        RemoveColliderOnChild(win, "Frame_Top");
                        RemoveColliderOnChild(win, "Frame_Left");
                        RemoveColliderOnChild(win, "Frame_Right");
                        OpenCurtainPairNeatly(win.Find("AutoCurtains"));
                    }
                }

                if (group.Find(item.doorName) == null)
                {
                    BuildOutwardFrenchBalconyDoor(
                        group,
                        item.doorName,
                        item.label,
                        new Vector3(item.xPos, 4.80f, -5.50f),
                        openingWidth: 2.04f,
                        doorHeight: 2.52f,
                        frameMat,
                        glassMat,
                        brassMat);
                }
            }
        }

        /// <summary>
        /// Dựng 1 bộ cửa ban công 2 cánh kính khung trắng mở đẩy ra ngoài (-Z), kèm tay cầm gạt đồng thau 2 mặt.
        /// </summary>
        private static void BuildOutwardFrenchBalconyDoor(
            Transform parent,
            string name,
            string label,
            Vector3 bottomCenter,
            float openingWidth,
            float doorHeight,
            Material frameMat,
            Material glassMat,
            Material brassMat)
        {
            Transform doorRoot = CreateGroup(parent, name, bottomCenter, Quaternion.identity);

            float halfW = openingWidth * 0.5f;
            float leafW = halfW - 0.01f;

            // Cánh trái: Pivot ở mép trái (-halfW), mở đẩy RA NGOÀI (-Z) bằng xoay +92° Y
            Transform leftPivot = CreateGroup(doorRoot, "BalconyLeaf_Left_Pivot", new Vector3(-halfW, 0f, 0f), Quaternion.identity);
            BuildFrenchDoorLeaf(leftPivot, leafW, doorHeight, dirX: +1, withAnimatedLever: false, frameMat, glassMat, brassMat, out _, out _);

            // Cánh phải: Pivot ở mép phải (+halfW), mở đẩy RA NGOÀI (-Z) bằng xoay -92° Y, chứa cặp tay cầm gạt chính (mặt trong & mặt ngoài)
            Transform rightPivot = CreateGroup(doorRoot, "BalconyLeaf_Right_Pivot", new Vector3(+halfW, 0f, 0f), Quaternion.identity);
            BuildFrenchDoorLeaf(rightPivot, leafW, doorHeight, dirX: -1, withAnimatedLever: true, frameMat, glassMat, brassMat, out Transform innerHandlePivot, out Transform outerHandlePivot);

            BalconyFrenchDoor doorComp = doorRoot.gameObject.AddComponent<BalconyFrenchDoor>();
            doorComp.WireDoor(label, leftPivot, rightPivot, innerHandlePivot, outerHandlePivot, angle: 92f);
        }

        private static void BuildFrenchDoorLeaf(
            Transform pivot,
            float leafW,
            float doorH,
            int dirX,
            bool withAnimatedLever,
            Material frameMat,
            Material glassMat,
            Material brassMat,
            out Transform innerLeverPivot,
            out Transform outerLeverPivot)
        {
            innerLeverPivot = null;
            outerLeverPivot = null;

            float cx = dirX * (leafW * 0.5f);
            float stileW = 0.068f;
            float railH = 0.075f;
            float bottomKickH = 0.24f;
            float leafThick = 0.055f;

            // Collider chắn lối toàn cánh cửa (tự xoay ra ngoài khi mở cửa, đồng thời nhận Raycast cho phím E)
            GameObject colGo = CreateBox(pivot, "Leaf_Collider", new Vector3(cx, doorH * 0.5f, 0f), new Vector3(leafW, doorH, leafThick + 0.02f), frameMat, withCollider: true);
            colGo.GetComponent<MeshRenderer>().enabled = false;

            // Khung cánh trắng tân cổ điển: thanh đứng 2 bên, đáy kính cao 24cm, thanh trên & thanh chia đố giữa
            CreateBox(pivot, "Stile_Hinge", new Vector3(dirX * (stileW * 0.5f), doorH * 0.5f, 0f), new Vector3(stileW, doorH, leafThick), frameMat, false);
            CreateBox(pivot, "Stile_Meeting", new Vector3(dirX * (leafW - stileW * 0.5f), doorH * 0.5f, 0f), new Vector3(stileW, doorH, leafThick), frameMat, false);
            CreateBox(pivot, "Rail_BottomKick", new Vector3(cx, bottomKickH * 0.5f, 0f), new Vector3(leafW - stileW * 1.5f, bottomKickH, leafThick), frameMat, false);
            CreateBox(pivot, "Rail_Top", new Vector3(cx, doorH - railH * 0.5f, 0f), new Vector3(leafW - stileW * 1.5f, railH, leafThick), frameMat, false);
            CreateBox(pivot, "Rail_MidMullion", new Vector3(cx, doorH * 0.56f, 0f), new Vector3(leafW - stileW * 1.5f, 0.042f, leafThick * 0.85f), frameMat, false);

            // Tấm kính phản chiếu bên trong khung cánh
            float glassH = doorH - bottomKickH - railH;
            CreateBox(pivot, "Leaf_GlassPane", new Vector3(cx, bottomKickH + glassH * 0.5f, 0f), new Vector3(leafW - stileW * 2f + 0.01f, glassH + 0.01f, 0.018f), glassMat, false);

            // Bản lề đồng thau nhỏ ở mép trục xoay
            CreateCylinder(pivot, "Hinge_Bottom", new Vector3(0f, 0.32f, -0.028f), 0.016f, 0.11f, brassMat);
            CreateCylinder(pivot, "Hinge_Top", new Vector3(0f, doorH - 0.30f, -0.028f), 0.016f, 0.11f, brassMat);

            // Tay cầm gạt đồng thau 2 mặt (mặt trong +Z & mặt ngoài ban công -Z) đặt đúng độ cao tầm tay 1.04m
            float handleX = dirX * (leafW - 0.075f);
            float handleY = 1.04f;
            float leverDir = -dirX; // Tay gạt hướng vào phía bản lề của từng cánh (đối xứng 2 bên chuẩn cửa Pháp)

            Transform inPiv = BuildLeverHandle(pivot, "Handle_Inner", new Vector3(handleX, handleY, +0.032f), isOuter: false, leverDir, brassMat);
            Transform outPiv = BuildLeverHandle(pivot, "Handle_Outer", new Vector3(handleX, handleY, -0.032f), isOuter: true, leverDir, brassMat);

            if (withAnimatedLever)
            {
                innerLeverPivot = inPiv;
                outerLeverPivot = outPiv;
            }
        }

        private static Transform BuildLeverHandle(Transform parent, string name, Vector3 localPos, bool isOuter, float leverDirX, Material brassMat)
        {
            float zSign = isOuter ? -1f : 1f;
            Transform mount = CreateGroup(parent, name, localPos, Quaternion.identity);

            // Ốp khóa đồng thau dọc ôm thanh cửa
            CreateBox(mount, "Escutcheon_Plate", new Vector3(0f, -0.02f, zSign * 0.006f), new Vector3(0.044f, 0.19f, 0.012f), brassMat, false);

            // Trục gạt tay nắm (xoay quanh trục Z khi nhân vật ấn tay cầm mở cửa!)
            Transform leverPivot = CreateGroup(mount, "Lever_Pivot", new Vector3(0f, 0.02f, zSign * 0.012f), Quaternion.identity);
            // Cổ trục nhô ra
            CreateBox(leverPivot, "Lever_Neck", new Vector3(0f, 0f, zSign * 0.028f), new Vector3(0.022f, 0.022f, 0.054f), brassMat, false);
            // Thanh tay cầm ngang bằng đồng sáng dễ nhìn
            CreateBox(leverPivot, "Lever_Grip", new Vector3(leverDirX * 0.068f, 0f, zSign * 0.056f), new Vector3(0.145f, 0.024f, 0.022f), brassMat, false);

            return leverPivot;
        }

        private static void OpenCurtainPairNeatly(Transform curtainGroup)
        {
            if (curtainGroup == null) return;

            Transform cLeft = curtainGroup.Find("Curtain_Left");
            if (cLeft != null)
            {
                Vector3 s = cLeft.localScale;
                s.x = 0.22f;
                cLeft.localScale = s;
                RemoveCollidersInChildren(cLeft);
            }

            Transform cRight = curtainGroup.Find("Curtain_Right");
            if (cRight != null)
            {
                Vector3 s = cRight.localScale;
                s.x = 0.22f;
                cRight.localScale = s;
                RemoveCollidersInChildren(cRight);
            }
        }

        private static void RemoveCollidersInChildren(Transform root)
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                // Dùng enabled = false thay vì DestroyImmediate để tương thích 100% với Prefab Instance trong Editor lẫn Runtime
                if (cols[i] != null) cols[i].enabled = false;
            }
        }

        private static void DisableChild(Transform parent, string childName)
        {
            Transform c = parent.Find(childName);
            if (c != null && c.gameObject.activeSelf)
            {
                c.gameObject.SetActive(false);
            }
        }

        private static void RemoveColliderOnChild(Transform parent, string childName)
        {
            Transform c = parent.Find(childName);
            if (c == null) return;
            Collider[] cols = c.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
        }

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

        private static Material MakeGlassMat(string name)
        {
            Material mat = MakeUrpMat(name, new Color(0.78f, 0.90f, 0.98f, 0.28f), 0.15f, 0.95f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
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
