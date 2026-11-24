using System;
using UnityEngine;
using UnityEngine.EventSystems;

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

        public bool InputEnabled { get; set; } = true;
        public bool IsSelectingDoubtZone { get; private set; }
        public bool IsSelectingPlayerTarget { get; private set; }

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
            IsSelectingDoubtZone = active;
            if (!active)
            {
                ClearZoneAndStudentHover();
            }
        }

        public void SetPlayerTargetSelectionMode(bool active)
        {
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
            // 鼠标位于 UGUI 按钮/弹窗之上时不穿透到底层 3D 射线
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                ClearHover();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);

            if (!InputEnabled)
            {
                // 对手思考或动画期间仍允许鼠标悬停人物查看人物档案，同时禁用卡牌与选人点击
                ClearCardAndSelectionHover();
                UpdateStudentInspectRaycast(ray);
                return;
            }

            // 必选技能人物阶段不响应右键取消；普通选牌与怀疑阶段支持右键取消
            if (!IsSelectingPlayerTarget && Input.GetMouseButtonDown(1))
            {
                OnCancelRequested?.Invoke();
                return;
            }

            if (IsSelectingPlayerTarget)
            {
                ClearInspectStudentHover();
                UpdatePlayerTargetRaycast(ray, Input.GetMouseButtonDown(0));
            }
            else if (IsSelectingDoubtZone)
            {
                ClearInspectStudentHover();
                UpdateDoubtZoneRaycast(ray, Input.GetMouseButtonDown(0));
            }
            else
            {
                UpdateCardRaycast(ray, Input.GetMouseButtonDown(0));
                // 卡牌检视优先：仅当未悬停在 3D 卡牌上时才触发人物档案悬停，避免两个面板叠压
                if (_hoveredCard != null)
                {
                    ClearInspectStudentHover();
                }
                else
                {
                    UpdateStudentInspectRaycast(ray);
                }
            }
        }

        private void UpdateStudentInspectRaycast(Ray ray)
        {
            StudentSelectTarget hitStudent = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, doubtZoneLayerMask))
            {
                hitStudent = hit.collider.GetComponentInParent<StudentSelectTarget>();
            }

            if (hitStudent != _inspectHoveredStudent)
            {
                if (_inspectHoveredStudent != null) _inspectHoveredStudent.SetInspectHovered(false);
                _inspectHoveredStudent = hitStudent;
                if (_inspectHoveredStudent != null) _inspectHoveredStudent.SetInspectHovered(true);
                OnStudentHovered?.Invoke(_inspectHoveredStudent != null ? _inspectHoveredStudent.SeatId : -1);
            }
        }

        internal void UpdateCardRaycast(Ray ray, bool clicked)
        {
            CardView hitCard = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, cardLayerMask))
            {
                hitCard = hit.collider.GetComponentInParent<CardView>();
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
                }
                else
                {
                    OnCancelRequested?.Invoke();
                }
            }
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

        private void ClearCardAndSelectionHover()
        {
            if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }
            ClearZoneAndStudentHover();
        }

        private void ClearHover()
        {
            ClearCardAndSelectionHover();
            ClearInspectStudentHover();
        }
    }
}
