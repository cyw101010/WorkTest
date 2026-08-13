using System;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 微信登录
    /// 封装微信小游戏/App的登录流程
    /// </summary>
    public class WeChatLogin : ILoginPlatform
    {
        public string PlatformName => "wechat";
        public LoginState State { get; private set; } = LoginState.None;
        public LoginResult LastResult { get; private set; }

        // 微信SDK接口（由平台桥接层注入）
        private static IWeChatBridge s_Bridge;

        /// <summary>
        /// 注册微信桥接层（由平台代码在初始化时调用）
        /// </summary>
        public static void RegisterBridge(IWeChatBridge bridge)
        {
            s_Bridge = bridge;
        }

        public void Init()
        {
            Debug.Log("[WeChatLogin] 初始化微信登录...");
            State = LoginState.None;

            // 检查本地缓存的登录信息
            var cachedToken = PlayerPrefs.GetString("WECHAT_TOKEN", "");
            if (!string.IsNullOrEmpty(cachedToken))
            {
                State = LoginState.LoggedIn;
                LastResult = LoginResult.Success(PlatformName,
                    PlayerPrefs.GetString("WECHAT_OPENID", ""),
                    cachedToken,
                    PlayerPrefs.GetString("WECHAT_NICKNAME", ""),
                    PlayerPrefs.GetString("WECHAT_AVATAR", ""));
            }

            Debug.Log("[WeChatLogin] 微信登录初始化完成");
        }

        public void Login(Action<LoginResult> callback)
        {
            if (State == LoginState.LoggingIn)
            {
                Debug.LogWarning("[WeChatLogin] 正在登录中，请勿重复操作");
                return;
            }

            State = LoginState.LoggingIn;
            Debug.Log("[WeChatLogin] 开始微信登录...");

            if (s_Bridge != null)
            {
                // 通过微信SDK登录
                s_Bridge.Login((code) =>
                {
                    if (string.IsNullOrEmpty(code))
                    {
                        OnLoginFailed("获取微信code失败", callback);
                        return;
                    }

                    // 用code向游戏服务器换取session和用户信息
                    ExchangeCodeForToken(code, callback);
                });
            }
            else
            {
                // 开发模式：模拟登录
                SimulateLogin(callback);
            }
        }

        public void SilentLogin(Action<LoginResult> callback)
        {
            var cachedToken = PlayerPrefs.GetString("WECHAT_TOKEN", "");
            if (!string.IsNullOrEmpty(cachedToken))
            {
                Debug.Log("[WeChatLogin] 静默登录成功（使用缓存Token）");
                LastResult = LoginResult.Success(PlatformName,
                    PlayerPrefs.GetString("WECHAT_OPENID", ""),
                    cachedToken,
                    PlayerPrefs.GetString("WECHAT_NICKNAME", ""),
                    PlayerPrefs.GetString("WECHAT_AVATAR", ""));
                State = LoginState.LoggedIn;
                callback?.Invoke(LastResult);
            }
            else
            {
                Debug.Log("[WeChatLogin] 静默登录失败，无缓存Token");
                State = LoginState.None;
                callback?.Invoke(LoginResult.Fail(PlatformName, "无缓存登录信息"));
            }
        }

        public void Logout()
        {
            Debug.Log("[WeChatLogin] 登出微信");

            // 清除本地缓存
            PlayerPrefs.DeleteKey("WECHAT_TOKEN");
            PlayerPrefs.DeleteKey("WECHAT_OPENID");
            PlayerPrefs.DeleteKey("WECHAT_NICKNAME");
            PlayerPrefs.DeleteKey("WECHAT_AVATAR");
            PlayerPrefs.Save();

            State = LoginState.None;
            LastResult = default;
        }

        public bool IsAuthorized()
        {
            return State == LoginState.LoggedIn;
        }

        #region 私有方法

        /// <summary>
        /// 用微信code向游戏服务器换取token
        /// </summary>
        private void ExchangeCodeForToken(string code, Action<LoginResult> callback)
        {
            Debug.Log($"[WeChatLogin] 向服务器换取token，code: {code}");

            // ===== 网络请求示例 =====
            // 实际项目中，此处应发起HTTP请求到游戏后端：
            // POST /api/auth/wechat_login
            // Body: { "code": code }
            // Response: { "openid": "...", "token": "...", "nickname": "...", "avatar": "..." }
            //
            // 以下为模拟实现
            CoroutineManager.Instance.Delay(0.5f, () =>
            {
                // 模拟服务器返回
                var mockResult = LoginResult.Success(PlatformName,
                    "wx_openid_" + DateTime.Now.Ticks,
                    "wx_token_" + Guid.NewGuid().ToString("N"),
                    "微信用户",
                    "https://example.com/avatar.png");

                OnLoginSuccess(mockResult, callback);
            });
        }

        private void OnLoginSuccess(LoginResult result, Action<LoginResult> callback)
        {
            LastResult = result;
            State = LoginState.LoggedIn;

            // 缓存登录信息
            PlayerPrefs.SetString("WECHAT_TOKEN", result.Token);
            PlayerPrefs.SetString("WECHAT_OPENID", result.OpenId);
            PlayerPrefs.SetString("WECHAT_NICKNAME", result.Nickname);
            PlayerPrefs.SetString("WECHAT_AVATAR", result.AvatarUrl);
            PlayerPrefs.Save();

            Debug.Log($"[WeChatLogin] 微信登录成功: {result.Nickname}");
            callback?.Invoke(result);
        }

        private void OnLoginFailed(string error, Action<LoginResult> callback)
        {
            LastResult = LoginResult.Fail(PlatformName, error);
            State = LoginState.LoginFailed;
            Debug.LogError($"[WeChatLogin] 微信登录失败: {error}");
            callback?.Invoke(LastResult);
        }

        /// <summary>
        /// 开发模式模拟登录
        /// </summary>
        private void SimulateLogin(Action<LoginResult> callback)
        {
            Debug.LogWarning("[WeChatLogin] 开发模式：模拟微信登录");

            CoroutineManager.Instance.Delay(0.3f, () =>
            {
                var result = LoginResult.Success(PlatformName,
                    "wx_dev_openid_123456",
                    "wx_dev_token_abcdef",
                    "开发测试用户(微信)",
                    "");

                OnLoginSuccess(result, callback);
            });
        }

        #endregion
    }

    /// <summary>
    /// 微信SDK桥接接口
    /// 由平台层实现，将微信原生SDK调用桥接到热更层
    /// </summary>
    public interface IWeChatBridge
    {
        /// <summary>
        /// 微信登录（获取code）
        /// </summary>
        void Login(Action<string> onGetCode);

        /// <summary>
        /// 获取用户信息
        /// </summary>
        void GetUserInfo(Action<string> onGetUserInfo);

        /// <summary>
        /// 分享
        /// </summary>
        void Share(string title, string description, string url);

        /// <summary>
        /// 支付
        /// </summary>
        void Pay(string prepayId, Action<bool> onResult);
    }
}