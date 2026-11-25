using System.Collections;
using ColdHer.Core;
using ColdHer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 3D 实体卡牌视图组件（唯一复用预制体 CardView.prefab）：
    /// 支持分层精简排版、背面已知记忆/答辩透视角标、悬停抬起高亮以及协程曲线飞牌与 180° 翻面动画。
    /// </summary>
    public class CardView : MonoBehaviour
    {
        [Header("3D 网格与边框引用")]
        [SerializeField] private MeshRenderer frontRenderer;
        [SerializeField] private MeshRenderer backRenderer;
        [SerializeField] private MeshRenderer highlightFrameRenderer;
        [SerializeField] private MeshRenderer bodyRenderer;

        [Header("正面分层排版 UI（World-Space Canvas）")]
        [SerializeField] private TMP_Text valueBadgeText;
        [SerializeField] private TMP_Text roleNameText;
        [SerializeField] private TMP_Text priorityBadgeText;
        [SerializeField] private Image factionBarImage;
        [SerializeField] private Image valueBadgeBg;
        [SerializeField] private GameObject disabledOverlay;

        [Header("背面记忆与答辩透视角标（World-Space Canvas）")]
        [SerializeField] private GameObject backBadgeRoot;
        [SerializeField] private Image backBadgeBg;
        [SerializeField] private TMP_Text backBadgeText;

        public int InstanceId { get; private set; }
        public CardType CardType { get; private set; }
        public CardZone CurrentZone { get; set; }
        public int OwnerPlayerId { get; set; }
        public bool IsFaceUp { get; private set; }
        public bool IsInteractable { get; set; }

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _baseScale = 1f;
        private bool _isInitialized;
        private bool _isHovered;
        private bool _isSelected;
        private bool _isDisabled;
        private bool _replayFocusHighlight;
        private bool _replayPrisonerHighlight;
        private float _hoverLift = 0.14f;
        private float _selectedLift = 0.22f;
        private Coroutine _moveRoutine;

        private Material _frontMat;
        private Material _backMat;
        private Material _highlightMat;

        private static readonly Color HoverHighlightColor = new Color(0.86f, 0.75f, 0.50f, 1f);
        private static readonly Color SelectHighlightColor = new Color(0.96f, 0.78f, 0.36f, 1f);
        private static readonly Color DisabledHighlightColor = new Color(0.75f, 0.22f, 0.20f, 1f);
        private static readonly Color ReplayPrisonerHighlightColor = new Color(0.95f, 0.24f, 0.22f, 1f);
        private static readonly Color ReplayFocusHighlightColor = new Color(0.98f, 0.82f, 0.34f, 1f);

        private void Awake()
        {
            // 防止未调用 Initialize/SnapTo 的静态展示牌（如主菜单装饰牌）被 Update 拉回原点抽搐
            _basePosition = transform.position;
            _baseRotation = transform.rotation;
            _baseScale = transform.localScale.x > 0.01f ? transform.localScale.x : 1f;
        }

        public void BindRuntimeReferences(
            MeshRenderer front,
            MeshRenderer back,
            MeshRenderer highlight,
            MeshRenderer body,
            TMP_Text valueTxt,
            TMP_Text nameTxt,
            TMP_Text priorityTxt,
            Image factionBar,
            Image valBg,
            GameObject disabledObj,
            GameObject backRoot,
            Image backBg,
            TMP_Text backTxt)
        {
            frontRenderer = front;
            backRenderer = back;
            highlightFrameRenderer = highlight;
            bodyRenderer = body;
            valueBadgeText = valueTxt;
            roleNameText = nameTxt;
            priorityBadgeText = priorityTxt;
            factionBarImage = factionBar;
            valueBadgeBg = valBg;
            disabledOverlay = disabledObj;
            backBadgeRoot = backRoot;
            backBadgeBg = backBg;
            backBadgeText = backTxt;
        }

        public void Initialize(CardInstance card, GameConfigSO config)
        {
            InstanceId = card.InstanceId;
            CardType = card.Type;
            CurrentZone = card.Zone;
            OwnerPlayerId = card.OwnerPlayerId;
            IsFaceUp = card.IsFaceUp;

            if (config != null)
            {
                _hoverLift = config.HoverLiftHeight;
                _selectedLift = config.SelectedLiftHeight;
            }

            var spec = CardSpec.Get(card.Type);
            Color factionColor = CardDefinitionSO.GetDefaultFactionColor(spec.Faction);

            // 使用独立实例材质避免互相覆盖贴图
            Shader litShader = Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Unlit/Color");

            if (frontRenderer != null)
            {
                Texture2D frontTex = ResourceLoader.LoadCardTexture(card.Type);
                _frontMat = new Material(litShader);
                _frontMat.mainTexture = frontTex;
                // 禁用卡面自身投影/接收阴影，杜绝斜视角卡身自投影暗影闪烁，同时确保自发光保真在任意帧恒定清晰
                _frontMat.color = new Color(0.38f, 0.38f, 0.38f, 1f);
                _frontMat.SetFloat("_Glossiness", 0.08f);
                _frontMat.SetFloat("_Metallic", 0.0f);
                _frontMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                _frontMat.EnableKeyword("_EMISSION");
                _frontMat.SetTexture("_EmissionMap", frontTex);
                _frontMat.SetColor("_EmissionColor", new Color(0.80f, 0.78f, 0.76f, 1f));
                frontRenderer.sharedMaterial = _frontMat;
                frontRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                frontRenderer.receiveShadows = false;
            }

            if (backRenderer != null)
            {
                Texture2D backTex = ResourceLoader.LoadCardBackTexture();
                _backMat = new Material(litShader);
                _backMat.mainTexture = backTex;
                _backMat.color = new Color(0.72f, 0.71f, 0.70f, 1f);
                _backMat.SetFloat("_Glossiness", 0.20f);
                _backMat.SetFloat("_Metallic", 0.06f);
                _backMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                _backMat.EnableKeyword("_EMISSION");
                _backMat.SetTexture("_EmissionMap", backTex);
                _backMat.SetColor("_EmissionColor", new Color(0.32f, 0.30f, 0.28f, 1f));
                backRenderer.sharedMaterial = _backMat;
                backRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                backRenderer.receiveShadows = false;
            }

            if (highlightFrameRenderer != null)
            {
                _highlightMat = new Material(unlitShader != null ? unlitShader : litShader);
                _highlightMat.color = HoverHighlightColor;
                highlightFrameRenderer.sharedMaterial = _highlightMat;
                highlightFrameRenderer.gameObject.SetActive(false);
            }

            ApplyChineseFontIfAvailable();

            if (valueBadgeText != null) valueBadgeText.text = spec.Value.ToString();
            if (roleNameText != null) roleNameText.text = spec.DisplayName;
            if (priorityBadgeText != null) priorityBadgeText.text = "P" + spec.VictoryPriority;
            if (factionBarImage != null) factionBarImage.color = factionColor;
            if (valueBadgeBg != null)
            {
                valueBadgeBg.color = spec.Value < 0
                    ? new Color(0.55f, 0.16f, 0.20f, 0.94f)
                    : new Color(0.10f, 0.13f, 0.20f, 0.92f);
            }

            if (disabledOverlay != null) disabledOverlay.SetActive(false);
            if (backBadgeRoot != null) backBadgeRoot.SetActive(false);

            _basePosition = transform.position;
            _baseRotation = transform.rotation;
            _isInitialized = true;
            gameObject.name = $"Card_{card.InstanceId}_{spec.ArtKey}";
        }

        private void ApplyChineseFontIfAvailable()
        {
            var font = ResourceLoader.LoadChineseFont();
            if (font == null) return;
            if (valueBadgeText != null) valueBadgeText.font = font;
            if (roleNameText != null) roleNameText.font = font;
            if (priorityBadgeText != null) priorityBadgeText.font = font;
            if (backBadgeText != null) backBadgeText.font = font;
        }

        public void SnapTo(Vector3 position, Quaternion rotation, bool faceUp, float uniformScale = 1f)
        {
            if (_moveRoutine != null)
            {
                StopCoroutine(_moveRoutine);
                _moveRoutine = null;
            }
            _basePosition = position;
            _baseRotation = rotation;
            _baseScale = uniformScale;
            _isInitialized = true;
            IsFaceUp = faceUp;
            _isHovered = false;
            _isSelected = false;
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * uniformScale;
            RefreshHighlightVisual();
        }

        public IEnumerator AnimateTo(
            Vector3 targetPos,
            Quaternion targetRot,
            bool faceUp,
            float duration,
            float arcHeight,
            AnimationCurve arcCurve,
            float targetScale = 1f)
        {
            _isHovered = false;
            _isSelected = false;
            _isInitialized = true;
            RefreshHighlightVisual();

            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            Vector3 startScale = transform.localScale;
            Vector3 endScale = Vector3.one * targetScale;
            _basePosition = targetPos;
            _baseRotation = targetRot;
            _baseScale = targetScale;
            IsFaceUp = faceUp;

            if (duration <= 0.01f)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
                transform.localScale = endScale;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                Vector3 pos = Vector3.Lerp(startPos, targetPos, smoothT);
                float arc = arcCurve != null ? arcCurve.Evaluate(t) : Mathf.Sin(t * Mathf.PI);
                pos.y += arc * arcHeight;
                transform.position = pos;
                transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
                transform.localScale = Vector3.Lerp(startScale, endScale, smoothT);
                yield return null;
            }

            transform.SetPositionAndRotation(targetPos, targetRot);
            transform.localScale = endScale;
        }

        public void SetHovered(bool hovered)
        {
            if (_isHovered == hovered) return;
            _isHovered = hovered;
            RefreshHighlightVisual();
        }

        public void SetSelected(bool selected)
        {
            if (_isSelected == selected) return;
            _isSelected = selected;
            RefreshHighlightVisual();
        }

        public void SetDisabledVisual(bool disabled)
        {
            _isDisabled = disabled;
            if (disabledOverlay != null) disabledOverlay.SetActive(disabled);
            RefreshHighlightVisual();
        }

        /// <summary>
        /// 更新牌背的“已知信息视觉标记”或“F2 答辩透视标记”。
        /// </summary>
        public void RefreshBackBadge(CardType? knownByHuman, bool demoXrayActive)
        {
            if (backBadgeRoot == null || backBadgeText == null) return;

            if (IsFaceUp || (CurrentZone == CardZone.Hand && OwnerPlayerId == 0))
            {
                backBadgeRoot.SetActive(false);
                return;
            }

            if (demoXrayActive)
            {
                var trueSpec = CardSpec.Get(CardType);
                backBadgeRoot.SetActive(true);
                backBadgeText.text = $"[透视]\n{trueSpec.DisplayName} ({trueSpec.Value})";
                if (backBadgeBg != null) backBadgeBg.color = new Color(0.36f, 0.14f, 0.36f, 0.94f);
                return;
            }

            if (knownByHuman.HasValue)
            {
                var knownSpec = CardSpec.Get(knownByHuman.Value);
                backBadgeRoot.SetActive(true);
                backBadgeText.text = $"已知\n{knownSpec.DisplayName} ({knownSpec.Value})";
                if (backBadgeBg != null) backBadgeBg.color = new Color(0.22f, 0.17f, 0.12f, 0.94f);
                return;
            }

            backBadgeRoot.SetActive(false);
        }

        public void StopMoveAnimation()
        {
            if (_moveRoutine != null)
            {
                StopCoroutine(_moveRoutine);
                _moveRoutine = null;
            }
        }

        public void SetReplayHighlight(bool isFocusCard, bool isPrisonerHighlight)
        {
            if (_replayFocusHighlight == isFocusCard && _replayPrisonerHighlight == isPrisonerHighlight) return;
            _replayFocusHighlight = isFocusCard;
            _replayPrisonerHighlight = isPrisonerHighlight;
            RefreshHighlightVisual();
        }

        private void RefreshHighlightVisual()
        {
            if (highlightFrameRenderer == null) return;

            bool show = _isHovered || _isSelected || _replayFocusHighlight || _replayPrisonerHighlight;
            highlightFrameRenderer.gameObject.SetActive(show);
            if (show && _highlightMat != null)
            {
                if (_isDisabled) _highlightMat.color = DisabledHighlightColor;
                else if (_isSelected) _highlightMat.color = SelectHighlightColor;
                else if (_isHovered) _highlightMat.color = HoverHighlightColor;
                else if (_replayPrisonerHighlight) _highlightMat.color = ReplayPrisonerHighlightColor;
                else _highlightMat.color = ReplayFocusHighlightColor;
            }
        }

        private void Update()
        {
            if (!_isInitialized || _moveRoutine != null) return;

            bool isHumanHand = CurrentZone == CardZone.Hand && OwnerPlayerId == 0;
            // 平滑响应悬停或选中时的局部抬起与适度放大手感（近景持牌前探清晰易读，不遮挡牌桌视野）
            float lift = _isSelected ? _selectedLift : (_isHovered ? _hoverLift : 0f);
            Vector3 desiredPos = _basePosition + (isHumanHand
                ? new Vector3(0f, lift * 0.34f, -lift * 0.24f)
                : new Vector3(0f, lift * 0.32f, 0f));

            if ((transform.position - desiredPos).sqrMagnitude > 0.00001f)
            {
                transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * 14f);
            }

            float targetScale = isHumanHand
                ? _baseScale * (_isSelected ? 1.10f : (_isHovered ? 1.07f : 1f))
                : _baseScale;
            Vector3 desiredScale = Vector3.one * targetScale;
            if ((transform.localScale - desiredScale).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, desiredScale, Time.deltaTime * 14f);
            }
        }

        private void OnDestroy()
        {
            if (_frontMat != null) Destroy(_frontMat);
            if (_backMat != null) Destroy(_backMat);
            if (_highlightMat != null) Destroy(_highlightMat);
        }
    }
}
