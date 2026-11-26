using System;
using System.Collections;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Data;
using TMPro;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 集中封装 Resources.Load / Resources.LoadAsync 并带缓存与缺失资源安全兜底。
    /// </summary>
    public static class ResourceLoader
    {
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, AudioClip> AudioCache = new Dictionary<string, AudioClip>();

        private static Texture2D _fallbackTexture;
        private static GameConfigSO _cachedConfig;
        private static CardCatalogSO _cachedCatalog;
        private static TMP_FontAsset _cachedChineseFont;
        private static TMP_FontAsset _cachedSerifFont;

        public static GameConfigSO LoadGameConfig()
        {
            if (_cachedConfig == null)
            {
                _cachedConfig = Resources.Load<GameConfigSO>("Config/GameConfig");
                if (_cachedConfig == null)
                {
                    _cachedConfig = ScriptableObject.CreateInstance<GameConfigSO>();
                    _cachedConfig.EnsureDefaultAIProfiles();
                    Debug.LogWarning("[ResourceLoader] 未找到 Resources/Config/GameConfig，已使用运行时默认配置。");
                }
                else
                {
                    _cachedConfig.EnsureDefaultAIProfiles();
                }
            }
            return _cachedConfig;
        }

        public static CardCatalogSO LoadCardCatalog()
        {
            if (_cachedCatalog == null)
            {
                _cachedCatalog = Resources.Load<CardCatalogSO>("Config/CardCatalog");
            }
            return _cachedCatalog;
        }

        public static TMP_FontAsset LoadChineseFont()
        {
            if (_cachedChineseFont == null)
            {
                _cachedChineseFont = Resources.Load<TMP_FontAsset>("Fonts/ChineseTMPFont");
            }
            return _cachedChineseFont;
        }

        /// <summary>
        /// 加载华文中宋（STZHONGS）展示型衬线字体，用于标题、印章、横幅、学生证与档案大标；
        /// 若尚未装配则安全回退至常规中文字体。
        /// </summary>
        public static TMP_FontAsset LoadChineseSerifFont()
        {
            if (_cachedSerifFont == null)
            {
                _cachedSerifFont = Resources.Load<TMP_FontAsset>("Fonts/ChineseSerifTMPFont");
            }
            return _cachedSerifFont != null ? _cachedSerifFont : LoadChineseFont();
        }

        public static GameObject LoadCardViewPrefab()
        {
            return Resources.Load<GameObject>("Prefabs/CardView");
        }

        public static Texture2D LoadCardTexture(CardType type)
        {
            var spec = CardSpec.Get(type);
            return LoadTexture("CardArt/" + spec.ArtKey);
        }

        public static Texture2D LoadCardBackTexture()
        {
            return LoadTexture("CardArt/card_back");
        }

        public static Texture2D LoadPreservationMatTexture()
        {
            return LoadTexture("CardArt/preservation_mat");
        }

        public static Texture2D LoadTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return GetFallbackTexture();
            if (TextureCache.TryGetValue(resourcePath, out var tex) && tex != null) return tex;

            tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                Debug.LogWarning($"[ResourceLoader] 贴图资源缺失：{resourcePath}，回退占位贴图。");
                tex = GetFallbackTexture();
            }
            else if (resourcePath.StartsWith("CardArt/"))
            {
                ApplyCardArtTextureTuning(tex);
            }
            TextureCache[resourcePath] = tex;
            return tex;
        }

        private static void ApplyCardArtTextureTuning(Texture2D tex)
        {
            if (tex == null) return;
            tex.filterMode = FilterMode.Trilinear;
            if (Application.isMobilePlatform)
            {
                // 安卓端采用 8x 各向异性过滤与适度负 Mip 偏移，在保持 3D 卡面文字清晰的同时降低移动端采样带宽
                tex.anisoLevel = 8;
                tex.mipMapBias = -0.65f;
            }
            else
            {
                // 3D 斜视角卡牌与右侧大图检视强制启用 16x 各向异性过滤与锐利负 Mip 偏移，防止降级到模糊 Mip
                tex.anisoLevel = 16;
                tex.mipMapBias = -0.90f;
            }
        }

        public static Sprite LoadCardSprite(CardType type)
        {
            string path = "CardArt/" + CardSpec.Get(type).ArtKey;
            return LoadSpriteFromTexturePath(path);
        }

        public static Sprite LoadCardBackSprite()
        {
            return LoadSpriteFromTexturePath("CardArt/card_back");
        }

        public static Sprite LoadSpriteFromTexturePath(string resourcePath)
        {
            if (SpriteCache.TryGetValue(resourcePath, out var sp) && sp != null) return sp;
            var tex = LoadTexture(resourcePath);
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[resourcePath] = sp;
            return sp;
        }

        /// <summary>
        /// 加载 Resources/UI/ 下的现代圆角/毛玻璃/Logo 精灵，优先读取带九宫格信息的 Sprite 资产，
        /// 若尚未重新导入为 Sprite 或导入资产的九宫格边距丢失（border == zero），则运行时按默认九宫格边距构建，保证边框绝不拉伸。
        /// </summary>
        public static Sprite LoadUISprite(string uiName, Vector4 fallbackBorder = default)
        {
            if (string.IsNullOrEmpty(uiName)) return null;
            string path = "UI/" + uiName;
            bool wantsBorder = fallbackBorder != Vector4.zero;
            string cacheKey = wantsBorder
                ? $"{path}#{fallbackBorder.x:0.##},{fallbackBorder.y:0.##},{fallbackBorder.z:0.##},{fallbackBorder.w:0.##}"
                : path;
            if (SpriteCache.TryGetValue(cacheKey, out var cached) && cached != null) return cached;

            var imported = Resources.Load<Sprite>(path);
            if (imported != null)
            {
                if (!wantsBorder || imported.border != Vector4.zero || imported.texture == null)
                {
                    SpriteCache[cacheKey] = imported;
                    return imported;
                }

                var safeBorder = ClampSpriteBorder(imported.rect.width, imported.rect.height, fallbackBorder);
                var slicedFallback = Sprite.Create(
                    imported.texture,
                    imported.rect,
                    new Vector2(0.5f, 0.5f),
                    imported.pixelsPerUnit > 0f ? imported.pixelsPerUnit : 100f,
                    0,
                    SpriteMeshType.FullRect,
                    safeBorder);
                SpriteCache[cacheKey] = slicedFallback;
                return slicedFallback;
            }

            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;

            var runtimeBorder = wantsBorder ? ClampSpriteBorder(tex.width, tex.height, fallbackBorder) : Vector4.zero;
            var runtimeSp = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                runtimeBorder);
            SpriteCache[cacheKey] = runtimeSp;
            return runtimeSp;
        }

        private static Vector4 ClampSpriteBorder(float width, float height, Vector4 border)
        {
            float maxX = Mathf.Max(0f, width * 0.49f);
            float maxY = Mathf.Max(0f, height * 0.49f);
            return new Vector4(
                Mathf.Clamp(border.x, 0f, maxX),
                Mathf.Clamp(border.y, 0f, maxY),
                Mathf.Clamp(border.z, 0f, maxX),
                Mathf.Clamp(border.w, 0f, maxY));
        }

        public static AudioClip LoadAudioClip(string clipName)
        {
            string path = "Audio/" + clipName;
            if (AudioCache.TryGetValue(path, out var clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>(path);
            if (clip != null) AudioCache[path] = clip;
            return clip;
        }

        public static IEnumerator PreloadAllCardTexturesAsync(Action<float> onProgress = null)
        {
            var specs = CardSpec.AllSpecs();
            int total = specs.Count + 2;
            int done = 0;

            string[] paths = new string[total];
            for (int i = 0; i < specs.Count; i++) paths[i] = "CardArt/" + specs[i].ArtKey;
            paths[specs.Count] = "CardArt/card_back";
            paths[specs.Count + 1] = "CardArt/preservation_mat";

            for (int i = 0; i < paths.Length; i++)
            {
                if (!TextureCache.ContainsKey(paths[i]))
                {
                    var req = Resources.LoadAsync<Texture2D>(paths[i]);
                    yield return req;
                    var tex = req.asset as Texture2D;
                    if (tex != null) ApplyCardArtTextureTuning(tex);
                    TextureCache[paths[i]] = tex != null ? tex : GetFallbackTexture();
                }
                done++;
                onProgress?.Invoke((float)done / total);
            }
        }

        private static Texture2D GetFallbackTexture()
        {
            if (_fallbackTexture == null)
            {
                _fallbackTexture = new Texture2D(4, 4);
                Color[] cols = new Color[16];
                for (int i = 0; i < cols.Length; i++) cols[i] = new Color(0.14f, 0.16f, 0.22f, 1f);
                _fallbackTexture.SetPixels(cols);
                _fallbackTexture.Apply();
            }
            return _fallbackTexture;
        }
    }
}
