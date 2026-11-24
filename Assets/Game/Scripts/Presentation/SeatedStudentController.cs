using System;
using System.Collections.Generic;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 驱动围坐旧校舍木椅上的 3D 校园角色（兼容 UniVRM / 任意 Unity Humanoid 模型）：
    /// - 自动摆出自然坐姿，左手在胸前微侧自然托举手牌扇；
    /// - 出牌时触发完整 4 阶段右手出牌动作（抽牌→前倾伸手指向目标落区→压牌落桌→收回）；
    /// - 提供暗夜 MToon 光影融合、轻柔呼吸、自然随机眨眼与回合视线跟随。
    /// </summary>
    public class SeatedStudentController : MonoBehaviour
    {
        private static readonly List<SeatedStudentController> ActiveStudents = new List<SeatedStudentController>();

        [Header("席位配置（1=林浅左 / 2=苏砚顶 / 3=夏弥右）")]
        [SerializeField] private int seatId = 1;
        [SerializeField] private float personalityPhaseOffset = 0f;
        [SerializeField] private float chairSeatSurfaceY = -0.311f;
        [SerializeField] private float hipsToSeatPadding = 0.095f;
        [SerializeField] private bool startHoldingCards = false;

        [Header("坐姿与持牌微调（Inspector 可实时微调）")]
        [SerializeField] private float thighForwardDeg = 86f;
        [SerializeField] private float thighSpreadDeg = 6f;
        [SerializeField] private float kneeBendDeg = 86f;
        [SerializeField] private float baseTorsoLeanDeg = 1.8f;

        [Header("视线与微动作")]
        [SerializeField] private float headLookSpeed = 3.6f;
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

        // 眨眼混合变形缓存（兼容 VRoid Fcl_EYE_Close / Alicia Blink / まばたき）
        private readonly List<(SkinnedMeshRenderer smr, int index)> _blinkTargets = new List<(SkinnedMeshRenderer, int)>();
        private float _nextBlinkTime;
        private float _blinkTimer = -1f;
        private const float BlinkDuration = 0.15f;

        // 回合注意力、持牌状态与出牌手势状态
        private int _currentActiveSeat = 0;
        private float _doubtReactTimer;
        private float _currentHeadYaw;
        private float _currentHeadPitch = 14f;
        private float _currentTurnLean;
        private bool _isHoldingHandCards = false;
        private float _holdHandBlend = 0f;

        private bool _isPlayingCard;
        private float _playGestureElapsed;
        private float _playGestureDuration = 0.92f;
        private Vector3 _playTargetWorldPos;

        public void ConfigureSeat(int seatIndex, float seatSurfaceY, float phaseOffset, bool holdCardsOnStart = false)
        {
            seatId = seatIndex;
            chairSeatSurfaceY = seatSurfaceY;
            personalityPhaseOffset = phaseOffset;
            startHoldingCards = holdCardsOnStart;
            _isHoldingHandCards = holdCardsOnStart;
            _holdHandBlend = holdCardsOnStart ? 1f : 0f;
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
        /// 触发指定席位人物执行完整的右手出牌动作（抽牌→前倾伸手指向目标落区→落桌轻压→优雅收回）。
        /// </summary>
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
        /// 向 TableSlotLayout 提供角色胸前左手持牌扇的精确世界坐标与朝向，让手牌真实握在人物手中而非摊在桌面上。
        /// </summary>
        public static bool TryGetHandFanAnchor(int targetSeatId, out Vector3 anchorWorldPos, out float facingYawDeg)
        {
            for (int i = 0; i < ActiveStudents.Count; i++)
            {
                var st = ActiveStudents[i];
                if (st == null || st.seatId != targetSeatId) continue;

                Transform tf = st.transform;
                Vector3 basePos = tf.position;
                if (st._bones.TryGetValue(HumanBodyBones.Chest, out var chest) && chest != null)
                {
                    basePos = new Vector3(tf.position.x, chest.position.y, tf.position.z);
                }
                else
                {
                    basePos = new Vector3(tf.position.x, 0.14f, tf.position.z);
                }

                // 压低至胸口偏左手侧（+forward 0.30m / -right 0.16m / Y ≈ 0.135m），远低于下巴与衣领，彻底杜绝牌扇糊脸！
                anchorWorldPos = basePos + tf.forward * 0.30f - tf.right * 0.16f;
                anchorWorldPos.y = 0.135f;
                facingYawDeg = tf.eulerAngles.y;
                return true;
            }

            anchorWorldPos = Vector3.zero;
            facingYawDeg = 0f;
            return false;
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
            DisableConflictingVrmLookAt();
            CacheHumanoidBones();
            CacheBlinkBlendShapes();
            if (applyNocturnalShading)
            {
                HarmonizeMToonForNocturnalRoom();
            }
            _nextBlinkTime = Time.time + UnityEngine.Random.Range(1.2f, 4.2f);
            // 首帧立即落座，彻底消除进入场景第 1 帧出现短暂 T-Pose 闪烁
            LateUpdate();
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

        private void HarmonizeMToonForNocturnalRoom()
        {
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
                        mat.SetColor("_Color", new Color(c.r * litMoodTint.r, c.g * litMoodTint.g, c.b * litMoodTint.b, c.a));
                    }
                    if (mat.HasProperty("_ShadeColor"))
                    {
                        Color sc = mat.GetColor("_ShadeColor");
                        mat.SetColor("_ShadeColor", new Color(sc.r * shadeMoodTint.r, sc.g * shadeMoodTint.g, sc.b * shadeMoodTint.b, sc.a));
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
                    if (mat.HasProperty("_RimColor"))
                    {
                        mat.SetColor("_RimColor", moonRimTint);
                    }
                    if (mat.HasProperty("_RimFresnelPower"))
                    {
                        mat.SetFloat("_RimFresnelPower", 4.2f);
                    }
                    if (mat.HasProperty("_RimLightingMix"))
                    {
                        mat.SetFloat("_RimLightingMix", 0.75f);
                    }
                }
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
                HumanBodyBones.RightHand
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

            // 计算 4 阶段出牌手势权重（pickW 抽牌 / reachW 伸手落桌 / tapW 轻压牌面）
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

            // 1. 还原 T-Pose 基准，按骨骼层级自上而下施加角色根空间坐姿与动作旋转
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

            // 2. 自动把骨盆精确落坐到木椅坐垫高度
            if (_hasHips && _bones.TryGetValue(HumanBodyBones.Hips, out var hips))
            {
                if (!_seatHeightAdjusted)
                {
                    hips.localPosition = _hipsRestLocalPos;
                    float deltaY = (chairSeatSurfaceY + hipsToSeatPadding) - hips.position.y;
                    transform.position += new Vector3(0f, deltaY, 0f);
                    _seatHeightAdjusted = true;
                }
            }

            // 3. 躯干微倾 + 呼吸起伏 + 出牌前倾转向
            float breath = Mathf.Sin(t * 1.45f) * 1.1f;
            float targetTurnLean = (_currentActiveSeat == seatId) ? 4.2f : (_doubtReactTimer > 0.1f ? -3.5f : 0f);
            _currentTurnLean = Mathf.Lerp(_currentTurnLean, targetTurnLean, dt * 3.5f);

            float playLean = reachW * (7.5f + gestureReachDist * 6.0f);
            float playTwist = reachW * gestureTargetYaw * 0.36f - pickW * 5.0f;
            float subtleSway = Mathf.Sin(t * 0.62f) * 1.2f;

            RotateBoneWorld(HumanBodyBones.Spine, rRight, baseTorsoLeanDeg + (_currentTurnLean + playLean) * 0.55f + breath * 0.45f);
            RotateBoneWorld(HumanBodyBones.Spine, rUp, playTwist * 0.45f);
            RotateBoneWorld(HumanBodyBones.Spine, rFwd, subtleSway * 0.45f);
            RotateBoneWorld(HumanBodyBones.Chest, rRight, (_currentTurnLean + playLean) * 0.45f + breath * 0.65f);
            RotateBoneWorld(HumanBodyBones.Chest, rUp, playTwist * 0.55f);
            RotateBoneWorld(HumanBodyBones.UpperChest, rRight, breath * 0.3f);

            // 4. 双腿自然落坐
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rRight, -thighForwardDeg);
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rUp, -thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.LeftLowerLeg, rRight, kneeBendDeg);
            RotateBoneWorld(HumanBodyBones.LeftFoot, rRight, -6f);

            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rRight, -thighForwardDeg);
            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rUp, thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.RightLowerLeg, rRight, kneeBendDeg);
            RotateBoneWorld(HumanBodyBones.RightFoot, rRight, -6f);

            // 5. 左臂：封面/空手时自然垂落膝前绝不举手；对局持牌时低姿托举胸前偏左的小牌扇，绝不遮挡面部
            float holdBreath = Mathf.Sin(t * 1.45f + 0.6f) * 1.2f;
            float lShYaw = Mathf.Lerp(0f, 5f, _holdHandBlend);
            float lUpDrop = Mathf.Lerp(74f, 61f, _holdHandBlend);
            float lUpFwd = Mathf.Lerp(-12f, -28f + holdBreath * 0.4f, _holdHandBlend);
            float lUpYaw = Mathf.Lerp(10f, 20f, _holdHandBlend);
            float lLowBend = Mathf.Lerp(-32f, -58f + holdBreath, _holdHandBlend);
            float lLowYaw = Mathf.Lerp(20f, 36f, _holdHandBlend);

            RotateBoneWorld(HumanBodyBones.LeftShoulder, rFwd, 6f);
            RotateBoneWorld(HumanBodyBones.LeftShoulder, rUp, lShYaw);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rFwd, lUpDrop);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rRight, lUpFwd);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rUp, lUpYaw);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rRight, lLowBend);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rUp, lLowYaw);
            RotateBoneWorld(HumanBodyBones.LeftHand, rRight, Mathf.Lerp(0f, -10f, _holdHandBlend));
            RotateBoneWorld(HumanBodyBones.LeftHand, rFwd, Mathf.Lerp(0f, 10f, _holdHandBlend));

            // 6. 右臂：封面/平时安静自然垂放膝上；出牌时流畅执行 抽牌(pickW) → 伸臂落牌(reachW) → 轻压(tapW) → 收回
            float rIdleDrop = Mathf.Lerp(-74f, -68f, _holdHandBlend);
            float rIdleFwd = Mathf.Lerp(-12f, -18f, _holdHandBlend);
            float rIdleYaw = Mathf.Lerp(-10f, -14f, _holdHandBlend);
            float rIdleElbowBend = Mathf.Lerp(-32f, -44f, _holdHandBlend);
            float rIdleElbowYaw = Mathf.Lerp(-20f, -26f, _holdHandBlend);

            float rDrop = rIdleDrop;
            float rFwdDeg = rIdleFwd;
            float rYaw = rIdleYaw;
            float rElbowBend = rIdleElbowBend;
            float rElbowYaw = rIdleElbowYaw;

            if (pickW > 0.001f)
            {
                rDrop = Mathf.Lerp(rDrop, -50f, pickW);
                rFwdDeg = Mathf.Lerp(rFwdDeg, -42f, pickW);
                rYaw = Mathf.Lerp(rYaw, -46f, pickW);
                rElbowBend = Mathf.Lerp(rElbowBend, -78f, pickW);
                rElbowYaw = Mathf.Lerp(rElbowYaw, -46f, pickW);
            }

            if (reachW > 0.001f)
            {
                float targetDrop = Mathf.Lerp(-44f, -34f, gestureReachDist);
                float targetFwd = -(62f + gestureReachDist * 22f) + tapW * 7f;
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
            RotateBoneWorld(HumanBodyBones.RightHand, rFwd, -reachW * 12f);

            // 7. 视线与头部跟随（出牌时专注盯住目标落牌区，平时盯住当前回合人物或牌桌）
            UpdateHeadLook(dt, t, rRight, rUp, rFwd);

            // 8. 自然随机眨眼
            UpdateBlink(dt);
        }

        private void UpdateHeadLook(float dt, float t, Vector3 rRight, Vector3 rUp, Vector3 rFwd)
        {
            if (!_bones.TryGetValue(HumanBodyBones.Head, out var headTf) || headTf == null) return;

            Vector3 lookTarget = _isPlayingCard ? _playTargetWorldPos : GetFocusWorldPosition(_currentActiveSeat);
            Vector3 toTarget = lookTarget - headTf.position;
            if (toTarget.sqrMagnitude < 0.001f) toTarget = rFwd;

            Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
            float rawYaw = Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg;
            float horiz = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.05f, horiz)) * Mathf.Rad2Deg;

            float idleYaw = Mathf.Sin(t * 0.43f) * 3.2f;
            float idlePitch = Mathf.Cos(t * 0.37f) * 1.6f;

            float targetYaw = Mathf.Clamp(rawYaw + idleYaw, -maxHeadYaw, maxHeadYaw);
            float targetPitch = Mathf.Clamp(rawPitch + idlePitch, -maxHeadPitchUp, maxHeadPitchDown);

            _currentHeadYaw = Mathf.Lerp(_currentHeadYaw, targetYaw, dt * headLookSpeed);
            _currentHeadPitch = Mathf.Lerp(_currentHeadPitch, targetPitch, dt * headLookSpeed);
            float subtleTilt = Mathf.Sin(t * 0.52f) * 2.0f + (_doubtReactTimer > 0.1f ? -4.5f : 0f);

            RotateBoneWorld(HumanBodyBones.Neck, rUp, _currentHeadYaw * 0.35f);
            RotateBoneWorld(HumanBodyBones.Neck, rRight, _currentHeadPitch * 0.35f);
            RotateBoneWorld(HumanBodyBones.Head, rUp, _currentHeadYaw * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rRight, _currentHeadPitch * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rFwd, subtleTilt);
        }

        private Vector3 GetFocusWorldPosition(int activeSeat)
        {
            if (activeSeat == seatId)
            {
                return new Vector3(0f, 0.08f, 0.02f);
            }

            switch (activeSeat)
            {
                case 0: return new Vector3(0f, 0.84f, -1.96f);    // 玩家落座平视眼神直视交汇
                case 1: return new Vector3(-1.66f, 0.54f, 0.22f); // 林浅席
                case 2: return new Vector3(0.02f, 0.54f, 1.24f);  // 苏砚席
                case 3: return new Vector3(1.66f, 0.54f, 0.22f);  // 夏弥席
                default: return new Vector3(0f, 0.08f, 0.05f);
            }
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
