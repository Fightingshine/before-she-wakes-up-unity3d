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
        [SerializeField] private float humanHandY = 0.272f;
        [SerializeField] private float humanHandZ = -1.14f;
        [SerializeField] private float humanHandSpacing = 0.194f;
        [SerializeField] private float humanHandPitch = -64f;
        [SerializeField] private float cardStackThickness = 0.0056f;

        [Header("分区自适应卡牌缩放（玩家手牌放大易读、对手持牌精巧、桌面整齐贴合）")]
        [SerializeField] private float playerHandCardScale = 0.90f;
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
            new Vector3(-0.72f, 0.010f, 0.34f), // 座位 1：林浅怀疑区（左中上，与夏弥严格对称）
            new Vector3( 0.34f, 0.010f, 0.46f), // 座位 2：苏砚怀疑区（顶右，与正面区严格对称）
            new Vector3( 0.72f, 0.010f, 0.34f)  // 座位 3：夏弥怀疑区（右中上，与林浅严格对称）
        };

        private static readonly Vector3[] DefaultDoubtZoneScales =
        {
            new Vector3(0.32f, 0.012f, 0.30f),
            new Vector3(0.28f, 0.012f, 0.28f),
            new Vector3(0.32f, 0.012f, 0.30f)
        };

        private void Awake()
        {
            // 自动升级旧场景序列化残留参数：收紧贴桌叠牌厚度、放大玩家近景手牌便于直读技能文字
            if (tableSurfaceY < 0.014f) tableSurfaceY = 0.014f;
            if (cardStackThickness > 0.008f || cardStackThickness < 0.003f) cardStackThickness = 0.0056f;
            if (playerHandCardScale < 0.85f || humanHandY < 0.25f)
            {
                playerHandCardScale = 0.90f;
                humanHandY = 0.272f;
                humanHandZ = -1.14f;
                humanHandSpacing = 0.194f;
                humanHandPitch = -64f;
            }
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
        /// 悬停三枚行动印章时点亮 3D 桌面对应落牌区引导光圈（0=清除, 1=正面技能区, 2=中央调和阵；怀疑统一走 3D 人物点选，不再显示旧红框）。
        /// </summary>
        public void SetActionPreviewZone(int mode)
        {
            EnsurePreviewPads();
            if (_faceUpPreviewPad != null) _faceUpPreviewPad.SetActive(mode == 1);
            if (_preservationPreviewPad != null) _preservationPreviewPad.SetActive(mode == 2);
            SetAllDoubtTargetsSelectable(false);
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
                // 玩家手牌：放大近景清晰扇面，按当前手牌张数（1~7张）自适应间距，保证 6 张开局零重叠且技能文字一眼看清
                float adaptiveSpacing = count <= 4
                    ? humanHandSpacing
                    : count == 5
                        ? 0.192f
                        : count == 6
                            ? 0.186f
                            : Mathf.Clamp(0.98f / Mathf.Max(1, count - 1), 0.125f, 0.186f);
                float x = centerOffset * adaptiveSpacing;
                float arcZ = humanHandZ + Mathf.Abs(centerOffset) * 0.010f - idx * 0.0025f;
                float y = humanHandY - Mathf.Abs(centerOffset) * 0.0055f;
                float yaw = centerOffset * 2.4f;
                float roll = -centerOffset * 1.8f;
                pos = new Vector3(x, y, arcZ);
                rot = Quaternion.Euler(humanHandPitch, yaw, faceUp ? roll : roll + 180f);
                return;
            }

            // 终局翻开三位 AI 最后一张底牌（faceUp == true）时，顺势摊平放回桌面展示真实身份
            if (faceUp)
            {
                float yFlat = tableSurfaceY + 0.008f + idx * cardStackThickness;
                if (seatId == 1)
                {
                    pos = new Vector3(-0.96f, yFlat, 0.16f + centerOffset * 0.18f);
                    rot = Quaternion.Euler(0f, 90f, 0f);
                    return;
                }
                if (seatId == 2)
                {
                    pos = new Vector3(centerOffset * 0.18f, yFlat, 0.68f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                }
                pos = new Vector3(0.96f, yFlat, 0.16f - centerOffset * 0.18f);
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

            // 自适应收拢薄扇（兼容官方 6 张开局手牌：总扇宽严格控制在 15.5cm 内，稳稳捏在指缝间不外溢）
            float oppSpacing = count <= 4 ? 0.044f : Mathf.Clamp(0.155f / Mathf.Max(1, count - 1), 0.024f, 0.044f);
            float oppRollStep = count <= 4 ? 5.2f : Mathf.Clamp(18f / Mathf.Max(1, count - 1), 2.8f, 5.2f);
            pos = anchor
                + seatRight * (centerOffset * oppSpacing)
                - seatForward * (idx * 0.0038f)
                + Vector3.down * (Mathf.Abs(centerOffset) * 0.0055f);

            // 卡面 (+Y) 朝向持牌者、卡背 (-Y) 与已知角标朝向桌面与玩家、卡顶 (+Z) 端正朝上，倾角与手背平面严格平行 (-74°)
            float fanRoll = -centerOffset * oppRollStep;
            rot = seatFacing * Quaternion.Euler(-74f, 0f, fanRoll);
        }

        /// <summary>
        /// 复盘上帝视角专用：将对面 3 席手牌正面朝向镜头整齐排开在各自桌沿内侧，避开正面区与怀疑区。
        /// </summary>
        public void GetReplayOpenHandTransform(int displaySeat, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            if (displaySeat == 0)
            {
                GetHandTransform(0, idx, count, faceUp: true, out pos, out rot);
                return;
            }

            float centerOffset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.016f + idx * cardStackThickness;
            float step = count <= 1 ? 0f : Mathf.Min(0.118f, 0.56f / (count - 1));

            if (displaySeat == 1)
            {
                pos = new Vector3(-1.04f, y, 0.10f + centerOffset * step);
                rot = Quaternion.Euler(-20f, 26f, 0f);
                return;
            }
            if (displaySeat == 2)
            {
                pos = new Vector3(centerOffset * step, y + 0.01f, 0.69f);
                rot = Quaternion.Euler(-22f, 0f, 0f);
                return;
            }
            pos = new Vector3(1.04f, y, 0.10f - centerOffset * step);
            rot = Quaternion.Euler(-20f, -26f, 0f);
        }

        public float GetReplayOpenHandScale(int displaySeat)
        {
            return displaySeat == 0 ? playerHandCardScale : 0.72f;
        }

        private void GetFaceUpTransform(int seatId, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;

            switch (seatId)
            {
                case 0:
                {
                    // 玩家正面技能区（右下，齐整单排错叠，不越过中线与桌沿）
                    float step = count <= 1 ? 0f : Mathf.Min(0.115f, 0.42f / (count - 1));
                    pos = new Vector3(0.66f + offset * step, y, -0.52f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                }
                case 1:
                {
                    // 林浅正面区（左中下，与左中上怀疑区 z=+0.34 严格分层对齐）
                    float step = count <= 1 ? 0f : Mathf.Min(0.092f, 0.30f / (count - 1));
                    pos = new Vector3(-0.72f, y, -0.14f + offset * step);
                    rot = Quaternion.Euler(0f, 90f, 0f);
                    return;
                }
                case 2:
                {
                    // 苏砚正面区（顶左，与顶右怀疑区 x=+0.34 严格对称）
                    float step = count <= 1 ? 0f : Mathf.Min(0.095f, 0.32f / (count - 1));
                    pos = new Vector3(-0.34f + offset * step, y, 0.46f);
                    rot = Quaternion.Euler(0f, 0f, 0f);
                    return;
                }
                default:
                {
                    // 夏弥正面区（右中下，与林浅正面区左右镜像对称）
                    float step = count <= 1 ? 0f : Mathf.Min(0.092f, 0.30f / (count - 1));
                    pos = new Vector3(0.72f, y, -0.14f - offset * step);
                    rot = Quaternion.Euler(0f, -90f, 0f);
                    return;
                }
            }
        }

        private void GetDoubtTransform(int seatId, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;
            float zFlip = faceUp ? 0f : 180f;

            // 暗置时紧凑齐整叠放易数张数；终局翻开时适度舒展便于看清每张怀疑点数
            float maxStep = faceUp ? 0.110f : 0.056f;
            float maxSpan = faceUp ? 0.34f : 0.22f;
            float step = count <= 1 ? 0f : Mathf.Min(maxStep, maxSpan / (count - 1));

            switch (seatId)
            {
                case 0:
                    pos = new Vector3(-0.66f + offset * step, y, -0.52f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                case 1:
                    // 林浅怀疑区（左中上，贴桌齐整竖列）
                    pos = new Vector3(-0.72f, y, 0.34f + offset * step);
                    rot = Quaternion.Euler(0f, 90f, zFlip);
                    return;
                case 2:
                    // 苏砚怀疑区（顶右，贴桌齐整横列）
                    pos = new Vector3(0.34f + offset * step, y, 0.46f);
                    rot = Quaternion.Euler(0f, 0f, zFlip);
                    return;
                default:
                    // 夏弥怀疑区（右中上，与林浅左右严格对称）
                    pos = new Vector3(0.72f, y, 0.34f - offset * step);
                    rot = Quaternion.Euler(0f, -90f, zFlip);
                    return;
            }
        }

        private void GetPreservationTransform(int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            // 中央调和区严格遵循官方“按摆放顺序清晰可见”规则：
            // 1~8 张排成笔直居中、紧密贴桌的单一横排鱼鳞列；超过 8 张自动均分为上下两行对称齐整队列，杜绝孤零零突出一张
            int rows = count <= 8 ? 1 : 2;
            int firstRowCount = rows == 1 ? count : (count + 1) / 2;
            int row = idx < firstRowCount ? 0 : 1;
            int col = row == 0 ? idx : idx - firstRowCount;
            int colsInRow = row == 0 ? firstRowCount : count - firstRowCount;

            float maxStep = faceUp ? 0.105f : 0.072f;
            float maxRowSpan = faceUp ? 0.56f : 0.46f;
            float stepX = colsInRow <= 1 ? 0f : Mathf.Min(maxStep, maxRowSpan / (colsInRow - 1));
            float x = (col - (colsInRow - 1) * 0.5f) * stepX;
            float z = rows == 1 ? 0.05f : (row == 0 ? 0.15f : -0.10f);
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;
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
