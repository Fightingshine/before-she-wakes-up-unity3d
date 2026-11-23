using ColdHer.Data;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 控制暗夜旧校舍桌面氛围：台灯暖光呼吸脉动、油灯摇曳、相机微呼吸与终局聚焦切换。
    /// </summary>
    public class TableAtmosphereController : MonoBehaviour
    {
        [Header("灯光与相机引用")]
        [SerializeField] private Light deskLampLight;
        [SerializeField] private Light oilLampLight;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Animator cameraAnimator;

        [Header("视角参数（Inspector 可调）")]
        [SerializeField] private Vector3 normalCamPos = new Vector3(0f, 1.85f, -1.52f);
        [SerializeField] private Vector3 normalCamEuler = new Vector3(50f, 0f, 0f);
        [SerializeField] private Vector3 endgameCamPos = new Vector3(0f, 2.02f, -1.05f);
        [SerializeField] private Vector3 endgameCamEuler = new Vector3(62f, 0f, 0f);
        [SerializeField] private float cameraLerpSpeed = 2.4f;
        [SerializeField] private float subtleBreathAmp = 0.015f;

        private GameConfigSO _config;
        private bool _isEndgameFocus;
        private float _baseLampIntensity = 2.8f;
        private float _oilBaseIntensity = 1.6f;

        public void BindReferences(Light deskLamp, Light oilLamp, Transform camTf, Animator camAnim = null)
        {
            deskLampLight = deskLamp;
            oilLampLight = oilLamp;
            cameraTransform = camTf;
            cameraAnimator = camAnim;
        }

        private void Start()
        {
            // 运行时统一开启 4x MSAA 与强制各向异性过滤，确保 3D 斜视角卡牌边缘与文字清晰锐利
            if (QualitySettings.antiAliasing < 4) QualitySettings.antiAliasing = 4;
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

            if (cameraTransform != null && (cameraAnimator == null || cameraAnimator.runtimeAnimatorController == null))
            {
                Vector3 targetPos = _isEndgameFocus ? endgameCamPos : normalCamPos;
                targetPos.y += Mathf.Sin(t * 0.65f) * subtleBreathAmp;
                Quaternion targetRot = Quaternion.Euler(_isEndgameFocus ? endgameCamEuler : normalCamEuler);

                cameraTransform.position = Vector3.Lerp(cameraTransform.position, targetPos, Time.deltaTime * cameraLerpSpeed);
                cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, targetRot, Time.deltaTime * cameraLerpSpeed);
            }
        }
    }
}
