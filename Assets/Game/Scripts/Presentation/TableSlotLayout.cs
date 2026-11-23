using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 统一计算 3D 暗夜木桌上 4 位玩家手牌、正面区、怀疑区及中央“沉睡的她”调和区的精确零重叠槽位，
    /// 并管理 3D 怀疑区标靶与行动悬停预览光圈。桌面顶面基准为 Y = 0。
    /// </summary>
    public class TableSlotLayout : MonoBehaviour
    {
        [Header("桌面基准参数（Inspector 可微调）")]
        [SerializeField] private float tableSurfaceY = 0.014f;
        [SerializeField] private float humanHandY = 0.23f;
        [SerializeField] private float humanHandZ = -0.66f;
        [SerializeField] private float humanHandSpacing = 0.235f;
        [SerializeField] private float humanHandPitch = -50f;
        [SerializeField] private float cardStackThickness = 0.0155f;

        [Header("对手怀疑区 3D 标靶（左=1 / 上=2 / 右=3）")]
        [SerializeField] private DoubtZoneTarget[] opponentDoubtTargets = new DoubtZoneTarget[3];

        private GameObject _faceUpPreviewPad;
        private GameObject _preservationPreviewPad;
        private Material _faceUpPreviewMat;
        private Material _preservationPreviewMat;

        private static readonly Vector3[] DefaultDoubtZonePositions =
        {
            new Vector3(-0.68f, 0.010f, 0.30f), // 座位 1：林浅怀疑区（紧贴左侧林浅手牌前方）
            new Vector3( 0.28f, 0.010f, 0.45f), // 座位 2：苏砚怀疑区（紧贴顶部苏砚手牌右下方，距夏弥留足 18cm 净空）
            new Vector3( 0.72f, 0.010f, 0.28f)  // 座位 3：夏弥怀疑区（紧贴右侧夏弥手牌前方）
        };

        private static readonly Vector3[] DefaultDoubtZoneScales =
        {
            new Vector3(0.32f, 0.012f, 0.30f),
            new Vector3(0.28f, 0.012f, 0.28f),
            new Vector3(0.32f, 0.012f, 0.30f)
        };

        private void Awake()
        {
            // 防止旧场景序列化残留的过小堆叠间距（如 0.009）覆盖防闪烁安全值
            if (cardStackThickness < 0.0155f) cardStackThickness = 0.0155f;
            if (tableSurfaceY < 0.014f) tableSurfaceY = 0.014f;

            EnsureAndSyncDoubtHitboxes();
        }

        private void EnsureAndSyncDoubtHitboxes()
        {
            if (opponentDoubtTargets == null || opponentDoubtTargets.Length < 3)
            {
                opponentDoubtTargets = new DoubtZoneTarget[3];
            }

            int zoneLayer = LayerMask.NameToLayer("InteractiveZone");
            if (zoneLayer < 0) zoneLayer = 9;

            for (int i = 0; i < 3; i++)
            {
                int seatId = i + 1;
                if (opponentDoubtTargets[i] == null)
                {
                    // 自愈兜底：若旧场景中因脚本拆文件出现空槽位，自动查找或动态重建标靶，确保 100% 亮起可点击
                    Transform existing = transform.Find($"DoubtZoneHitbox_Seat{seatId}");
                    GameObject zoneGo;
                    if (existing != null)
                    {
                        zoneGo = existing.gameObject;
                    }
                    else
                    {
                        zoneGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        zoneGo.name = $"DoubtZoneHitbox_Seat{seatId}_Runtime";
                        zoneGo.transform.SetParent(transform, false);
                    }

                    zoneGo.layer = zoneLayer;
                    var comp = zoneGo.GetComponent<DoubtZoneTarget>();
                    if (comp == null) comp = zoneGo.AddComponent<DoubtZoneTarget>();
                    comp.Configure(seatId, zoneGo.GetComponent<MeshRenderer>());
                    opponentDoubtTargets[i] = comp;
                }

                var target = opponentDoubtTargets[i];
                target.gameObject.layer = zoneLayer;
                target.transform.position = DefaultDoubtZonePositions[i];
                target.transform.localScale = DefaultDoubtZoneScales[i];
                target.SetSelectable(false);
            }
        }

        public void SetDoubtTargets(DoubtZoneTarget[] targets)
        {
            opponentDoubtTargets = targets;
        }

        public void SetAllDoubtTargetsSelectable(bool selectable)
        {
            EnsureAndSyncDoubtHitboxesIfMissing();
            for (int i = 0; i < opponentDoubtTargets.Length; i++)
            {
                if (opponentDoubtTargets[i] != null)
                {
                    opponentDoubtTargets[i].SetSelectable(selectable);
                }
            }
        }

        private void EnsureAndSyncDoubtHitboxesIfMissing()
        {
            if (opponentDoubtTargets == null || opponentDoubtTargets.Length < 3
                || opponentDoubtTargets[0] == null || opponentDoubtTargets[1] == null || opponentDoubtTargets[2] == null)
            {
                EnsureAndSyncDoubtHitboxes();
            }
        }

        /// <summary>
        /// 悬停三枚行动印章或进入怀疑选人模式时点亮 3D 桌面对应落牌区引导光圈（0=清除, 1=正面技能区, 2=中央调和阵, 3=对手怀疑区）。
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
                    new Vector3(0.66f, 0.068f, -0.50f),
                    new Vector3(0.42f, 0.36f, 1f),
                    new Color(0.42f, 0.80f, 0.90f, 0.65f),
                    out _faceUpPreviewMat);
            }

            if (_preservationPreviewPad == null)
            {
                _preservationPreviewPad = CreateGlowPad(
                    "PreservationZonePreviewGlow",
                    new Vector3(0f, 0.068f, 0.04f),
                    new Vector3(0.50f, 0.68f, 1f),
                    new Color(0.46f, 0.84f, 0.50f, 0.65f),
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
                float x = centerOffset * humanHandSpacing;
                float arcZ = humanHandZ + Mathf.Abs(centerOffset) * 0.022f - idx * 0.002f;
                float y = humanHandY - Mathf.Abs(centerOffset) * 0.012f;
                float yaw = centerOffset * 4.5f;
                pos = new Vector3(x, y, arcZ);
                rot = Quaternion.Euler(humanHandPitch, yaw, 0f);
                return;
            }

            float zFlip = faceUp ? 0f : 180f;
            float yHand = tableSurfaceY + idx * cardStackThickness;

            if (seatId == 1)
            {
                pos = new Vector3(-1.03f, yHand, 0.14f + centerOffset * 0.22f);
                rot = Quaternion.Euler(0f, 90f, zFlip);
                return;
            }

            if (seatId == 2)
            {
                pos = new Vector3(centerOffset * 0.22f, yHand, 0.69f);
                rot = Quaternion.Euler(0f, 180f, zFlip);
                return;
            }

            pos = new Vector3(1.03f, yHand, 0.14f - centerOffset * 0.22f);
            rot = Quaternion.Euler(0f, -90f, zFlip);
        }

        private void GetFaceUpTransform(int seatId, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.004f + seatId * 0.0015f + idx * cardStackThickness;

            switch (seatId)
            {
                case 0:
                    pos = new Vector3(0.66f + offset * 0.15f, y, -0.52f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                case 1:
                    // 林浅正面区（左中下，与上方怀疑区 z=+0.30 留出 18cm 清晰间距）
                    pos = new Vector3(-0.68f, y, -0.14f + offset * 0.13f);
                    rot = Quaternion.Euler(0f, 90f, 0f);
                    return;
                case 2:
                    // 苏砚正面区（顶左，与顶右怀疑区关于苏砚手牌严格对称）
                    pos = new Vector3(-0.28f + offset * 0.11f, y, 0.45f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                default:
                    // 夏弥正面区（右中下，与上方怀疑区 z=+0.28 留出清晰间距）
                    pos = new Vector3(0.72f, y, -0.14f + offset * 0.13f);
                    rot = Quaternion.Euler(0f, -90f, 0f);
                    return;
            }
        }

        private void GetDoubtTransform(int seatId, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.008f + seatId * 0.0015f + idx * cardStackThickness;
            float zFlip = faceUp ? 0f : 180f;

            switch (seatId)
            {
                case 0:
                    pos = new Vector3(-0.66f + offset * 0.12f, y, -0.52f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                case 1:
                    // 林浅怀疑区（紧贴左侧林浅手牌前方，与林浅正面区完全不重合）
                    pos = new Vector3(-0.68f, y, 0.30f + offset * 0.10f);
                    rot = Quaternion.Euler(0f, 90f, zFlip);
                    return;
                case 2:
                    // 苏砚怀疑区（紧贴顶部苏砚手牌右下方，与右侧夏弥怀疑区留足 18cm 净空）
                    pos = new Vector3(0.28f + offset * 0.10f, y, 0.45f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                default:
                    // 夏弥怀疑区（紧贴右侧夏弥手牌前方）
                    pos = new Vector3(0.72f, y, 0.28f + offset * 0.10f);
                    rot = Quaternion.Euler(0f, -90f, zFlip);
                    return;
            }
        }

        private void GetPreservationTransform(int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            int col = idx % 4;
            int row = idx / 4;
            int colsInRow = Mathf.Min(4, count - row * 4);
            float x = (col - (colsInRow - 1) * 0.5f) * 0.13f;
            float z = 0.10f - row * 0.18f;
            float y = tableSurfaceY + 0.010f + idx * cardStackThickness;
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
