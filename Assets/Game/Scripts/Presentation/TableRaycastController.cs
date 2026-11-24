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
        public event Action<int> OnDoubtZoneClicked;
        public event Action<int> OnPlayerTargetClicked;
        public event Action OnCancelRequested;

        public bool InputEnabled { get; set; } = true;
        public bool IsSelectingDoubtZone { get; private set; }
        public bool IsSelectingPlayerTarget { get; private set; }

        private CardView _hoveredCard;
        private DoubtZoneTarget _hoveredZone;
        private StudentSelectTarget _hoveredStudent;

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
            if (!InputEnabled)
            {
                ClearHover();
                return;
            }

            // 必选技能人物阶段不响应右键取消；普通选牌与怀疑阶段支持右键取消
            if (!IsSelectingPlayerTarget && Input.GetMouseButtonDown(1))
            {
                OnCancelRequested?.Invoke();
                return;
            }

            // 鼠标位于 UGUI 按钮/弹窗之上时不穿透到底层 3D 射线
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                ClearHover();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);

            if (IsSelectingPlayerTarget)
            {
                UpdatePlayerTargetRaycast(ray);
            }
            else if (IsSelectingDoubtZone)
            {
                UpdateDoubtZoneRaycast(ray);
            }
            else
            {
                UpdateCardRaycast(ray);
            }
        }

        private void UpdateCardRaycast(Ray ray)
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

            if (Input.GetMouseButtonDown(0))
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

        private void UpdatePlayerTargetRaycast(Ray ray)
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

            if (Input.GetMouseButtonDown(0) && _hoveredStudent != null)
            {
                OnPlayerTargetClicked?.Invoke(_hoveredStudent.SeatId);
            }
        }

        private void UpdateDoubtZoneRaycast(Ray ray)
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

            if (Input.GetMouseButtonDown(0))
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

        private void ClearHover()
        {
            if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }
            ClearZoneAndStudentHover();
        }
    }
}
