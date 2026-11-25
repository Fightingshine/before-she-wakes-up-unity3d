using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 驱动围坐旧校舍木椅上的 3D 校园角色（兼容 UniVRM / 任意 Unity Humanoid 模型）：
    /// - 自动落座并抑制裙摆弹簧穿模，使前裙摆自然垂落于桌面之下；
    /// - 30 根手指骨骼完整实装「捏牌手势」（左手拇指+食中指捏住牌扇下角，右手出牌时捏牌落桌）；
    /// - 支持风纪委员/大小姐/班长/共犯/怀疑直接 3D 点选人物，悬停时亮起轮廓光并直视玩家；
    /// - 暗夜 MToon 光影融合、自然眨眼与回合视线跟随。
    /// </summary>
    public class SeatedStudentController : MonoBehaviour
    {
        private static readonly List<SeatedStudentController> ActiveStudents = new List<SeatedStudentController>();
        private static int _activeCameraSeat = -1;

        [Header("席位配置（按 360°/N 顺时针排列）")]
        [SerializeField] private int seatId = 1;
        [SerializeField] private int totalSeats = 4;
        [SerializeField] private float personalityPhaseOffset = 0f;
        [SerializeField] private float chairSeatSurfaceY = -0.311f;
        [SerializeField] private float hipsToSeatPadding = 0.068f;
        [SerializeField] private bool startHoldingCards = false;

        [Header("坐姿与防裙摆穿模微调（Inspector 可实时微调）")]
        [SerializeField] private float thighForwardDeg = 62f;
        [SerializeField] private float thighSpreadDeg = 4f;
        [SerializeField] private float kneeBendDeg = 64f;
        [SerializeField] private float baseTorsoLeanDeg = 1.6f;

        [Header("视线与微动作")]
        [SerializeField] private float headLookSpeed = 3.8f;
        [SerializeField] private float maxHeadYaw = 36f;
        [SerializeField] private float maxHeadPitchUp = 12f;
        [SerializeField] private float maxHeadPitchDown = 28f;

        [Header("暗夜旧校舍光影融合（仅运行时修改实例材质，不改动源资产）")]
        [SerializeField] private bool applyNocturnalShading = true;
        [SerializeField] private Color litMoodTint = new Color(0.64f, 0.60f, 0.56f, 1f);
        [SerializeField] private Color shadeMoodTint = new Color(0.36f, 0.38f, 0.48f, 1f);
        [SerializeField] private Color moonRimTint = new Color(0.14f, 0.20f, 0.32f, 1f);

        private Animator _animator;
        private readonly Dictionary<HumanBodyBones, Transform> _bones = new Dictionary<HumanBodyBones, Transform>();
        private readonly Dictionary<HumanBodyBones, Quaternion> _restLocalRot = new Dictionary<HumanBodyBones, Quaternion>();
        private Vector3 _hipsRestLocalPos;
        private bool _hasHips;
        private bool _seatHeightAdjusted;
        private bool _visualsInitialized;
        private GameObject _appliedPrefab;
        private string _matchDisplayName;
        private bool _suppressAdditiveReflection;
        private float _matchNightTintScale = 1f;
        private bool _isFirstPersonHidden;

        // 裙摆骨骼缓存（按层级深度与父骨骼归属精准整理，避免腿穿出裙面或裙摆顶穿桌沿）
        private struct SkirtBoneEntry
        {
            public Transform Tf;
            public Quaternion RestLocalRot;
            public int Kind; // 0=Front, 1=LeftSide, 2=RightSide, 3=Back
            public int ChainDepth; // 0=裙链根骨, 1=中段, 2+=下摆
            public bool IsUnderUpperLeg; // 是否挂在大腿骨骼下（已随大腿前倾）
        }
        private readonly List<SkirtBoneEntry> _skirtBones = new List<SkirtBoneEntry>();

        // MToon 实例材质缓存（供悬停查看档案与选人轮廓高亮实时反馈）
        private readonly List<Material> _mtoonMaterials = new List<Material>();
        private StudentSelectTarget _selectTarget;
        private bool _isSelectionSelectable;
        private bool _isSelectionHovered;
        private bool _isInspectHovered;
        private Color _selectionRimColor = new Color(0.95f, 0.78f, 0.36f, 1f);
        private static readonly Color InspectHoverRimColor = new Color(0.88f, 0.78f, 0.56f, 1f);

        // 眨眼混合变形缓存
        private readonly List<(SkinnedMeshRenderer smr, int index)> _blinkTargets = new List<(SkinnedMeshRenderer, int)>();
        private float _nextBlinkTime;
        private float _blinkTimer = -1f;
        private const float BlinkDuration = 0.15f;

        // 回合注意力、持牌状态与出牌手势状态
        private int _currentActiveSeat = 0;
        private float _doubtReactTimer;
        private float _currentHeadYaw;
        private float _currentHeadPitch = 12f;
        private float _currentTurnLean;
        private bool _isHoldingHandCards = false;
        private float _holdHandBlend = 0f;

        private bool _isPlayingCard;
        private float _playGestureElapsed;
        private float _playGestureDuration = 0.92f;
        private Vector3 _playTargetWorldPos;

        public void ConfigureSeat(int seatIndex, float seatSurfaceY, float phaseOffset, bool holdCardsOnStart = false, int seatCount = 4)
        {
            seatId = seatIndex;
            totalSeats = MatchRulePreset.ClampPlayerCount(seatCount);
            chairSeatSurfaceY = seatSurfaceY;
            personalityPhaseOffset = phaseOffset;
            startHoldingCards = holdCardsOnStart;
            _isHoldingHandCards = holdCardsOnStart;
            _holdHandBlend = holdCardsOnStart ? 1f : 0f;
        }

        public static void BroadcastCameraSeat(int activeCameraSeat)
        {
            _activeCameraSeat = activeCameraSeat;
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st != null)
                {
                    st.SetFirstPersonHidden(st.seatId == activeCameraSeat);
                }
            }
        }

        public void SetFirstPersonHidden(bool hidden)
        {
            _isFirstPersonHidden = hidden;
            var renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = !hidden;
            }
            if (_selectTarget != null) _selectTarget.SetFirstPersonHidden(hidden);
        }

        public static void BroadcastActiveSeat(int activeSeatId)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                if (ActiveStudents[i] != null)
                {
                    ActiveStudents[i]._currentActiveSeat = activeSeatId;
                }
            }
        }

        public static bool TryApplyMatchAvatar(int displaySeat, GameObject prefab, string displayName,
            bool suppressAdditiveReflection = false, float nightTintScale = 1f)
        {
            var seat = ActiveStudents.Find(student => student != null && student.seatId == displaySeat);
            if (seat == null && displaySeat >= 0 && displaySeat < GameState.MaxPlayerCount)
            {
                seat = SpawnRuntimeSeatFallback(displaySeat);
            }
            return seat != null && seat.ReplaceAvatar(prefab, displayName, suppressAdditiveReflection, nightTintScale);
        }

        private static SeatedStudentController SpawnRuntimeSeatFallback(int seatIndex)
        {
            Transform parent = null;
            int resolvedSeatCount = GameState.DefaultPlayerCount;
            var layout = FindObjectOfType<TableSlotLayout>();
            if (layout != null && MatchRulePreset.IsSupported(layout.SeatCount))
            {
                resolvedSeatCount = layout.SeatCount;
            }
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                if (ActiveStudents[i] != null)
                {
                    if (parent == null && ActiveStudents[i].transform.parent != null)
                        parent = ActiveStudents[i].transform.parent;
                    if (layout == null && MatchRulePreset.IsSupported(ActiveStudents[i].totalSeats))
                        resolvedSeatCount = ActiveStudents[i].totalSeats;
                }
            }

            float radius = resolvedSeatCount == 3 ? 1.44f : (resolvedSeatCount == 5 ? 1.62f : (resolvedSeatCount == 6 ? 1.80f : 1.48f));
            float yaw = seatIndex * (360f / resolvedSeatCount);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 pos = rot * new Vector3(0f, -0.78f, -radius);
            var go = new GameObject($"Student_Seat{seatIndex}_Runtime");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);

            float seatSurfaceY = -0.311f;
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                if (ActiveStudents[i] != null)
                {
                    seatSurfaceY = ActiveStudents[i].chairSeatSurfaceY;
                    break;
                }
            }

            var ctrl = go.AddComponent<SeatedStudentController>();
            ctrl.ConfigureSeat(seatIndex, seatSurfaceY, seatIndex * 1.3f, holdCardsOnStart: true, seatCount: resolvedSeatCount);
            if (!ActiveStudents.Contains(ctrl)) ActiveStudents.Add(ctrl);
            return ctrl;
        }

        private bool ReplaceAvatar(GameObject prefab, string displayName, bool suppressAdditiveReflection, float nightTintScale)
        {
            if (prefab == null) return false;
            if (prefab == _appliedPrefab)
            {
                _matchDisplayName = displayName;
                _selectTarget?.SetDisplayName(displayName);
                return true;
            }

            var previous = GetComponentInChildren<Animator>();
            Transform oldRoot = previous != null ? previous.transform : null;
            while (oldRoot != null && oldRoot != transform && oldRoot.parent != transform) oldRoot = oldRoot.parent;
            var avatar = Instantiate(prefab, transform, false);
            avatar.name = prefab.name;
            var animator = avatar.GetComponentInChildren<Animator>();
            var renderers = avatar.GetComponentsInChildren<Renderer>();
            if (animator == null || !animator.isHuman || animator.GetBoneTransform(HumanBodyBones.Hips) == null
                || animator.GetBoneTransform(HumanBodyBones.LeftHand) == null || renderers.Length == 0)
            {
                avatar.SetActive(false);
                Destroy(avatar);
                return false;
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            if (bounds.size.y < 0.01f)
            {
                avatar.SetActive(false);
                Destroy(avatar);
                return false;
            }
            float standingHeight = 1.92f;
            Vector3 position = avatar.transform.position;
            float scale = standingHeight / bounds.size.y;
            Transform hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform shoulderBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (hipsBone != null && shoulderBone != null)
            {
                float rawTorso = shoulderBone.position.y - hipsBone.position.y;
                if (rawTorso > 0.05f)
                {
                    const float targetTorso = 0.442f;
                    float torsoScale = targetTorso / rawTorso;
                    scale = Mathf.Clamp(torsoScale, scale * 0.94f, scale * 1.16f);
                }
            }
            avatar.transform.localScale *= scale;
            Vector3 centerOffset = (bounds.center - position) * scale;
            avatar.transform.position -= new Vector3(centerOffset.x, 0f, centerOffset.z);
            foreach (var collider in avatar.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (oldRoot != null && oldRoot != transform)
            {
                oldRoot.gameObject.SetActive(false);
                oldRoot.SetParent(null, false);
                Destroy(oldRoot.gameObject);
            }
            _appliedPrefab = prefab;
            _matchDisplayName = displayName;
            _suppressAdditiveReflection = suppressAdditiveReflection;
            _matchNightTintScale = nightTintScale;
            if (_visualsInitialized)
            {
                RefreshAvatarRig();
                _selectTarget?.SetDisplayName(displayName);
                SetFirstPersonHidden(_activeCameraSeat == seatId);
                LateUpdate();
            }
            return true;
        }

        public static void BroadcastDoubtEvent(int actorSeatId, int targetSeatId)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st == null) continue;
                st._currentActiveSeat = targetSeatId;
                if (st.seatId == targetSeatId)
                {
                    st._doubtReactTimer = 1.6f;
                }
            }
        }

        /// <summary>
        /// 开启或关闭 3D 人物直接点选高亮与碰撞标靶（风纪委员/大小姐/班长/共犯/怀疑共用）。
        /// </summary>
        public static void BroadcastSelectableTargets(IList<int> allowedSeatIds, bool isDoubtMode)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st == null || st._selectTarget == null) continue;
                bool allowed = allowedSeatIds != null && allowedSeatIds.Contains(st.seatId);
                st._selectTarget.SetSelectionState(allowed, isDoubtMode);
            }
        }

        public static void TriggerPlayCardGesture(int actorSeatId, Vector3 targetWorldPos, float duration = 0.92f)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st == null || st.seatId != actorSeatId) continue;
                st._isPlayingCard = true;
                st._playGestureElapsed = 0f;
                st._playGestureDuration = Mathf.Max(0.42f, duration);
                st._playTargetWorldPos = targetWorldPos;
                st._currentActiveSeat = actorSeatId;
            }
        }

        public static void BroadcastHoldingCards(int seatIndex, bool holding)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st != null && (seatIndex < 0 || st.seatId == seatIndex))
                {
                    st._isHoldingHandCards = holding;
                }
            }
        }

        /// <summary>
        /// 向 TableSlotLayout 提供精确位于“拇指(内侧)与食中指(外侧)捏合缝隙”处的牌扇锚点：
        /// 锚点沿卡牌上方向抬升半卡高，使卡牌底缘紧贴指关节上方，彻底杜绝手掌/手腕/指骨穿插卡面。
        /// </summary>
        public static bool TryGetHandFanAnchor(int targetSeatId, out Vector3 anchorWorldPos, out float facingYawDeg)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st == null || st.seatId != targetSeatId) continue;

                Transform tf = st.transform;
                facingYawDeg = tf.eulerAngles.y;

                // 优先取左手食指近节关节作为捏合基准：
                // - 沿 -forward 内缩 2.4cm（恰好落在食中指外侧与拇指内侧的夹缝中，所有堆叠牌再向内错开，绝不穿出指背）
                // - 沿 +up 抬升 8.2cm（0.56x 牌半高 8.8cm，使牌底缘恰好轻卡在指根捏合处，完全离开手掌与手腕！）
                if (st._bones.TryGetValue(HumanBodyBones.LeftIndexProximal, out var idxBone) && idxBone != null)
                {
                    anchorWorldPos = idxBone.position
                        - tf.forward * 0.024f
                        + Vector3.up * 0.082f
                        + tf.right * 0.026f;
                    return true;
                }

                if (st._bones.TryGetValue(HumanBodyBones.LeftHand, out var lHand) && lHand != null)
                {
                    anchorWorldPos = lHand.position
                        - tf.forward * 0.016f
                        + Vector3.up * 0.115f
                        + tf.right * 0.018f;
                    return true;
                }

                Vector3 basePos = new Vector3(tf.position.x, 0.14f, tf.position.z);
                anchorWorldPos = basePos + tf.forward * 0.28f - tf.right * 0.16f;
                anchorWorldPos.y = 0.175f;
                return true;
            }

            anchorWorldPos = Vector3.zero;
            facingYawDeg = 0f;
            return false;
        }

        public bool TryGetHeadWorldPosition(out Vector3 headWorldPos)
        {
            if (_bones.TryGetValue(HumanBodyBones.Head, out var head) && head != null)
            {
                headWorldPos = head.position + new Vector3(0f, 0.08f, 0f);
                return true;
            }
            headWorldPos = transform.position + new Vector3(0f, 1.35f, 0f);
            return false;
        }

        public static bool TryGetStudentHeadWorldPosition(int targetSeatId, out Vector3 headWorldPos)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st != null && st.seatId == targetSeatId)
                {
                    return st.TryGetHeadWorldPosition(out headWorldPos);
                }
            }
            headWorldPos = Vector3.zero;
            return false;
        }

        public void SetSelectionHighlight(bool selectable, bool hovered, Color rimColor)
        {
            _isSelectionSelectable = selectable;
            _isSelectionHovered = hovered;
            _selectionRimColor = rimColor;
            ApplyCurrentRimLighting();
        }

        public void SetInspectHover(bool hovered)
        {
            if (_isInspectHovered == hovered) return;
            _isInspectHovered = hovered;
            ApplyCurrentRimLighting();
        }

        private void OnEnable()
        {
            if (!ActiveStudents.Contains(this)) ActiveStudents.Add(this);
        }

        private void OnDisable()
        {
            ActiveStudents.Remove(this);
        }

        private void Start()
        {
            _isHoldingHandCards = startHoldingCards;
            _holdHandBlend = startHoldingCards ? 1f : 0f;

            RefreshAvatarRig();
            _visualsInitialized = true;

            // 仅在对局场景中挂载 3D 点选标靶，保持封面场景零冗余碰撞
            if (startHoldingCards || FindObjectOfType<TabletopDirector>() != null)
            {
                _selectTarget = GetComponent<StudentSelectTarget>();
                if (_selectTarget == null) _selectTarget = gameObject.AddComponent<StudentSelectTarget>();
                _selectTarget.Initialize(seatId, this);
                if (!string.IsNullOrEmpty(_matchDisplayName)) _selectTarget.SetDisplayName(_matchDisplayName);
            }

            _nextBlinkTime = Time.time + UnityEngine.Random.Range(1.2f, 4.2f);
            SetFirstPersonHidden(_activeCameraSeat == seatId);
            // 首帧立即落座，彻底消除进入场景第 1 帧出现短暂 T-Pose 闪烁
            LateUpdate();
        }

        private void RefreshAvatarRig()
        {
            _bones.Clear();
            _restLocalRot.Clear();
            _hasHips = false;
            _seatHeightAdjusted = false;
            foreach (var material in _mtoonMaterials) if (material != null) Destroy(material);
            _mtoonMaterials.Clear();
            DisableConflictingVrmLookAt();
            DisableSkirtSpringBones();
            CacheHumanoidBones();
            CacheSkirtBones();
            CacheBlinkBlendShapes();
            if (applyNocturnalShading) HarmonizeMToonForNocturnalRoom();
        }

        private void DisableConflictingVrmLookAt()
        {
            var behaviours = GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                var b = behaviours[i];
                if (b == null || b == this) continue;
                if (b.GetType().Name.IndexOf("LookAt", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    b.enabled = false;
                }
            }
        }

        /// <summary>
        /// 仅从 VRMSpringBone 中移除裙摆/围裙骨骼（完整保留头发与发带物理摆动），
        /// 防止屈腿落座时大腿碰撞器将裙摆向上顶穿木桌边框。
        /// </summary>
        private void DisableSkirtSpringBones()
        {
            var behaviours = GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                var b = behaviours[i];
                if (b == null || b == this) continue;
                if (!string.Equals(b.GetType().Name, "VRMSpringBone", StringComparison.Ordinal)) continue;

                FieldInfo rootBonesField = b.GetType().GetField("RootBones", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (rootBonesField == null) continue;

                var list = rootBonesField.GetValue(b) as IList;
                if (list == null) continue;

                bool modified = false;
                for (int k = list.Count - 1; k >= 0; k--)
                {
                    if (list[k] is Transform tf && IsSkirtBoneName(tf.name))
                    {
                        list.RemoveAt(k);
                        modified = true;
                    }
                }

                if (modified && list.Count == 0)
                {
                    b.enabled = false;
                }
            }
        }

        private static bool IsSkirtBoneName(string boneName)
        {
            if (string.IsNullOrEmpty(boneName)) return false;
            string low = boneName.ToLowerInvariant();
            return low.Contains("skirt") || low.Contains("apron") || low.Contains("dress");
        }

        private void CacheSkirtBones()
        {
            _skirtBones.Clear();
            _bones.TryGetValue(HumanBodyBones.LeftUpperLeg, out var leftUpperLeg);
            _bones.TryGetValue(HumanBodyBones.RightUpperLeg, out var rightUpperLeg);

            var allTfs = GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < allTfs.Length; i++)
            {
                var tf = allTfs[i];
                if (tf == null || !IsSkirtBoneName(tf.name)) continue;
                string low = tf.name.ToLowerInvariant();
                if (low.EndsWith("_end")) continue;

                int kind = 0;
                if (low.Contains("front")) kind = 0;
                else if (low.Contains("back")) kind = 3;
                else if (low.Contains("_l_") || low.Contains("left")) kind = 1;
                else if (low.Contains("_r_") || low.Contains("right")) kind = 2;
                else kind = 0;

                int depth = 0;
                bool underUpperLeg = false;
                Transform cur = tf.parent;
                while (cur != null && cur != transform)
                {
                    if (IsSkirtBoneName(cur.name)) depth++;
                    if (cur == leftUpperLeg || cur == rightUpperLeg) underUpperLeg = true;
                    cur = cur.parent;
                }

                _skirtBones.Add(new SkirtBoneEntry
                {
                    Tf = tf,
                    RestLocalRot = tf.localRotation,
                    Kind = kind,
                    ChainDepth = depth,
                    IsUnderUpperLeg = underUpperLeg
                });
            }

            // 严格按父→子深度排序，确保子骨骼始终在父骨骼更新后再施加局部微调
            _skirtBones.Sort((a, b) => a.ChainDepth.CompareTo(b.ChainDepth));
        }

        private void HarmonizeMToonForNocturnalRoom()
        {
            _mtoonMaterials.Clear();
            var renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.name.Contains("MToon")) continue;

                    if (mat.HasProperty("_Color"))
                    {
                        Color c = mat.GetColor("_Color");
                        mat.SetColor("_Color", new Color(c.r * litMoodTint.r * _matchNightTintScale,
                            c.g * litMoodTint.g * _matchNightTintScale, c.b * litMoodTint.b * _matchNightTintScale, c.a));
                    }
                    if (mat.HasProperty("_ShadeColor"))
                    {
                        Color sc = mat.GetColor("_ShadeColor");
                        mat.SetColor("_ShadeColor", new Color(sc.r * shadeMoodTint.r * _matchNightTintScale,
                            sc.g * shadeMoodTint.g * _matchNightTintScale, sc.b * shadeMoodTint.b * _matchNightTintScale, sc.a));
                    }
                    if (mat.HasProperty("_ShadeToony"))
                    {
                        mat.SetFloat("_ShadeToony", Mathf.Min(mat.GetFloat("_ShadeToony"), 0.62f));
                    }
                    if (mat.HasProperty("_LightColorAttenuation"))
                    {
                        mat.SetFloat("_LightColorAttenuation", 0.38f);
                    }
                    if (mat.HasProperty("_IndirectLightIntensity"))
                    {
                        mat.SetFloat("_IndirectLightIntensity", 0.16f);
                    }
                    if (mat.HasProperty("_ReceiveShadowRate"))
                    {
                        mat.SetFloat("_ReceiveShadowRate", 0.78f);
                    }
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        Color em = mat.GetColor("_EmissionColor");
                        mat.SetColor("_EmissionColor", new Color(em.r * 0.2f, em.g * 0.2f, em.b * 0.2f, em.a));
                    }
                    // MToon 直接叠加 MatCap，不受室内灯光和上方暗夜色调控制。
                    if (_suppressAdditiveReflection && mat.HasProperty("_SphereAdd"))
                        mat.SetTexture("_SphereAdd", Texture2D.blackTexture);
                    _mtoonMaterials.Add(mat);
                }
            }
            ApplyCurrentRimLighting();
        }

        private void ApplyCurrentRimLighting()
        {
            Color targetRim = moonRimTint;
            float fresnel = 4.2f;
            float rimLift = 0.0f;
            float rimMix = 0.75f;

            if (_isSelectionHovered)
            {
                targetRim = _selectionRimColor * 1.15f;
                fresnel = 2.0f;
                rimLift = 0.18f;
                rimMix = 0.15f;
            }
            else if (_isSelectionSelectable)
            {
                targetRim = _selectionRimColor * 0.45f;
                fresnel = 2.8f;
                rimLift = 0.06f;
                rimMix = 0.35f;
            }
            else if (_isInspectHovered)
            {
                targetRim = InspectHoverRimColor * 0.80f;
                fresnel = 2.5f;
                rimLift = 0.08f;
                rimMix = 0.32f;
            }

            for (int i = 0; i < _mtoonMaterials.Count; i++)
            {
                var mat = _mtoonMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", targetRim);
                if (mat.HasProperty("_RimFresnelPower")) mat.SetFloat("_RimFresnelPower", fresnel);
                if (mat.HasProperty("_RimLift")) mat.SetFloat("_RimLift", rimLift);
                if (mat.HasProperty("_RimLightingMix")) mat.SetFloat("_RimLightingMix", rimMix);
            }
        }

        private void CacheHumanoidBones()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator == null || !_animator.isHuman) return;

            if (_animator.runtimeAnimatorController == null)
            {
                _animator.enabled = false;
            }

            HumanBodyBones[] tracked =
            {
                HumanBodyBones.Hips,
                HumanBodyBones.Spine,
                HumanBodyBones.Chest,
                HumanBodyBones.UpperChest,
                HumanBodyBones.Neck,
                HumanBodyBones.Head,
                HumanBodyBones.LeftUpperLeg,
                HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot,
                HumanBodyBones.RightUpperLeg,
                HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot,
                HumanBodyBones.LeftShoulder,
                HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand,
                HumanBodyBones.RightShoulder,
                HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand,
                // 左手 15 根指骨（精细捏牌扇手势）
                HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
                HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
                // 右手 15 根指骨（精细捏单张牌出牌手势）
                HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
                HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
                HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
                HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
                HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
            };

            foreach (var b in tracked)
            {
                var tf = _animator.GetBoneTransform(b);
                if (tf != null)
                {
                    _bones[b] = tf;
                    _restLocalRot[b] = tf.localRotation;
                }
            }

            if (_bones.TryGetValue(HumanBodyBones.Hips, out var hips))
            {
                _hipsRestLocalPos = hips.localPosition;
                _hasHips = true;
            }
        }

        private void CacheBlinkBlendShapes()
        {
            _blinkTargets.Clear();
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
            foreach (var smr in renderers)
            {
                if (smr == null || smr.sharedMesh == null) continue;
                int count = smr.sharedMesh.blendShapeCount;
                for (int i = 0; i < count; i++)
                {
                    string name = smr.sharedMesh.GetBlendShapeName(i);
                    string lower = name.ToLowerInvariant();
                    bool isFullBlink =
                        lower == "fcl_eye_close"
                        || lower == "blink"
                        || lower == "eye_blink"
                        || lower == "eyeblink"
                        || lower.EndsWith(".blink")
                        || (lower.Contains("eye_close") && !lower.Contains("_l") && !lower.Contains("_r") && !lower.Contains("left") && !lower.Contains("right"))
                        || (name.Contains("まばたき") && !name.Contains("左") && !name.Contains("右"));

                    if (isFullBlink)
                    {
                        _blinkTargets.Add((smr, i));
                        break;
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (_bones.Count == 0) return;

            float dt = Time.deltaTime;
            float t = Time.time + personalityPhaseOffset;

            if (_doubtReactTimer > 0f)
            {
                _doubtReactTimer = Mathf.Max(0f, _doubtReactTimer - dt);
            }

            _holdHandBlend = Mathf.MoveTowards(_holdHandBlend, _isHoldingHandCards ? 1f : 0f, dt * 3.5f);

            // 4 阶段右手捏牌出牌权重
            float pickW = 0f;
            float reachW = 0f;
            float tapW = 0f;
            float gestureTargetYaw = 0f;
            float gestureReachDist = 0.5f;

            if (_isPlayingCard)
            {
                _playGestureElapsed += dt;
                float u = Mathf.Clamp01(_playGestureElapsed / _playGestureDuration);

                if (u < 0.26f)
                {
                    pickW = Mathf.Sin((u / 0.26f) * Mathf.PI);
                }

                if (u >= 0.18f && u < 0.56f)
                {
                    reachW = SmoothStep01((u - 0.18f) / 0.38f);
                }
                else if (u >= 0.56f && u < 0.74f)
                {
                    reachW = 1f;
                    tapW = Mathf.Sin(((u - 0.56f) / 0.18f) * Mathf.PI);
                }
                else if (u >= 0.74f)
                {
                    reachW = 1f - SmoothStep01((u - 0.74f) / 0.26f);
                }

                Vector3 localTarget = transform.InverseTransformPoint(_playTargetWorldPos);
                gestureTargetYaw = Mathf.Clamp(Mathf.Atan2(localTarget.x, Mathf.Max(0.25f, localTarget.z)) * Mathf.Rad2Deg, -42f, 42f);
                gestureReachDist = Mathf.Clamp01((localTarget.z - 0.32f) / 0.95f);

                if (_playGestureElapsed >= _playGestureDuration)
                {
                    _isPlayingCard = false;
                }
            }

            // 1. 还原 T-Pose 基准
            foreach (var kv in _restLocalRot)
            {
                if (_bones.TryGetValue(kv.Key, out var tf) && tf != null)
                {
                    tf.localRotation = kv.Value;
                }
            }

            Vector3 rRight = transform.right;
            Vector3 rUp = transform.up;
            Vector3 rFwd = transform.forward;

            // 2. 将角色臀部/大腿根精准落坐到木椅坐垫表面（以大腿根关节对齐椅面 + 坐姿腿厚，杜绝任何模型悬空）
            if (_hasHips && _bones.TryGetValue(HumanBodyBones.Hips, out var hips))
            {
                if (!_seatHeightAdjusted)
                {
                    hips.localPosition = _hipsRestLocalPos;
                    float anchorY;
                    float seatClearance;
                    bool hasLeftLeg = _bones.TryGetValue(HumanBodyBones.LeftUpperLeg, out var lLegRef) && lLegRef != null;
                    bool hasRightLeg = _bones.TryGetValue(HumanBodyBones.RightUpperLeg, out var rLegRef) && rLegRef != null;
                    if (hasLeftLeg && hasRightLeg)
                    {
                        anchorY = (lLegRef.position.y + rLegRef.position.y) * 0.5f;
                        seatClearance = 0.042f;
                    }
                    else
                    {
                        anchorY = hips.position.y;
                        seatClearance = hipsToSeatPadding;
                    }

                    float deltaY = (chairSeatSurfaceY + seatClearance) - anchorY;
                    transform.position += new Vector3(0f, deltaY, 0f);
                    _seatHeightAdjusted = true;
                }
            }

            // 3. 躯干微倾 + 呼吸起伏 + 出牌前倾转向
            float breath = Mathf.Sin(t * 1.45f) * 1.0f;
            float targetTurnLean = (_currentActiveSeat == seatId) ? 3.8f : (_doubtReactTimer > 0.1f ? -3.5f : 0f);
            _currentTurnLean = Mathf.Lerp(_currentTurnLean, targetTurnLean, dt * 3.5f);

            float playLean = reachW * (7.2f + gestureReachDist * 5.8f);
            float playTwist = reachW * gestureTargetYaw * 0.36f - pickW * 5.0f;
            float subtleSway = Mathf.Sin(t * 0.62f) * 1.1f;

            RotateBoneWorld(HumanBodyBones.Spine, rRight, baseTorsoLeanDeg + (_currentTurnLean + playLean) * 0.55f + breath * 0.45f);
            RotateBoneWorld(HumanBodyBones.Spine, rUp, playTwist * 0.45f);
            RotateBoneWorld(HumanBodyBones.Spine, rFwd, subtleSway * 0.45f);
            RotateBoneWorld(HumanBodyBones.Chest, rRight, (_currentTurnLean + playLean) * 0.45f + breath * 0.65f);
            RotateBoneWorld(HumanBodyBones.Chest, rUp, playTwist * 0.55f);
            RotateBoneWorld(HumanBodyBones.UpperChest, rRight, breath * 0.3f);

            // 4. 双腿自然斜下坐姿（兼容旧场景序列化值并限制在大腿安全倾角 ≤62° 内，让膝盖稳居桌沿之下）
            float effThighFwd = Mathf.Clamp(thighForwardDeg, 45f, 62f);
            float effKneeBend = Mathf.Clamp(kneeBendDeg, 48f, effThighFwd + 6f);
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rRight, -effThighFwd);
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rUp, -thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.LeftLowerLeg, rRight, effKneeBend);
            RotateBoneWorld(HumanBodyBones.LeftFoot, rRight, -6f);

            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rRight, -effThighFwd);
            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rUp, thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.RightLowerLeg, rRight, effKneeBend);
            RotateBoneWorld(HumanBodyBones.RightFoot, rRight, -6f);

            PoseSkirtBonesCleanly(rRight, rFwd);

            // 5. 左臂：封面/空手自然垂放膝前；对局持牌时略微抬肘并内收，确保手腕与前臂完全悬浮于木桌边框之上
            float lShYaw = Mathf.Lerp(0f, 5f, _holdHandBlend);
            float lUpDrop = Mathf.Lerp(75f, 58f, _holdHandBlend);
            float lUpFwd = Mathf.Lerp(-12f, -22f, _holdHandBlend);
            float lUpYaw = Mathf.Lerp(10f, 16f, _holdHandBlend);
            float lLowBend = Mathf.Lerp(-32f, -64f, _holdHandBlend);
            float lLowYaw = Mathf.Lerp(18f, 32f, _holdHandBlend);

            RotateBoneWorld(HumanBodyBones.LeftShoulder, rFwd, 6f);
            RotateBoneWorld(HumanBodyBones.LeftShoulder, rUp, lShYaw);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rFwd, lUpDrop);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rRight, lUpFwd);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rUp, lUpYaw);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rRight, lLowBend);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rUp, lLowYaw);

            // 自适应防穿桌护栏：若长臂角色（如林浅）左手腕仍低于桌面安全净空 (+0.08m)，自动微抬前臂脱离桌沿
            if (_holdHandBlend > 0.001f && _bones.TryGetValue(HumanBodyBones.LeftHand, out var lHandCheck) && lHandCheck != null)
            {
                const float minHandAboveTableY = 0.085f;
                if (lHandCheck.position.y < minHandAboveTableY)
                {
                    float liftDeg = Mathf.Clamp((minHandAboveTableY - lHandCheck.position.y) * 300f, 0f, 34f) * _holdHandBlend;
                    RotateBoneWorld(HumanBodyBones.LeftUpperArm, rRight, -liftDeg * 0.45f);
                    RotateBoneWorld(HumanBodyBones.LeftLowerArm, rRight, -liftDeg * 0.85f);
                }
            }

            // 关键防穿模：持牌时直接构造与牌面严格平行的手掌世界朝向
            // VRM 左手基准：-X=指尖方向, +Y=手背(朝向玩家 +rFwd), -Y=掌心(朝向人物自己 -rFwd), +Z=拇指方向
            if (_holdHandBlend > 0.001f && _bones.TryGetValue(HumanBodyBones.LeftHand, out var lHandTf) && lHandTf != null)
            {
                Quaternion relaxedHandRot = lHandTf.rotation;
                Vector3 palmBackDir = (rFwd * 0.96f - rUp * 0.28f).normalized; // 手背 (+Y) 严格平行卡背朝向桌心
                Vector3 fingersUpDir = (rUp * 0.94f + rRight * 0.28f + rFwd * 0.18f).normalized; // 四指 (-X) 向上微倾贴住牌背底缘
                Vector3 localX = -fingersUpDir;
                Vector3 localZ = Vector3.Cross(localX, palmBackDir).normalized;
                Vector3 orthoY = Vector3.Cross(localZ, localX).normalized;
                Quaternion pinchHandRot = Quaternion.LookRotation(localZ, orthoY);
                lHandTf.rotation = Quaternion.Slerp(relaxedHandRot, pinchHandRot, _holdHandBlend);
            }

            // 6. 右臂：封面/平时安静自然垂放膝上；出牌时流畅执行 抽牌 → 捏牌伸臂落桌 → 松指轻压 → 收回
            float rIdleDrop = Mathf.Lerp(-75f, -68f, _holdHandBlend);
            float rIdleFwd = Mathf.Lerp(-12f, -18f, _holdHandBlend);
            float rIdleYaw = Mathf.Lerp(-10f, -14f, _holdHandBlend);
            float rIdleElbowBend = Mathf.Lerp(-32f, -44f, _holdHandBlend);
            float rIdleElbowYaw = Mathf.Lerp(-18f, -24f, _holdHandBlend);

            float rDrop = rIdleDrop;
            float rFwdDeg = rIdleFwd;
            float rYaw = rIdleYaw;
            float rElbowBend = rIdleElbowBend;
            float rElbowYaw = rIdleElbowYaw;

            if (pickW > 0.001f)
            {
                rDrop = Mathf.Lerp(rDrop, -54f, pickW);
                rFwdDeg = Mathf.Lerp(rFwdDeg, -38f, pickW);
                rYaw = Mathf.Lerp(rYaw, -44f, pickW);
                rElbowBend = Mathf.Lerp(rElbowBend, -74f, pickW);
                rElbowYaw = Mathf.Lerp(rElbowYaw, -44f, pickW);
            }

            if (reachW > 0.001f)
            {
                float targetDrop = Mathf.Lerp(-44f, -34f, gestureReachDist);
                float targetFwd = -(60f + gestureReachDist * 22f) + tapW * 7f;
                float targetYawArm = Mathf.Clamp(gestureTargetYaw * 0.85f, -38f, 38f);
                float targetElbow = -(24f - gestureReachDist * 14f) + tapW * 6f;

                rDrop = Mathf.Lerp(rDrop, targetDrop, reachW);
                rFwdDeg = Mathf.Lerp(rFwdDeg, targetFwd, reachW);
                rYaw = Mathf.Lerp(rYaw, targetYawArm, reachW);
                rElbowBend = Mathf.Lerp(rElbowBend, targetElbow, reachW);
                rElbowYaw = Mathf.Lerp(rElbowYaw, -6f, reachW);
            }

            RotateBoneWorld(HumanBodyBones.RightShoulder, rFwd, -6f);
            RotateBoneWorld(HumanBodyBones.RightShoulder, rUp, -reachW * 14f);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rFwd, rDrop);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rRight, rFwdDeg);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rUp, rYaw);
            RotateBoneWorld(HumanBodyBones.RightLowerArm, rRight, rElbowBend);
            RotateBoneWorld(HumanBodyBones.RightLowerArm, rUp, rElbowYaw);
            RotateBoneWorld(HumanBodyBones.RightHand, rRight, reachW * (-8f + tapW * 18f));
            RotateBoneWorld(HumanBodyBones.RightHand, rFwd, -reachW * 14f);

            // 7. 30 根手指骨骼实时驱动：左手捏牌扇手势 + 右手出牌捏牌/自然放松手势
            PoseHandsPinchFingers(pickW, reachW, tapW);

            // 8. 视线与头部跟随（选人悬停时直视玩家眼睛，出牌时盯住落牌区）
            UpdateHeadLook(dt, t, rRight, rUp, rFwd);

            // 9. 自然随机眨眼
            UpdateBlink(dt);
        }

        private void PoseSkirtBonesCleanly(Vector3 rRight, Vector3 rFwd)
        {
            for (int i = 0; i < _skirtBones.Count; i++)
            {
                var entry = _skirtBones[i];
                if (entry.Tf == null) continue;
                entry.Tf.localRotation = entry.RestLocalRot;

                if (entry.Kind == 0)
                {
                    // 前裙摆：挂在大腿骨骼下时已随大腿前倾，根骨微抬 -12° 腾出大腿覆面净空、杜绝大腿穿出裙面，
                    // 仅在膝盖末节（depth>=2）顺势向下微垂 +18°，既不穿腿也不顶穿桌面！
                    if (entry.IsUnderUpperLeg)
                    {
                        if (entry.ChainDepth == 0)
                            entry.Tf.rotation = Quaternion.AngleAxis(-12f, rRight) * entry.Tf.rotation;
                        else if (entry.ChainDepth >= 2)
                            entry.Tf.rotation = Quaternion.AngleAxis(18f, rRight) * entry.Tf.rotation;
                    }
                    else
                    {
                        if (entry.ChainDepth == 0)
                            entry.Tf.rotation = Quaternion.AngleAxis(-64f, rRight) * entry.Tf.rotation;
                        else if (entry.ChainDepth >= 2)
                            entry.Tf.rotation = Quaternion.AngleAxis(20f, rRight) * entry.Tf.rotation;
                    }
                }
                else if (entry.Kind == 1 || entry.Kind == 2)
                {
                    // 侧裙摆：如夏弥侧裙挂在 Hips 下，根骨需随大腿前摆 -46° 包裹坐姿大腿外侧（不再直垂露出大腿），
                    // 且仅在根骨施加 6° 轻微外展，杜绝三节叠加 42° 向走道外翻。
                    float sideSign = (entry.Kind == 1) ? -1f : 1f;
                    if (!entry.IsUnderUpperLeg)
                    {
                        if (entry.ChainDepth == 0)
                        {
                            entry.Tf.rotation = Quaternion.AngleAxis(-46f, rRight) * entry.Tf.rotation;
                            entry.Tf.rotation = Quaternion.AngleAxis(sideSign * 6f, rFwd) * entry.Tf.rotation;
                        }
                        else if (entry.ChainDepth >= 2)
                        {
                            entry.Tf.rotation = Quaternion.AngleAxis(14f, rRight) * entry.Tf.rotation;
                        }
                    }
                    else if (entry.ChainDepth == 0)
                    {
                        entry.Tf.rotation = Quaternion.AngleAxis(4f, rRight) * entry.Tf.rotation;
                        entry.Tf.rotation = Quaternion.AngleAxis(sideSign * 6f, rFwd) * entry.Tf.rotation;
                    }
                }
                else
                {
                    // 后裙摆：仅根骨微向后贴合椅面
                    if (entry.ChainDepth == 0)
                    {
                        entry.Tf.rotation = Quaternion.AngleAxis(20f, rRight) * entry.Tf.rotation;
                    }
                }
            }
        }

        /// <summary>
        /// 使用完整 30 根 Humanoid 指骨实现零穿模“轻捏牌缘”手势：
        /// - 左手：食/中指微舒展贴在牌背下缘外侧，拇指微内扣轻压在牌面内侧形成夹缝，无名指与小指在牌底下方自然收拢，绝不反折穿牌；
        /// - 右手：平时自然微曲放松；出牌时拇指与食中指轻捏送出，落桌轻压后顺势舒展。
        /// </summary>
        private void PoseHandsPinchFingers(float pickW, float reachW, float tapW)
        {
            // 左手：轻柔贴合牌背底缘，大拇指经精确欧拉角 (+X 50° / -Y 32° / +Z 16°) 完全内扣弯曲到牌后按住牌面内侧
            float lh = _holdHandBlend;
            PoseThumb(
                HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
                xBendIntoPalm: Mathf.Lerp(14f, 50f, lh),
                yFoldAcross: Mathf.Lerp(10f, 32f, lh),
                zCurl: Mathf.Lerp(6f, 16f, lh),
                interDeg: Mathf.Lerp(8f, 22f, lh),
                distDeg: Mathf.Lerp(6f, 16f, lh),
                isLeft: true);

            CurlFinger(HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                Mathf.Lerp(14f, 14f, lh), Mathf.Lerp(18f, 16f, lh), Mathf.Lerp(10f, 10f, lh), isLeft: true);
            CurlFinger(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                Mathf.Lerp(18f, 18f, lh), Mathf.Lerp(20f, 18f, lh), Mathf.Lerp(12f, 12f, lh), isLeft: true);
            CurlFinger(HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                Mathf.Lerp(24f, 34f, lh), Mathf.Lerp(26f, 30f, lh), Mathf.Lerp(14f, 18f, lh), isLeft: true);
            CurlFinger(HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
                Mathf.Lerp(28f, 42f, lh), Mathf.Lerp(28f, 36f, lh), Mathf.Lerp(16f, 20f, lh), isLeft: true);

            // 右手：平时自然放松；抽牌与送牌时大拇指与食中指对捏单张牌，落桌轻压后逐渐松开
            float pinchW = Mathf.Clamp01(Mathf.Max(pickW, reachW * (1f - tapW * 0.70f)));
            PoseThumb(
                HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
                xBendIntoPalm: Mathf.Lerp(14f, 52f, pinchW),
                yFoldAcross: Mathf.Lerp(10f, 34f, pinchW),
                zCurl: Mathf.Lerp(6f, 18f, pinchW),
                interDeg: Mathf.Lerp(8f, 24f, pinchW),
                distDeg: Mathf.Lerp(6f, 18f, pinchW),
                isLeft: false);

            CurlFinger(HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
                Mathf.Lerp(14f, 28f, pinchW), Mathf.Lerp(18f, 26f, pinchW), Mathf.Lerp(10f, 16f, pinchW), isLeft: false);
            CurlFinger(HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
                Mathf.Lerp(18f, 34f, pinchW), Mathf.Lerp(20f, 30f, pinchW), Mathf.Lerp(12f, 18f, pinchW), isLeft: false);
            CurlFinger(HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
                Mathf.Lerp(24f, 52f, pinchW), Mathf.Lerp(26f, 46f, pinchW), Mathf.Lerp(14f, 26f, pinchW), isLeft: false);
            CurlFinger(HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
                Mathf.Lerp(28f, 60f, pinchW), Mathf.Lerp(28f, 52f, pinchW), Mathf.Lerp(16f, 30f, pinchW), isLeft: false);
        }

        private void CurlFinger(HumanBodyBones prox, HumanBodyBones inter, HumanBodyBones dist, float pDeg, float iDeg, float dDeg, bool isLeft)
        {
            float sign = isLeft ? 1f : -1f;
            ApplyLocalEulerOffset(prox, new Vector3(0f, 0f, sign * pDeg));
            ApplyLocalEulerOffset(inter, new Vector3(0f, 0f, sign * iDeg));
            ApplyLocalEulerOffset(dist, new Vector3(0f, 0f, sign * dDeg));
        }

        private void PoseThumb(HumanBodyBones prox, HumanBodyBones inter, HumanBodyBones dist, float xBendIntoPalm, float yFoldAcross, float zCurl, float interDeg, float distDeg, bool isLeft)
        {
            // Unity 左手系验证：+X 弯向掌心(-Y/牌后)，左手 -Y / 右手 +Y 向食指方向内收，消除大拇指外翘
            float ySign = isLeft ? -1f : 1f;
            float zSign = isLeft ? 1f : -1f;
            ApplyLocalEulerOffset(prox, new Vector3(xBendIntoPalm, ySign * yFoldAcross, zSign * zCurl));
            ApplyLocalEulerOffset(inter, new Vector3(interDeg * 0.72f, ySign * interDeg * 0.35f, zSign * interDeg * 0.45f));
            ApplyLocalEulerOffset(dist, new Vector3(distDeg * 0.65f, 0f, zSign * distDeg * 0.50f));
        }

        private void ApplyLocalEulerOffset(HumanBodyBones bone, Vector3 localEuler)
        {
            if (_bones.TryGetValue(bone, out var tf) && tf != null && _restLocalRot.TryGetValue(bone, out var rest))
            {
                tf.localRotation = rest * Quaternion.Euler(localEuler);
            }
        }

        private void UpdateHeadLook(float dt, float t, Vector3 rRight, Vector3 rUp, Vector3 rFwd)
        {
            if (!_bones.TryGetValue(HumanBodyBones.Head, out var headTf) || headTf == null) return;

            Vector3 cameraPos = Camera.main != null ? Camera.main.transform.position : new Vector3(0f, 0.90f, -2.14f);
            Vector3 lookTarget = (_isSelectionHovered || _isInspectHovered)
                ? cameraPos
                : (_isPlayingCard ? _playTargetWorldPos : GetFocusWorldPosition(_currentActiveSeat));

            Vector3 toTarget = lookTarget - headTf.position;
            if (toTarget.sqrMagnitude < 0.001f) toTarget = rFwd;

            Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
            float rawYaw = Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg;
            float horiz = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.05f, horiz)) * Mathf.Rad2Deg;

            float idleYaw = Mathf.Sin(t * 0.43f) * 3.0f;
            float idlePitch = Mathf.Cos(t * 0.37f) * 1.5f;

            float targetYaw = Mathf.Clamp(rawYaw + idleYaw, -maxHeadYaw, maxHeadYaw);
            float targetPitch = Mathf.Clamp(rawPitch + idlePitch, -maxHeadPitchUp, maxHeadPitchDown);

            _currentHeadYaw = Mathf.Lerp(_currentHeadYaw, targetYaw, dt * headLookSpeed);
            _currentHeadPitch = Mathf.Lerp(_currentHeadPitch, targetPitch, dt * headLookSpeed);
            float subtleTilt = Mathf.Sin(t * 0.52f) * 1.8f + (_doubtReactTimer > 0.1f ? -4.5f : 0f);

            RotateBoneWorld(HumanBodyBones.Neck, rUp, _currentHeadYaw * 0.35f);
            RotateBoneWorld(HumanBodyBones.Neck, rRight, _currentHeadPitch * 0.35f);
            RotateBoneWorld(HumanBodyBones.Head, rUp, _currentHeadYaw * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rRight, _currentHeadPitch * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rFwd, subtleTilt);
        }

        private Vector3 GetFocusWorldPosition(int activeSeat)
        {
            int n = MatchRulePreset.IsSupported(totalSeats) ? totalSeats : GameState.DefaultPlayerCount;
            if (activeSeat == seatId || activeSeat < 0 || activeSeat >= n)
            {
                return new Vector3(0f, 0.08f, 0f);
            }

            if (TryGetStudentHeadWorldPosition(activeSeat, out Vector3 headWorld))
            {
                return headWorld;
            }

            return Quaternion.Euler(0f, activeSeat * (360f / n), 0f) * new Vector3(0f, 0.54f, -1.48f);
        }

        private void UpdateBlink(float dt)
        {
            if (_blinkTargets.Count == 0) return;

            float weight = 0f;
            if (_blinkTimer >= 0f)
            {
                _blinkTimer += dt;
                if (_blinkTimer >= BlinkDuration)
                {
                    _blinkTimer = -1f;
                    _nextBlinkTime = Time.time + UnityEngine.Random.Range(2.4f, 5.6f);
                }
                else
                {
                    weight = Mathf.Sin((_blinkTimer / BlinkDuration) * Mathf.PI) * 100f;
                }
            }
            else if (Time.time >= _nextBlinkTime)
            {
                _blinkTimer = 0f;
            }

            for (int i = 0; i < _blinkTargets.Count; i++)
            {
                var (smr, idx) = _blinkTargets[i];
                if (smr != null) smr.SetBlendShapeWeight(idx, weight);
            }
        }

        private void RotateBoneWorld(HumanBodyBones bone, Vector3 worldAxis, float degrees)
        {
            if (Mathf.Abs(degrees) < 0.001f) return;
            if (_bones.TryGetValue(bone, out var tf) && tf != null)
            {
                tf.rotation = Quaternion.AngleAxis(degrees, worldAxis) * tf.rotation;
            }
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
