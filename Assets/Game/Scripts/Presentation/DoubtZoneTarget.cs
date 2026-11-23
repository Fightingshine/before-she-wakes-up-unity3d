using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 挂载于桌面 3 位对手怀疑区的 3D 碰撞体标靶，供两段式射线点选怀疑目标使用。
    /// 必须独立存在于同名文件 DoubtZoneTarget.cs 中，满足 Unity 场景/预制体 MonoBehaviour 序列化规范。
    /// </summary>
    public class DoubtZoneTarget : MonoBehaviour
    {
        [SerializeField] private int targetPlayerId;
        [SerializeField] private MeshRenderer highlightRenderer;

        private Material _mat;
        private GameObject _glowQuad;
        private MeshRenderer _glowRenderer;
        private bool _isHighlighted;

        private static readonly Color IdleColor = new Color(0.96f, 0.20f, 0.18f, 0.78f);
        private static readonly Color HoverColor = new Color(1.00f, 0.80f, 0.30f, 0.96f);

        public int TargetPlayerId => targetPlayerId;

        public void Configure(int playerId, MeshRenderer rendererRef)
        {
            targetPlayerId = playerId;
            highlightRenderer = rendererRef;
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
                // 抬高至世界高度约 Y = 0.075，确保即使该怀疑区已有叠牌，血红发光框仍稳稳浮在最上方清晰可见
                _glowQuad.transform.localPosition = new Vector3(0f, 5.4f, 0f);
                _glowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _glowQuad.transform.localScale = new Vector3(1.14f, 1.14f, 1f);

                _glowRenderer = _glowQuad.GetComponent<MeshRenderer>();
                _glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _glowRenderer.receiveShadows = false;
            }

            if (_mat == null)
            {
                _mat = CreateZoneGlowMaterial(IdleColor);
                if (_glowRenderer != null) _glowRenderer.sharedMaterial = _mat;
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
                float s = _isHighlighted ? 1.22f : (1.12f + Mathf.Sin(Time.time * 3.6f + targetPlayerId) * 0.03f);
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
