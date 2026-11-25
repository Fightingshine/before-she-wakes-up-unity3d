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

        [Header("视角参数（Inspector 可调）")]
        [SerializeField] private Vector3 normalCamPos = new Vector3(0f, 0.88f, -2.02f);
        [SerializeField] private Vector3 normalCamEuler = new Vector3(16f, 0f, 0f);
        [SerializeField] private Vector3 endgameCamPos = new Vector3(0f, 1.38f, -1.18f);
        [SerializeField] private Vector3 endgameCamEuler = new Vector3(46f, 0f, 0f);
        [SerializeField] private float cameraLerpSpeed = 2.4f;
        [SerializeField] private float subtleBreathAmp = 0.010f;

        [Header("对局按住 Tab 俯身鸟瞰全局牌桌")]
        [SerializeField] private bool enableTabPeek = false;
        [SerializeField] private Vector3 peekWorldPos = new Vector3(0f, 1.82f, -1.52f);
        [SerializeField] private float peekPitch = 48f;
        [SerializeField] private float peekMaxYaw = 10f;
        [SerializeField] private float peekBlendSpeed = 4.6f;

        private GameConfigSO _config;
        private bool _isEndgameFocus;
        private float _baseLampIntensity = 2.8f;
        private float _oilBaseIntensity = 1.6f;
        private float _candleBaseIntensity = 1.35f;
        private Quaternion _branchBaseLocalRot = Quaternion.identity;
        private bool _hasBranchBaseRot;

        private float _peekBlend;
        private float _peekYaw;

        public bool IsPeekingRoom => _peekBlend > 0.05f;
        public bool IsEndgameFocus => _isEndgameFocus;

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
            // 运行时统一开启 4x MSAA、8 逐像素光源与强制各向异性过滤，确保室内三色温光照与卡面文字均锐利稳定
            if (QualitySettings.antiAliasing < 4) QualitySettings.antiAliasing = 4;
            if (QualitySettings.pixelLightCount < 8) QualitySettings.pixelLightCount = 8;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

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
        }

        public void SetEndgameFocus(bool endgame)
        {
            _isEndgameFocus = endgame;
            if (cameraAnimator != null && cameraAnimator.runtimeAnimatorController != null)
            {
                cameraAnimator.SetBool("IsEndgame", endgame);
            }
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

            if (cameraTransform != null && (cameraAnimator == null || cameraAnimator.runtimeAnimatorController == null))
            {
                Vector3 targetPos = _isEndgameFocus ? endgameCamPos : normalCamPos;
                targetPos.y += Mathf.Sin(t * 0.65f) * subtleBreathAmp;
                Quaternion targetRot = Quaternion.Euler(_isEndgameFocus ? endgameCamEuler : normalCamEuler);

                cameraTransform.position = Vector3.Lerp(cameraTransform.position, targetPos, Time.deltaTime * cameraLerpSpeed);
                cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, targetRot, Time.deltaTime * cameraLerpSpeed);
            }
        }

        private void LateUpdate()
        {
            if (!enableTabPeek || peekCameraTransform == null)
            {
                return;
            }

            bool wantPeek = !_isEndgameFocus && Input.GetKey(KeyCode.Tab);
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

            float normMouseX = Mathf.Clamp((Input.mousePosition.x / Mathf.Max(1f, Screen.width)) * 2f - 1f, -1f, 1f);
            float targetYaw = wantPeek ? normMouseX * peekMaxYaw : 0f;
            _peekYaw = Mathf.Lerp(_peekYaw, targetYaw, Time.unscaledDeltaTime * 6.5f);

            // 使用 SmoothStep 实现丝滑起落，并在 LateUpdate 中覆盖子相机世界位姿而不干扰父级 CameraRig Animator
            float smooth = _peekBlend * _peekBlend * (3f - 2f * _peekBlend);
            Transform parent = peekCameraTransform.parent;
            Vector3 basePos = parent != null ? parent.position : normalCamPos;
            Quaternion baseRot = parent != null ? parent.rotation : Quaternion.Euler(normalCamEuler);

            Quaternion peekRot = Quaternion.Euler(peekPitch, _peekYaw, 0f);
            peekCameraTransform.position = Vector3.Lerp(basePos, peekWorldPos, smooth);
            peekCameraTransform.rotation = Quaternion.Slerp(baseRot, peekRot, smooth);
        }
    }
}
