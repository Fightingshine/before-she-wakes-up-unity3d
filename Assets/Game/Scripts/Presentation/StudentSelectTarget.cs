using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 挂接于 3D 落座校园角色身上的射线点选标靶组件（位于 Layer 9 InteractiveZone）：
    /// 仅在风纪委员/大小姐/班长/共犯/怀疑等“选人”阶段激活碰撞体与头顶浮标，
    /// 平时完全关闭碰撞，绝不遮挡或干扰卡牌射线点击。
    /// </summary>
    public class StudentSelectTarget : MonoBehaviour
    {
        [SerializeField] private int seatId = 1;
        [SerializeField] private string seatDisplayName = "同学";

        private SeatedStudentController _student;
        private CapsuleCollider _hitCollider;
        private GameObject _labelRoot;
        private Image _labelBg;
        private TextMeshProUGUI _labelText;

        private bool _isSelectable;
        private bool _isHovered;
        private bool _isDoubtStyle;

        private static readonly Color SkillIdleBg = new Color(0.16f, 0.13f, 0.08f, 0.90f);
        private static readonly Color SkillHoverBg = new Color(0.46f, 0.34f, 0.12f, 0.98f);
        private static readonly Color SkillRimColor = new Color(0.95f, 0.78f, 0.36f, 1f);

        private static readonly Color DoubtIdleBg = new Color(0.28f, 0.07f, 0.08f, 0.90f);
        private static readonly Color DoubtHoverBg = new Color(0.58f, 0.12f, 0.13f, 0.98f);
        private static readonly Color DoubtRimColor = new Color(0.95f, 0.28f, 0.24f, 1f);

        public int SeatId => seatId;
        public bool IsSelectable => _isSelectable;

        public void Initialize(int seatIndex, SeatedStudentController controller)
        {
            seatId = seatIndex;
            _student = controller;
            seatDisplayName = seatIndex == 1 ? "林浅" : (seatIndex == 2 ? "苏砚" : "夏弥");

            int zoneLayer = LayerMask.NameToLayer("InteractiveZone");
            if (zoneLayer < 0) zoneLayer = 9;

            // 创建独立子节点挂载交互碰撞体（不影响主角色层）
            Transform hitTf = transform.Find("StudentSelectHitbox");
            GameObject hitGo = hitTf != null ? hitTf.gameObject : new GameObject("StudentSelectHitbox");
            hitGo.transform.SetParent(transform, false);
            hitGo.layer = zoneLayer;

            _hitCollider = hitGo.GetComponent<CapsuleCollider>();
            if (_hitCollider == null) _hitCollider = hitGo.AddComponent<CapsuleCollider>();
            _hitCollider.direction = 1; // Y 轴竖直胶囊，包覆人物头部与上身
            _hitCollider.radius = 0.29f;
            _hitCollider.height = 0.92f;
            _hitCollider.center = new Vector3(0f, 0.42f, 0.02f);
            _hitCollider.enabled = false;

            EnsureFloatingLabel();
            SetSelectionState(false, false);
        }

        public void SetSelectionState(bool selectable, bool isDoubtMode)
        {
            _isSelectable = selectable;
            _isDoubtStyle = isDoubtMode;
            if (!selectable) _isHovered = false;

            if (_hitCollider != null)
            {
                _hitCollider.enabled = selectable;
                SyncHitboxToHead();
            }

            if (_labelRoot != null)
            {
                _labelRoot.SetActive(selectable);
                if (selectable && _labelText != null)
                {
                    _labelText.text = isDoubtMode ? $"怀疑 · {seatDisplayName}" : $"选择 · {seatDisplayName}";
                }
            }

            RefreshVisual();
        }

        public void SetHovered(bool hovered)
        {
            if (!_isSelectable) hovered = false;
            if (_isHovered == hovered) return;
            _isHovered = hovered;
            RefreshVisual();
        }

        private void SyncHitboxToHead()
        {
            if (_hitCollider == null || _student == null) return;
            if (_student.TryGetHeadWorldPosition(out Vector3 headWorld))
            {
                Vector3 localHead = _hitCollider.transform.InverseTransformPoint(headWorld);
                _hitCollider.center = new Vector3(localHead.x, localHead.y - 0.16f, localHead.z);
                if (_labelRoot != null)
                {
                    _labelRoot.transform.position = headWorld + new Vector3(0f, 0.28f, 0f);
                }
            }
        }

        private void EnsureFloatingLabel()
        {
            if (_labelRoot != null) return;

            _labelRoot = new GameObject("StudentSelectPromptCanvas", typeof(RectTransform), typeof(Canvas));
            _labelRoot.transform.SetParent(transform, false);
            _labelRoot.transform.localScale = Vector3.one * 0.0018f;

            var canvas = _labelRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 25;

            var rt = _labelRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(210f, 52f);

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(_labelRoot.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            _labelBg = bgGo.GetComponent<Image>();
            var pillSprite = ResourceLoader.LoadUISprite("ui_brass_pill");
            if (pillSprite != null)
            {
                _labelBg.sprite = pillSprite;
                _labelBg.type = Image.Type.Sliced;
            }
            _labelBg.raycastTarget = false;

            var txtGo = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(bgGo.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(10f, 4f);
            txtRt.offsetMax = new Vector2(-10f, -4f);

            _labelText = txtGo.GetComponent<TextMeshProUGUI>();
            var font = ResourceLoader.LoadChineseSerifFont() ?? ResourceLoader.LoadChineseFont();
            if (font != null) _labelText.font = font;
            _labelText.fontSize = 25f;
            _labelText.fontStyle = FontStyles.Bold;
            _labelText.alignment = TextAlignmentOptions.Center;
            _labelText.color = new Color(0.98f, 0.94f, 0.86f, 1f);
            _labelText.raycastTarget = false;

            _labelRoot.SetActive(false);
        }

        private void RefreshVisual()
        {
            if (_student != null)
            {
                Color rim = _isDoubtStyle ? DoubtRimColor : SkillRimColor;
                _student.SetSelectionHighlight(_isSelectable, _isHovered, rim);
            }

            if (_labelBg != null)
            {
                _labelBg.color = _isDoubtStyle
                    ? (_isHovered ? DoubtHoverBg : DoubtIdleBg)
                    : (_isHovered ? SkillHoverBg : SkillIdleBg);
            }

            if (_labelRoot != null && _isSelectable)
            {
                float targetScale = _isHovered ? 0.00215f : 0.00175f;
                _labelRoot.transform.localScale = Vector3.one * targetScale;
            }
        }

        private void LateUpdate()
        {
            if (!_isSelectable) return;
            SyncHitboxToHead();

            if (_labelRoot != null && Camera.main != null)
            {
                float pulse = _isHovered ? 0f : Mathf.Sin(Time.time * 4.5f) * 0.015f;
                if (_student != null && _student.TryGetHeadWorldPosition(out Vector3 headWorld))
                {
                    _labelRoot.transform.position = headWorld + new Vector3(0f, 0.27f + pulse, 0f);
                }
                // 浮标始终正对镜头，平视视角下清晰易读
                _labelRoot.transform.rotation = Camera.main.transform.rotation;
            }
        }
    }
}
