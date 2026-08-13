using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 音效管理器
    /// 提供音效的加载、缓存、播放、音量控制
    /// 支持：背景音乐(BGM)、音效(SFX)、语音(Voice)
    /// </summary>
    public class AudioManager : MonoSingleton<AudioManager>, IManager
    {
        #region 音频通道

        private AudioSource m_BGMPlayer;
        private AudioSource[] m_SFXPlayers;
        private AudioSource m_VoicePlayer;

        private int m_SFXChannelIndex;

        #endregion

        #region 缓存

        private readonly Dictionary<string, AudioClip> m_AudioClipCache = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, AssetHandle> m_AssetHandleCache = new Dictionary<string, AssetHandle>();
        private readonly List<AudioSource> m_ActiveSFX = new List<AudioSource>();

        #endregion

        #region 音量设置

        private float m_BGMVolume = 1f;
        private float m_SFXVolume = 1f;
        private float m_VoiceVolume = 1f;
        private bool m_BGMMute;
        private bool m_SFXMute;
        private bool m_VoiceMute;

        #endregion

        // ===== 配置 =====
        private const int SFX_CHANNEL_COUNT = 8;
        private const string AUDIO_ROOT_NAME = "[AudioManager]";

        public ManagerPriority Priority => ManagerPriority.Audio;

        protected override void OnSingletonInit()
        {
            InitAudioSystem();
            Debug.Log("[AudioManager] 音效管理器初始化完成");
        }

        public void OnInit()
        {
            // 由MonoSingleton自动初始化
        }

        public void OnUpdate(float deltaTime)
        {
            // 清理已播放完毕的SFX
            for (int i = m_ActiveSFX.Count - 1; i >= 0; i--)
            {
                if (m_ActiveSFX[i] != null && !m_ActiveSFX[i].isPlaying)
                {
                    var source = m_ActiveSFX[i];
                    m_ActiveSFX.RemoveAt(i);
                    // 回收AudioSource
                    source.clip = null;
                    source.gameObject.SetActive(false);
                }
            }
        }

        public void OnDestroy()
        {
            // 释放所有缓存的音频资源
            foreach (var kv in m_AssetHandleCache)
            {
                kv.Value?.Release();
            }
            m_AudioClipCache.Clear();
            m_AssetHandleCache.Clear();
            m_ActiveSFX.Clear();

            Debug.Log("[AudioManager] 音效管理器已销毁");
        }

        #region 初始化

        private void InitAudioSystem()
        {
            // 创建BGM播放器
            m_BGMPlayer = CreateAudioSource("BGM_Player", true);

            // 创建SFX播放器池
            m_SFXPlayers = new AudioSource[SFX_CHANNEL_COUNT];
            for (int i = 0; i < SFX_CHANNEL_COUNT; i++)
            {
                m_SFXPlayers[i] = CreateAudioSource($"SFX_Player_{i}", false);
            }

            // 创建语音播放器
            m_VoicePlayer = CreateAudioSource("Voice_Player", false);
        }

        private AudioSource CreateAudioSource(string name, bool isBGM)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform);
            go.SetActive(false);

            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = isBGM;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1f;
            source.maxDistance = 50f;

            return source;
        }

        #endregion

        #region 加载音频

        /// <summary>
        /// 加载音频Clip（通过YooAsset）
        /// </summary>
        private AudioClip LoadAudioClip(string audioPath)
        {
            if (string.IsNullOrEmpty(audioPath)) return null;

            // 检查缓存
            if (m_AudioClipCache.TryGetValue(audioPath, out var clip))
            {
                return clip;
            }

            // 通过资源管理器加载
            var resMgr = ResourceManager.Instance;
            clip = resMgr.LoadAsset<AudioClip>(audioPath);

            if (clip != null)
            {
                m_AudioClipCache[audioPath] = clip;
            }

            return clip;
        }

        /// <summary>
        /// 异步加载音频Clip
        /// </summary>
        private void LoadAudioClipAsync(string audioPath, Action<AudioClip> callback)
        {
            if (string.IsNullOrEmpty(audioPath))
            {
                callback?.Invoke(null);
                return;
            }

            // 检查缓存
            if (m_AudioClipCache.TryGetValue(audioPath, out var cachedClip))
            {
                callback?.Invoke(cachedClip);
                return;
            }

            var package = YooAssets.GetPackage("DefaultPackage");
            var handle = package.LoadAssetAsync<AudioClip>(audioPath);
            m_AssetHandleCache[audioPath] = handle;

            handle.Completed += (result) =>
            {
                if (result.Status == EOperationStatus.Succeed)
                {
                    var clip = result.AssetObject as AudioClip;
                    if (clip != null)
                    {
                        m_AudioClipCache[audioPath] = clip;
                    }
                    callback?.Invoke(clip);
                }
                else
                {
                    Debug.LogError($"[AudioManager] 加载音频失败: {audioPath}");
                    callback?.Invoke(null);
                }
            };
        }

        #endregion

        #region BGM（背景音乐）

        /// <summary>
        /// 播放BGM
        /// </summary>
        public void PlayBGM(string audioPath, float fadeInDuration = 0f)
        {
            var clip = LoadAudioClip(audioPath);
            if (clip == null)
            {
                Debug.LogError($"[AudioManager] BGM加载失败: {audioPath}");
                return;
            }

            // 如果正在播放同一首，不重复播放
            if (m_BGMPlayer.isPlaying && m_BGMPlayer.clip == clip)
            {
                return;
            }

            m_BGMPlayer.gameObject.SetActive(true);
            m_BGMPlayer.clip = clip;
            m_BGMPlayer.volume = m_BGMMute ? 0f : m_BGMVolume;
            m_BGMPlayer.Play();

            // 渐入
            if (fadeInDuration > 0f)
            {
                m_BGMPlayer.volume = 0f;
                StartCoroutine(FadeVolume(m_BGMPlayer, m_BGMMute ? 0f : m_BGMVolume, fadeInDuration));
            }
        }

        /// <summary>
        /// 停止BGM
        /// </summary>
        public void StopBGM(float fadeOutDuration = 0f)
        {
            if (!m_BGMPlayer.isPlaying) return;

            if (fadeOutDuration > 0f)
            {
                StartCoroutine(FadeVolume(m_BGMPlayer, 0f, fadeOutDuration, () =>
                {
                    m_BGMPlayer.Stop();
                    m_BGMPlayer.gameObject.SetActive(false);
                }));
            }
            else
            {
                m_BGMPlayer.Stop();
                m_BGMPlayer.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 暂停BGM
        /// </summary>
        public void PauseBGM()
        {
            if (m_BGMPlayer.isPlaying)
            {
                m_BGMPlayer.Pause();
            }
        }

        /// <summary>
        /// 恢复BGM
        /// </summary>
        public void ResumeBGM()
        {
            if (!m_BGMPlayer.isPlaying && m_BGMPlayer.clip != null)
            {
                m_BGMPlayer.Play();
            }
        }

        /// <summary>
        /// 设置BGM音量
        /// </summary>
        public void SetBGMVolume(float volume)
        {
            m_BGMVolume = Mathf.Clamp01(volume);
            if (!m_BGMMute)
            {
                m_BGMPlayer.volume = m_BGMVolume;
            }
        }

        /// <summary>
        /// 设置BGM静音
        /// </summary>
        public void SetBGMMute(bool mute)
        {
            m_BGMMute = mute;
            m_BGMPlayer.volume = mute ? 0f : m_BGMVolume;
        }

        /// <summary>
        /// 获取BGM音量
        /// </summary>
        public float GetBGMVolume() => m_BGMVolume;

        /// <summary>
        /// 是否BGM静音
        /// </summary>
        public bool IsBGMMute() => m_BGMMute;

        #endregion

        #region SFX（音效）

        /// <summary>
        /// 播放音效
        /// </summary>
        public void PlaySFX(string audioPath, float volumeScale = 1f)
        {
            var clip = LoadAudioClip(audioPath);
            if (clip == null)
            {
                Debug.LogError($"[AudioManager] SFX加载失败: {audioPath}");
                return;
            }

            // 轮询通道
            var source = m_SFXPlayers[m_SFXChannelIndex];
            m_SFXChannelIndex = (m_SFXChannelIndex + 1) % SFX_CHANNEL_COUNT;

            source.gameObject.SetActive(true);
            source.clip = clip;
            source.volume = m_SFXMute ? 0f : m_SFXVolume * volumeScale;
            source.Play();

            m_ActiveSFX.Add(source);
        }

        /// <summary>
        /// 在指定位置播放3D音效
        /// </summary>
        public void PlaySFX3D(string audioPath, Vector3 position, float volumeScale = 1f)
        {
            var clip = LoadAudioClip(audioPath);
            if (clip == null) return;

            // 创建一个临时的AudioSource播放3D音效
            var go = new GameObject($"SFX_3D_{audioPath.GetHashCode()}");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = m_SFXMute ? 0f : m_SFXVolume * volumeScale;
            source.spatialBlend = 1f; // 完全3D
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.Play();

            // 播放完毕后自动销毁
            Destroy(go, clip.length + 0.1f);
        }

        /// <summary>
        /// 设置SFX音量
        /// </summary>
        public void SetSFXVolume(float volume)
        {
            m_SFXVolume = Mathf.Clamp01(volume);
        }

        /// <summary>
        /// 设置SFX静音
        /// </summary>
        public void SetSFXMute(bool mute)
        {
            m_SFXMute = mute;
        }

        /// <summary>
        /// 获取SFX音量
        /// </summary>
        public float GetSFXVolume() => m_SFXVolume;

        /// <summary>
        /// 是否SFX静音
        /// </summary>
        public bool IsSFXMute() => m_SFXMute;

        /// <summary>
        /// 停止所有SFX
        /// </summary>
        public void StopAllSFX()
        {
            foreach (var source in m_SFXPlayers)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
                source.gameObject.SetActive(false);
            }
            m_ActiveSFX.Clear();
        }

        #endregion

        #region Voice（语音）

        /// <summary>
        /// 播放语音
        /// </summary>
        public void PlayVoice(string audioPath)
        {
            var clip = LoadAudioClip(audioPath);
            if (clip == null)
            {
                Debug.LogError($"[AudioManager] 语音加载失败: {audioPath}");
                return;
            }

            // 如果正在播放语音，先停止
            if (m_VoicePlayer.isPlaying)
            {
                m_VoicePlayer.Stop();
            }

            m_VoicePlayer.gameObject.SetActive(true);
            m_VoicePlayer.clip = clip;
            m_VoicePlayer.volume = m_VoiceMute ? 0f : m_VoiceVolume;
            m_VoicePlayer.Play();
        }

        /// <summary>
        /// 停止语音
        /// </summary>
        public void StopVoice()
        {
            if (m_VoicePlayer.isPlaying)
            {
                m_VoicePlayer.Stop();
                m_VoicePlayer.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 设置语音音量
        /// </summary>
        public void SetVoiceVolume(float volume)
        {
            m_VoiceVolume = Mathf.Clamp01(volume);
            if (!m_VoiceMute)
            {
                m_VoicePlayer.volume = m_VoiceVolume;
            }
        }

        /// <summary>
        /// 设置语音静音
        /// </summary>
        public void SetVoiceMute(bool mute)
        {
            m_VoiceMute = mute;
            m_VoicePlayer.volume = mute ? 0f : m_VoiceVolume;
        }

        /// <summary>
        /// 获取语音音量
        /// </summary>
        public float GetVoiceVolume() => m_VoiceVolume;

        /// <summary>
        /// 是否语音静音
        /// </summary>
        public bool IsVoiceMute() => m_VoiceMute;

        #endregion

        #region 音频工具

        private IEnumerator FadeVolume(AudioSource source, float targetVolume, float duration, Action onComplete = null)
        {
            float startVolume = source.volume;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                source.volume = Mathf.Lerp(startVolume, targetVolume, elapsed / duration);
                yield return null;
            }

            source.volume = targetVolume;
            onComplete?.Invoke();
        }

        /// <summary>
        /// 清理音频缓存
        /// </summary>
        public void ClearAudioCache()
        {
            foreach (var kv in m_AssetHandleCache)
            {
                kv.Value?.Release();
            }
            m_AssetHandleCache.Clear();
            m_AudioClipCache.Clear();
        }

        /// <summary>
        /// 预加载音频
        /// </summary>
        public void PreloadAudio(List<string> audioPaths)
        {
            foreach (var path in audioPaths)
            {
                if (!m_AudioClipCache.ContainsKey(path))
                {
                    LoadAudioClipAsync(path, null);
                }
            }
        }

        #endregion
    }
}