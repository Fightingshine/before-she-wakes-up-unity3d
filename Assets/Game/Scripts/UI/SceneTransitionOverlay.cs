using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 跨场景暗场过渡与异步加载进度遮罩（覆盖 L11 SceneManager.LoadSceneAsync）。
    /// </summary>
    public class SceneTransitionOverlay : MonoBehaviour
    {
        public static SceneTransitionOverlay Instance { get; private set; }

        private CanvasGroup _canvasGroup;
        private Image _progressFill;
        private TMP_Text _statusText;
        private bool _isLoading;
        public bool IsLoading => _isLoading;

        public static SceneTransitionOverlay EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<SceneTransitionOverlay>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var go = new GameObject("SceneTransitionOverlay");
            Instance = go.AddComponent<SceneTransitionOverlay>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildOverlayCanvas();
        }

        private void BuildOverlayCanvas()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            MobileAdaptiveCanvas.EnsureOnCanvas(transform);

            gameObject.AddComponent<GraphicRaycaster>();

            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            var bg = UIStyleHelper.CreatePanel("FadeBg", transform, new Color(0.055f, 0.042f, 0.035f, 1f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);

            var seal = UIStyleHelper.CreateIcon("LoadSeal", bg.transform, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(0.5f, 0.60f);
            seal.rectTransform.anchorMax = new Vector2(0.5f, 0.60f);
            seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            float sealSize = UIStyleHelper.Pick(76f, 108f, 92f);
            seal.rectTransform.sizeDelta = new Vector2(sealSize, sealSize);

            _statusText = UIStyleHelper.CreateText("Status", bg.transform, "正在步入圣莉莉旧校舍…", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_statusText, 20f, 26f);
            _statusText.rectTransform.anchorMin = new Vector2(0.15f, 0.46f);
            _statusText.rectTransform.anchorMax = new Vector2(0.85f, 0.54f);
            _statusText.rectTransform.offsetMin = Vector2.zero;
            _statusText.rectTransform.offsetMax = Vector2.zero;

            var barBg = UIStyleHelper.CreateTintedPill("ProgressBg", bg.transform, new Color(0.20f, 0.16f, 0.12f, 0.94f));
            barBg.rectTransform.anchorMin = new Vector2(UIStyleHelper.Pick(0.37f, 0.30f), 0.425f);
            barBg.rectTransform.anchorMax = new Vector2(UIStyleHelper.Pick(0.63f, 0.70f), UIStyleHelper.Pick(0.434f, 0.442f));
            barBg.rectTransform.offsetMin = Vector2.zero;
            barBg.rectTransform.offsetMax = Vector2.zero;

            var fillRt = UIStyleHelper.CreateRect("Fill", barBg.transform);
            UIStyleHelper.StretchFull(fillRt, 2f, 2f);
            _progressFill = fillRt.gameObject.AddComponent<Image>();
            _progressFill.color = UIStyleHelper.AccentGold;
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;
        }

        public void LoadSceneAsync(string sceneName)
        {
            if (_isLoading || string.IsNullOrWhiteSpace(sceneName)) return;
            StartCoroutine(LoadSceneRoutine(sceneName));
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) yield break;
            _isLoading = true;
            _canvasGroup.blocksRaycasts = true;
            if (_statusText != null)
            {
                _statusText.text = ResolveLoadingCaption(sceneName);
            }
            if (_progressFill != null) _progressFill.fillAmount = 0f;

            yield return FadeRoutine(0f, 1f, 0.28f);

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                yield return FadeRoutine(1f, 0f, 0.20f);
                _canvasGroup.blocksRaycasts = false;
                _isLoading = false;
                yield break;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                if (_statusText != null) _statusText.text = $"场景加载失败：{sceneName}";
                yield return new WaitForSeconds(1.0f);
                yield return FadeRoutine(1f, 0f, 0.25f);
                _canvasGroup.blocksRaycasts = false;
                _isLoading = false;
                yield break;
            }

            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                if (_progressFill != null) _progressFill.fillAmount = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }

            if (_progressFill != null) _progressFill.fillAmount = 1f;
            yield return new WaitForSeconds(0.12f);
            op.allowSceneActivation = true;

            while (!op.isDone) yield return null;
            yield return null;

            yield return FadeRoutine(1f, 0f, 0.30f);
            _canvasGroup.blocksRaycasts = false;
            _isLoading = false;
        }

        private static string ResolveLoadingCaption(string sceneName)
        {
            switch (sceneName)
            {
                case "TabletopScene_3P": return "正在步入旧校舍保健暗室…";
                case "TabletopScene": return "正在步入暗夜旧校舍…";
                case "TabletopScene_5P": return "正在步入钟楼图书阅览室…";
                case "TabletopScene_6P": return "正在步入学生会档案礼堂…";
                case "MainMenuScene": return "正在返回主菜单…";
                default: return "正在步入圣莉莉旧校舍…";
            }
        }

        private IEnumerator FadeRoutine(float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            _canvasGroup.alpha = to;
        }
    }
}
