using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 挂载于桌面 3 位对手怀疑区的 3D 碰撞体标靶，供两段式射线点选怀疑目标使用。
    /// 自带呼吸脉动血红发光框与清晰 3D 姓名铭牌（如「怀疑 · 林浅」），悬停时高亮金光并提示点击盖章。
    /// </summary>
    public class DoubtZoneTarget : MonoBehaviour
    {
        [SerializeField] private int targetPlayerId;
        [SerializeField] private MeshRenderer highlightRenderer;

        private Material _mat;
        private GameObject _glowQuad;
        private MeshRenderer _glowRenderer;
        private GameObject _labelCanvasGo;
        private Image _labelBg;
        private TMP_Text _labelText;
        private bool _isHighlighted;
        private string _ownerName = "";

        private static readonly Color IdleColor = new Color(0.96f, 0.20f, 0.18f, 0.80f);
        private static readonly Color HoverColor = new Color(1.00f, 0.82f, 0.30f, 0.98f);
        private static readonly Color IdleLabelBg = new Color(0.32f, 0.07f, 0.07f, 0.92f);
        private static readonly Color HoverLabelBg = new Color(0.56f, 0.36f, 0.10f, 0.96f);

        public int TargetPlayerId => targetPlayerId;

        public void Configure(int playerId, MeshRenderer rendererRef)
        {
            targetPlayerId = playerId;
            highlightRenderer = rendererRef;
        }

        public void SetOwnerDisplayName(string ownerName)
        {
            _ownerName = ownerName;
            RefreshLabelText();
        }

        public void SetSelectable(bool active)
        {
            gameObject.SetActive(active);
            if (active)
            {
                EnsureVisualReady();
                SetHighlighted(false);
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            _isHighlighted = highlighted;
            EnsureVisualReady();
            ApplyGlowColor(highlighted ? HoverColor : IdleColor);
            if (_labelBg != null) _labelBg.color = highlighted ? HoverLabelBg : IdleLabelBg;
            RefreshLabelText();
        }

        private string GetEffectiveOwnerName()
        {
            if (!string.IsNullOrEmpty(_ownerName)) return _ownerName;
            switch (targetPlayerId)
            {
                case 1: return "林浅";
                case 2: return "苏砚";
                case 3: return "夏弥";
                default: return $"玩家{targetPlayerId}";
            }
        }

        private void RefreshLabelText()
        {
            if (_labelText == null) return;
            string name = GetEffectiveOwnerName();
            _labelText.text = _isHighlighted ? $"点击盖章 · {name}" : $"怀疑 · {name}";
            _labelText.color = _isHighlighted ? new Color(1f, 0.95f, 0.72f, 1f) : new Color(0.98f, 0.90f, 0.84f, 1f);
        }

        private void EnsureVisualReady()
        {
            if (highlightRenderer != null && highlightRenderer.enabled)
            {
                highlightRenderer.enabled = false;
            }

            if (_glowQuad == null)
            {
                _glowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _glowQuad.name = "GlowReticleVisual";
                Destroy(_glowQuad.GetComponent<Collider>());
                _glowQuad.transform.SetParent(transform, false);
                _glowQuad.transform.localPosition = new Vector3(0f, 5.4f, 0f);
                _glowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _glowQuad.transform.localScale = new Vector3(1.06f, 1.06f, 1f);

                _glowRenderer = _glowQuad.GetComponent<MeshRenderer>();
                _glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _glowRenderer.receiveShadows = false;
            }

            if (_mat == null)
            {
                _mat = CreateZoneGlowMaterial(IdleColor);
                if (_glowRenderer != null) _glowRenderer.sharedMaterial = _mat;
            }

            if (_labelCanvasGo == null)
            {
                // 使用独立世界坐标缩放补偿父节点非等比缩放，确保「怀疑 · 姓名」标签比例端正、清晰可读
                _labelCanvasGo = new GameObject("DoubtOwnerLabelCanvas", typeof(RectTransform), typeof(Canvas));
                _labelCanvasGo.transform.SetParent(transform, false);
                _labelCanvasGo.transform.localPosition = new Vector3(0f, 6.4f, 0f);
                _labelCanvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                Vector3 ps = transform.localScale;
                float invX = ps.x > 0.001f ? 1f / ps.x : 1f;
                float invZ = ps.z > 0.001f ? 1f / ps.z : 1f;
                _labelCanvasGo.transform.localScale = new Vector3(0.00125f * invX, 0.00125f * invZ, 0.00125f);

                var canvas = _labelCanvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var crt = _labelCanvasGo.GetComponent<RectTransform>();
                crt.sizeDelta = new Vector2(210f, 54f);

                var bgGo = new GameObject("LabelBg", typeof(RectTransform), typeof(Image));
                bgGo.transform.SetParent(crt, false);
                var bgrt = bgGo.GetComponent<RectTransform>();
                bgrt.anchorMin = Vector2.zero;
                bgrt.anchorMax = Vector2.one;
                bgrt.offsetMin = Vector2.zero;
                bgrt.offsetMax = Vector2.zero;

                _labelBg = bgGo.GetComponent<Image>();
                var pillSp = ResourceLoader.LoadUISprite("ui_pill_white", new Vector4(34, 16, 34, 16));
                if (pillSp != null)
                {
                    _labelBg.sprite = pillSp;
                    _labelBg.type = Image.Type.Sliced;
                    _labelBg.pixelsPerUnitMultiplier = 1.6f;
                }
                _labelBg.color = IdleLabelBg;
                _labelBg.raycastTarget = false;

                var txtGo = new GameObject("LabelTxt", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtGo.transform.SetParent(bgrt, false);
                var trt = txtGo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(8f, 2f);
                trt.offsetMax = new Vector2(-8f, -2f);

                _labelText = txtGo.GetComponent<TextMeshProUGUI>();
                var font = ResourceLoader.LoadChineseSerifFont();
                if (font != null) _labelText.font = font;
                _labelText.fontSize = 26f;
                _labelText.fontStyle = FontStyles.Bold;
                _labelText.alignment = TextAlignmentOptions.Center;
                _labelText.enableWordWrapping = false;
                _labelText.raycastTarget = false;

                RefreshLabelText();
            }
        }

        private void Update()
        {
            if (_mat == null) return;
            float pulse = 0.76f + Mathf.Sin(Time.time * 4.6f + targetPlayerId) * 0.24f;
            Color baseCol = _isHighlighted ? HoverColor : IdleColor;
            Color animated = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (_isHighlighted ? 1f : pulse));
            ApplyGlowColor(animated);

            if (_glowQuad != null)
            {
                float s = _isHighlighted ? 1.14f : (1.04f + Mathf.Sin(Time.time * 3.6f + targetPlayerId) * 0.03f);
                _glowQuad.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private void ApplyGlowColor(Color c)
        {
            if (_mat == null) return;
            if (_mat.HasProperty("_TintColor")) _mat.SetColor("_TintColor", c);
            else if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
        }

        internal static Material CreateZoneGlowMaterial(Color initialColor)
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Unlit/Transparent")
                ?? Shader.Find("Standard");
            var mat = new Material(shader);
            Texture2D frameTex = Resources.Load<Texture2D>("UI/ui_zone_frame");
            mat.mainTexture = frameTex != null ? frameTex : Texture2D.whiteTexture;
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", initialColor);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", initialColor);
            return mat;
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
