using ColdHer.Data;
using UnityEngine;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 跨场景音频总管：严格遵循课内 L11 规范，循环播放 Streaming BGM，
    /// 使用 PlayOneShot 播放短音效，并通过 AudioListener.volume 联动全局音量。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("音源组件（可在 Inspector 调整）")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("可选覆盖音轨（留空则从 Resources/Audio 动态加载）")]
        [SerializeField] private AudioClip bgmSuspense;
        [SerializeField] private AudioClip sfxCardDeal;
        [SerializeField] private AudioClip sfxCardPlace;
        [SerializeField] private AudioClip sfxCardFlip;
        [SerializeField] private AudioClip sfxUiClick;
        [SerializeField] private AudioClip sfxHeartbeat;
        [SerializeField] private AudioClip sfxReveal;
        [SerializeField] private AudioClip sfxVictory;
        [SerializeField] private AudioClip sfxDefeat;

        private float _bgmVolume = 0.45f;
        private float _sfxVolume = 0.90f;

        public static AudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var go = new GameObject("AudioManager");
            Instance = go.AddComponent<AudioManager>();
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

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
                bgmSource.spatialBlend = 0f;
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0f;
            }

            LoadClipsIfMissing();
            ApplySavedVolumes();
            PlayBgm();
        }

        private void LoadClipsIfMissing()
        {
            if (bgmSuspense == null) bgmSuspense = ResourceLoader.LoadAudioClip("bgm_suspense");
            if (sfxCardDeal == null) sfxCardDeal = ResourceLoader.LoadAudioClip("sfx_card_deal");
            if (sfxCardPlace == null) sfxCardPlace = ResourceLoader.LoadAudioClip("sfx_card_place");
            if (sfxCardFlip == null) sfxCardFlip = ResourceLoader.LoadAudioClip("sfx_card_flip");
            if (sfxUiClick == null) sfxUiClick = ResourceLoader.LoadAudioClip("sfx_ui_click");
            if (sfxHeartbeat == null) sfxHeartbeat = ResourceLoader.LoadAudioClip("sfx_heartbeat");
            if (sfxReveal == null) sfxReveal = ResourceLoader.LoadAudioClip("sfx_reveal");
            if (sfxVictory == null) sfxVictory = ResourceLoader.LoadAudioClip("sfx_victory");
            if (sfxDefeat == null) sfxDefeat = ResourceLoader.LoadAudioClip("sfx_defeat");
        }

        public void ApplySavedVolumes()
        {
            var profile = SaveManager.LoadProfile(ResourceLoader.LoadGameConfig());
            SetVolumes(profile.MasterVolume, profile.BgmVolume, profile.SfxVolume);
        }

        public void SetVolumes(float master, float bgm, float sfx)
        {
            AudioListener.volume = Mathf.Clamp01(master);
            _bgmVolume = Mathf.Clamp01(bgm);
            _sfxVolume = Mathf.Clamp01(sfx);
            if (bgmSource != null) bgmSource.volume = _bgmVolume;
        }

        public void PlayBgm()
        {
            if (bgmSource == null || bgmSuspense == null) return;
            if (bgmSource.clip == bgmSuspense && bgmSource.isPlaying) return;
            bgmSource.clip = bgmSuspense;
            bgmSource.loop = true;
            bgmSource.volume = _bgmVolume;
            bgmSource.Play();
        }

        public void PlayCardDeal() => PlayOneShot(sfxCardDeal, 0.85f);
        public void PlayCardPlace() => PlayOneShot(sfxCardPlace, 0.95f);
        public void PlayCardFlip() => PlayOneShot(sfxCardFlip, 0.90f);
        public void PlayUiClick() => PlayOneShot(sfxUiClick, 0.70f);
        public void PlayHeartbeat() => PlayOneShot(sfxHeartbeat, 1.0f);
        public void PlayReveal() => PlayOneShot(sfxReveal, 0.85f);
        public void PlayVictory() => PlayOneShot(sfxVictory, 0.95f);
        public void PlayDefeat() => PlayOneShot(sfxDefeat, 0.95f);

        private void PlayOneShot(AudioClip clip, float scale)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.PlayOneShot(clip, _sfxVolume * scale);
        }
    }
}
