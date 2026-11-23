using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 通用实体拟物 UI 物理手感组件（借鉴《小丑牌》《炉石传说》《杀戮尖塔 2》）：
    /// 提供悬停弹性缩放、微倾角度、纸签滑出、按压微陷回弹、弹窗盖章落点与新消息晃动提醒，
    /// 并支持悬停状态回调以联动 3D 桌面区域光圈。
    /// </summary>
    public class UIMotionJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("交互手感参数")]
        public float HoverScale = 1.055f;
        public float PressScale = 0.94f;
        public float HoverTiltDeg = 0f;
        public float RestTiltDeg = 0f;
        public float HoverSlideX = 0f;
        public float HoverSlideY = 0f;
        public float SpringSpeed = 14f;

        public Action<bool> OnHoverChanged;

        private RectTransform _rt;
        private Selectable _selectable;
        private Vector2 _restAnchoredPos;
        private bool _hasCapturedRest;
        private bool _isHovered;
        private bool _isPressed;

        private float _popTimer;
        private float _popStartScale = 1f;
        private float _wiggleTimer;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            _selectable = GetComponent<Selectable>();
        }

        private void OnEnable()
        {
            _isHovered = false;
            _isPressed = false;
            if (_rt != null && Mathf.Abs(RestTiltDeg) > 0.01f)
            {
                _rt.localRotation = Quaternion.Euler(0f, 0f, RestTiltDeg);
            }
        }

        private void CaptureRestIfNeeded()
        {
            if (_hasCapturedRest || _rt == null) return;
            bool inLayout = transform.parent != null && transform.parent.GetComponent<LayoutGroup>() != null;
            if (!inLayout)
            {
                _restAnchoredPos = _rt.anchoredPosition;
            }
            _hasCapturedRest = true;
        }

        public void SetRestTilt(float deg)
        {
            RestTiltDeg = deg;
            if (_rt == null) _rt = GetComponent<RectTransform>();
            if (_rt != null) _rt.localRotation = Quaternion.Euler(0f, 0f, deg);
        }

        /// <summary>
        /// 播放一次盖章/翻页弹性落点动画（例如弹窗开启、便签贴出、行动印章展开）。
        /// </summary>
        public void PlayPopIn(float fromScale = 0.86f)
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            _popStartScale = fromScale;
            _popTimer = 0.24f;
            if (_rt != null) _rt.localScale = Vector3.one * fromScale;
        }

        /// <summary>
        /// 播放一次提醒微晃（例如调查手账本收到新推理记录时）。
        /// </summary>
        public void PlayWiggle()
        {
            _wiggleTimer = 0.55f;
        }

        private bool IsInteractable()
        {
            return _selectable == null || _selectable.interactable;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            CaptureRestIfNeeded();
            _isHovered = true;
            OnHoverChanged?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isHovered && !_isPressed) return;
            _isHovered = false;
            _isPressed = false;
            OnHoverChanged?.Invoke(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            CaptureRestIfNeeded();
            _isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        private void Update()
        {
            if (_rt == null) return;
            float dt = Time.unscaledDeltaTime;

            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - dt);
                float progress = 1f - (_popTimer / 0.24f);
                float overshoot = 1f + Mathf.Sin(progress * Mathf.PI) * 0.055f;
                float s = Mathf.Lerp(_popStartScale, 1f, Mathf.SmoothStep(0f, 1f, progress)) * overshoot;
                _rt.localScale = Vector3.one * s;
                return;
            }

            bool active = IsInteractable();
            float targetScale = !active ? 1f : (_isPressed ? PressScale : (_isHovered ? HoverScale : 1f));
            Vector3 desiredScale = Vector3.one * targetScale;
            if ((_rt.localScale - desiredScale).sqrMagnitude > 0.00001f)
            {
                _rt.localScale = Vector3.Lerp(_rt.localScale, desiredScale, dt * SpringSpeed);
            }

            float targetTilt = (active && _isHovered) ? HoverTiltDeg : RestTiltDeg;
            if (_wiggleTimer > 0f)
            {
                _wiggleTimer = Mathf.Max(0f, _wiggleTimer - dt);
                float damper = _wiggleTimer / 0.55f;
                targetTilt += Mathf.Sin(_wiggleTimer * 28f) * 8.5f * damper;
            }

            Quaternion desiredRot = Quaternion.Euler(0f, 0f, targetTilt);
            if (Quaternion.Angle(_rt.localRotation, desiredRot) > 0.05f)
            {
                _rt.localRotation = Quaternion.Slerp(_rt.localRotation, desiredRot, dt * SpringSpeed);
            }

            bool inLayout = transform.parent != null && transform.parent.GetComponent<LayoutGroup>() != null;
            if (!inLayout && _hasCapturedRest && (Mathf.Abs(HoverSlideX) > 0.01f || Mathf.Abs(HoverSlideY) > 0.01f))
            {
                Vector2 desiredPos = (active && _isHovered)
                    ? _restAnchoredPos + new Vector2(HoverSlideX, HoverSlideY)
                    : _restAnchoredPos;
                if ((_rt.anchoredPosition - desiredPos).sqrMagnitude > 0.01f)
                {
                    _rt.anchoredPosition = Vector2.Lerp(_rt.anchoredPosition, desiredPos, dt * SpringSpeed);
                }
            }
        }
    }
}
