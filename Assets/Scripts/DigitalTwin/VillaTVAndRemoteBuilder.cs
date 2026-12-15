using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Tự động nâng cấp toàn bộ Tivi trong nhà (Phòng khách Tầng 1 & Phòng giải trí Tầng 3) thành SmartTVController
    /// có màn hình phát sáng 4K + đèn nguồn + ánh sáng màn hình, và đặt sẵn 1 chiếc điều khiển ON/OFF (SmartTVRemote)
    /// gọn gàng ngay trên mặt bàn trà của mỗi phòng có Tivi.
    /// </summary>
    public static class VillaTVAndRemoteBuilder
    {
        public static void EnsureAllTVsAndRemotes(Transform villaRoot, bool forceRebuild = false)
        {
            if (villaRoot == null) return;

            // 1. Phòng Khách Tầng 1: SmartTV_Living (quay mặt -X về phía Sofa & Bàn trà CoffeeTable_Real)
            Transform livingFurn = villaRoot.Find("Floor_01/Furniture_And_MEP/LivingRoom_Furniture");
            if (livingFurn != null)
            {
                Transform tvLiving = livingFurn.Find("SmartTV_Living");
                SmartTVController tvCtrl = EnsureSmartTVOnObject(
                    tvLiving,
                    displayName: "Tivi Phòng khách",
                    screenFacingSignX: -1,
                    themeSeed: 0,
                    forceRebuild: forceRebuild);

                Transform coffeeTable = livingFurn.Find("CoffeeTable_Real") ?? livingFurn.Find("CoffeeTable");
                float tableTopY = ComputeSurfaceTopY(coffeeTable, fallbackLocalY: 1.07f, livingFurn);

                EnsureRemoteOnTable(
                    livingFurn,
                    remoteName: "TVRemote_LivingRoom",
                    label: "Điều khiển Tivi Phòng khách",
                    localPos: new Vector3(-5.22f, tableTopY + 0.011f, -2.38f),
                    localRot: Quaternion.Euler(0f, 76f, 0f), // Đầu IR hướng nhẹ về phía TV (+X)
                    tvCtrl: tvCtrl,
                    forceRebuild: forceRebuild);
            }

            // 2. Phòng Giải Trí Tầng 3: CinemaScreen (quay mặt +X về phía Sofa & Bàn trà Lounge_CoffeeTable_Real)
            Transform entFurn = villaRoot.Find("Floor_03/Furniture_And_MEP/EntertainmentRoom_Furniture");
            if (entFurn != null)
            {
                Transform tvCinema = entFurn.Find("CinemaScreen");
                SmartTVController tvCtrl = EnsureSmartTVOnObject(
                    tvCinema,
                    displayName: "Tivi Phòng giải trí",
                    screenFacingSignX: +1,
                    themeSeed: 1,
                    forceRebuild: forceRebuild);

                Transform loungeTable = entFurn.Find("Lounge_CoffeeTable_Real");
                float tableTopY = ComputeSurfaceTopY(loungeTable, fallbackLocalY: 9.07f, entFurn);

                EnsureRemoteOnTable(
                    entFurn,
                    remoteName: "TVRemote_EntertainmentRoom",
                    label: "Điều khiển Tivi Phòng giải trí",
                    localPos: new Vector3(5.65f, tableTopY + 0.011f, -1.16f),
                    localRot: Quaternion.Euler(0f, -84f, 0f), // Đầu IR hướng về phía màn hình (-X)
                    tvCtrl: tvCtrl,
                    forceRebuild: forceRebuild);
            }
        }

        private static SmartTVController EnsureSmartTVOnObject(
            Transform tvObj,
            string displayName,
            int screenFacingSignX,
            int themeSeed,
            bool forceRebuild)
        {
            if (tvObj == null) return null;

            Transform screenGroup = tvObj.Find("SmartTV_DisplayRig");
            if (screenGroup != null && forceRebuild)
            {
                DestroyObj(screenGroup.gameObject);
                screenGroup = null;
            }

            if (screenGroup == null)
            {
                // Tạo mặt hiển thị Quad riêng gắn sát mặt trước hướng về Sofa (tránh méo tỷ lệ vì tvObj có localScale phi đồng nhất)
                GameObject rigGo = new GameObject("SmartTV_DisplayRig");
                rigGo.transform.SetParent(tvObj, false);
                rigGo.transform.localPosition = Vector3.zero;
                rigGo.transform.localRotation = Quaternion.identity;
                rigGo.transform.localScale = Vector3.one;
                screenGroup = rigGo.transform;

                // Mặt màn hình Quad: Quad Unity hướng nhìn theo -Z cục bộ -> xoay Y = +90° để nhìn ra -X, xoay Y = -90° để nhìn ra +X
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "TV_DisplaySurface";
                quad.transform.SetParent(screenGroup, false);
                quad.transform.localPosition = new Vector3(screenFacingSignX * 0.54f, 0f, 0f);
                quad.transform.localRotation = Quaternion.Euler(0f, screenFacingSignX < 0 ? 90f : -90f, 0f);
                quad.transform.localScale = new Vector3(0.95f, 0.93f, 1f);
                DestroyCollider(quad);

                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material offScreenMat = new Material(lit) { name = "Mat_TV_OffScreen" };
                if (offScreenMat.HasProperty("_BaseColor")) offScreenMat.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.045f, 1f));
                if (offScreenMat.HasProperty("_Smoothness")) offScreenMat.SetFloat("_Smoothness", 0.92f);
                quad.GetComponent<MeshRenderer>().sharedMaterial = offScreenMat;

                // Đèn LED báo nguồn góc dưới màn hình
                GameObject led = GameObject.CreatePrimitive(PrimitiveType.Cube);
                led.name = "TV_PowerLED";
                led.transform.SetParent(screenGroup, false);
                led.transform.localPosition = new Vector3(screenFacingSignX * 0.55f, -0.475f, screenFacingSignX * 0.42f);
                led.transform.localScale = new Vector3(0.18f, 0.025f, 0.025f);
                DestroyCollider(led);
                Material ledMat = MakeEmissiveMat("Mat_TV_StandbyRed", new Color(0.92f, 0.22f, 0.18f, 1f), 2.2f);
                led.GetComponent<MeshRenderer>().sharedMaterial = ledMat;

                // Đèn hắt ánh sáng màn hình dịu nhẹ vào khu vực Sofa khi TV bật (tắt shadow để mượt FPS)
                GameObject lightGo = new GameObject("TV_ScreenAmbientLight");
                lightGo.transform.SetParent(screenGroup, false);
                lightGo.transform.localPosition = new Vector3(screenFacingSignX * 4.5f, 0f, 0f);
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.75f, 0.86f, 1.0f, 1f);
                l.intensity = 0f;
                l.range = 6.0f;
                l.shadows = LightShadows.None;
                l.enabled = false;
            }

            SmartTVController ctrl = tvObj.GetComponent<SmartTVController>();
            if (ctrl == null)
            {
                ctrl = tvObj.gameObject.AddComponent<SmartTVController>();
            }

            Transform surf = screenGroup.Find("TV_DisplaySurface");
            Transform ledTr = screenGroup.Find("TV_PowerLED");
            Transform lightTr = screenGroup.Find("TV_ScreenAmbientLight");

            ctrl.WireTV(
                displayName,
                themeSeed,
                surf != null ? surf.GetComponent<MeshRenderer>() : null,
                ledTr != null ? ledTr.GetComponent<MeshRenderer>() : null,
                lightTr != null ? lightTr.GetComponent<Light>() : null);

            return ctrl;
        }

        private static void EnsureRemoteOnTable(
            Transform parent,
            string remoteName,
            string label,
            Vector3 localPos,
            Quaternion localRot,
            SmartTVController tvCtrl,
            bool forceRebuild)
        {
            Transform existing = parent.Find(remoteName);
            if (existing != null && forceRebuild)
            {
                DestroyObj(existing.gameObject);
                existing = null;
            }

            if (existing == null)
            {
                existing = BuildTVRemoteVisual(parent, remoteName, localPos, localRot);
            }

            SmartTVRemote remote = existing.GetComponent<SmartTVRemote>();
            if (remote == null) remote = existing.gameObject.AddComponent<SmartTVRemote>();

            Transform pwr = existing.Find("Remote_PowerButton");
            Transform ir = existing.Find("Remote_IrTip");
            LineRenderer beam = existing.GetComponent<LineRenderer>();

            remote.WireRemote(
                label,
                tvCtrl,
                pwr != null ? pwr.GetComponent<MeshRenderer>() : null,
                ir != null ? ir.GetComponent<MeshRenderer>() : null,
                beam);
        }

        /// <summary>
        /// Dựng mô hình chiếc điều khiển Tivi 3D hiện đại (dài 21cm x rộng 5.8cm x dày 1.8cm, đầu phát IR hướng +Z).
        /// Có nút nguồn ON/OFF nổi bật, dãy nút bấm tối giản và tia phát tín hiệu IR khi chiếu vào Tivi.
        /// </summary>
        private static Transform BuildTVRemoteVisual(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            root.transform.localScale = Vector3.one;

            // Collider lớn nhẹ quanh điều khiển giúp dễ chỉ vào & nhặt trên bàn trà ở cả TPS và FPS
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.015f, 0f);
            col.size = new Vector3(0.11f, 0.06f, 0.25f);

            Material bodyMat = MakeUrpMat("Mat_Remote_BodyBlack", Hex("#191D24"), 0.22f, 0.55f);
            Material trimMat = MakeUrpMat("Mat_Remote_SilverTrim", Hex("#9AA5B4"), 0.72f, 0.72f);
            Material keyMat = MakeUrpMat("Mat_Remote_KeyDark", Hex("#2C333F"), 0.10f, 0.40f);
            Material pwrMat = MakeEmissiveMat("Mat_Remote_PowerRed", Hex("#F03E36"), 2.0f);
            Material irMat = MakeUrpMat("Mat_Remote_IrDark", Hex("#2E1216"), 0.10f, 0.85f);

            // Thân điều khiển thon gọn + viền bạc
            CreateVisualBox(root.transform, "Remote_Body", new Vector3(0f, 0f, 0f), new Vector3(0.058f, 0.018f, 0.210f), bodyMat);
            CreateVisualBox(root.transform, "Remote_TopBevel", new Vector3(0f, 0.008f, 0f), new Vector3(0.052f, 0.004f, 0.200f), trimMat);
            CreateVisualBox(root.transform, "Remote_FacePanel", new Vector3(0f, 0.0095f, 0f), new Vector3(0.048f, 0.003f, 0.194f), bodyMat);

            // Mắt phát hồng ngoại (IR Emitter) ở mũi điều khiển (+Z)
            GameObject irTip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            irTip.name = "Remote_IrTip";
            irTip.transform.SetParent(root.transform, false);
            irTip.transform.localPosition = new Vector3(0f, 0.001f, 0.106f);
            irTip.transform.localScale = new Vector3(0.014f, 0.012f, 0.014f);
            DestroyCollider(irTip);
            irTip.GetComponent<MeshRenderer>().sharedMaterial = irMat;

            // Nút nguồn ON/OFF tròn nổi bật phía trên điều khiển
            GameObject pwrBtn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pwrBtn.name = "Remote_PowerButton";
            pwrBtn.transform.SetParent(root.transform, false);
            pwrBtn.transform.localPosition = new Vector3(0f, 0.012f, 0.068f);
            pwrBtn.transform.localScale = new Vector3(0.022f, 0.0035f, 0.022f);
            DestroyCollider(pwrBtn);
            pwrBtn.GetComponent<MeshRenderer>().sharedMaterial = pwrMat;

            // Nhãn "ON/OFF" nhỏ sắc nét ngay dưới nút nguồn (mặt chữ hướng lên +Y)
            GameObject lblGo = new GameObject("Label_OnOff");
            lblGo.transform.SetParent(root.transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 0.0125f, 0.046f);
            lblGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lblGo.transform.localScale = new Vector3(0.0028f, 0.0028f, 0.0028f);
            TextMesh tm = lblGo.AddComponent<TextMesh>();
            tm.text = "ON/OFF";
            tm.fontSize = 32;
            tm.characterSize = 0.8f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;

            // Vòng phím điều hướng D-Pad & 2 thanh tăng giảm âm lượng / kênh
            GameObject dpad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dpad.name = "Remote_DPad";
            dpad.transform.SetParent(root.transform, false);
            dpad.transform.localPosition = new Vector3(0f, 0.0115f, 0.008f);
            dpad.transform.localScale = new Vector3(0.032f, 0.003f, 0.032f);
            DestroyCollider(dpad);
            dpad.GetComponent<MeshRenderer>().sharedMaterial = trimMat;

            CreateVisualBox(root.transform, "Remote_VolBar", new Vector3(-0.013f, 0.0115f, -0.044f), new Vector3(0.012f, 0.004f, 0.042f), keyMat);
            CreateVisualBox(root.transform, "Remote_ChBar", new Vector3(+0.013f, 0.0115f, -0.044f), new Vector3(0.012f, 0.004f, 0.042f), keyMat);

            // Tia phát xung tín hiệu hồng ngoại (ẩn mặc định, lóe sáng 0.2s khi chiếu bấm bật/tắt TV)
            LineRenderer lr = root.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.010f;
            lr.endWidth = 0.026f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material beamMat = new Material(unlit) { name = "Mat_Remote_IrBeam" };
            Color beamCol = new Color(0.25f, 0.90f, 1.0f, 0.85f);
            if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", beamCol);
            if (beamMat.HasProperty("_Color")) beamMat.SetColor("_Color", beamCol);
            lr.sharedMaterial = beamMat;
            lr.startColor = beamCol;
            lr.endColor = new Color(0.25f, 0.90f, 1.0f, 0.15f);
            lr.enabled = false;

            return root.transform;
        }

        private static float ComputeSurfaceTopY(Transform tableObj, float fallbackLocalY, Transform relativeParent)
        {
            if (tableObj == null) return fallbackLocalY;

            Renderer[] rends = tableObj.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return fallbackLocalY;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                b.Encapsulate(rends[i].bounds);
            }

            Vector3 topWorld = new Vector3(b.center.x, b.max.y, b.center.z);
            return relativeParent != null ? relativeParent.InverseTransformPoint(topWorld).y : topWorld.y;
        }

        private static void CreateVisualBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            DestroyCollider(go);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
        }

        private static void DestroyObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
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

        private static Material MakeEmissiveMat(string name, Color color, float intensity)
        {
            Material mat = MakeUrpMat(name, color, 0f, 0.85f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
            return mat;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
