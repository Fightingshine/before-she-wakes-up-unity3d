using System;
using System.Collections.Generic;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 驱动围坐旧校舍木椅上的 3D 校园角色（兼容 UniVRM / 任意 Unity Humanoid 模型）：
    /// 自动摆出自然坐姿（基于角色根坐标系旋转，兼容任意骨骼局部轴向），
    /// 并提供轻柔呼吸、自然随机眨眼、回合视线跟随与被怀疑时的细微反应。
    /// </summary>
    public class SeatedStudentController : MonoBehaviour
    {
        private static readonly List<SeatedStudentController> ActiveStudents = new List<SeatedStudentController>();

        [Header("席位配置（1=林浅左 / 2=苏砚顶 / 3=夏弥右）")]
        [SerializeField] private int seatId = 1;
        [SerializeField] private float personalityPhaseOffset = 0f;
        [SerializeField] private float chairSeatSurfaceY = -0.364f;
        [SerializeField] private float hipsToSeatPadding = 0.088f;

        [Header("坐姿微调（Inspector 可实时微调）")]
        [SerializeField] private float thighForwardDeg = 86f;
        [SerializeField] private float thighSpreadDeg = 6f;
        [SerializeField] private float kneeBendDeg = 86f;
        [SerializeField] private float upperArmDropDeg = 72f;
        [SerializeField] private float upperArmForwardDeg = 14f;
        [SerializeField] private float forearmBendDeg = 38f;
        [SerializeField] private float baseTorsoLeanDeg = 1.8f;

        [Header("视线与微动作")]
        [SerializeField] private float headLookSpeed = 3.2f;
        [SerializeField] private float maxHeadYaw = 34f;
        [SerializeField] private float maxHeadPitchUp = 12f;
        [SerializeField] private float maxHeadPitchDown = 26f;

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

        // 回合注意力与情绪反应状态
        private int _currentActiveSeat = 0;
        private float _doubtReactTimer;
        private float _currentHeadYaw;
        private float _currentHeadPitch = 14f;
        private float _currentTurnLean;

        public void ConfigureSeat(int seatIndex, float seatSurfaceY, float phaseOffset)
        {
            seatId = seatIndex;
            chairSeatSurfaceY = seatSurfaceY;
            personalityPhaseOffset = phaseOffset;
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
            // 关闭 VRM 默认 LookAt 头部覆盖组件（保留 SpringBone 头发物理），避免与回合注视争抢头部旋转
            var behaviours = GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                var b = behaviours[i];
                if (b == null || b == this) continue;
                string typeName = b.GetType().Name;
                if (typeName.IndexOf("LookAt", StringComparison.OrdinalIgnoreCase) >= 0)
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
                var mats = r.materials; // 运行时实例化，绝不污染项目源材质
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null) continue;
                    string sName = mat.shader.name;
                    if (!sName.Contains("MToon")) continue;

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

            // 禁用空 Animator 覆写，由本脚本在 LateUpdate 稳定驱动坐姿与微交互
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
                        || lower.Contains("eye_close") && !lower.Contains("_l") && !lower.Contains("_r") && !lower.Contains("left") && !lower.Contains("right")
                        || name.Contains("まばたき") && !name.Contains("左") && !name.Contains("右");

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

            // 1. 还原 T-Pose 基准，按骨骼层级自上而下施加世界/角色根空间坐姿旋转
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

            // 2. 自动把骨盆精确落坐到木椅坐垫高度（仅校准一次后保持轻微呼吸微动）
            if (_hasHips && _bones.TryGetValue(HumanBodyBones.Hips, out var hips))
            {
                if (!_seatHeightAdjusted)
                {
                    hips.localPosition = _hipsRestLocalPos;
                    float currentHipsY = hips.position.y;
                    float desiredHipsY = chairSeatSurfaceY + hipsToSeatPadding;
                    float deltaY = desiredHipsY - currentHipsY;
                    transform.position += new Vector3(0f, deltaY, 0f);
                    _seatHeightAdjusted = true;
                }
            }

            // 3. 躯干微倾 + 轻柔呼吸起伏 + 轮到自己行动微微前倾 / 被怀疑时微退
            float breath = Mathf.Sin(t * 1.45f) * 1.15f;
            float targetTurnLean = (_currentActiveSeat == seatId) ? 5.0f : (_doubtReactTimer > 0.1f ? -3.5f : 0f);
            _currentTurnLean = Mathf.Lerp(_currentTurnLean, targetTurnLean, dt * 3.5f);

            float spinePitch = baseTorsoLeanDeg + _currentTurnLean * 0.55f + breath * 0.45f;
            float chestPitch = _currentTurnLean * 0.45f + breath * 0.70f;
            float subtleSway = Mathf.Sin(t * 0.62f) * 1.4f;

            RotateBoneWorld(HumanBodyBones.Spine, rRight, spinePitch);
            RotateBoneWorld(HumanBodyBones.Spine, rFwd, subtleSway * 0.5f);
            RotateBoneWorld(HumanBodyBones.Chest, rRight, chestPitch);
            RotateBoneWorld(HumanBodyBones.UpperChest, rRight, breath * 0.35f);

            // 4. 双腿自然落坐（大腿前伸 + 膝盖下垂 + 双膝微合/微张）
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rRight, -thighForwardDeg);
            RotateBoneWorld(HumanBodyBones.LeftUpperLeg, rUp, -thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.LeftLowerLeg, rRight, kneeBendDeg);
            RotateBoneWorld(HumanBodyBones.LeftFoot, rRight, -6f);

            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rRight, -thighForwardDeg);
            RotateBoneWorld(HumanBodyBones.RightUpperLeg, rUp, thighSpreadDeg);
            RotateBoneWorld(HumanBodyBones.RightLowerLeg, rRight, kneeBendDeg);
            RotateBoneWorld(HumanBodyBones.RightFoot, rRight, -6f);

            // 5. 双臂自然垂落微收于身前/膝上（严格位于桌面下方，绝不穿模挡牌）
            RotateBoneWorld(HumanBodyBones.LeftShoulder, rFwd, 8f);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rFwd, upperArmDropDeg);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rRight, -upperArmForwardDeg);
            RotateBoneWorld(HumanBodyBones.LeftUpperArm, rUp, 14f);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rRight, -forearmBendDeg);
            RotateBoneWorld(HumanBodyBones.LeftLowerArm, rUp, 26f);

            RotateBoneWorld(HumanBodyBones.RightShoulder, rFwd, -8f);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rFwd, -upperArmDropDeg);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rRight, -upperArmForwardDeg);
            RotateBoneWorld(HumanBodyBones.RightUpperArm, rUp, -14f);
            RotateBoneWorld(HumanBodyBones.RightLowerArm, rRight, -forearmBendDeg);
            RotateBoneWorld(HumanBodyBones.RightLowerArm, rUp, -26f);

            // 6. 视线与头部跟随（轮到谁行动 / 怀疑谁就微微转头看过去，平时略微低头凝视牌桌中心）
            UpdateHeadLook(dt, t, rRight, rUp, rFwd);

            // 7. 自然随机眨眼
            UpdateBlink(dt);
        }

        private void UpdateHeadLook(float dt, float t, Vector3 rRight, Vector3 rUp, Vector3 rFwd)
        {
            if (!_bones.TryGetValue(HumanBodyBones.Head, out var headTf) || headTf == null) return;

            Vector3 lookTarget = GetFocusWorldPosition(_currentActiveSeat);
            Vector3 toTarget = lookTarget - headTf.position;
            if (toTarget.sqrMagnitude < 0.001f) toTarget = rFwd;

            // 将目标方向投影到角色根平面求相对偏航与俯仰
            Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
            float rawYaw = Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg;
            float horiz = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
            float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.05f, horiz)) * Mathf.Rad2Deg;

            // 加入细微自然视线微动，避免石膏像般僵硬
            float idleYaw = Mathf.Sin(t * 0.43f) * 3.5f;
            float idlePitch = Mathf.Cos(t * 0.37f) * 1.8f;

            float targetYaw = Mathf.Clamp(rawYaw + idleYaw, -maxHeadYaw, maxHeadYaw);
            float targetPitch = Mathf.Clamp(rawPitch + idlePitch, -maxHeadPitchUp, maxHeadPitchDown);

            _currentHeadYaw = Mathf.Lerp(_currentHeadYaw, targetYaw, dt * headLookSpeed);
            _currentHeadPitch = Mathf.Lerp(_currentHeadPitch, targetPitch, dt * headLookSpeed);
            float subtleTilt = Mathf.Sin(t * 0.52f) * 2.2f + (_doubtReactTimer > 0.1f ? -4.5f : 0f);

            RotateBoneWorld(HumanBodyBones.Neck, rUp, _currentHeadYaw * 0.35f);
            RotateBoneWorld(HumanBodyBones.Neck, rRight, _currentHeadPitch * 0.35f);
            RotateBoneWorld(HumanBodyBones.Head, rUp, _currentHeadYaw * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rRight, _currentHeadPitch * 0.65f);
            RotateBoneWorld(HumanBodyBones.Head, rFwd, subtleTilt);
        }

        private Vector3 GetFocusWorldPosition(int activeSeat)
        {
            // 若轮到自己行动，专注低头看桌面中央“沉睡的她”与自己前方牌区
            if (activeSeat == seatId)
            {
                return new Vector3(0f, 0.08f, 0.02f);
            }

            switch (activeSeat)
            {
                case 0: return new Vector3(0f, 0.72f, -1.85f);    // 玩家落座平视眼神直视交汇
                case 1: return new Vector3(-1.58f, 0.42f, 0.20f); // 林浅席
                case 2: return new Vector3(0.02f, 0.42f, 1.15f);  // 苏砚席
                case 3: return new Vector3(1.58f, 0.42f, 0.20f);  // 夏弥席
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
                    float norm = _blinkTimer / BlinkDuration;
                    weight = Mathf.Sin(norm * Mathf.PI) * 100f;
                }
            }
            else if (Time.time >= _nextBlinkTime)
            {
                _blinkTimer = 0f;
            }

            for (int i = 0; i < _blinkTargets.Count; i++)
            {
                var (smr, idx) = _blinkTargets[i];
                if (smr != null)
                {
                    smr.SetBlendShapeWeight(idx, weight);
                }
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
    }
}
