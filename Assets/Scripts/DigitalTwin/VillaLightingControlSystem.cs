using System;
using System.Collections.Generic;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Hệ thống điều khiển toàn bộ đèn 3 tầng biệt thự bằng các công tắc tường ON/OFF 3D:
    /// 1. Cạnh cửa chính bên trong đại sảnh: Cụm 3 công tắc (Đèn ngoài T1 / Đèn chùm / Tổng đèn trong T1).
    /// 2. Bên trong và cạnh cửa ra vào từng phòng:
    ///    - Tầng 1: Bếp & Phòng ăn, Gara ô tô.
    ///    - Tầng 2: Phòng ngủ Master, Phòng ngủ 2.
    ///    - Tầng 3: Phòng thờ, Phòng làm việc, Phòng giải trí.
    /// 3. Đèn giữa các tầng đặt ngay vị trí cầu thang đi lên (đồng bộ 2 chiều dưới chân & trên đầu cầu thang):
    ///    - Cầu thang & hành lang Tầng 1 -> Tầng 2 (chân thang T1 & đầu thang T2).
    ///    - Cầu thang & sảnh Tầng 2 -> Tầng 3 (chân thang T2 & đầu thang T3).
    /// </summary>
    public class VillaLightingControlSystem : MonoBehaviour
    {
        public const string PanelGroupName = "Lobby_LightingSwitchPanel_3Gang";
        public const string SwitchExteriorName = "WallSwitch_F1_ExteriorLights";
        public const string SwitchChandelierName = "WallSwitch_Lobby_Chandelier";
        public const string SwitchInteriorName = "WallSwitch_F1_InteriorLights";

        public const string RoomSwitchesF1Group = "Floor01_RoomAndStair_Switches";
        public const string RoomSwitchesF2Group = "Floor02_RoomAndStair_Switches";
        public const string RoomSwitchesF3Group = "Floor03_RoomAndStair_Switches";

        [Header("References")]
        [SerializeField] private Transform villaRoot;

        // Trạng thái từng mạch đèn (mặc định đang BẬT khi vào nhà)
        private bool _exteriorF1On = true;
        private bool _chandelierOn = true;
        private bool _livingF1On = true;
        private bool _kitchenDiningOn = true;
        private bool _garageOn = true;
        private bool _stairF1F2On = true;
        private bool _exteriorF2On = true;
        private bool _masterBedroomOn = true;
        private bool _bedroom2On = true;
        private bool _stairF2F3On = true;
        private bool _exteriorF3On = true;
        private bool _worshipRoomOn = true;
        private bool _studyRoomOn = true;
        private bool _entertainmentRoomOn = true;

        // Các mạch điều khiển Light + Emissive độc lập
        private readonly LightCircuit _exteriorF1Circuit = new LightCircuit();
        private readonly LightCircuit _chandelierCircuit = new LightCircuit();
        private readonly LightCircuit _livingF1Circuit = new LightCircuit();
        private readonly LightCircuit _kitchenDiningCircuit = new LightCircuit();
        private readonly LightCircuit _garageCircuit = new LightCircuit();
        private readonly LightCircuit _stairF1F2Circuit = new LightCircuit();
        private readonly LightCircuit _exteriorF2Circuit = new LightCircuit();
        private readonly LightCircuit _masterBedroomCircuit = new LightCircuit();
        private readonly LightCircuit _bedroom2Circuit = new LightCircuit();
        private readonly LightCircuit _stairF2F3Circuit = new LightCircuit();
        private readonly LightCircuit _exteriorF3Circuit = new LightCircuit();
        private readonly LightCircuit _worshipRoomCircuit = new LightCircuit();
        private readonly LightCircuit _studyRoomCircuit = new LightCircuit();
        private readonly LightCircuit _entertainmentRoomCircuit = new LightCircuit();

        // Các công tắc đã liên kết
        private SmartWallSwitch _swExteriorF1;
        private SmartWallSwitch _swChandelier;
        private SmartWallSwitch _swLivingRoom;
        private SmartWallSwitch _swKitchenDining;
        private SmartWallSwitch _swGarage;
        private SmartWallSwitch _swStair12Mid;
        private SmartWallSwitch _swExteriorF2;
        private SmartWallSwitch _swMasterBedroom;
        private SmartWallSwitch _swBedroom2;
        private SmartWallSwitch _swStair23Mid;
        private SmartWallSwitch _swExteriorF3;
        private SmartWallSwitch _swWorshipRoom;
        private SmartWallSwitch _swStudyRoom;
        private SmartWallSwitch _swEntertainmentRoom;

        private bool _circuitsInitialized;

        public bool IsExteriorF1LightsOn => _exteriorF1On;
        public bool IsChandelierOn => _chandelierOn;
        public bool IsLivingRoomLightsOn => _livingF1On;

        private sealed class EmissiveSlot
        {
            public Material RuntimeMat;
            public Color OriginalBaseColor;
            public Color OriginalEmissionColor;
            public bool HadEmission;
        }

        private sealed class LightCircuit
        {
            public readonly List<Light> Lights = new List<Light>();
            public readonly List<EmissiveSlot> EmissiveSlots = new List<EmissiveSlot>();

            public void ClearAndDispose()
            {
                Lights.Clear();
                for (int i = 0; i < EmissiveSlots.Count; i++)
                {
                    if (EmissiveSlots[i].RuntimeMat != null)
                    {
                        Destroy(EmissiveSlots[i].RuntimeMat);
                    }
                }
                EmissiveSlots.Clear();
            }

            public void CollectFrom(Transform root, bool includeAllEmissives)
            {
                if (root == null) return;

                Light[] foundLights = root.GetComponentsInChildren<Light>(includeInactive: true);
                for (int i = 0; i < foundLights.Length; i++)
                {
                    if (foundLights[i] != null && !Lights.Contains(foundLights[i]))
                    {
                        Lights.Add(foundLights[i]);
                    }
                }

                if (!Application.isPlaying) return;

                MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
                var clonedMap = new Dictionary<Material, EmissiveSlot>();

                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null) continue;

                    Material[] sharedMats = mr.sharedMaterials;
                    if (sharedMats == null || sharedMats.Length == 0) continue;

                    bool modified = false;
                    Material[] updated = new Material[sharedMats.Length];

                    for (int m = 0; m < sharedMats.Length; m++)
                    {
                        Material src = sharedMats[m];
                        if (src == null)
                        {
                            updated[m] = null;
                            continue;
                        }

                        if (!IsLightFixtureEmissive(src, mr.name, includeAllEmissives))
                        {
                            updated[m] = src;
                            continue;
                        }

                        if (!clonedMap.TryGetValue(src, out EmissiveSlot slot))
                        {
                            Material clone = new Material(src) { name = src.name + "_CircuitRT" };
                            Color origBase = clone.HasProperty("_BaseColor")
                                ? clone.GetColor("_BaseColor")
                                : (clone.HasProperty("_Color") ? clone.GetColor("_Color") : Color.white);
                            Color origEmis = clone.HasProperty("_EmissionColor")
                                ? clone.GetColor("_EmissionColor")
                                : Color.black;

                            slot = new EmissiveSlot
                            {
                                RuntimeMat = clone,
                                OriginalBaseColor = origBase,
                                OriginalEmissionColor = origEmis,
                                HadEmission = clone.IsKeywordEnabled("_EMISSION") || origEmis.maxColorComponent > 0.01f
                            };
                            clonedMap[src] = slot;
                            EmissiveSlots.Add(slot);
                        }

                        updated[m] = slot.RuntimeMat;
                        modified = true;
                    }

                    if (modified)
                    {
                        mr.sharedMaterials = updated;
                    }
                }
            }

            public void ApplyState(bool isOn)
            {
                for (int i = 0; i < Lights.Count; i++)
                {
                    if (Lights[i] != null) Lights[i].enabled = isOn;
                }

                Color unlitBulbColor = new Color(0.58f, 0.56f, 0.52f, 1f);
                for (int i = 0; i < EmissiveSlots.Count; i++)
                {
                    EmissiveSlot slot = EmissiveSlots[i];
                    if (slot.RuntimeMat == null) continue;

                    if (isOn)
                    {
                        if (slot.RuntimeMat.HasProperty("_BaseColor")) slot.RuntimeMat.SetColor("_BaseColor", slot.OriginalBaseColor);
                        if (slot.RuntimeMat.HasProperty("_Color")) slot.RuntimeMat.SetColor("_Color", slot.OriginalBaseColor);
                        if (slot.HadEmission)
                        {
                            slot.RuntimeMat.EnableKeyword("_EMISSION");
                            if (slot.RuntimeMat.HasProperty("_EmissionColor")) slot.RuntimeMat.SetColor("_EmissionColor", slot.OriginalEmissionColor);
                        }
                    }
                    else
                    {
                        if (slot.RuntimeMat.HasProperty("_BaseColor")) slot.RuntimeMat.SetColor("_BaseColor", unlitBulbColor);
                        if (slot.RuntimeMat.HasProperty("_Color")) slot.RuntimeMat.SetColor("_Color", unlitBulbColor);
                        slot.RuntimeMat.DisableKeyword("_EMISSION");
                        if (slot.RuntimeMat.HasProperty("_EmissionColor")) slot.RuntimeMat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            private static bool IsLightFixtureEmissive(Material mat, string objName, bool includeAllEmissives)
            {
                if (mat.IsKeywordEnabled("_EMISSION")) return true;
                if (mat.HasProperty("_EmissionColor") && mat.GetColor("_EmissionColor").maxColorComponent > 0.05f) return true;

                string mName = mat.name;
                if (mName.Contains("LightWarm") || mName.Contains("Emissive") || mName.Contains("Bulb")) return true;
                if (includeAllEmissives && (mName.Contains("Crystal") || objName.Contains("Bulb") || objName.Contains("LampGlass") || objName.Contains("LanternFrame") || objName.Contains("Diffuser")))
                {
                    return true;
                }
                return false;
            }
        }

        private void Awake()
        {
            AutoResolveVilla();
            EnsureAllSwitchesAndStairLightsBuilt(villaRoot, forceRebuild: false);
            BindAllSwitches();
            InitializeCircuits();
            ApplyAllStates();
        }

        private void OnDestroy()
        {
            _exteriorF1Circuit.ClearAndDispose();
            _chandelierCircuit.ClearAndDispose();
            _livingF1Circuit.ClearAndDispose();
            _kitchenDiningCircuit.ClearAndDispose();
            _garageCircuit.ClearAndDispose();
            _stairF1F2Circuit.ClearAndDispose();
            _exteriorF2Circuit.ClearAndDispose();
            _masterBedroomCircuit.ClearAndDispose();
            _bedroom2Circuit.ClearAndDispose();
            _stairF2F3Circuit.ClearAndDispose();
            _exteriorF3Circuit.ClearAndDispose();
            _worshipRoomCircuit.ClearAndDispose();
            _studyRoomCircuit.ClearAndDispose();
            _entertainmentRoomCircuit.ClearAndDispose();
        }

        public void SetVillaRoot(Transform root)
        {
            villaRoot = root;
            EnsureAllSwitchesAndStairLightsBuilt(villaRoot, forceRebuild: false);
            BindAllSwitches();
        }

        #region Public Toggle API

        public void SetExteriorF1Lights(bool on)
        {
            EnsureCircuitsReady();
            _exteriorF1On = on;
            _exteriorF1Circuit.ApplyState(on);
            RefreshSwitch(_swExteriorF1, on);
        }

        public void SetChandelier(bool on)
        {
            EnsureCircuitsReady();
            _chandelierOn = on;
            _chandelierCircuit.ApplyState(on);
            RefreshSwitch(_swChandelier, on);
        }

        /// <summary>
        /// Công tắc Đèn Phòng khách (chỉ bật/tắt riêng đèn Phòng khách — độc lập hoàn toàn với Bếp/Ăn và Gara).
        /// </summary>
        public void SetLivingRoomLights(bool on)
        {
            EnsureCircuitsReady();
            _livingF1On = on;
            _livingF1Circuit.ApplyState(on);
            RefreshSwitch(_swLivingRoom, on);
        }

        public void SetKitchenDiningLights(bool on)
        {
            EnsureCircuitsReady();
            _kitchenDiningOn = on;
            _kitchenDiningCircuit.ApplyState(on);
            RefreshSwitch(_swKitchenDining, on);
        }

        public void SetGarageLights(bool on)
        {
            EnsureCircuitsReady();
            _garageOn = on;
            _garageCircuit.ApplyState(on);
            RefreshSwitch(_swGarage, on);
        }

        public void SetStairF1F2Lights(bool on)
        {
            EnsureCircuitsReady();
            _stairF1F2On = on;
            _stairF1F2Circuit.ApplyState(on);
            RefreshSwitch(_swStair12Mid, on);
        }

        public void SetExteriorF2Lights(bool on)
        {
            EnsureCircuitsReady();
            _exteriorF2On = on;
            _exteriorF2Circuit.ApplyState(on);
            RefreshSwitch(_swExteriorF2, on);
        }

        public void SetMasterBedroomLights(bool on)
        {
            EnsureCircuitsReady();
            _masterBedroomOn = on;
            _masterBedroomCircuit.ApplyState(on);
            RefreshSwitch(_swMasterBedroom, on);
        }

        public void SetBedroom2Lights(bool on)
        {
            EnsureCircuitsReady();
            _bedroom2On = on;
            _bedroom2Circuit.ApplyState(on);
            RefreshSwitch(_swBedroom2, on);
        }

        public void SetStairF2F3Lights(bool on)
        {
            EnsureCircuitsReady();
            _stairF2F3On = on;
            _stairF2F3Circuit.ApplyState(on);
            RefreshSwitch(_swStair23Mid, on);
        }

        public void SetExteriorF3Lights(bool on)
        {
            EnsureCircuitsReady();
            _exteriorF3On = on;
            _exteriorF3Circuit.ApplyState(on);
            RefreshSwitch(_swExteriorF3, on);
        }

        public void SetWorshipRoomLights(bool on)
        {
            EnsureCircuitsReady();
            _worshipRoomOn = on;
            _worshipRoomCircuit.ApplyState(on);
            RefreshSwitch(_swWorshipRoom, on);
        }

        public void SetStudyRoomLights(bool on)
        {
            EnsureCircuitsReady();
            _studyRoomOn = on;
            _studyRoomCircuit.ApplyState(on);
            RefreshSwitch(_swStudyRoom, on);
        }

        public void SetEntertainmentRoomLights(bool on)
        {
            EnsureCircuitsReady();
            _entertainmentRoomOn = on;
            _entertainmentRoomCircuit.ApplyState(on);
            RefreshSwitch(_swEntertainmentRoom, on);
        }

        private void EnsureCircuitsReady()
        {
            if (!_circuitsInitialized) InitializeCircuits();
        }

        private static void RefreshSwitch(SmartWallSwitch sw, bool on)
        {
            if (sw != null) sw.RefreshState(on);
        }

        #endregion

        #region Circuit Initialization & Switch Binding

        private void InitializeCircuits()
        {
            AutoResolveVilla();
            if (villaRoot == null) return;

            _exteriorF1Circuit.ClearAndDispose();
            _chandelierCircuit.ClearAndDispose();
            _livingF1Circuit.ClearAndDispose();
            _kitchenDiningCircuit.ClearAndDispose();
            _garageCircuit.ClearAndDispose();
            _stairF1F2Circuit.ClearAndDispose();
            _exteriorF2Circuit.ClearAndDispose();
            _masterBedroomCircuit.ClearAndDispose();
            _bedroom2Circuit.ClearAndDispose();
            _stairF2F3Circuit.ClearAndDispose();
            _exteriorF3Circuit.ClearAndDispose();
            _worshipRoomCircuit.ClearAndDispose();
            _studyRoomCircuit.ClearAndDispose();
            _entertainmentRoomCircuit.ClearAndDispose();

            // --- TẦNG 1 ---
            _exteriorF1Circuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/WallSconces"), true);
            _exteriorF1Circuit.CollectFrom(villaRoot.Find("Environment_Garden/Garden_LampPosts"), true);
            _exteriorF1Circuit.CollectFrom(villaRoot.Find("Environment_Garden/Perimeter_Fence/GatePillar_Left/GatePillarLamp"), true);
            _exteriorF1Circuit.CollectFrom(villaRoot.Find("Environment_Garden/Perimeter_Fence/GatePillar_Right/GatePillarLamp"), true);

            _chandelierCircuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/Chandelier_Lobby"), true);

            _livingF1Circuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/RoomLights/RoomLight_LivingRoom"), true);
            _kitchenDiningCircuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/RoomLights/RoomLight_Kitchen"), true);
            _kitchenDiningCircuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/RoomLights/RoomLight_Dining"), true);
            _garageCircuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/RoomLights/RoomLight_Garage"), true);

            // --- CẦU THANG & HÀNH LANG GIỮA TẦNG 1 -> TẦNG 2 ---
            _stairF1F2Circuit.CollectFrom(villaRoot.Find("Floor_01/Lighting/StairLights/StairLight_F1_F2"), true);
            _stairF1F2Circuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/RoomLights/RoomLight_F2_Gallery"), true);

            // --- PHÒNG & ĐÈN NGOÀI TẦNG 2 ---
            _exteriorF2Circuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/WallSconces"), true);
            _masterBedroomCircuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/RoomLights/RoomLight_MasterBedroom"), true);
            _bedroom2Circuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/RoomLights/RoomLight_Bedroom2"), true);

            // --- CẦU THANG & SẢNH GIỮA TẦNG 2 -> TẦNG 3 ---
            _stairF2F3Circuit.CollectFrom(villaRoot.Find("Floor_02/Lighting/StairLights/StairLight_F2_F3"), true);
            _stairF2F3Circuit.CollectFrom(villaRoot.Find("Floor_03/Lighting/StairLights/CorridorLight_F3_Stair"), true);

            // --- PHÒNG & ĐÈN NGOÀI TẦNG 3 (Bao gồm đèn cột ban công Tầng 3 + đèn diềm mái) ---
            _exteriorF3Circuit.CollectFrom(villaRoot.Find("Floor_03/Lighting/WallSconces"), true);
            _exteriorF3Circuit.CollectFrom(villaRoot.Find("Roof_System/Eaves_SoffitLights"), true);
            _worshipRoomCircuit.CollectFrom(villaRoot.Find("Floor_03/Lighting/RoomLights/RoomLight_WorshipRoom"), true);
            _studyRoomCircuit.CollectFrom(villaRoot.Find("Floor_03/Lighting/RoomLights/RoomLight_StudyRoom"), true);
            _entertainmentRoomCircuit.CollectFrom(villaRoot.Find("Floor_03/Lighting/RoomLights/RoomLight_EntertainmentRoom"), true);

            _circuitsInitialized = true;
        }

        private void ApplyAllStates()
        {
            _exteriorF1Circuit.ApplyState(_exteriorF1On);
            _chandelierCircuit.ApplyState(_chandelierOn);
            _livingF1Circuit.ApplyState(_livingF1On);
            _kitchenDiningCircuit.ApplyState(_kitchenDiningOn);
            _garageCircuit.ApplyState(_garageOn);
            _stairF1F2Circuit.ApplyState(_stairF1F2On);
            _exteriorF2Circuit.ApplyState(_exteriorF2On);
            _masterBedroomCircuit.ApplyState(_masterBedroomOn);
            _bedroom2Circuit.ApplyState(_bedroom2On);
            _stairF2F3Circuit.ApplyState(_stairF2F3On);
            _exteriorF3Circuit.ApplyState(_exteriorF3On);
            _worshipRoomCircuit.ApplyState(_worshipRoomOn);
            _studyRoomCircuit.ApplyState(_studyRoomOn);
            _entertainmentRoomCircuit.ApplyState(_entertainmentRoomOn);
        }

        private void BindAllSwitches()
        {
            if (villaRoot == null) return;

            Transform f1Int = villaRoot.Find("Floor_01/Interactive_Devices");
            Transform f2Int = villaRoot.Find("Floor_02/Interactive_Devices");
            Transform f3Int = villaRoot.Find("Floor_03/Interactive_Devices");

            // Cụm 3 nút đại sảnh cạnh cửa chính (Đèn ngoài T1 / Đèn chùm / Đèn Phòng khách)
            _swExteriorF1 = FindSwitch(f1Int, $"{PanelGroupName}/{SwitchExteriorName}");
            _swChandelier = FindSwitch(f1Int, $"{PanelGroupName}/{SwitchChandelierName}");
            _swLivingRoom = FindSwitch(f1Int, $"{PanelGroupName}/{SwitchInteriorName}");

            // Các phòng & công tắc giữa cầu thang Tầng 1->2
            _swKitchenDining = FindSwitch(f1Int, $"{RoomSwitchesF1Group}/WallSwitch_F1_KitchenDining");
            _swGarage = FindSwitch(f1Int, $"{RoomSwitchesF1Group}/WallSwitch_F1_Garage");
            _swStair12Mid = FindSwitch(f1Int, $"{RoomSwitchesF1Group}/WallSwitch_Stair12_MidLanding");

            // Các phòng, đèn ngoài & công tắc giữa cầu thang Tầng 2->3
            _swExteriorF2 = FindSwitch(f2Int, $"{RoomSwitchesF2Group}/WallSwitch_F2_ExteriorLights");
            _swMasterBedroom = FindSwitch(f2Int, $"{RoomSwitchesF2Group}/WallSwitch_F2_MasterBedroom");
            _swBedroom2 = FindSwitch(f2Int, $"{RoomSwitchesF2Group}/WallSwitch_F2_Bedroom2");
            _swStair23Mid = FindSwitch(f2Int, $"{RoomSwitchesF2Group}/WallSwitch_Stair23_MidLanding");

            // Đèn ngoài & 3 phòng Tầng 3
            _swExteriorF3 = FindSwitch(f3Int, $"{RoomSwitchesF3Group}/WallSwitch_F3_ExteriorLights");
            _swWorshipRoom = FindSwitch(f3Int, $"{RoomSwitchesF3Group}/WallSwitch_F3_WorshipRoom");
            _swStudyRoom = FindSwitch(f3Int, $"{RoomSwitchesF3Group}/WallSwitch_F3_StudyRoom");
            _swEntertainmentRoom = FindSwitch(f3Int, $"{RoomSwitchesF3Group}/WallSwitch_F3_EntertainmentRoom");

            Bind(_swExteriorF1, () => _exteriorF1On, () => SetExteriorF1Lights(!_exteriorF1On));
            Bind(_swChandelier, () => _chandelierOn, () => SetChandelier(!_chandelierOn));
            Bind(_swLivingRoom, () => _livingF1On, () => SetLivingRoomLights(!_livingF1On));
            Bind(_swKitchenDining, () => _kitchenDiningOn, () => SetKitchenDiningLights(!_kitchenDiningOn));
            Bind(_swGarage, () => _garageOn, () => SetGarageLights(!_garageOn));

            Bind(_swStair12Mid, () => _stairF1F2On, () => SetStairF1F2Lights(!_stairF1F2On));

            Bind(_swExteriorF2, () => _exteriorF2On, () => SetExteriorF2Lights(!_exteriorF2On));
            Bind(_swMasterBedroom, () => _masterBedroomOn, () => SetMasterBedroomLights(!_masterBedroomOn));
            Bind(_swBedroom2, () => _bedroom2On, () => SetBedroom2Lights(!_bedroom2On));

            Bind(_swStair23Mid, () => _stairF2F3On, () => SetStairF2F3Lights(!_stairF2F3On));

            Bind(_swExteriorF3, () => _exteriorF3On, () => SetExteriorF3Lights(!_exteriorF3On));
            Bind(_swWorshipRoom, () => _worshipRoomOn, () => SetWorshipRoomLights(!_worshipRoomOn));
            Bind(_swStudyRoom, () => _studyRoomOn, () => SetStudyRoomLights(!_studyRoomOn));
            Bind(_swEntertainmentRoom, () => _entertainmentRoomOn, () => SetEntertainmentRoomLights(!_entertainmentRoomOn));
        }

        private static void Bind(SmartWallSwitch sw, Func<bool> getter, Action toggle)
        {
            if (sw != null) sw.BindDevice(getter, toggle);
        }

        private static SmartWallSwitch FindSwitch(Transform root, string relPath)
        {
            if (root == null) return null;
            Transform t = root.Find(relPath);
            return t != null ? t.GetComponent<SmartWallSwitch>() : null;
        }

        #endregion

        #region Static Builder: All Switches & Stairwell Lights (Editor + Runtime)

        private struct SwitchMatPack
        {
            public Material Brass;
            public Material Plate;
            public Material Recess;
            public Material Paddle;
            public Material OnLed;
            public Material OffLed;
            public Material LampWarm;
            public Material Iron;
        }

        /// <summary>
        /// Dựng đầy đủ toàn bộ bảng công tắc ON/OFF cho 3 tầng + đèn chiếu nghỉ giữa các tầng.
        /// </summary>
        public static void EnsureAllSwitchesAndStairLightsBuilt(Transform villaRoot, bool forceRebuild = false)
        {
            if (villaRoot == null) return;

            SwitchMatPack mats = LoadSwitchMaterials(villaRoot);

            // 1. Bổ sung 3 cụm đèn chiếu sáng cầu thang giữa các tầng (chiếu nghỉ T1->T2, chiếu nghỉ T2->T3, sảnh thang T3)
            EnsureStairwellLights(villaRoot, mats, forceRebuild);

            // 2. Cụm 3 công tắc đại sảnh cạnh cửa chính (Đèn ngoài T1 / Đèn chùm / Đèn trong T1)
            EnsureLobbyLightingSwitchPanel(villaRoot, mats, forceRebuild);

            // 3. Công tắc phòng & chân cầu thang Tầng 1
            EnsureFloor01RoomAndStairSwitches(villaRoot, mats, forceRebuild);

            // 4. Công tắc phòng & cụm 2 nút cầu thang Tầng 2
            EnsureFloor02RoomAndStairSwitches(villaRoot, mats, forceRebuild);

            // 5. Công tắc đầu cầu thang & 3 phòng Tầng 3
            EnsureFloor03RoomAndStairSwitches(villaRoot, mats, forceRebuild);
        }

        private static void EnsureStairwellLights(Transform villaRoot, SwitchMatPack mats, bool forceRebuild)
        {
            // Đèn tường chiếu nghỉ giữa Tầng 1 và Tầng 2 (tường sau cầu thang Z = +5.37, X = 1.15, Y = 4.45)
            Transform f1Lighting = villaRoot.Find("Floor_01/Lighting");
            if (f1Lighting != null)
            {
                Transform stairLights = RecreateOrGetGroup(f1Lighting, "StairLights", forceRebuild);
                if (stairLights.Find("StairLight_F1_F2") == null)
                {
                    BuildStairWallLamp(stairLights, "StairLight_F1_F2", new Vector3(1.15f, 4.35f, 5.36f), Quaternion.Euler(0f, 180f, 0f), mats);
                }
            }

            // Đèn tường chiếu nghỉ giữa Tầng 2 và Tầng 3 (tường sau cầu thang Z = +5.37, X = 1.15, Y = 8.15)
            Transform f2Lighting = villaRoot.Find("Floor_02/Lighting");
            if (f2Lighting != null)
            {
                Transform stairLights = RecreateOrGetGroup(f2Lighting, "StairLights", forceRebuild);
                if (stairLights.Find("StairLight_F2_F3") == null)
                {
                    BuildStairWallLamp(stairLights, "StairLight_F2_F3", new Vector3(1.15f, 8.15f, 5.36f), Quaternion.Euler(0f, 180f, 0f), mats);
                }
            }

            // Đèn trần sảnh đầu cầu thang Tầng 3 (X = 1.15, Y = 12.16, Z = 1.60)
            Transform f3Lighting = villaRoot.Find("Floor_03/Lighting");
            if (f3Lighting != null)
            {
                Transform stairLights = RecreateOrGetGroup(f3Lighting, "StairLights", forceRebuild);
                if (stairLights.Find("CorridorLight_F3_Stair") == null)
                {
                    BuildCeilingLampFixture(stairLights, "CorridorLight_F3_Stair", new Vector3(1.15f, 12.16f, 1.60f), 0.46f, 4.4f, 8.5f, mats);
                }
            }
        }

        private static void EnsureLobbyLightingSwitchPanel(Transform villaRoot, SwitchMatPack mats, bool forceRebuild)
        {
            Transform interactive = villaRoot.Find("Floor_01/Interactive_Devices");
            if (interactive == null) return;

            Transform panel = interactive.Find(PanelGroupName);
            if (panel != null && forceRebuild)
            {
                DestroyObj(panel.gameObject);
                panel = null;
            }
            if (panel != null) return;

            // Tường trong mặt tiền bên trái cửa chính (X = -1.60 -> -1.20, tâm X = -1.40, Z = -5.37 hướng +Z vào đại sảnh)
            Transform panelTr = CreateGroup(interactive, PanelGroupName, new Vector3(-1.40f, 1.84f, -5.37f), Quaternion.identity);

            BuildMultiGangBackingPlate(panelTr, gangCount: 3, mats);

            BuildCompactGangSwitch(panelTr, SwitchExteriorName, new Vector3(-0.114f, -0.006f, 0.019f), "NGOAI T1", "Đèn ngoài Tầng 1", mats);
            BuildCompactGangSwitch(panelTr, SwitchChandelierName, new Vector3(0.000f, -0.006f, 0.019f), "DEN CHUM", "Đèn chùm đại sảnh", mats);
            BuildCompactGangSwitch(panelTr, SwitchInteriorName, new Vector3(+0.114f, -0.006f, 0.019f), "P. KHACH", "Đèn Phòng khách", mats);
        }

        private static void EnsureFloor01RoomAndStairSwitches(Transform villaRoot, SwitchMatPack mats, bool forceRebuild)
        {
            Transform interactive = villaRoot.Find("Floor_01/Interactive_Devices");
            if (interactive == null) return;

            Transform group = RecreateOrGetGroup(interactive, RoomSwitchesF1Group, forceRebuild);

            // 1. Bên trong cửa vòm Phòng Bếp & Ăn: mặt tường trong Partition_LivingKitchen (Z = +1.58 hướng +Z, X = -3.75 cạnh cửa -4.17)
            if (group.Find("WallSwitch_F1_KitchenDining") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F1_KitchenDining", new Vector3(-3.75f, 1.84f, 1.58f), Quaternion.identity, "BEP & AN", "Đèn Bếp & Phòng ăn", mats);
            }

            // 2. Bên trong cửa vào Gara ô tô: mặt trong Partition_GarageWall (X = +2.88 hướng +X, Z = +1.15 cạnh cửa +0.78, cao 1.24m trên nền gara 0.10m)
            if (group.Find("WallSwitch_F1_Garage") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F1_Garage", new Vector3(2.88f, 1.34f, 1.15f), Quaternion.Euler(0f, 90f, 0f), "GARA", "Đèn Gara ô tô", mats);
            }

            // 3. Công tắc đèn cầu thang Tầng 1-2 đặt ở GIỮA CẦU THANG (chiếu nghỉ Y = 2.70m, Z = 4.55m),
            // áp sát mặt tường bên Partition_GarageWall (X = +2.72 hướng -X) — VUÔNG GÓC 90° với bóng đèn StairLight_F1_F2 trên tường sau (Z = +5.36)!
            if (group.Find("WallSwitch_Stair12_MidLanding") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_Stair12_MidLanding", new Vector3(2.72f, 3.94f, 4.55f), Quaternion.Euler(0f, -90f, 0f), "THANG 1-2", "Đèn cầu thang Tầng 1-2", mats);
            }
        }

        private static void EnsureFloor02RoomAndStairSwitches(Transform villaRoot, SwitchMatPack mats, bool forceRebuild)
        {
            Transform interactive = villaRoot.Find("Floor_02/Interactive_Devices");
            if (interactive == null) return;

            Transform group = RecreateOrGetGroup(interactive, RoomSwitchesF2Group, forceRebuild);

            // 1. Công tắc ON/OFF phía trong Tầng 2 để tắt đèn bên ngoài Tầng 2 (mặt hành lang Partition_MasterWall: X = -2.72 hướng +X)
            if (group.Find("WallSwitch_F2_ExteriorLights") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F2_ExteriorLights", new Vector3(-2.72f, 6.04f, 0.15f), Quaternion.Euler(0f, 90f, 0f), "NGOAI T2", "Đèn ngoài Tầng 2", mats);
            }

            // 2. Bên trong cửa Phòng ngủ Master: mặt trong Partition_MasterWall (X = -2.88 hướng -X, Z = +0.15 cạnh cửa +0.53)
            if (group.Find("WallSwitch_F2_MasterBedroom") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F2_MasterBedroom", new Vector3(-2.88f, 6.04f, 0.15f), Quaternion.Euler(0f, -90f, 0f), "MASTER", "Đèn Phòng ngủ Master", mats);
            }

            // 3. Bên trong cửa Phòng ngủ 2: mặt trong Partition_Bedroom2Wall (X = +2.88 hướng +X, Z = +0.15 cạnh cửa +0.53)
            if (group.Find("WallSwitch_F2_Bedroom2") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F2_Bedroom2", new Vector3(2.88f, 6.04f, 0.15f), Quaternion.Euler(0f, 90f, 0f), "NGU 2", "Đèn Phòng ngủ 2", mats);
            }

            // 4. Công tắc đèn cầu thang Tầng 2-3 đặt ở GIỮA CẦU THANG (chiếu nghỉ Y = 6.70m, Z = 4.55m),
            // áp sát mặt tường bên Partition_Bedroom2Wall (X = +2.72 hướng -X) — VUÔNG GÓC 90° với bóng đèn StairLight_F2_F3 trên tường sau (Z = +5.36)!
            if (group.Find("WallSwitch_Stair23_MidLanding") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_Stair23_MidLanding", new Vector3(2.72f, 7.94f, 4.55f), Quaternion.Euler(0f, -90f, 0f), "THANG 2-3", "Đèn cầu thang Tầng 2-3", mats);
            }
        }

        private static void EnsureFloor03RoomAndStairSwitches(Transform villaRoot, SwitchMatPack mats, bool forceRebuild)
        {
            Transform interactive = villaRoot.Find("Floor_03/Interactive_Devices");
            if (interactive == null) return;

            Transform group = RecreateOrGetGroup(interactive, RoomSwitchesF3Group, forceRebuild);

            // 1. Công tắc ON/OFF phía trong Tầng 3 (bên trong Phòng thờ, ngay cạnh cửa ra ban công) để tắt đèn bên ngoài Tầng 3 & diềm mái:
            // Áp sát mặt trong tường mặt tiền (Z = -5.37 hướng +Z vào Phòng thờ, trụ tường giữa vòm 2 & vòm 3 tại X = +1.20)
            if (group.Find("WallSwitch_F3_ExteriorLights") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F3_ExteriorLights", new Vector3(1.20f, 9.84f, -5.37f), Quaternion.identity, "NGOAI T3", "Đèn ngoài Tầng 3", mats);
            }

            // 2. Bên trong cửa Phòng thờ: mặt trong Partition_WorshipRear (Z = +0.52 hướng -Z, X = +1.45 cạnh cửa +1.00)
            if (group.Find("WallSwitch_F3_WorshipRoom") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F3_WorshipRoom", new Vector3(1.45f, 9.84f, 0.52f), Quaternion.Euler(0f, 180f, 0f), "PHONG THO", "Đèn Phòng thờ", mats);
            }

            // 3. Bên trong cửa Phòng làm việc: mặt trong Partition_StudyWall (X = -4.18 hướng -X, Z = +3.00 cạnh cửa +2.63, tránh kệ sách ở Z <= +2.0)
            if (group.Find("WallSwitch_F3_StudyRoom") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F3_StudyRoom", new Vector3(-4.18f, 9.84f, 3.00f), Quaternion.Euler(0f, -90f, 0f), "LAM VIEC", "Đèn Phòng làm việc", mats);
            }

            // 4. Bên trong cửa Phòng giải trí: mặt trong Partition_EntertainmentWall (X = +4.18 hướng +X, Z = +3.00 cạnh cửa +2.63)
            if (group.Find("WallSwitch_F3_EntertainmentRoom") == null)
            {
                BuildSingleRoomSwitch(group, "WallSwitch_F3_EntertainmentRoom", new Vector3(4.18f, 9.84f, 3.00f), Quaternion.Euler(0f, 90f, 0f), "GIAI TRI", "Đèn Phòng giải trí", mats);
            }
        }

        private static void BuildSingleRoomSwitch(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            string headerTag,
            string deviceLabel,
            SwitchMatPack mats)
        {
            Transform holder = CreateGroup(parent, name, localPos, localRot);
            BuildMultiGangBackingPlate(holder, gangCount: 1, mats);
            BuildCompactGangSwitchOnExisting(holder, headerTag, deviceLabel, mats);
        }

        private static void BuildMultiGangBackingPlate(Transform panelTr, int gangCount, SwitchMatPack mats)
        {
            float width = gangCount == 1 ? 0.140f : (gangCount == 2 ? 0.258f : 0.378f);
            CreateVisualBox(panelTr, "Panel_BackPlate", new Vector3(0f, 0.008f, 0.007f), new Vector3(width, 0.246f, 0.014f), mats.Plate);
            CreateVisualBox(panelTr, "Panel_OuterBrassTrim", new Vector3(0f, 0.008f, 0.015f), new Vector3(width - 0.012f, 0.234f, 0.004f), mats.Brass);
            CreateVisualBox(panelTr, "Panel_InnerSurface", new Vector3(0f, 0.008f, 0.017f), new Vector3(width - 0.024f, 0.222f, 0.004f), mats.Plate);
        }

        private static void BuildCompactGangSwitch(
            Transform panel,
            string name,
            Vector3 localPos,
            string headerTag,
            string deviceLabel,
            SwitchMatPack mats)
        {
            Transform swTr = CreateGroup(panel, name, localPos, Quaternion.identity);
            BuildCompactGangSwitchVisuals(swTr, headerTag, deviceLabel, mats, Vector3.zero);
        }

        private static void BuildCompactGangSwitchOnExisting(
            Transform holder,
            string headerTag,
            string deviceLabel,
            SwitchMatPack mats)
        {
            BuildCompactGangSwitchVisuals(holder, headerTag, deviceLabel, mats, new Vector3(0f, -0.006f, 0.019f));
        }

        private static void BuildCompactGangSwitchVisuals(
            Transform swTr,
            string headerTag,
            string deviceLabel,
            SwitchMatPack mats,
            Vector3 offset)
        {
            BoxCollider col = swTr.gameObject.AddComponent<BoxCollider>();
            col.center = offset + new Vector3(0f, 0.008f, 0.014f);
            col.size = new Vector3(0.106f, 0.210f, 0.036f);

            CreatePlateText(swTr, "Header_Tag", headerTag, offset + new Vector3(0f, 0.098f, 0.004f), new Color(0.14f, 0.17f, 0.22f, 1f), 0.0042f);
            CreateVisualBox(swTr, "Bezel", offset + new Vector3(0f, -0.002f, 0.003f), new Vector3(0.096f, 0.168f, 0.005f), mats.Brass);
            CreateVisualBox(swTr, "Recess", offset + new Vector3(0f, -0.002f, 0.006f), new Vector3(0.086f, 0.158f, 0.005f), mats.Recess);

            GameObject onLed = CreateVisualBox(swTr, "LED_ON", offset + new Vector3(0f, 0.062f, 0.011f), new Vector3(0.056f, 0.011f, 0.006f), mats.OnLed);
            GameObject offLed = CreateVisualBox(swTr, "LED_OFF", offset + new Vector3(0f, -0.066f, 0.011f), new Vector3(0.056f, 0.011f, 0.006f), mats.OffLed);

            Transform rockerTr = CreateGroup(swTr, "Rocker_Pivot", offset + new Vector3(0f, -0.002f, 0.010f), Quaternion.identity);
            CreateVisualBox(rockerTr, "Rocker_Paddle", new Vector3(0f, 0f, 0.010f), new Vector3(0.058f, 0.102f, 0.017f), mats.Paddle);
            CreateVisualBox(rockerTr, "Rocker_Groove", new Vector3(0f, 0f, 0.0195f), new Vector3(0.048f, 0.0035f, 0.004f), mats.Recess);

            CreatePlateText(rockerTr, "Label_ON", "ON", new Vector3(0f, 0.028f, 0.0205f), Hex("#0F9D58"), 0.0050f);
            CreatePlateText(rockerTr, "Label_OFF", "OFF", new Vector3(0f, -0.028f, 0.0205f), Hex("#DC3545"), 0.0050f);

            SmartWallSwitch sw = swTr.gameObject.AddComponent<SmartWallSwitch>();
            sw.WireRockerOnOffVisuals(
                label: deviceLabel,
                openVerb: "Bật",
                closeVerb: "Tắt",
                rocker: rockerTr,
                onLed: onLed.GetComponent<MeshRenderer>(),
                offLed: offLed.GetComponent<MeshRenderer>(),
                radius: 2.55f);
        }

        private static void BuildStairWallLamp(Transform parent, string name, Vector3 localPos, Quaternion localRot, SwitchMatPack mats)
        {
            Transform lamp = CreateGroup(parent, name, localPos, localRot);
            CreateVisualBox(lamp, "Backplate", new Vector3(0f, 0f, 0.02f), new Vector3(0.14f, 0.24f, 0.04f), mats.Iron);
            CreateVisualBox(lamp, "Arm", new Vector3(0f, -0.02f, 0.09f), new Vector3(0.05f, 0.05f, 0.12f), mats.Brass);
            CreateVisualBox(lamp, "LampGlass", new Vector3(0f, 0.06f, 0.16f), new Vector3(0.16f, 0.24f, 0.16f), mats.LampWarm);
            CreateVisualBox(lamp, "LampCap", new Vector3(0f, 0.20f, 0.16f), new Vector3(0.20f, 0.05f, 0.20f), mats.Iron);

            AddWarmPointLight(lamp, "Light_Stair", new Vector3(0f, 0.06f, 0.24f), 4.2f, 8.5f);
        }

        private static void BuildCeilingLampFixture(Transform parent, string name, Vector3 localPos, float diameter, float intensity, float range, SwitchMatPack mats)
        {
            Transform lamp = CreateGroup(parent, name, localPos, Quaternion.identity);
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "CeilingRim";
            rim.transform.SetParent(lamp, false);
            rim.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            rim.transform.localScale = new Vector3(diameter, 0.025f, diameter);
            DestroyCollider(rim);
            rim.GetComponent<MeshRenderer>().sharedMaterial = mats.Brass;

            GameObject diffuser = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            diffuser.name = "Diffuser";
            diffuser.transform.SetParent(lamp, false);
            diffuser.transform.localPosition = new Vector3(0f, -0.045f, 0f);
            diffuser.transform.localScale = new Vector3(diameter * 0.86f, 0.022f, diameter * 0.86f);
            DestroyCollider(diffuser);
            diffuser.GetComponent<MeshRenderer>().sharedMaterial = mats.LampWarm;

            AddWarmPointLight(lamp, "Light_Ceiling", new Vector3(0f, -0.22f, 0f), intensity, range);
        }

        private static void AddWarmPointLight(Transform parent, string name, Vector3 localPos, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Hex("#FFD27D");
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        #endregion

        #region Helpers

        private void AutoResolveVilla()
        {
            if (villaRoot == null)
            {
                GameObject found = GameObject.Find("NeoclassicalVilla_3Floors");
                if (found != null) villaRoot = found.transform;
            }
        }

        private static SwitchMatPack LoadSwitchMaterials(Transform villaRoot)
        {
            return new SwitchMatPack
            {
                Brass = FindExistingMat(villaRoot, "Mat_BrassGold") ?? MakeUrpMat("Mat_LightPanel_Brass", Hex("#C9A24B"), 0.88f, 0.78f),
                Plate = MakeUrpMat("Mat_LightPanel_PlateIvory", Hex("#F2EFE9"), 0.08f, 0.62f),
                Recess = MakeUrpMat("Mat_LightPanel_RecessSlate", Hex("#1E242D"), 0.35f, 0.45f),
                Paddle = MakeUrpMat("Mat_LightPanel_RockerWhite", Hex("#FFFFFF"), 0.05f, 0.72f),
                OnLed = MakeEmissiveUrpMat("Mat_LightPanel_OnLedGreen", Hex("#1AE07A"), 2.4f),
                OffLed = MakeUrpMat("Mat_LightPanel_OffLedDim", Hex("#29303D"), 0.0f, 0.8f),
                LampWarm = FindExistingMat(villaRoot, "Mat_LightWarm_Emissive") ?? MakeEmissiveUrpMat("Mat_StairLamp_Warm", Hex("#FFD27D"), 3.0f),
                Iron = FindExistingMat(villaRoot, "Mat_WroughtIron") ?? MakeUrpMat("Mat_StairLamp_Iron", Hex("#221C17"), 0.80f, 0.64f)
            };
        }

        private static Transform RecreateOrGetGroup(Transform parent, string name, bool forceRebuild)
        {
            Transform existing = parent.Find(name);
            if (existing != null && forceRebuild)
            {
                DestroyObj(existing.gameObject);
                existing = null;
            }
            return existing != null ? existing : CreateGroup(parent, name, Vector3.zero, Quaternion.identity);
        }

        private static Transform CreateGroup(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject CreateVisualBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            DestroyCollider(go);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
        }

        private static void DestroyObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static void CreatePlateText(Transform parent, string name, string text, Vector3 localPos, Color color, float scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = new Vector3(scale, scale, scale);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 36;
            tm.characterSize = 0.85f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
        }

        private static Material FindExistingMat(Transform searchRoot, string nameContains)
        {
            if (searchRoot == null) return null;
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

        private static Material MakeEmissiveUrpMat(string name, Color color, float intensity)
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

        #endregion
    }
}
