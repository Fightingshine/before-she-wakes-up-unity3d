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
        [SerializeField] private float humanHandY = 0.205f;
        [SerializeField] private float humanHandZ = -1.06f;
        [SerializeField] private float humanHandSpacing = 0.156f;
        [SerializeField] private float humanHandPitch = -68f;
        [SerializeField] private float cardStackThickness = 0.0155f;

        [Header("分区自适应卡牌缩放（杜绝牌过大糊脸与遮挡调和阵）")]
        [SerializeField] private float playerHandCardScale = 0.72f;
        [SerializeField] private float opponentHandCardScale = 0.56f;
        [SerializeField] private float tabletopCardScale = 0.78f;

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
            // 防止旧场景序列化残留的参数覆盖新版精致比例与手持位置
            if (cardStackThickness < 0.0155f) cardStackThickness = 0.0155f;
            if (tableSurfaceY < 0.014f) tableSurfaceY = 0.014f;
            if (humanHandSpacing > 0.17f || humanHandY > 0.23f)
            {
                humanHandY = 0.205f;
                humanHandZ = -1.06f;
                humanHandSpacing = 0.156f;
                humanHandPitch = -68f;
            }
            if (playerHandCardScale <= 0.1f) playerHandCardScale = 0.72f;
            if (opponentHandCardScale <= 0.1f) opponentHandCardScale = 0.56f;
            if (tabletopCardScale <= 0.1f) tabletopCardScale = 0.78f;

            EnsureAndSyncDoubtHitboxes();
        }

        /// <summary>
        /// 返回不同区域的自适应卡牌缩放：对手手中精巧不糊脸、玩家手里清晰不遮阵、落桌后规整易读。
        /// </summary>
        public float GetCardScale(CardZone zone, int ownerPlayerId, bool faceUp)
        {
            if (zone == CardZone.Hand)
            {
                if (ownerPlayerId == 0) return playerHandCardScale;
                return faceUp ? tabletopCardScale : opponentHandCardScale;
            }
            return tabletopCardScale;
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
                // 玩家手牌：自然立持于身前下方视野（离开桌面，像亲手握牌的弧形扇面）
                float x = centerOffset * humanHandSpacing;
                float arcZ = humanHandZ + Mathf.Abs(centerOffset) * 0.018f - idx * 0.003f;
                float y = humanHandY - Mathf.Abs(centerOffset) * 0.012f;
                float yaw = centerOffset * 4.0f;
                float roll = -centerOffset * 3.2f;
                pos = new Vector3(x, y, arcZ);
                rot = Quaternion.Euler(humanHandPitch, yaw, roll);
                return;
            }

            // 终局翻开三位 AI 最后一张底牌（faceUp == true）时，顺势摊平放回桌面展示真实身份
            if (faceUp)
            {
                float yFlat = tableSurfaceY + 0.012f + idx * cardStackThickness;
                if (seatId == 1)
                {
                    pos = new Vector3(-0.96f, yFlat, 0.16f + centerOffset * 0.20f);
                    rot = Quaternion.Euler(0f, 90f, 0f);
                    return;
                }
                if (seatId == 2)
                {
                    pos = new Vector3(centerOffset * 0.20f, yFlat, 0.66f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                }
                pos = new Vector3(0.96f, yFlat, 0.16f - centerOffset * 0.20f);
                rot = Quaternion.Euler(0f, -90f, 0f);
                return;
            }

            // 对局进行中：三位 AI 同学用手在胸前微侧竖立持牌扇（绝不摆在桌面上！牌背朝向玩家、卡面朝向人物自己）
            Vector3 anchor;
            float facingYaw;
            if (!SeatedStudentController.TryGetHandFanAnchor(seatId, out anchor, out facingYaw))
            {
                if (seatId == 1) { anchor = new Vector3(-1.34f, 0.20f, 0.30f); facingYaw = 96f; }
                else if (seatId == 2) { anchor = new Vector3(0.15f, 0.20f, 0.94f); facingYaw = 176f; }
                else { anchor = new Vector3(1.34f, 0.20f, 0.10f); facingYaw = -96f; }
            }

            Quaternion seatFacing = Quaternion.Euler(0f, facingYaw, 0f);
            Vector3 seatRight = seatFacing * Vector3.right;
            Vector3 seatForward = seatFacing * Vector3.forward;

            // 精巧薄扇错开（匹配 0.56x 卡面与手指捏合夹缝：间距 4.8cm、单张厚度错开 4.5mm 既防闪烁又完整纳入拇指与食中指之间）
            pos = anchor
                + seatRight * (centerOffset * 0.048f)
                - seatForward * (idx * 0.0045f)
                + Vector3.down * (Mathf.Abs(centerOffset) * 0.007f);

            // 卡面 (+Y) 朝向持牌者、卡背 (-Y) 与已知角标朝向桌面与玩家、卡顶 (+Z) 端正朝上，倾角与手背平面严格平行 (-74°)
            float fanRoll = -centerOffset * 5.8f;
            rot = seatFacing * Quaternion.Euler(-74f, 0f, fanRoll);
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
