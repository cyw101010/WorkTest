using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 登录管理器
    /// 统一管理多平台登录，提供登录状态查询、切换等
    /// </summary>
    public class LoginManager : Singleton<LoginManager>, IManager
    {
        private readonly Dictionary<string, ILoginPlatform> m_Platforms = new Dictionary<string, ILoginPlatform>();
        private ILoginPlatform m_CurrentPlatform;

        public ManagerPriority Priority => ManagerPriority.Login;

        /// <summary>
        /// 当前登录平台
        /// </summary>
        public ILoginPlatform CurrentPlatform => m_CurrentPlatform;

        /// <summary>
        /// 当前登录状态
        /// </summary>
        public LoginState CurrentState => m_CurrentPlatform?.State ?? LoginState.None;

        /// <summary>
        /// 是否已登录
        /// </summary>
        public bool IsLoggedIn => m_CurrentPlatform != null && m_CurrentPlatform.State == LoginState.LoggedIn;

        public void OnInit()
        {
            Debug.Log("[LoginManager] 登录管理器初始化完成");
        }

        public void OnUpdate(float deltaTime)
        {
            // 登录管理器不需要每帧更新
        }

        public void OnDestroy()
        {
            m_Platforms.Clear();
            m_CurrentPlatform = null;
            Debug.Log("[LoginManager] 登录管理器已销毁");
        }

        #region 平台注册

        /// <summary>
        /// 注册登录平台
        /// </summary>
        public void RegisterPlatform(ILoginPlatform platform)
        {
            if (platform == null)
            {
                Debug.LogError("[LoginManager] 注册平台失败：platform为空");
                return;
            }

            if (m_Platforms.ContainsKey(platform.PlatformName))
            {
                Debug.LogWarning($"[LoginManager] 平台已注册: {platform.PlatformName}，覆盖");
            }

            m_Platforms[platform.PlatformName] = platform;
            platform.Init();
            Debug.Log($"[LoginManager] 注册登录平台: {platform.PlatformName}");
        }

        /// <summary>
        /// 获取指定平台
        /// </summary>
        public ILoginPlatform GetPlatform(string platformName)
        {
            m_Platforms.TryGetValue(platformName, out var platform);
            return platform;
        }

        /// <summary>
        /// 获取所有已注册平台
        /// </summary>
        public Dictionary<string, ILoginPlatform>.ValueCollection GetAllPlatforms()
        {
            return m_Platforms.Values;
        }

        #endregion

        #region 登录操作

        /// <summary>
        /// 使用指定平台登录
        /// </summary>
        public void Login(string platformName, Action<LoginResult> callback = null)
        {
            if (!m_Platforms.TryGetValue(platformName, out var platform))
            {
                Debug.LogError($"[LoginManager] 未注册的登录平台: {platformName}");
                callback?.Invoke(LoginResult.Fail(platformName, $"未注册的平台: {platformName}"));
                return;
            }

            m_CurrentPlatform = platform;
            platform.Login((result) =>
            {
                if (result.Success)
                {
                    OnLoginSuccess(result);
                }
                callback?.Invoke(result);
            });
        }

        /// <summary>
        /// 静默登录（尝试所有已注册平台的缓存token）
        /// </summary>
        public void SilentLogin(Action<LoginResult> callback = null)
        {
            foreach (var kv in m_Platforms)
            {
                var platform = kv.Value;
                if (platform.State == LoginState.LoggedIn)
                {
                    m_CurrentPlatform = platform;
                    callback?.Invoke(platform.LastResult);
                    return;
                }
            }

            // 尝试静默登录
            foreach (var kv in m_Platforms)
            {
                var platform = kv.Value;
                platform.SilentLogin((result) =>
                {
                    if (result.Success)
                    {
                        m_CurrentPlatform = platform;
                        OnLoginSuccess(result);
                        callback?.Invoke(result);
                    }
                });
                return;
            }

            callback?.Invoke(LoginResult.Fail("unknown", "无可用登录平台"));
        }

        /// <summary>
        /// 登出
        /// </summary>
        public void Logout()
        {
            m_CurrentPlatform?.Logout();
            m_CurrentPlatform = null;
            Debug.Log("[LoginManager] 已登出");
        }

        /// <summary>
        /// 登出指定平台
        /// </summary>
        public void Logout(string platformName)
        {
            if (m_Platforms.TryGetValue(platformName, out var platform))
            {
                platform.Logout();
                if (m_CurrentPlatform == platform)
                {
                    m_CurrentPlatform = null;
                }
            }
        }

        #endregion

        #region 事件

        /// <summary>
        /// 登录成功事件
        /// </summary>
        public event Action<LoginResult> OnLoginSuccessEvent;

        /// <summary>
        /// 登录失败事件
        /// </summary>
        public event Action<string> OnLoginFailedEvent;

        /// <summary>
        /// 登出事件
        /// </summary>
        public event Action OnLogoutEvent;

        private void OnLoginSuccess(LoginResult result)
        {
            OnLoginSuccessEvent?.Invoke(result);
        }

        #endregion

        #region Token管理

        /// <summary>
        /// 获取当前Token
        /// </summary>
        public string GetCurrentToken()
        {
            return m_CurrentPlatform?.LastResult.Token ?? "";
        }

        /// <summary>
        /// 获取当前OpenId
        /// </summary>
        public string GetCurrentOpenId()
        {
            return m_CurrentPlatform?.LastResult.OpenId ?? "";
        }

        /// <summary>
        /// 获取当前平台名
        /// </summary>
        public string GetCurrentPlatformName()
        {
            return m_CurrentPlatform?.PlatformName ?? "";
        }

        #endregion
    }
}