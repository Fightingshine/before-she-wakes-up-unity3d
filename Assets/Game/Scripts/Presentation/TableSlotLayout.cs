using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 挂载于桌面 3 位对手怀疑区的 3D 碰撞体标靶，供两段式射线点选怀疑目标使用。
    /// 使用 Legacy Shaders/Particles/Alpha Blended + 发光边框贴图并带呼吸脉动，确保在任意卡面与桌布上方清晰醒目。
    /// </summary>
    public class DoubtZoneTarget : MonoBehaviour
    {
        [SerializeField] private int targetPlayerId;
        [SerializeField] private MeshRenderer highlightRenderer;

        private Material _mat;
        private GameObject _glowQuad;
        private MeshRenderer _glowRenderer;
        private bool _isHighlighted;

        private static readonly Color IdleColor = new Color(0.95f, 0.20f, 0.18f, 0.65f);
        private static readonly Color HoverColor = new Color(1.00f, 0.78f, 0.28f, 0.92f);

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
            // 隐藏原有 Cube 的厚方盒渲染，改由紧贴其上方的清晰发光边框 Quad 呈现，避免与桌面卡面重叠穿插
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
                // 抬高至局部上方（不受父物体 Y 缩放 0.012 压扁，约世界高度 Y=0.030，稳稳浮在桌布与已有卡牌之上）
                _glowQuad.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                _glowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _glowQuad.transform.localScale = new Vector3(1.12f, 1.12f, 1f);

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
            float pulse = 0.78f + Mathf.Sin(Time.time * 4.5f + targetPlayerId) * 0.22f;
            Color baseCol = _isHighlighted ? HoverColor : IdleColor;
            Color animated = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (_isHighlighted ? 1f : pulse));
            ApplyGlowColor(animated);

            if (_glowQuad != null)
            {
                float s = _isHighlighted ? 1.20f : (1.10f + Mathf.Sin(Time.time * 3.5f + targetPlayerId) * 0.03f);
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

    /// <summary>
    /// 统一计算 3D 暗夜木桌上 4 位玩家手牌、正面区、怀疑区及中央“沉睡的她”调和区的精确槽位。
    /// 桌面顶面基准为 Y = 0。
    /// </summary>
    public class TableSlotLayout : MonoBehaviour
    {
        [Header("桌面基准参数（Inspector 可微调）")]
        [SerializeField] private float tableSurfaceY = 0.012f;
        [SerializeField] private float humanHandY = 0.23f;
        [SerializeField] private float humanHandZ = -0.66f;
        [SerializeField] private float humanHandSpacing = 0.24f;
        [SerializeField] private float humanHandPitch = -50f;
        [SerializeField] private float cardStackThickness = 0.009f;

        [Header("对手怀疑区 3D 标靶（左=1 / 上=2 / 右=3）")]
        [SerializeField] private DoubtZoneTarget[] opponentDoubtTargets = new DoubtZoneTarget[3];

        private GameObject _faceUpPreviewPad;
        private GameObject _preservationPreviewPad;
        private Material _faceUpPreviewMat;
        private Material _preservationPreviewMat;

        public void SetDoubtTargets(DoubtZoneTarget[] targets)
        {
            opponentDoubtTargets = targets;
        }

        public void SetAllDoubtTargetsSelectable(bool selectable)
        {
            if (opponentDoubtTargets == null) return;
            for (int i = 0; i < opponentDoubtTargets.Length; i++)
            {
                if (opponentDoubtTargets[i] != null)
                {
                    opponentDoubtTargets[i].SetSelectable(selectable);
                }
            }
        }

        /// <summary>
        /// 悬停三枚行动印章时联动点亮 3D 桌面对应落牌区柔和引导光晕（0=清除, 1=正面技能区, 2=中央调和阵, 3=对手怀疑区）。
        /// </summary>
        public void SetActionPreviewZone(int mode)
        {
            EnsurePreviewPads();
            if (_faceUpPreviewPad != null) _faceUpPreviewPad.SetActive(mode == 1);
            if (_preservationPreviewPad != null) _preservationPreviewPad.SetActive(mode == 2);
            SetAllDoubtTargetsSelectable(mode == 3);
        }

        private void EnsurePreviewPads()
        {
            if (_faceUpPreviewPad == null)
            {
                _faceUpPreviewPad = CreateGlowPad(
                    "FaceUpZonePreviewGlow",
                    new Vector3(0.58f, 0.028f, -0.36f),
                    new Vector3(0.38f, 0.38f, 1f),
                    new Color(0.42f, 0.80f, 0.90f, 0.62f),
                    out _faceUpPreviewMat);
            }

            if (_preservationPreviewPad == null)
            {
                _preservationPreviewPad = CreateGlowPad(
                    "PreservationZonePreviewGlow",
                    new Vector3(0f, 0.028f, 0.06f),
                    new Vector3(0.52f, 0.72f, 1f),
                    new Color(0.46f, 0.84f, 0.50f, 0.62f),
                    out _preservationPreviewMat);
            }
        }

        private GameObject CreateGlowPad(string goName, Vector3 pos, Vector3 scale, Color color, out Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = goName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;

            mat = DoubtZoneTarget.CreateZoneGlowMaterial(color);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private void OnDestroy()
        {
            if (_faceUpPreviewMat != null) Destroy(_faceUpPreviewMat);
            if (_preservationPreviewMat != null) Destroy(_preservationPreviewMat);
        }

        public Vector3 GetDeckSpawnPosition()
        {
            return new Vector3(0f, tableSurfaceY + 0.08f, 0.06f);
        }

        public void GetCardTransform(
            CardZone zone,
            int ownerPlayerId,
            int slotIndex,
            int totalInZone,
            bool faceUp,
            out Vector3 position,
            out Quaternion rotation)
        {
            switch (zone)
            {
                case CardZone.Hand:
                    GetHandTransform(ownerPlayerId, slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
                case CardZone.FaceUp:
                    GetFaceUpTransform(ownerPlayerId, slotIndex, totalInZone, out position, out rotation);
                    return;
                case CardZone.Doubt:
                    GetDoubtTransform(ownerPlayerId, slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
                case CardZone.Preservation:
                default:
                    GetPreservationTransform(slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
            }
        }

        private void GetHandTransform(int seatId, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float centerOffset = idx - (count - 1) * 0.5f;

            if (seatId == 0)
            {
                // 人类玩家近景微弧扇形立牌（正面对着相机）
                float x = centerOffset * humanHandSpacing;
                float arcZ = humanHandZ + Mathf.Abs(centerOffset) * 0.022f;
                float y = humanHandY - Mathf.Abs(centerOffset) * 0.012f;
                float yaw = centerOffset * 4.5f;
                pos = new Vector3(x, y, arcZ);
                rot = Quaternion.Euler(humanHandPitch, yaw, 0f);
                return;
            }

            float zFlip = faceUp ? 0f : 180f;

            if (seatId == 1)
            {
                // 左侧 AI（林浅）
                pos = new Vector3(-0.98f, tableSurfaceY + idx * 0.002f, 0.06f + centerOffset * 0.17f);
                rot = Quaternion.Euler(0f, 90f, zFlip);
                return;
            }

            if (seatId == 2)
            {
                // 对面 AI（苏砚）
                pos = new Vector3(centerOffset * 0.18f, tableSurfaceY + idx * 0.002f, 0.68f);
                rot = Quaternion.Euler(0f, 180f, zFlip);
                return;
            }

            // 右侧 AI（夏弥）
            pos = new Vector3(0.98f, tableSurfaceY + idx * 0.002f, 0.06f - centerOffset * 0.17f);
            rot = Quaternion.Euler(0f, -90f, zFlip);
        }

        private void GetFaceUpTransform(int seatId, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + idx * cardStackThickness;

            switch (seatId)
            {
                case 0:
                    pos = new Vector3(0.58f + offset * 0.14f, y, -0.36f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                case 1:
                    pos = new Vector3(-0.68f, y, -0.14f + offset * 0.14f);
                    rot = Quaternion.Euler(0f, 90f, 0f);
                    return;
                case 2:
                    pos = new Vector3(-0.24f + offset * 0.14f, y, 0.42f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                default:
                    pos = new Vector3(0.68f, y, -0.14f + offset * 0.14f);
                    rot = Quaternion.Euler(0f, -90f, 0f);
                    return;
            }
        }

        private void GetDoubtTransform(int seatId, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + idx * cardStackThickness;
            float zFlip = faceUp ? 0f : 180f;

            switch (seatId)
            {
                case 0:
                    pos = new Vector3(-0.58f + offset * 0.11f, y, -0.36f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                case 1:
                    pos = new Vector3(-0.52f, y, 0.22f + offset * 0.10f);
                    rot = Quaternion.Euler(0f, 90f, zFlip);
                    return;
                case 2:
                    pos = new Vector3(0.24f + offset * 0.10f, y, 0.42f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                default:
                    pos = new Vector3(0.52f, y, 0.22f + offset * 0.10f);
                    rot = Quaternion.Euler(0f, -90f, zFlip);
                    return;
            }
        }

        private void GetPreservationTransform(int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            int col = idx % 4;
            int row = idx / 4;
            int colsInRow = Mathf.Min(4, count - row * 4);
            float x = (col - (colsInRow - 1) * 0.5f) * 0.15f;
            float z = 0.12f - row * 0.16f;
            float y = tableSurfaceY + 0.006f + idx * cardStackThickness;
            pos = new Vector3(x, y, z);
            rot = Quaternion.Euler(0f, 0f, faceUp ? 0f : 180f);
        }

        public Vector3 GetSeatAnchorWorldPosition(int seatId)
        {
            switch (seatId)
            {
                case 0: return new Vector3(0f, 0.35f, -0.78f);
                case 1: return new Vector3(-1.02f, 0.26f, 0.28f);
                case 2: return new Vector3(0f, 0.26f, 0.80f);
                default: return new Vector3(1.02f, 0.26f, 0.28f);
            }
        }
    }
}
