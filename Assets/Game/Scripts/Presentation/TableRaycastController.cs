using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 课内 L11 射线检测核心模块：使用 Camera.main.ScreenPointToRay + Physics.Raycast + LayerMask
    /// 实现 3D 实体卡牌悬停/点选以及两段式“怀疑”对手桌面区域点选。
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
        public event Action OnCancelRequested;

        public bool InputEnabled { get; set; } = true;
        public bool IsSelectingDoubtZone { get; private set; }

        private CardView _hoveredCard;
        private DoubtZoneTarget _hoveredZone;

        public void ConfigureMasks(LayerMask cardMask, LayerMask zoneMask)
        {
            cardLayerMask = cardMask;
            doubtZoneLayerMask = zoneMask;
        }

        public void SetDoubtZoneSelectionMode(bool active)
        {
            IsSelectingDoubtZone = active;
            if (!active && _hoveredZone != null)
            {
                _hoveredZone.SetHighlighted(false);
                _hoveredZone = null;
            }
        }

        private void Update()
        {
            if (!InputEnabled)
            {
                ClearHover();
                return;
            }

            if (Input.GetMouseButtonDown(1))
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

            if (IsSelectingDoubtZone)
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

        private void UpdateDoubtZoneRaycast(Ray ray)
        {
            if (_hoveredCard != null)
            {
                _hoveredCard.SetHovered(false);
                _hoveredCard = null;
                OnCardHovered?.Invoke(null);
            }

            DoubtZoneTarget hitZone = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, doubtZoneLayerMask))
            {
                hitZone = hit.collider.GetComponentInParent<DoubtZoneTarget>();
            }

            if (hitZone != _hoveredZone)
            {
                if (_hoveredZone != null) _hoveredZone.SetHighlighted(false);
                _hoveredZone = hitZone;
                if (_hoveredZone != null) _hoveredZone.SetHighlighted(true);
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (_hoveredZone != null)
                {
                    OnDoubtZoneClicked?.Invoke(_hoveredZone.TargetPlayerId);
                }
                else
                {
                    OnCancelRequested?.Invoke();
                }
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
            if (_hoveredZone != null)
            {
                _hoveredZone.SetHighlighted(false);
                _hoveredZone = null;
            }
        }
    }
}
