using DigitalTwin.VillaCamera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DigitalTwin.VillaBuilder
{
    /// <summary>
    /// Công cụ tự động cấu hình Camera Digital Twin (New Input System), EventSystem và giao diện nút bấm HUD
    /// hỗ trợ đầy đủ Cắt lớp tầng, Nhân vật Chủ nhà (Góc nhìn 3 & Góc nhìn 1), Xuyên tường và Thanh gợi ý tương tác phím [E].
    /// Menu: Tools > Digital Twin > Setup Camera & UI System
    /// </summary>
    public static class VillaCameraUISetup
    {
        private const string MenuPath = "Tools/Digital Twin/Setup Camera & UI System";
        private const string CanvasName = "VillaDigitalTwin_Canvas";

        [MenuItem(MenuPath, false, 20)]
        public static void SetupCameraAndUIInScene()
        {
            // 1. Kiểm tra Main Camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            // Gắn hoặc cập nhật VillaDigitalTwinCameraController trên Main Camera
            VillaDigitalTwinCameraController camCtrl = mainCam.GetComponent<VillaDigitalTwinCameraController>();
            if (camCtrl == null)
            {
                camCtrl = Undo.AddComponent<VillaDigitalTwinCameraController>(mainCam.gameObject);
            }

            // Tạo hoặc nạp sẵn Material mẫu URP Transparent cho X-Ray để không bị nháy biên dịch shader
            Material xrayTemplate = EnsureXRayTemplateMaterial();

            // Tự động liên kết cây Hierarchy của NeoclassicalVilla_3Floors
            GameObject villaObj = GameObject.Find("NeoclassicalVilla_3Floors");
            if (villaObj != null)
            {
                Transform root = villaObj.transform;
                camCtrl.SetVillaReferences(
                    root,
                    FindChild(root, "Environment_Garden"),
                    FindChild(root, "Floor_01"),
                    FindChild(root, "Floor_02"),
                    FindChild(root, "Floor_03"),
                    FindChild(root, "Roof_System"),
                    xrayTemplate
                );
            }
            else
            {
                camCtrl.SetVillaReferences(null, null, null, null, null, null, xrayTemplate);
                Debug.LogWarning("[VillaCameraUISetup] Không tìm thấy 'NeoclassicalVilla_3Floors' trong Scene. Controller sẽ tự tìm lại khi Play.");
            }

            // Liên kết sẵn nhân vật Chủ nhà & Access Controller nếu đã có trong Scene
            HomeownerCharacterController homeowner = Object.FindFirstObjectByType<HomeownerCharacterController>();
            VillaAccessEntryController accessCtrl = Object.FindFirstObjectByType<VillaAccessEntryController>();
            camCtrl.SetHomeownerReferences(homeowner, accessCtrl);
            EditorUtility.SetDirty(camCtrl);

            // 2. Đảm bảo EventSystem sử dụng InputSystemUIInputModule chuẩn Unity 6 New Input System
            EnsureInputSystemEventSystem();

            // 3. Tạo mới giao diện HUD hiện đại ở góc dưới màn hình + thanh trạng thái trên cùng + gợi ý phím [E]
            GameObject oldCanvas = GameObject.Find(CanvasName);
            if (oldCanvas != null)
            {
                Undo.DestroyObjectImmediate(oldCanvas);
            }

            BuildDigitalTwinHUD(camCtrl);

            // Lưu Scene để bấm Play là chạy ngay
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[VillaCameraUISetup] Đã gắn hoàn chỉnh Camera Digital Twin + HUD (Góc nhìn 1/3 Chủ nhà + Cắt tầng + X-Ray) vào Scene!");
        }

        private static void EnsureInputSystemEventSystem()
        {
            EventSystem es = Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
                es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
                return;
            }

            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null)
            {
                Undo.DestroyObjectImmediate(legacy);
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                Undo.AddComponent<InputSystemUIInputModule>(es.gameObject);
            }
        }

        private static void BuildDigitalTwinHUD(VillaDigitalTwinCameraController camCtrl)
        {
            Sprite roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Font fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Root Canvas
            GameObject canvasGo = new GameObject(CanvasName);
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Digital Twin HUD");

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            VillaCameraHUD hud = canvasGo.AddComponent<VillaCameraHUD>();

            // --- THANH TRẠNG THÁI & HƯỚNG DẪN PHÍA TRÊN ---
            GameObject topBar = CreatePanel(canvasGo.transform, "TopStatusBar", roundedSprite, new Color(0.07f, 0.10f, 0.15f, 0.86f));
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -18f);
            topRt.sizeDelta = new Vector2(1380f, 46f);

            Outline topOutline = topBar.AddComponent<Outline>();
            topOutline.effectColor = new Color(0.83f, 0.65f, 0.28f, 0.38f);
            topOutline.effectDistance = new Vector2(1f, -1f);

            Text statusText = CreateLabel(topBar.transform, "StatusText", "Chủ nhà (Góc nhìn thứ 3) • WASD: Đi | Chuột: Xoay | V: Đổi góc nhìn 1/3 | E: Mở cổng/cửa", fallbackFont, 17, new Color(0.95f, 0.96f, 0.98f, 1f));
            RectTransform stRt = statusText.GetComponent<RectTransform>();
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(16f, 4f);
            stRt.offsetMax = new Vector2(-16f, -4f);

            // --- TÂM NGẮM NHỎ GIỮA MÀN HÌNH (HIỆN KHI Ở GÓC NHÌN THỨ 1) ---
            GameObject crosshair = CreatePanel(canvasGo.transform, "WalkthroughCrosshair", roundedSprite, new Color(1f, 1f, 1f, 0.88f));
            RectTransform chRt = crosshair.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.pivot = new Vector2(0.5f, 0.5f);
            chRt.anchoredPosition = Vector2.zero;
            chRt.sizeDelta = new Vector2(8f, 8f);
            crosshair.GetComponent<Image>().raycastTarget = false;
            crosshair.SetActive(false);

            // --- THANH GỢI Ý TƯƠNG TÁC PHÍM [E] (CỔNG, CỬA CHÍNH VÀ CÔNG TẮC THIẾT BỊ) ---
            GameObject promptBar = CreatePanel(canvasGo.transform, "InteractionPromptBar", roundedSprite, new Color(0.06f, 0.14f, 0.18f, 0.92f));
            RectTransform prRt = promptBar.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.5f, 0f);
            prRt.anchorMax = new Vector2(0.5f, 0f);
            prRt.pivot = new Vector2(0.5f, 0f);
            prRt.anchoredPosition = new Vector2(0f, 110f);
            prRt.sizeDelta = new Vector2(680f, 44f);
            promptBar.GetComponent<Image>().raycastTarget = false;

            Outline prOutline = promptBar.AddComponent<Outline>();
            prOutline.effectColor = new Color(0.06f, 0.72f, 0.50f, 0.75f);
            prOutline.effectDistance = new Vector2(1.5f, -1.5f);

            Text promptText = CreateLabel(promptBar.transform, "PromptText", "[E] Mở Cổng trượt tự động", fallbackFont, 18, new Color(0.90f, 1f, 0.96f, 1f));
            RectTransform ptRt = promptText.GetComponent<RectTransform>();
            ptRt.anchorMin = Vector2.zero;
            ptRt.anchorMax = Vector2.one;
            ptRt.offsetMin = new Vector2(14f, 2f);
            ptRt.offsetMax = new Vector2(-14f, -2f);
            promptBar.SetActive(false);

            // --- THANH DOCK NÚT BẤM Ở GÓC DƯỚI MÀN HÌNH ---
            GameObject bottomDock = CreatePanel(canvasGo.transform, "BottomControlDock", roundedSprite, new Color(0.06f, 0.09f, 0.14f, 0.90f));
            RectTransform dockRt = bottomDock.GetComponent<RectTransform>();
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, 22f);
            dockRt.sizeDelta = new Vector2(1150f, 72f);

            Outline dockOutline = bottomDock.AddComponent<Outline>();
            dockOutline.effectColor = new Color(0.83f, 0.65f, 0.28f, 0.45f);
            dockOutline.effectDistance = new Vector2(1.5f, -1.5f);

            HorizontalLayoutGroup hlg = bottomDock.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 10, 10);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Nhóm 1: Cắt lớp từng tầng
            Button btnOverview = CreateDockButton(bottomDock.transform, "Btn_Overview", "Toàn cảnh", 132f, roundedSprite, fallbackFont);
            Button btnFloor01 = CreateDockButton(bottomDock.transform, "Btn_Floor01", "Tầng 1", 108f, roundedSprite, fallbackFont);
            Button btnFloor02 = CreateDockButton(bottomDock.transform, "Btn_Floor02", "Tầng 2", 108f, roundedSprite, fallbackFont);
            Button btnFloor03 = CreateDockButton(bottomDock.transform, "Btn_Floor03", "Tầng 3", 108f, roundedSprite, fallbackFont);

            CreateDivider(bottomDock.transform);

            // Nhóm 2: Nhân vật Chủ nhà (Góc nhìn 3 & Góc nhìn 1)
            Button btnThirdPerson = CreateDockButton(bottomDock.transform, "Btn_ThirdPerson", "Góc nhìn 3 (TPS)", 196f, roundedSprite, fallbackFont);
            Button btnFirstPerson = CreateDockButton(bottomDock.transform, "Btn_FirstPerson", "Góc nhìn 1 (FPS)", 196f, roundedSprite, fallbackFont);

            CreateDivider(bottomDock.transform);

            // Nhóm 3: Nhìn xuyên tường
            Button btnXRay = CreateDockButton(bottomDock.transform, "Btn_XRay", "Xuyên tường", 156f, roundedSprite, fallbackFont);

            // Nối toàn bộ tham chiếu vào VillaCameraHUD
            hud.WireReferences(
                camCtrl,
                btnOverview,
                btnFloor01,
                btnFloor02,
                btnFloor03,
                btnThirdPerson,
                btnFirstPerson,
                btnXRay,
                statusText,
                crosshair,
                promptBar,
                promptText
            );

            EditorUtility.SetDirty(hud);
        }

        private static GameObject CreatePanel(Transform parent, string name, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private static Button CreateDockButton(Transform parent, string name, string label, float width, Sprite sprite, Font font)
        {
            GameObject go = CreatePanel(parent, name, sprite, new Color(0.12f, 0.16f, 0.23f, 0.92f));
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;

            Text txt = CreateLabel(go.transform, "Label", label, font, 18, new Color(0.92f, 0.94f, 0.97f, 1f));
            RectTransform rt = txt.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 2f);
            rt.offsetMax = new Vector2(-8f, -2f);

            return btn;
        }

        private static void CreateDivider(Transform parent)
        {
            GameObject div = new GameObject("Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            div.transform.SetParent(parent, false);
            div.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.22f);
            LayoutElement le = div.AddComponent<LayoutElement>();
            le.preferredWidth = 2f;
            le.minWidth = 2f;
        }

        private static Text CreateLabel(Transform parent, string name, string content, Font font, int fontSize, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            return txt;
        }

        private static GameObject FindChild(Transform root, string childName)
        {
            Transform t = root.Find(childName);
            return t != null ? t.gameObject : null;
        }

        private static Material EnsureXRayTemplateMaterial()
        {
            const string folder = "Assets/Materials/Villa";
            const string path = "Assets/Materials/Villa/Mat_XRay_ExteriorTemplate.mat";

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Materials", "Villa");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(lit != null ? lit : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (lit != null)
            {
                mat.shader = lit;
            }

            Color c = new Color(0.96f, 0.95f, 0.92f, 0.15f);
            mat.SetColor("_BaseColor", c);
            mat.SetColor("_Color", c);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }
    }
}
