using ColdHer.Core;
using ColdHer.Data;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 控制暗夜旧校舍室内氛围：台灯暖光呼吸、油灯与柜顶烛火摇曳、窗外树影微摆、
    /// 终局聚焦切换，以及对局中不干扰 Animator 状态机的「按住 Tab 抬头环顾」子相机插值。
    /// </summary>
    public class TableAtmosphereController : MonoBehaviour
    {
        [Header("灯光与相机引用")]
        [SerializeField] private Light deskLampLight;
        [SerializeField] private Light oilLampLight;
        [SerializeField] private Light cabinetCandleLight;
        [SerializeField] private Transform windowBranchPivot;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Animator cameraAnimator;
        [SerializeField] private Transform peekCameraTransform;

        [Header("视角参数（Inspector 可调，基于南席本地基准自动旋转至 N 席）")]
        [SerializeField] private int seatCount = GameState.DefaultPlayerCount;
        [SerializeField] private float cameraFov = 54f;
        [SerializeField] private Vector3 normalCamPos = new Vector3(0f, 0.90f, -2.14f);
        [SerializeField] private Vector3 normalCamEuler = new Vector3(17.5f, 0f, 0f);
        [SerializeField] private Vector3 endgameCamPos = new Vector3(0f, 1.54f, -1.32f);
        [SerializeField] private Vector3 endgameCamEuler = new Vector3(47f, 0f, 0f);
        [SerializeField] private float subtleBreathAmp = 0.010f;

        [Header("对局按住 Tab 俯身鸟瞰全局牌桌")]
        [SerializeField] private bool enableTabPeek = false;
        [SerializeField] private Vector3 peekWorldPos = new Vector3(0f, 1.88f, -1.62f);
        [SerializeField] private float peekPitch = 48f;
        [SerializeField] private float peekMaxYaw = 10f;
        [SerializeField] private float peekBlendSpeed = 4.6f;

        private GameConfigSO _config;
        private bool _isEndgameFocus;
        private int _activeViewSeat;
        private float _currentSeatYaw;
        private float _targetSeatYaw;
        private float _seatYawVelocity;
        private float _endgameBlend;
        private float _baseLampIntensity = 2.8f;
        private float _oilBaseIntensity = 1.6f;
        private float _candleBaseIntensity = 1.35f;
        private Quaternion _branchBaseLocalRot = Quaternion.identity;
        private bool _hasBranchBaseRot;

        private float _peekBlend;
        private float _peekYaw;
        private bool _touchPeekActive;

        public bool IsPeekingRoom => _peekBlend > 0.05f;
        public bool IsTouchPeekActive => _touchPeekActive;
        public bool IsEndgameFocus => _isEndgameFocus;
        public int ActiveViewSeat => _activeViewSeat;
        public int SeatCount => MatchRulePreset.IsSupported(seatCount) ? seatCount : GameState.DefaultPlayerCount;

        public void ToggleTouchPeek()
        {
            _touchPeekActive = !_touchPeekActive;
        }

        public void SetTouchPeek(bool active)
        {
            _touchPeekActive = active;
        }

        public void ConfigureCameraGeometry(
            int seats,
            Vector3 normalPos,
            Vector3 normalEuler,
            Vector3 endgamePos,
            Vector3 endgameEuler,
            Vector3 peekPos,
            float peekPitchDeg,
            float fov)
        {
            seatCount = MatchRulePreset.ClampPlayerCount(seats);
            normalCamPos = normalPos;
            normalCamEuler = normalEuler;
            endgameCamPos = endgamePos;
            endgameCamEuler = endgameEuler;
            peekWorldPos = peekPos;
            peekPitch = peekPitchDeg;
            cameraFov = fov;
        }

        public void BindReferences(Light deskLamp, Light oilLamp, Transform camTf, Animator camAnim = null)
        {
            deskLampLight = deskLamp;
            oilLampLight = oilLamp;
            cameraTransform = camTf;
            cameraAnimator = camAnim;
        }

        public void BindRoomAtmosphere(Light cabinetCandle, Transform branchPivot, Transform peekCam, bool allowTabPeek)
        {
            cabinetCandleLight = cabinetCandle;
            windowBranchPivot = branchPivot;
            peekCameraTransform = peekCam;
            enableTabPeek = allowTabPeek;
        }

        private void Start()
        {
            if (Application.isMobilePlatform)
            {
                // 安卓端统一锁 60fps 稳帧，并采用 2x MSAA / 4 逐像素光源 / 按需各向异性过滤，平衡卡面清晰度与移动 GPU 功耗
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
                QualitySettings.antiAliasing = 2;
                QualitySettings.pixelLightCount = 4;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            }
            else
            {
                // 桌面端统一开启 4x MSAA、8 逐像素光源与强制各向异性过滤，确保室内三色温光照与卡面文字均锐利稳定
                if (QualitySettings.antiAliasing < 4) QualitySettings.antiAliasing = 4;
                if (QualitySettings.pixelLightCount < 8) QualitySettings.pixelLightCount = 8;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            }

            _config = ResourceLoader.LoadGameConfig();
            if (_config != null)
            {
                _baseLampIntensity = _config.LampBaseIntensity;
            }
            if (oilLampLight != null)
            {
                _oilBaseIntensity = oilLampLight.intensity;
            }
            if (cabinetCandleLight != null)
            {
                _candleBaseIntensity = cabinetCandleLight.intensity;
            }
            if (windowBranchPivot != null)
            {
                _branchBaseLocalRot = windowBranchPivot.localRotation;
                _hasBranchBaseRot = true;
            }

            if (!MatchRulePreset.IsSupported(seatCount))
            {
                seatCount = MatchRulePreset.ResolvePlayerCountFromSceneName(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }

            // 兼容旧 4 人场景序列化默认参数，自动升级至四面方桌环绕机位
            if (SeatCount == GameState.DefaultPlayerCount && Mathf.Abs(normalCamPos.z - (-2.02f)) < 0.04f)
            {
                normalCamPos = new Vector3(0f, 0.90f, -2.14f);
                normalCamEuler = new Vector3(17.5f, 0f, 0f);
                endgameCamPos = new Vector3(0f, 1.54f, -1.32f);
                endgameCamEuler = new Vector3(47f, 0f, 0f);
                peekWorldPos = new Vector3(0f, 1.88f, -1.62f);
            }

            if (peekCameraTransform != null && cameraFov >= 35f)
            {
                var cam = peekCameraTransform.GetComponent<Camera>();
                if (cam != null) cam.fieldOfView = cameraFov;
            }

            // 交由本控制器统一驱动 N 席 360° 环绕轨道 + 终局焦距平滑过渡
            if (cameraTransform != null && cameraAnimator != null)
            {
                cameraAnimator.enabled = false;
            }
            ApplyCameraPoseImmediate();
        }

        public void SetViewSeat(int seatIndex, bool instant = false)
        {
            int n = SeatCount;
            _activeViewSeat = ((seatIndex % n) + n) % n;
            _targetSeatYaw = _activeViewSeat * (360f / n);
            if (instant)
            {
                _currentSeatYaw = _targetSeatYaw;
                _seatYawVelocity = 0f;
                ApplyCameraPoseImmediate();
            }
        }

        public void SetEndgameFocus(bool endgame)
        {
            _isEndgameFocus = endgame;
            if (endgame) _touchPeekActive = false;
        }

        private void ApplyCameraPoseImmediate()
        {
            if (cameraTransform == null) return;
            float eg = _endgameBlend * _endgameBlend * (3f - 2f * _endgameBlend);
            Quaternion orbit = Quaternion.Euler(0f, _currentSeatYaw, 0f);
            Vector3 localPos = Vector3.Lerp(normalCamPos, endgameCamPos, eg);
            Quaternion localRot = Quaternion.Slerp(Quaternion.Euler(normalCamEuler), Quaternion.Euler(endgameCamEuler), eg);
            cameraTransform.SetPositionAndRotation(orbit * localPos, orbit * localRot);
        }

        private void Update()
        {
            float t = Time.time;
            float amp = _config != null ? _config.LampFlickerAmplitude : 0.18f;
            float spd = _config != null ? _config.LampFlickerSpeed : 1.9f;

            if (deskLampLight != null)
            {
                float wave = Mathf.Sin(t * spd) * 0.6f + (Mathf.PerlinNoise(t * 1.3f, 0.2f) - 0.5f) * 0.8f;
                deskLampLight.intensity = _baseLampIntensity + wave * amp;
            }

            if (oilLampLight != null)
            {
                float flicker = (Mathf.PerlinNoise(t * 4.5f, 3.7f) - 0.5f) * 0.45f;
                oilLampLight.intensity = Mathf.Max(0.4f, _oilBaseIntensity + flicker);
            }

            if (cabinetCandleLight != null)
            {
                float cWave = (Mathf.PerlinNoise(t * 5.2f, 9.1f) - 0.5f) * 0.38f + Mathf.Sin(t * 7.8f) * 0.06f;
                cabinetCandleLight.intensity = Mathf.Max(0.45f, _candleBaseIntensity + cWave);
            }

            if (windowBranchPivot != null && _hasBranchBaseRot)
            {
                float swayZ = Mathf.Sin(t * 0.72f) * 2.4f + (Mathf.PerlinNoise(t * 0.55f, 4.3f) - 0.5f) * 3.0f;
                float swayX = Mathf.Cos(t * 0.48f) * 1.1f;
                windowBranchPivot.localRotation = _branchBaseLocalRot * Quaternion.Euler(swayX, 0f, swayZ);
            }

            if (cameraTransform != null)
            {
                float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                _currentSeatYaw = Mathf.SmoothDampAngle(_currentSeatYaw, _targetSeatYaw, ref _seatYawVelocity, 0.24f, 420f, udt);
                _endgameBlend = Mathf.MoveTowards(_endgameBlend, _isEndgameFocus ? 1f : 0f, udt * 2.2f);
                float eg = _endgameBlend * _endgameBlend * (3f - 2f * _endgameBlend);

                Quaternion orbit = Quaternion.Euler(0f, _currentSeatYaw, 0f);
                Vector3 localPos = Vector3.Lerp(normalCamPos, endgameCamPos, eg);
                localPos.y += Mathf.Sin(t * 0.65f) * subtleBreathAmp;
                Quaternion localRot = Quaternion.Slerp(Quaternion.Euler(normalCamEuler), Quaternion.Euler(endgameCamEuler), eg);

                cameraTransform.position = orbit * localPos;
                cameraTransform.rotation = orbit * localRot;
            }
        }

        private void LateUpdate()
        {
            if (peekCameraTransform == null || (!enableTabPeek && !_touchPeekActive && _peekBlend <= 0.0005f))
            {
                return;
            }

            bool wantPeek = !_isEndgameFocus && ((enableTabPeek && Input.GetKey(KeyCode.Tab)) || _touchPeekActive);
            float targetBlend = wantPeek ? 1f : 0f;
            _peekBlend = Mathf.MoveTowards(_peekBlend, targetBlend, Time.unscaledDeltaTime * peekBlendSpeed);

            if (_peekBlend <= 0.0005f)
            {
                _peekYaw = 0f;
                if (peekCameraTransform.parent != null)
                {
                    peekCameraTransform.localPosition = Vector3.zero;
                    peekCameraTransform.localRotation = Quaternion.identity;
                }
                return;
            }

            float normMouseX = Application.isMobilePlatform
                ? 0f
                : Mathf.Clamp((Input.mousePosition.x / Mathf.Max(1f, Screen.width)) * 2f - 1f, -1f, 1f);
            float targetYaw = wantPeek ? normMouseX * peekMaxYaw : 0f;
            _peekYaw = Mathf.Lerp(_peekYaw, targetYaw, Time.unscaledDeltaTime * 6.5f);

            // 使用 SmoothStep 沿当前主视角方位角平滑抬升鸟瞰全局方桌
            float smooth = _peekBlend * _peekBlend * (3f - 2f * _peekBlend);
            Quaternion orbit = Quaternion.Euler(0f, _currentSeatYaw, 0f);
            Transform parent = peekCameraTransform.parent;
            Vector3 basePos = parent != null ? parent.position : (orbit * normalCamPos);
            Quaternion baseRot = parent != null ? parent.rotation : (orbit * Quaternion.Euler(normalCamEuler));

            Vector3 peekWorld = orbit * peekWorldPos;
            Quaternion peekRot = orbit * Quaternion.Euler(peekPitch, _peekYaw, 0f);
            peekCameraTransform.position = Vector3.Lerp(basePos, peekWorld, smooth);
            peekCameraTransform.rotation = Quaternion.Slerp(baseRot, peekRot, smooth);
        }
    }
}
