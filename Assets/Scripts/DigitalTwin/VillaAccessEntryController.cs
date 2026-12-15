using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Điều khiển đóng/mở mượt mà cho:
    /// 1. Cổng 2 cánh tân cổ điển mở đẩy vào trong (GateLeaf_Left_Pivot xoay -95° Y, GateLeaf_Right_Pivot xoay +95° Y),
    ///    điều khiển bằng nút công tắc nhấn trên Trụ cổng phải.
    /// 2. Cửa cuốn Gara ô tô (GarageDoor_Rollup cuốn lên/xuống theo localScale.y từ 1.0 -> 0.06),
    ///    điều khiển bằng nút công tắc nhấn (cùng kiểu nút mở cổng) gắn cạnh cửa cuốn gara.
    /// 3. Đảm bảo Cửa chính 2 cánh dùng tay cầm đồng thau (không công tắc tường, không tự động) cùng các hệ thống đèn & Tivi.
    /// </summary>
    public class VillaAccessEntryController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform villaRoot;
        [SerializeField] private Transform homeownerTransform;
        [SerializeField] private Transform gateLeafLeftPivot;
        [SerializeField] private Transform gateLeafRightPivot;
        [SerializeField] private SmartWallSwitch gateOuterSwitch;
        [SerializeField] private SmartWallSwitch gateInnerSwitch;
        [SerializeField] private Transform garageRollupPivot;
        [SerializeField] private SmartWallSwitch garageOuterSwitch;
        [SerializeField] private SmartWallSwitch garageInnerSwitch;

        [Header("Double Swing Gate Settings (2 cánh mở vào trong)")]
        [SerializeField] private float gateOpenAngle = 95f;
        [SerializeField] private float gateOpenSpeed = 1.15f;

        [Header("Garage Roll-Up Door Settings (Cửa cuốn lên xuống)")]
        [SerializeField] private float garageOpenScaleY = 0.055f;
        [SerializeField] private float garageRollSpeed = 0.62f;

        public event Action<bool> OnGateStateChanged;
        public event Action<bool> OnGarageStateChanged;

        public bool IsGateOpen => _gateTargetOpen;
        public bool IsGarageOpen => _garageTargetOpen;

        private Quaternion _gateLeftClosedRot;
        private Quaternion _gateRightClosedRot;
        private bool _gateOriginCaptured;
        private float _gateProgress;
        private bool _gateTargetOpen;

        private Vector3 _garageClosedScale = Vector3.one;
        private bool _garageOriginCaptured;
        private float _garageProgress;
        private bool _garageTargetOpen;

        private BalconyFrenchDoor _mainDoorHandleCtrl;

        private void Awake()
        {
            AutoResolveReferences();
            VillaWalkableHouseHelper.EnsureWalkableStairwells(villaRoot);
            VillaBalconyAndWorshipBuilder.EnsureWorshipAndBalconyUpgrades(villaRoot, forceRebuildDoors: false);
            VillaStairsAndDoorsBuilder.EnsureStairRailingsAndWoodenDoors(villaRoot, forceRebuild: false);
            EnsureSwitchesAndBindAll();
            EnsureLightingControlSystem();
            EnsureSmartTVsAndRemotes();
            CaptureClosedTransforms();
        }

        private void Update()
        {
            if (homeownerTransform == null)
            {
                HomeownerCharacterController hc = FindFirstObjectByType<HomeownerCharacterController>();
                if (hc != null) homeownerTransform = hc.transform;
            }

            if (gateLeafLeftPivot == null || gateLeafRightPivot == null || garageRollupPivot == null || garageOuterSwitch == null)
            {
                AutoResolveReferences();
                EnsureSwitchesAndBindAll();
                CaptureClosedTransforms();
            }

            AnimateDoubleSwingGate(Time.deltaTime);
            AnimateGarageRollupDoor(Time.deltaTime);
        }

        public void SetReferences(Transform villa, Transform homeowner)
        {
            villaRoot = villa;
            homeownerTransform = homeowner;
            AutoResolveReferences();
            EnsureSwitchesAndBindAll();
            CaptureClosedTransforms();
        }

        #region Public Control API

        public void SetGateOpen(bool open)
        {
            if (_gateTargetOpen != open)
            {
                _gateTargetOpen = open;
                SyncGateSwitchesVisual();
                OnGateStateChanged?.Invoke(_gateTargetOpen);
            }
            else
            {
                SyncGateSwitchesVisual();
            }
        }

        public void ToggleGateManual() => SetGateOpen(!_gateTargetOpen);

        public void SetGarageOpen(bool open)
        {
            if (_garageTargetOpen != open)
            {
                _garageTargetOpen = open;
                SyncGarageSwitchesVisual();
                OnGarageStateChanged?.Invoke(_garageTargetOpen);
            }
            else
            {
                SyncGarageSwitchesVisual();
            }
        }

        public void ToggleGarageManual() => SetGarageOpen(!_garageTargetOpen);

        public void ResetAutoSensors()
        {
            SetGateOpen(false);
            SetGarageOpen(false);
            if (_mainDoorHandleCtrl != null) _mainDoorHandleCtrl.SetDoorOpen(false);
        }

        #endregion

        #region Internal Setup & Animation

        private void EnsureSwitchesAndBindAll()
        {
            if (villaRoot == null) return;

            // 1. Cổng 2 cánh mở vào trong + Nút công tắc nhấn trụ cổng phải
            var builtGate = VillaDoubleSwingGateBuilder.EnsureDoubleSwingGateAndSwitch(villaRoot, forceRebuild: false);
            if (builtGate.LeftLeafPivot != null) gateLeafLeftPivot = builtGate.LeftLeafPivot;
            if (builtGate.RightLeafPivot != null) gateLeafRightPivot = builtGate.RightLeafPivot;
            if (builtGate.OuterSwitch != null) gateOuterSwitch = builtGate.OuterSwitch;
            if (builtGate.InnerSwitch != null) gateInnerSwitch = builtGate.InnerSwitch;

            if (gateOuterSwitch != null) gateOuterSwitch.BindDevice(() => IsGateOpen, ToggleGateManual);
            if (gateInnerSwitch != null) gateInnerSwitch.BindDevice(() => IsGateOpen, ToggleGateManual);
            SyncGateSwitchesVisual();

            // 2. Cửa chính 2 cánh: gỡ công tắc tường cũ, mở trực tiếp bằng tay cầm đồng thau 2 mặt (đẩy ra ngoài -Z)
            _mainDoorHandleCtrl = VillaDoubleSwingGateBuilder.EnsureMainDoorHandleControl(villaRoot);

            // 3. Cửa cuốn Gara ô tô + Nút công tắc nhấn (giống nút mở cổng) gắn cạnh cửa gara
            var builtGarage = VillaDoubleSwingGateBuilder.EnsureGarageRollupSwitches(villaRoot, forceRebuild: false);
            if (builtGarage.GarageRollupPivot != null) garageRollupPivot = builtGarage.GarageRollupPivot;
            if (builtGarage.OuterSwitch != null) garageOuterSwitch = builtGarage.OuterSwitch;
            if (builtGarage.InnerSwitch != null) garageInnerSwitch = builtGarage.InnerSwitch;

            if (garageOuterSwitch != null) garageOuterSwitch.BindDevice(() => IsGarageOpen, ToggleGarageManual);
            if (garageInnerSwitch != null) garageInnerSwitch.BindDevice(() => IsGarageOpen, ToggleGarageManual);
            SyncGarageSwitchesVisual();
        }

        private void EnsureLightingControlSystem()
        {
            if (villaRoot == null) return;

            VillaLightingControlSystem lightingCtrl = FindFirstObjectByType<VillaLightingControlSystem>();
            if (lightingCtrl == null)
            {
                lightingCtrl = villaRoot.gameObject.AddComponent<VillaLightingControlSystem>();
            }
            lightingCtrl.SetVillaRoot(villaRoot);
        }

        private void EnsureSmartTVsAndRemotes()
        {
            if (villaRoot == null) return;
            VillaTVAndRemoteBuilder.EnsureAllTVsAndRemotes(villaRoot, forceRebuild: false);
        }

        private void SyncGateSwitchesVisual()
        {
            if (gateOuterSwitch != null) gateOuterSwitch.RefreshState(_gateTargetOpen);
            if (gateInnerSwitch != null) gateInnerSwitch.RefreshState(_gateTargetOpen);
        }

        private void SyncGarageSwitchesVisual()
        {
            if (garageOuterSwitch != null) garageOuterSwitch.RefreshState(_garageTargetOpen);
            if (garageInnerSwitch != null) garageInnerSwitch.RefreshState(_garageTargetOpen);
        }

        private void AnimateDoubleSwingGate(float dt)
        {
            if (gateLeafLeftPivot == null || gateLeafRightPivot == null || !_gateOriginCaptured) return;

            float target = _gateTargetOpen ? 1f : 0f;
            if (Mathf.Approximately(_gateProgress, target)) return;

            _gateProgress = Mathf.MoveTowards(_gateProgress, target, gateOpenSpeed * dt);
            float eased = Mathf.SmoothStep(0f, 1f, _gateProgress);
            float angle = gateOpenAngle * eased;

            gateLeafLeftPivot.localRotation = _gateLeftClosedRot * Quaternion.Euler(0f, -angle, 0f);
            gateLeafRightPivot.localRotation = _gateRightClosedRot * Quaternion.Euler(0f, angle, 0f);
        }

        private void AnimateGarageRollupDoor(float dt)
        {
            if (garageRollupPivot == null || !_garageOriginCaptured) return;

            float target = _garageTargetOpen ? 1f : 0f;
            if (Mathf.Approximately(_garageProgress, target)) return;

            _garageProgress = Mathf.MoveTowards(_garageProgress, target, garageRollSpeed * dt);
            float eased = Mathf.SmoothStep(0f, 1f, _garageProgress);

            Vector3 sc = _garageClosedScale;
            sc.y = Mathf.Lerp(_garageClosedScale.y, garageOpenScaleY, eased);
            garageRollupPivot.localScale = sc;
        }

        private void AutoResolveReferences()
        {
            if (villaRoot == null)
            {
                GameObject villaObj = GameObject.Find("NeoclassicalVilla_3Floors");
                if (villaObj != null) villaRoot = villaObj.transform;
            }
        }

        private void CaptureClosedTransforms()
        {
            if (gateLeafLeftPivot != null && gateLeafRightPivot != null && !_gateOriginCaptured)
            {
                _gateLeftClosedRot = gateLeafLeftPivot.localRotation;
                _gateRightClosedRot = gateLeafRightPivot.localRotation;
                _gateOriginCaptured = true;
            }

            if (garageRollupPivot != null && !_garageOriginCaptured)
            {
                _garageClosedScale = garageRollupPivot.localScale;
                _garageOriginCaptured = true;
            }
        }

        #endregion
    }
}
