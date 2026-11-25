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
        [Header("桌面基准参数（Inspector 可微调，按当前主视角 N 向对称旋转）")]
        [SerializeField] private int seatCount = GameState.DefaultPlayerCount;
        [SerializeField] private float zoneRadiusZ = 0.68f;
        [SerializeField] private float zoneHalfSpreadX = 0.32f;
        [SerializeField] private float openHandRadiusZ = 0.94f;
        [SerializeField] private float tableSurfaceY = 0.014f;
        [SerializeField] private float humanHandY = 0.285f;
        [SerializeField] private float humanHandZ = -1.24f;
        [SerializeField] private float humanHandSpacing = 0.194f;
        [SerializeField] private float humanHandPitch = -62f;
        [SerializeField] private float cardStackThickness = 0.0056f;

        [Header("分区自适应卡牌缩放（玩家手牌放大易读、对手持牌精巧、桌面整齐贴合）")]
        [SerializeField] private float playerHandCardScale = 0.90f;
        [SerializeField] private float opponentHandCardScale = 0.56f;
        [SerializeField] private float tabletopCardScale = 0.78f;

        [Header("N 席怀疑区 3D 标靶（按 360°/N 顺时针排列）")]
        [SerializeField] private DoubtZoneTarget[] opponentDoubtTargets = new DoubtZoneTarget[4];

        public int SeatCount => MatchRulePreset.IsSupported(seatCount) ? seatCount : GameState.DefaultPlayerCount;
        public float SeatAngleStep => 360f / SeatCount;
        public int ActiveViewSeat { get; private set; }

        private GameObject _faceUpPreviewPad;
        private GameObject _preservationPreviewPad;
        private Material _faceUpPreviewMat;
        private Material _preservationPreviewMat;
        private Transform _preservationMatTransform;

        private Vector3 LocalDoubtZonePos => new Vector3(-zoneHalfSpreadX, 0.010f, -zoneRadiusZ);
        private Vector3 LocalFaceUpPreviewPos => new Vector3(zoneHalfSpreadX, 0.068f, -zoneRadiusZ);
        private static readonly Vector3 DoubtZoneScale = new Vector3(0.32f, 0.012f, 0.28f);

        public void ConfigureTableGeometry(
            int seats,
            float zoneZ,
            float zoneHalfX,
            float openHandZ,
            float fgHandZ,
            float fgHandY)
        {
            seatCount = MatchRulePreset.ClampPlayerCount(seats);
            zoneRadiusZ = zoneZ;
            zoneHalfSpreadX = zoneHalfX;
            openHandRadiusZ = openHandZ;
            humanHandZ = fgHandZ;
            humanHandY = fgHandY;
            opponentDoubtTargets = new DoubtZoneTarget[seatCount];
        }

        private void Awake()
        {
            if (!MatchRulePreset.IsSupported(seatCount))
            {
                seatCount = MatchRulePreset.ResolvePlayerCountFromSceneName(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
            if (zoneRadiusZ <= 0.1f) zoneRadiusZ = 0.68f;
            if (zoneHalfSpreadX <= 0.05f) zoneHalfSpreadX = 0.32f;
            if (openHandRadiusZ <= 0.1f) openHandRadiusZ = 0.94f;

            // 自动升级旧 4 人场景序列化残留参数：收紧贴桌叠牌厚度、匹配四向方桌与近景手牌
            if (tableSurfaceY < 0.014f) tableSurfaceY = 0.014f;
            if (cardStackThickness > 0.008f || cardStackThickness < 0.003f) cardStackThickness = 0.0056f;
            if (seatCount == GameState.DefaultPlayerCount
                && (playerHandCardScale < 0.85f || humanHandY < 0.275f || Mathf.Abs(humanHandZ - (-1.14f)) < 0.04f))
            {
                playerHandCardScale = 0.90f;
                humanHandY = 0.285f;
                humanHandZ = -1.24f;
                humanHandSpacing = 0.194f;
                humanHandPitch = -62f;
            }
            if (opponentHandCardScale <= 0.1f) opponentHandCardScale = 0.56f;
            if (tabletopCardScale <= 0.1f) tabletopCardScale = 0.78f;

            var matObj = GameObject.Find("PreservationRitualMat");
            if (matObj != null) _preservationMatTransform = matObj.transform;

            EnsureAndSyncDoubtHitboxes();
        }

        public void SetActiveViewSeat(int seatIndex)
        {
            int n = SeatCount;
            ActiveViewSeat = ((seatIndex % n) + n) % n;
            Quaternion viewRot = SeatRotation(ActiveViewSeat);

            if (_faceUpPreviewPad != null)
            {
                _faceUpPreviewPad.transform.SetPositionAndRotation(viewRot * LocalFaceUpPreviewPos, viewRot * Quaternion.Euler(90f, 0f, 0f));
            }
            if (_preservationPreviewPad != null)
            {
                _preservationPreviewPad.transform.SetPositionAndRotation(new Vector3(0f, 0.068f, 0f), viewRot * Quaternion.Euler(90f, 0f, 0f));
            }
            if (_preservationMatTransform == null)
            {
                var matObj = GameObject.Find("PreservationRitualMat");
                if (matObj != null) _preservationMatTransform = matObj.transform;
            }
            if (_preservationMatTransform != null)
            {
                _preservationMatTransform.rotation = Quaternion.Euler(90f, ActiveViewSeat * SeatAngleStep, 0f);
            }
        }

        private Quaternion SeatRotation(int seatId)
        {
            int n = SeatCount;
            int s = ((seatId % n) + n) % n;
            return Quaternion.Euler(0f, s * (360f / n), 0f);
        }

        /// <summary>
        /// 返回不同区域的自适应卡牌缩放：当前主视角手牌放大清晰、对手手中精巧、桌面整齐贴合。
        /// </summary>
        public float GetCardScale(CardZone zone, int ownerSeat, bool faceUp)
        {
            if (zone == CardZone.Hand)
            {
                if (ownerSeat == ActiveViewSeat) return playerHandCardScale;
                return faceUp ? tabletopCardScale : opponentHandCardScale;
            }
            return tabletopCardScale;
        }

        private void EnsureAndSyncDoubtHitboxes()
        {
            int n = SeatCount;
            var existingBySeat = new DoubtZoneTarget[n];
            if (opponentDoubtTargets != null)
            {
                for (int i = 0; i < opponentDoubtTargets.Length; i++)
                {
                    var t = opponentDoubtTargets[i];
                    if (t != null && t.TargetPlayerId >= 0 && t.TargetPlayerId < n)
                        existingBySeat[t.TargetPlayerId] = t;
                }
            }
            opponentDoubtTargets = existingBySeat;

            int zoneLayer = LayerMask.NameToLayer("InteractiveZone");
            if (zoneLayer < 0) zoneLayer = 9;

            for (int seatId = 0; seatId < n; seatId++)
            {
                if (opponentDoubtTargets[seatId] == null)
                {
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
                    opponentDoubtTargets[seatId] = comp;
                }

                Quaternion rot = SeatRotation(seatId);
                var target = opponentDoubtTargets[seatId];
                target.gameObject.layer = zoneLayer;
                target.transform.SetPositionAndRotation(rot * LocalDoubtZonePos, rot);
                target.transform.localScale = DoubtZoneScale;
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
                    opponentDoubtTargets[i].SetSelectable(selectable && opponentDoubtTargets[i].TargetPlayerId != ActiveViewSeat);
                }
            }
        }

        private void EnsureAndSyncDoubtHitboxesIfMissing()
        {
            int n = SeatCount;
            if (opponentDoubtTargets == null || opponentDoubtTargets.Length < n)
            {
                EnsureAndSyncDoubtHitboxes();
                return;
            }
            for (int i = 0; i < n; i++)
            {
                if (opponentDoubtTargets[i] == null)
                {
                    EnsureAndSyncDoubtHitboxes();
                    return;
                }
            }
        }

        /// <summary>
        /// 悬停三枚行动印章时点亮 3D 桌面对应落牌区引导光圈（0=清除, 1=正面技能区, 2=中央调和阵）。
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
            Quaternion viewRot = SeatRotation(ActiveViewSeat);
            if (_faceUpPreviewPad == null)
            {
                _faceUpPreviewPad = CreateGlowPad(
                    "FaceUpZonePreviewGlow",
                    viewRot * LocalFaceUpPreviewPos,
                    new Vector3(0.42f, 0.34f, 1f),
                    new Color(0.42f, 0.80f, 0.90f, 0.65f),
                    out _faceUpPreviewMat);
                _faceUpPreviewPad.transform.rotation = viewRot * Quaternion.Euler(90f, 0f, 0f);
            }

            if (_preservationPreviewPad == null)
            {
                _preservationPreviewPad = CreateGlowPad(
                    "PreservationZonePreviewGlow",
                    new Vector3(0f, 0.068f, 0f),
                    new Vector3(0.50f, 0.66f, 1f),
                    new Color(0.46f, 0.84f, 0.50f, 0.65f),
                    out _preservationPreviewMat);
                _preservationPreviewPad.transform.rotation = viewRot * Quaternion.Euler(90f, 0f, 0f);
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
            return new Vector3(0f, tableSurfaceY + 0.08f, 0f);
        }

        public void GetCardTransform(
            CardZone zone,
            int ownerSeat,
            int slotIndex,
            int totalInZone,
            bool faceUp,
            out Vector3 position,
            out Quaternion rotation)
        {
            switch (zone)
            {
                case CardZone.Hand:
                    GetHandTransform(ownerSeat, slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
                case CardZone.FaceUp:
                    GetFaceUpTransform(ownerSeat, slotIndex, totalInZone, out position, out rotation);
                    return;
                case CardZone.Doubt:
                    GetDoubtTransform(ownerSeat, slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
                case CardZone.Preservation:
                default:
                    GetPreservationTransform(slotIndex, totalInZone, faceUp, out position, out rotation);
                    return;
            }
        }

        private void GetHandTransform(int logicalSeat, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float centerOffset = idx - (count - 1) * 0.5f;
            Quaternion seatRot = SeatRotation(logicalSeat);

            if (logicalSeat == ActiveViewSeat)
            {
                // 当前第一人称主视角手牌：在所属桌沿前景放大清晰扇面，四向旋转自动对齐镜头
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
                pos = seatRot * new Vector3(x, y, arcZ);
                rot = seatRot * Quaternion.Euler(humanHandPitch, yaw, faceUp ? roll : roll + 180f);
                return;
            }

            // 终局翻开其他席位底牌时，顺势摊平放回各自桌沿且正面朝向当前镜头便于阅读
            if (faceUp)
            {
                float yFlat = tableSurfaceY + 0.008f + idx * cardStackThickness;
                pos = seatRot * new Vector3(centerOffset * 0.16f, yFlat, -(openHandRadiusZ - 0.02f));
                rot = SeatRotation(ActiveViewSeat);
                return;
            }

            // 对局进行中：其他席位 3D 角色左手在胸前微侧竖立持牌扇
            Vector3 anchor;
            float facingYaw;
            if (!SeatedStudentController.TryGetHandFanAnchor(logicalSeat, out anchor, out facingYaw))
            {
                anchor = seatRot * new Vector3(-0.16f, 0.20f, -(openHandRadiusZ + 0.26f));
                facingYaw = logicalSeat * SeatAngleStep;
            }

            Quaternion seatFacing = Quaternion.Euler(0f, facingYaw, 0f);
            Vector3 seatRight = seatFacing * Vector3.right;
            Vector3 seatForward = seatFacing * Vector3.forward;

            float oppSpacing = count <= 4 ? 0.044f : Mathf.Clamp(0.155f / Mathf.Max(1, count - 1), 0.024f, 0.044f);
            float oppRollStep = count <= 4 ? 5.2f : Mathf.Clamp(18f / Mathf.Max(1, count - 1), 2.8f, 5.2f);
            pos = anchor
                + seatRight * (centerOffset * oppSpacing)
                - seatForward * (idx * 0.0038f)
                + Vector3.down * (Mathf.Abs(centerOffset) * 0.0055f);

            float fanRoll = -centerOffset * oppRollStep;
            rot = seatFacing * Quaternion.Euler(-74f, 0f, fanRoll);
        }

        /// <summary>
        /// 复盘上帝视角专用：将非主视角的其余席位手牌正面朝向当前镜头整齐排开在各自桌沿内侧。
        /// </summary>
        public void GetReplayOpenHandTransform(int logicalSeat, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            if (logicalSeat == ActiveViewSeat)
            {
                GetHandTransform(logicalSeat, idx, count, faceUp: true, out pos, out rot);
                return;
            }

            int n = SeatCount;
            int rel = ((logicalSeat - ActiveViewSeat) % n + n) % n;
            Quaternion viewRot = SeatRotation(ActiveViewSeat);
            float centerOffset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.016f + idx * cardStackThickness;

            Vector3 localPos;
            Quaternion localRot;
            if (n == 4)
            {
                float step = count <= 1 ? 0f : Mathf.Min(0.114f, 0.56f / (count - 1));
                if (rel == 1)
                {
                    localPos = new Vector3(-openHandRadiusZ, y, centerOffset * step);
                    localRot = Quaternion.Euler(-20f, 26f, 0f);
                }
                else if (rel == 2)
                {
                    localPos = new Vector3(centerOffset * step, y + 0.01f, openHandRadiusZ);
                    localRot = Quaternion.Euler(-22f, 0f, 0f);
                }
                else
                {
                    localPos = new Vector3(openHandRadiusZ, y, -centerOffset * step);
                    localRot = Quaternion.Euler(-20f, -26f, 0f);
                }
            }
            else
            {
                float relAngle = rel * SeatAngleStep;
                float maxSpan = n >= 6 ? 0.44f : 0.50f;
                float step = count <= 1 ? 0f : Mathf.Min(0.108f, maxSpan / (count - 1));
                Quaternion relRot = Quaternion.Euler(0f, relAngle, 0f);
                Vector3 baseLocal = relRot * new Vector3(0f, y, -openHandRadiusZ);
                Vector3 edgeDir = relRot * Vector3.right;
                if (edgeDir.x < -0.15f) edgeDir = -edgeDir;
                localPos = baseLocal + edgeDir * (centerOffset * step);
                float yawToCam = Mathf.Clamp(-baseLocal.x / Mathf.Max(0.4f, openHandRadiusZ) * 26f, -28f, 28f);
                localRot = Quaternion.Euler(-21f, yawToCam, 0f);
            }

            pos = viewRot * localPos;
            rot = viewRot * localRot;
        }

        public float GetReplayOpenHandScale(int logicalSeat)
        {
            return logicalSeat == ActiveViewSeat ? playerHandCardScale : (SeatCount >= 6 ? 0.66f : 0.72f);
        }

        private void GetFaceUpTransform(int logicalSeat, int idx, int count, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;
            float step = count <= 1 ? 0f : Mathf.Min(0.095f, 0.28f / (count - 1));
            Quaternion seatRot = SeatRotation(logicalSeat);
            pos = seatRot * new Vector3(zoneHalfSpreadX + offset * step, y, -zoneRadiusZ);
            rot = seatRot;
        }

        private void GetDoubtTransform(int logicalSeat, int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            float offset = idx - (count - 1) * 0.5f;
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;
            float zFlip = faceUp ? 0f : 180f;
            float maxStep = faceUp ? 0.098f : 0.052f;
            float maxSpan = faceUp ? 0.28f : 0.20f;
            float step = count <= 1 ? 0f : Mathf.Min(maxStep, maxSpan / (count - 1));
            Quaternion seatRot = SeatRotation(logicalSeat);
            pos = seatRot * new Vector3(-zoneHalfSpreadX + offset * step, y, -zoneRadiusZ);
            rot = seatRot * Quaternion.Euler(0f, 0f, zFlip);
        }

        private void GetPreservationTransform(int idx, int count, bool faceUp, out Vector3 pos, out Quaternion rot)
        {
            int rows = count <= 8 ? 1 : 2;
            int firstRowCount = rows == 1 ? count : (count + 1) / 2;
            int row = idx < firstRowCount ? 0 : 1;
            int col = row == 0 ? idx : idx - firstRowCount;
            int colsInRow = row == 0 ? firstRowCount : count - firstRowCount;

            float maxStep = faceUp ? 0.100f : 0.070f;
            float maxRowSpan = faceUp ? 0.54f : 0.44f;
            float stepX = colsInRow <= 1 ? 0f : Mathf.Min(maxStep, maxRowSpan / (colsInRow - 1));
            float x = (col - (colsInRow - 1) * 0.5f) * stepX;
            float z = rows == 1 ? 0f : (row == 0 ? 0.12f : -0.12f);
            float y = tableSurfaceY + 0.004f + idx * cardStackThickness;
            Quaternion viewRot = SeatRotation(ActiveViewSeat);
            pos = viewRot * new Vector3(x, y, z);
            rot = viewRot * Quaternion.Euler(0f, 0f, faceUp ? 0f : 180f);
        }

        public Vector3 GetSeatAnchorWorldPosition(int seatId)
        {
            return SeatRotation(seatId) * new Vector3(0f, 0.30f, -(openHandRadiusZ - 0.06f));
        }
    }
}
