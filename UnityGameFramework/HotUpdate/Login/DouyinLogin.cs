using System;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 抖音登录
    /// 封装抖音小游戏/App的登录流程
    /// </summary>
    public class DouyinLogin : ILoginPlatform
    {
        public string PlatformName => "douyin";
        public LoginState State { get; private set; } = LoginState.None;
        public LoginResult LastResult { get; private set; }

        // 抖音SDK桥接
        private static IDouyinBridge s_Bridge;

        /// <summary>
        /// 注册抖音桥接层
        /// </summary>
        public static void RegisterBridge(IDouyinBridge bridge)
        {
            s_Bridge = bridge;
        }

        public void Init()
        {
            Debug.Log("[DouyinLogin] 初始化抖音登录...");
            State = LoginState.None;

            // 检查本地缓存
            var cachedToken = PlayerPrefs.GetString("DOUYIN_TOKEN", "");
            if (!string.IsNullOrEmpty(cachedToken))
            {
                State = LoginState.LoggedIn;
                LastResult = LoginResult.Success(PlatformName,
                    PlayerPrefs.GetString("DOUYIN_OPENID", ""),
                    cachedToken,
                    PlayerPrefs.GetString("DOUYIN_NICKNAME", ""),
                    PlayerPrefs.GetString("DOUYIN_AVATAR", ""));
            }

            Debug.Log("[DouyinLogin] 抖音登录初始化完成");
        }

        public void Login(Action<LoginResult> callback)
        {
            if (State == LoginState.LoggingIn)
            {
                Debug.LogWarning("[DouyinLogin] 正在登录中，请勿重复操作");
                return;
            }

            State = LoginState.LoggingIn;
            Debug.Log("[DouyinLogin] 开始抖音登录...");

            if (s_Bridge != null)
            {
                // 通过抖音SDK获取匿名code
                s_Bridge.GetAnonymousCode((code) =>
                {
                    if (string.IsNullOrEmpty(code))
                    {
                        OnLoginFailed("获取抖音匿名code失败", callback);
                        return;
                    }

                    // 用code向游戏服务器换取session
                    ExchangeCodeForToken(code, callback);
                });
            }
            else
            {
                // 开发模式模拟登录
                SimulateLogin(callback);
            }
        }

        public void SilentLogin(Action<LoginResult> callback)
        {
            var cachedToken = PlayerPrefs.GetString("DOUYIN_TOKEN", "");
            if (!string.IsNullOrEmpty(cachedToken))
            {
                Debug.Log("[DouyinLogin] 静默登录成功（使用缓存Token）");
                LastResult = LoginResult.Success(PlatformName,
                    PlayerPrefs.GetString("DOUYIN_OPENID", ""),
                    cachedToken,
                    PlayerPrefs.GetString("DOUYIN_NICKNAME", ""),
                    PlayerPrefs.GetString("DOUYIN_AVATAR", ""));
                State = LoginState.LoggedIn;
                callback?.Invoke(LastResult);
            }
            else
            {
                Debug.Log("[DouyinLogin] 静默登录失败，无缓存Token");
                State = LoginState.None;
                callback?.Invoke(LoginResult.Fail(PlatformName, "无缓存登录信息"));
            }
        }

        public void Logout()
        {
            Debug.Log("[DouyinLogin] 登出抖音");

            PlayerPrefs.DeleteKey("DOUYIN_TOKEN");
            PlayerPrefs.DeleteKey("DOUYIN_OPENID");
            PlayerPrefs.DeleteKey("DOUYIN_NICKNAME");
            PlayerPrefs.DeleteKey("DOUYIN_AVATAR");
            PlayerPrefs.Save();

            State = LoginState.None;
            LastResult = default;
        }

        public bool IsAuthorized()
        {
            return State == LoginState.LoggedIn;
        }

        #region 私有方法

        private void ExchangeCodeForToken(string code, Action<LoginResult> callback)
        {
            Debug.Log($"[DouyinLogin] 向服务器换取token，code: {code}");

            // ===== 网络请求示例 =====
            // POST /api/auth/douyin_login
            // Body: { "code": code, "anonymous": true }
            // Response: { "openid": "...", "token": "...", "nickname": "...", "avatar": "..." }
            //
            // 以下为模拟实现
            CoroutineManager.Instance.Delay(0.5f, () =>
            {
                var mockResult = LoginResult.Success(PlatformName,
                    "dy_openid_" + DateTime.Now.Ticks,
                    "dy_token_" + Guid.NewGuid().ToString("N"),
                    "抖音用户",
                    "https://example.com/dy_avatar.png");

                OnLoginSuccess(mockResult, callback);
            });
        }

        private void OnLoginSuccess(LoginResult result, Action<LoginResult> callback)
        {
            LastResult = result;
            State = LoginState.LoggedIn;

            PlayerPrefs.SetString("DOUYIN_TOKEN", result.Token);
            PlayerPrefs.SetString("DOUYIN_OPENID", result.OpenId);
            PlayerPrefs.SetString("DOUYIN_NICKNAME", result.Nickname);
            PlayerPrefs.SetString("DOUYIN_AVATAR", result.AvatarUrl);
            PlayerPrefs.Save();

            Debug.Log($"[DouyinLogin] 抖音登录成功: {result.Nickname}");
            callback?.Invoke(result);
        }

        private void OnLoginFailed(string error, Action<LoginResult> callback)
        {
            LastResult = LoginResult.Fail(PlatformName, error);
            State = LoginState.LoginFailed;
            Debug.LogError($"[DouyinLogin] 抖音登录失败: {error}");
            callback?.Invoke(LastResult);
        }

        private void SimulateLogin(Action<LoginResult> callback)
        {
            Debug.LogWarning("[DouyinLogin] 开发模式：模拟抖音登录");

            CoroutineManager.Instance.Delay(0.3f, () =>
            {
                var result = LoginResult.Success(PlatformName,
                    "dy_dev_openid_654321",
                    "dy_dev_token_ghijkl",
                    "开发测试用户(抖音)",
                    "");

                OnLoginSuccess(result, callback);
            });
        }

        #endregion
    }

    /// <summary>
    /// 抖音SDK桥接接口
    /// 由平台层实现，将抖音原生SDK调用桥接到热更层
    /// </summary>
    public interface IDouyinBridge
    {
        /// <summary>
        /// 获取匿名登录code
        /// </summary>
        void GetAnonymousCode(Action<string> onGetCode);

        /// <summary>
        /// 获取用户信息（需要用户授权）
        /// </summary>
        void GetUserInfo(Action<string> onGetUserInfo);

        /// <summary>
        /// 分享到抖音
        /// </summary>
        void Share(string title, string description, string url);

        /// <summary>
        /// 抖音支付
        /// </summary>
        void Pay(string orderId, Action<bool> onResult);
    }
}