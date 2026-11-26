using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 课内 L11 射线检测核心模块：使用 Camera.main.ScreenPointToRay + Physics.Raycast + LayerMask
    /// 实现 3D 实体卡牌悬停/点选、两段式“怀疑”点选（桌面区域 + 3D 人物），
    /// 以及风纪委员/大小姐/班长/共犯等技能的 3D 人物直接点选。
    /// </summary>
    public class TableRaycastController : MonoBehaviour
    {
        [Header("射线检测参数（Inspector 可调）")]
        [SerializeField] private LayerMask cardLayerMask = ~0;
        [SerializeField] private LayerMask doubtZoneLayerMask = ~0;
        [SerializeField] private float maxRayDistance = 20f;

        public event Action<CardView> OnCardHovered;
        public event Action<CardView> OnCardClicked;
        public event Action<int> OnStudentHovered;
        public event Action<int> OnDoubtZoneClicked;
        public event Action<int> OnPlayerTargetClicked;
        public event Action OnCancelRequested;

        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                if (_inputEnabled == value) return;
                _inputEnabled = value;
                _touchTap.Cancel();
            }
        }
        public bool IsSelectingDoubtZone { get; private set; }
        public bool IsSelectingPlayerTarget { get; private set; }

        private readonly TableTouchTap _touchTap = new TableTouchTap();
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        private bool _inputEnabled = true;
        private CardView _hoveredCard;
        private DoubtZoneTarget _hoveredZone;
        private StudentSelectTarget _hoveredStudent;
        private StudentSelectTarget _inspectHoveredStudent;

        public void ConfigureMasks(LayerMask cardMask, LayerMask zoneMask)
        {
            cardLayerMask = cardMask;
            doubtZoneLayerMask = zoneMask;
        }

        public void SetDoubtZoneSelectionMode(bool active)
        {
            if (IsSelectingDoubtZone != active) _touchTap.Cancel();
            IsSelectingDoubtZone = active;
            if (!active)
            {
                ClearZoneAndStudentHover();
            }
        }

        public void SetPlayerTargetSelectionMode(bool active)
        {
            if (IsSelectingPlayerTarget != active) _touchTap.Cancel();
            IsSelectingPlayerTarget = active;
            if (!active)
            {
                ClearZoneAndStudentHover();
            }
            else if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }
        }

        private void Update()
        {
            if (Application.isMobilePlatform)
            {
                UpdateTouch();
                return;
            }

            // 鼠标位于 UGUI 按钮/弹窗之上时不穿透到底层 3D 射线
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                ClearHover();
                return;
            }

            UpdatePointer(Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetMouseButtonDown(1));
        }

        private void UpdateTouch()
        {
            if (Input.touchCount != 1)
            {
                _touchTap.Cancel();
                return;
            }

            Touch touch = Input.GetTouch(0);
            Vector2 position = touch.position;
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    float maxMovement = Mathf.Max(14f, Mathf.Min(Screen.width, Screen.height) * 0.022f);
                    _touchTap.Begin(touch.fingerId, position.x, position.y, maxMovement, IsTouchOverUi(touch));
                    break;
                case TouchPhase.Moved:
                    _touchTap.Move(touch.fingerId, position.x, position.y);
                    break;
                case TouchPhase.Ended:
                    bool blocked = IsTouchOverUi(touch);
                    if (_touchTap.End(touch.fingerId, position.x, position.y, blocked))
                        UpdatePointer(position, clicked: true, cancel: false);
                    else if (blocked)
                        ClearHover();
                    break;
                case TouchPhase.Canceled:
                    _touchTap.Cancel();
                    break;
            }
        }

        private bool IsTouchOverUi(Touch touch)
        {
            var events = EventSystem.current;
            if (events == null) return false;

            // 用当前触点射线检测 UI，结果不依赖 EventSystem 与牌桌脚本的 Update 先后。
            var pointer = new PointerEventData(events) { position = touch.position, pointerId = touch.fingerId };
            events.RaycastAll(pointer, _uiHits);
            bool blocked = _uiHits.Exists(hit => hit.module is GraphicRaycaster);
            _uiHits.Clear();
            return blocked;
        }

        private void OnDisable() => _touchTap.Cancel();

        private void OnApplicationPause(bool paused)
        {
            if (paused) _touchTap.Cancel();
        }

        private void UpdatePointer(Vector2 position, bool clicked, bool cancel)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(position);

            if (!InputEnabled)
            {
                if (Application.isMobilePlatform && clicked)
                {
                    // 移动端在对手回合或动画期间也支持轻点 3D 卡牌放大检视 / 轻点人物切换档案，再点同目标或空白处收起
                    ClearZoneAndStudentHover();
                    if (TryTouchInspectCard(ray))
                    {
                        ClearInspectStudentHover();
                    }
                    else
                    {
                        ClearHoveredCardOnly();
                        UpdateStudentInspectRaycast(ray, toggleOnRepeat: true);
                    }
                    return;
                }

                // 桌面端对手思考或动画期间仍允许鼠标悬停人物查看人物档案，同时禁用卡牌与选人点击
                ClearCardAndSelectionHover();
                UpdateStudentInspectRaycast(ray, toggleOnRepeat: false);
                return;
            }

            // 必选技能人物阶段不响应右键取消；普通选牌与怀疑阶段支持右键取消
            if (!IsSelectingPlayerTarget && cancel)
            {
                OnCancelRequested?.Invoke();
                return;
            }

            if (IsSelectingPlayerTarget)
            {
                ClearInspectStudentHover();
                UpdatePlayerTargetRaycast(ray, clicked);
            }
            else if (IsSelectingDoubtZone)
            {
                ClearInspectStudentHover();
                UpdateDoubtZoneRaycast(ray, clicked);
            }
            else
            {
                bool touchMode = Application.isMobilePlatform && clicked;
                bool cardHandled = UpdateCardRaycast(ray, clicked, touchMode);
                // 卡牌检视优先：仅当未命中 3D 卡牌时才触发人物档案查看，避免两个面板叠压
                if (cardHandled || _hoveredCard != null)
                {
                    ClearInspectStudentHover();
                }
                else
                {
                    bool hitStudent = UpdateStudentInspectRaycast(ray, toggleOnRepeat: touchMode);
                    if (touchMode && !hitStudent)
                    {
                        OnCancelRequested?.Invoke();
                    }
                }
            }
        }

        private bool TryTouchInspectCard(Ray ray)
        {
            CardView hitCard = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, cardLayerMask))
            {
                hitCard = hit.collider.GetComponentInParent<CardView>();
            }
            if (hitCard == null) return false;

            if (hitCard == _hoveredCard)
            {
                ClearHoveredCardOnly();
                return true;
            }

            if (_hoveredCard != null) _hoveredCard.SetHovered(false);
            _hoveredCard = hitCard;
            OnCardHovered?.Invoke(_hoveredCard);
            return true;
        }

        private bool UpdateStudentInspectRaycast(Ray ray, bool toggleOnRepeat)
        {
            StudentSelectTarget hitStudent = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, doubtZoneLayerMask))
            {
                hitStudent = hit.collider.GetComponentInParent<StudentSelectTarget>();
            }

            if (toggleOnRepeat && hitStudent != null && hitStudent == _inspectHoveredStudent)
            {
                ClearInspectStudentHover();
                return true;
            }

            if (hitStudent != _inspectHoveredStudent)
            {
                if (_inspectHoveredStudent != null) _inspectHoveredStudent.SetInspectHovered(false);
                _inspectHoveredStudent = hitStudent;
                if (_inspectHoveredStudent != null) _inspectHoveredStudent.SetInspectHovered(true);
                OnStudentHovered?.Invoke(_inspectHoveredStudent != null ? _inspectHoveredStudent.SeatId : -1);
            }
            return hitStudent != null;
        }

        internal void UpdateCardRaycast(Ray ray, bool clicked)
        {
            UpdateCardRaycast(ray, clicked, touchMode: false);
        }

        private bool UpdateCardRaycast(Ray ray, bool clicked, bool touchMode)
        {
            CardView hitCard = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, cardLayerMask))
            {
                hitCard = hit.collider.GetComponentInParent<CardView>();
            }

            // 移动端轻点不可操作卡牌（如场上正面牌/调和牌/怀疑牌）时支持再次轻点收起卡面检视框，不误触取消手牌选择
            if (touchMode && hitCard != null && !hitCard.IsInteractable)
            {
                if (hitCard == _hoveredCard)
                {
                    ClearHoveredCardOnly();
                }
                else
                {
                    if (_hoveredCard != null) _hoveredCard.SetHovered(false);
                    _hoveredCard = hitCard;
                    OnCardHovered?.Invoke(_hoveredCard);
                }
                return true;
            }

            if (hitCard != _hoveredCard)
            {
                if (_hoveredCard != null) _hoveredCard.SetHovered(false);
                _hoveredCard = hitCard;
                if (_hoveredCard != null && _hoveredCard.IsInteractable)
                {
                    _hoveredCard.SetHovered(true);
                }
                OnCardHovered?.Invoke(_hoveredCard);
            }

            if (clicked)
            {
                if (_hoveredCard != null && _hoveredCard.IsInteractable)
                {
                    OnCardClicked?.Invoke(_hoveredCard);
                    return true;
                }
                else if (!touchMode)
                {
                    OnCancelRequested?.Invoke();
                }
            }
            return hitCard != null;
        }

        internal void UpdatePlayerTargetRaycast(Ray ray, bool clicked)
        {
            StudentSelectTarget hitStudent = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, doubtZoneLayerMask))
            {
                var candidate = hit.collider.GetComponentInParent<StudentSelectTarget>();
                if (candidate != null && candidate.IsSelectable)
                {
                    hitStudent = candidate;
                }
            }

            if (hitStudent != _hoveredStudent)
            {
                if (_hoveredStudent != null) _hoveredStudent.SetHovered(false);
                _hoveredStudent = hitStudent;
                if (_hoveredStudent != null) _hoveredStudent.SetHovered(true);
            }

            if (clicked && _hoveredStudent != null)
            {
                OnPlayerTargetClicked?.Invoke(_hoveredStudent.SeatId);
            }
        }

        internal void UpdateDoubtZoneRaycast(Ray ray, bool clicked)
        {
            if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }

            DoubtZoneTarget hitZone = null;
            StudentSelectTarget hitStudent = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, doubtZoneLayerMask))
            {
                hitZone = hit.collider.GetComponentInParent<DoubtZoneTarget>();
                if (hitZone == null)
                {
                    var st = hit.collider.GetComponentInParent<StudentSelectTarget>();
                    if (st != null && st.IsSelectable) hitStudent = st;
                }
            }

            if (hitZone != _hoveredZone)
            {
                if (_hoveredZone != null) _hoveredZone.SetHighlighted(false);
                _hoveredZone = hitZone;
                if (_hoveredZone != null) _hoveredZone.SetHighlighted(true);
            }

            if (hitStudent != _hoveredStudent)
            {
                if (_hoveredStudent != null) _hoveredStudent.SetHovered(false);
                _hoveredStudent = hitStudent;
                if (_hoveredStudent != null) _hoveredStudent.SetHovered(true);
            }

            if (clicked)
            {
                if (_hoveredStudent != null)
                {
                    OnDoubtZoneClicked?.Invoke(_hoveredStudent.SeatId);
                }
                else if (_hoveredZone != null)
                {
                    OnDoubtZoneClicked?.Invoke(_hoveredZone.TargetPlayerId);
                }
                else
                {
                    OnCancelRequested?.Invoke();
                }
            }
        }

        private void ClearZoneAndStudentHover()
        {
            if (_hoveredZone != null)
            {
                _hoveredZone.SetHighlighted(false);
                _hoveredZone = null;
            }
            if (_hoveredStudent != null)
            {
                _hoveredStudent.SetHovered(false);
                _hoveredStudent = null;
            }
        }

        private void ClearInspectStudentHover()
        {
            if (_inspectHoveredStudent != null)
            {
                _inspectHoveredStudent.SetInspectHovered(false);
                _inspectHoveredStudent = null;
                OnStudentHovered?.Invoke(-1);
            }
        }

        private void ClearHoveredCardOnly()
        {
            if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }
        }

        private void ClearCardAndSelectionHover()
        {
            ClearHoveredCardOnly();
            ClearZoneAndStudentHover();
        }

        private void ClearHover()
        {
            ClearCardAndSelectionHover();
            ClearInspectStudentHover();
        }
    }
}
