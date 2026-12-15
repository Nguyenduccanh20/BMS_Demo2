using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Bộ tạo hình nhân vật Chủ nhà (Homeowner) dùng chung cho cả Editor và Runtime.
    /// Đảm bảo dù người dùng bấm Play ngay lập tức mà chưa chạy menu Editor, nhân vật Chủ nhà vẫn tự xuất hiện
    /// ngoài đường trước cổng (Z = -19.2m) với đầy đủ hình khối, vật liệu URP, hoạt ảnh bước đi và điều khiển Góc nhìn 1 & 3.
    /// </summary>
    public static class HomeownerCharacterFactory
    {
        public const string CharacterObjectName = "Homeowner_Character";
        public static readonly Vector3 DefaultStreetSpawn = new Vector3(0f, -0.04f, -19.2f);
        public const float DefaultStreetYaw = 0f;

        public struct CharacterMaterialSet
        {
            public Material Skin;
            public Material Hair;
            public Material Jacket;
            public Material JacketDark;
            public Material Shirt;
            public Material Trousers;
            public Material Shoes;
            public Material GoldAccent;
            public Material DarkDetail;
        }

        /// <summary>
        /// Tạo nhanh nhân vật Chủ nhà hoàn chỉnh ngay khi chạy Runtime.
        /// </summary>
        public static HomeownerCharacterController CreateRuntimeHomeowner()
        {
            CharacterMaterialSet mats = CreateRuntimeMaterials();
            return BuildHomeownerGameObject(mats, DefaultStreetSpawn, DefaultStreetYaw);
        }

        /// <summary>
        /// Dựng đầy đủ GameObject nhân vật Chủ nhà (cao 1.76m, tầm mắt 1.62m) từ bộ Material truyền vào.
        /// </summary>
        public static HomeownerCharacterController BuildHomeownerGameObject(
            CharacterMaterialSet mats,
            Vector3 spawnPosition,
            float spawnYaw)
        {
            GameObject root = new GameObject(CharacterObjectName);
            root.transform.position = spawnPosition;
            root.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);

            // CharacterController chuẩn cho người trưởng thành cao 1.76m, bước cầu thang/tam cấp mượt
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.76f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.stepOffset = 0.38f;
            cc.slopeLimit = 55f;
            cc.skinWidth = 0.04f;

            HomeownerCharacterAnimator animator = root.AddComponent<HomeownerCharacterAnimator>();
            HomeownerCharacterController controller = root.AddComponent<HomeownerCharacterController>();

            // Điểm neo Camera Góc nhìn 1 (tầm mắt 1.62m) và Tâm nhìn Góc nhìn 3 (1.48m)
            Transform eyeAnchor = CreateGroup(root.transform, "CameraEyeAnchor", new Vector3(0f, 1.62f, 0.06f));
            Transform lookTarget = CreateGroup(root.transform, "CameraLookTarget", new Vector3(0f, 1.48f, 0f));

            // Cây mô hình nhân vật Chủ nhà đơn giản, tinh gọn, lịch sự
            Transform visualRoot = CreateGroup(root.transform, "VisualRoot", Vector3.zero);
            Transform hipsPivot = CreateGroup(visualRoot, "Hips_Pivot", new Vector3(0f, 0.88f, 0f));

            // 1. Hông & Thắt lưng
            CreatePart(PrimitiveType.Cube, hipsPivot, "Pelvis", new Vector3(0f, -0.02f, 0f), new Vector3(0.34f, 0.14f, 0.20f), mats.Trousers);
            CreatePart(PrimitiveType.Cube, hipsPivot, "Belt_Band", new Vector3(0f, 0.045f, 0f), new Vector3(0.355f, 0.042f, 0.214f), mats.Shoes);
            CreatePart(PrimitiveType.Cube, hipsPivot, "Belt_Buckle", new Vector3(0f, 0.045f, 0.108f), new Vector3(0.056f, 0.046f, 0.016f), mats.GoldAccent);

            // 2. Thân trên (Áo vest smart-casual xanh navy + áo sơ mi trắng bên trong)
            Transform torsoPivot = CreateGroup(hipsPivot, "Torso_Pivot", new Vector3(0f, 0.05f, 0f));
            CreatePart(PrimitiveType.Cube, torsoPivot, "Jacket_Torso", new Vector3(0f, 0.24f, 0f), new Vector3(0.38f, 0.46f, 0.22f), mats.Jacket);
            CreatePart(PrimitiveType.Sphere, torsoPivot, "Chest_Rounding", new Vector3(0f, 0.34f, 0f), new Vector3(0.41f, 0.24f, 0.23f), mats.Jacket);
            CreatePart(PrimitiveType.Sphere, torsoPivot, "Shoulder_Left", new Vector3(-0.205f, 0.42f, 0f), new Vector3(0.135f, 0.135f, 0.15f), mats.Jacket);
            CreatePart(PrimitiveType.Sphere, torsoPivot, "Shoulder_Right", new Vector3(0.205f, 0.42f, 0f), new Vector3(0.135f, 0.135f, 0.15f), mats.Jacket);

            // Áo sơ mi trắng phía trước & cổ áo
            CreatePart(PrimitiveType.Cube, torsoPivot, "Shirt_Front", new Vector3(0f, 0.28f, 0.104f), new Vector3(0.11f, 0.34f, 0.025f), mats.Shirt);
            CreatePart(PrimitiveType.Cylinder, torsoPivot, "Shirt_Collar", new Vector3(0f, 0.475f, 0f), new Vector3(0.135f, 0.032f, 0.135f), mats.Shirt);

            // Ve áo vest & khuy áo (phân biệt rõ mặt trước/sau khi ở góc nhìn thứ 3)
            Transform lapelL = CreatePart(PrimitiveType.Cube, torsoPivot, "Jacket_Lapel_L", new Vector3(-0.075f, 0.33f, 0.112f), new Vector3(0.055f, 0.22f, 0.018f), mats.JacketDark);
            lapelL.localRotation = Quaternion.Euler(0f, 0f, -12f);
            Transform lapelR = CreatePart(PrimitiveType.Cube, torsoPivot, "Jacket_Lapel_R", new Vector3(0.075f, 0.33f, 0.112f), new Vector3(0.055f, 0.22f, 0.018f), mats.JacketDark);
            lapelR.localRotation = Quaternion.Euler(0f, 0f, 12f);
            CreatePart(PrimitiveType.Sphere, torsoPivot, "Jacket_Button_Top", new Vector3(0f, 0.19f, 0.116f), new Vector3(0.024f, 0.024f, 0.014f), mats.JacketDark);
            CreatePart(PrimitiveType.Sphere, torsoPivot, "Jacket_Button_Bottom", new Vector3(0f, 0.11f, 0.116f), new Vector3(0.024f, 0.024f, 0.014f), mats.JacketDark);

            // 3. Cổ & Đầu
            Transform headPivot = CreateGroup(torsoPivot, "Head_Pivot", new Vector3(0f, 0.49f, 0f));
            CreatePart(PrimitiveType.Cylinder, headPivot, "Neck", new Vector3(0f, 0.045f, 0f), new Vector3(0.095f, 0.055f, 0.095f), mats.Skin);
            CreatePart(PrimitiveType.Sphere, headPivot, "Head_Base", new Vector3(0f, 0.20f, 0f), new Vector3(0.215f, 0.245f, 0.22f), mats.Skin);
            CreatePart(PrimitiveType.Sphere, headPivot, "Ear_Left", new Vector3(-0.105f, 0.195f, -0.005f), new Vector3(0.032f, 0.055f, 0.036f), mats.Skin);
            CreatePart(PrimitiveType.Sphere, headPivot, "Ear_Right", new Vector3(0.105f, 0.195f, -0.005f), new Vector3(0.032f, 0.055f, 0.036f), mats.Skin);

            // Mái tóc gọn gàng
            CreatePart(PrimitiveType.Sphere, headPivot, "Hair_Crown", new Vector3(0f, 0.255f, -0.018f), new Vector3(0.226f, 0.165f, 0.226f), mats.Hair);
            CreatePart(PrimitiveType.Sphere, headPivot, "Hair_Back", new Vector3(0f, 0.20f, -0.045f), new Vector3(0.214f, 0.17f, 0.165f), mats.Hair);
            CreatePart(PrimitiveType.Cube, headPivot, "Hair_Fringe", new Vector3(0f, 0.295f, 0.068f), new Vector3(0.17f, 0.052f, 0.07f), mats.Hair);

            // Nét mặt tối giản hướng +Z
            CreatePart(PrimitiveType.Sphere, headPivot, "Eye_Left", new Vector3(-0.042f, 0.205f, 0.098f), new Vector3(0.022f, 0.022f, 0.016f), mats.DarkDetail);
            CreatePart(PrimitiveType.Sphere, headPivot, "Eye_Right", new Vector3(0.042f, 0.205f, 0.098f), new Vector3(0.022f, 0.022f, 0.016f), mats.DarkDetail);
            CreatePart(PrimitiveType.Cube, headPivot, "Brow_Left", new Vector3(-0.042f, 0.232f, 0.100f), new Vector3(0.038f, 0.009f, 0.012f), mats.Hair);
            CreatePart(PrimitiveType.Cube, headPivot, "Brow_Right", new Vector3(0.042f, 0.232f, 0.100f), new Vector3(0.038f, 0.009f, 0.012f), mats.Hair);
            CreatePart(PrimitiveType.Sphere, headPivot, "Nose_Bridge", new Vector3(0f, 0.182f, 0.108f), new Vector3(0.022f, 0.032f, 0.022f), mats.Skin);

            // 4. Hai cánh tay (Pivot tại khớp vai)
            Transform leftArmPivot = CreateGroup(torsoPivot, "LeftArm_Pivot", new Vector3(-0.245f, 0.42f, 0f));
            BuildArm(leftArmPivot, isLeft: true, mats);

            Transform rightArmPivot = CreateGroup(torsoPivot, "RightArm_Pivot", new Vector3(0.245f, 0.42f, 0f));
            BuildArm(rightArmPivot, isLeft: false, mats);

            // 5. Hai chân & Giày da (Pivot tại khớp háng, đế giày chạm đúng Y = 0)
            Transform leftLegPivot = CreateGroup(hipsPivot, "LeftLeg_Pivot", new Vector3(-0.105f, -0.04f, 0f));
            BuildLeg(leftLegPivot, mats);

            Transform rightLegPivot = CreateGroup(hipsPivot, "RightLeg_Pivot", new Vector3(0.105f, -0.04f, 0f));
            BuildLeg(rightLegPivot, mats);

            // Nối toàn bộ khớp Rig vào Animator & Controller
            animator.WireRig(visualRoot, hipsPivot, torsoPivot, headPivot, leftArmPivot, rightArmPivot, leftLegPivot, rightLegPivot);
            controller.WireReferences(animator, visualRoot, eyeAnchor, lookTarget);
            controller.ConfigureStreetSpawn(spawnPosition, spawnYaw);

            return controller;
        }

        private static void BuildArm(Transform armPivot, bool isLeft, CharacterMaterialSet mats)
        {
            CreatePart(PrimitiveType.Capsule, armPivot, "Arm_Sleeve", new Vector3(0f, -0.23f, 0f), new Vector3(0.105f, 0.245f, 0.105f), mats.Jacket);
            CreatePart(PrimitiveType.Cylinder, armPivot, "Shirt_Cuff", new Vector3(0f, -0.455f, 0f), new Vector3(0.088f, 0.022f, 0.088f), mats.Shirt);

            if (isLeft)
            {
                CreatePart(PrimitiveType.Cylinder, armPivot, "WristWatch_Band", new Vector3(0f, -0.482f, 0f), new Vector3(0.082f, 0.012f, 0.082f), mats.Shoes);
                CreatePart(PrimitiveType.Cylinder, armPivot, "WristWatch_Dial", new Vector3(-0.040f, -0.482f, 0.012f), new Vector3(0.032f, 0.008f, 0.032f), mats.GoldAccent);
            }

            CreatePart(PrimitiveType.Sphere, armPivot, "Hand", new Vector3(0f, -0.525f, 0.006f), new Vector3(0.082f, 0.105f, 0.072f), mats.Skin);
        }

        private static void BuildLeg(Transform legPivot, CharacterMaterialSet mats)
        {
            CreatePart(PrimitiveType.Capsule, legPivot, "Leg_Trouser", new Vector3(0f, -0.38f, 0f), new Vector3(0.142f, 0.39f, 0.145f), mats.Trousers);
            CreatePart(PrimitiveType.Cube, legPivot, "Shoe_Base", new Vector3(0f, -0.795f, 0.025f), new Vector3(0.112f, 0.088f, 0.215f), mats.Shoes);
            CreatePart(PrimitiveType.Sphere, legPivot, "Shoe_Toe", new Vector3(0f, -0.802f, 0.128f), new Vector3(0.108f, 0.072f, 0.095f), mats.Shoes);
        }

        private static CharacterMaterialSet CreateRuntimeMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            return new CharacterMaterialSet
            {
                Skin = CreateMat(lit, "Mat_Homeowner_Skin_RT", Hex("#E8BE9E"), 0.0f, 0.28f),
                Hair = CreateMat(lit, "Mat_Homeowner_Hair_RT", Hex("#2C221E"), 0.0f, 0.22f),
                Jacket = CreateMat(lit, "Mat_Homeowner_JacketNavy_RT", Hex("#243447"), 0.02f, 0.20f),
                JacketDark = CreateMat(lit, "Mat_Homeowner_JacketLapel_RT", Hex("#1A2636"), 0.05f, 0.28f),
                Shirt = CreateMat(lit, "Mat_Homeowner_ShirtWhite_RT", Hex("#F5F6F8"), 0.0f, 0.18f),
                Trousers = CreateMat(lit, "Mat_Homeowner_TrousersKhaki_RT", Hex("#A9967E"), 0.0f, 0.16f),
                Shoes = CreateMat(lit, "Mat_Homeowner_ShoesLeather_RT", Hex("#2E1D15"), 0.08f, 0.52f),
                GoldAccent = CreateMat(lit, "Mat_Homeowner_GoldAccent_RT", Hex("#D4AF37"), 0.88f, 0.78f),
                DarkDetail = CreateMat(lit, "Mat_Homeowner_EyeDetail_RT", Hex("#16191F"), 0.05f, 0.65f)
            };
        }

        private static Material CreateMat(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            Material mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static Transform CreateGroup(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static Transform CreatePart(PrimitiveType primitive, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            return go.transform;
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
