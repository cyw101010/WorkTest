using System;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 登录结果
    /// </summary>
    public struct LoginResult
    {
        public bool Success;
        public string Platform;       // 平台标识: "wechat" / "douyin"
        public string OpenId;         // 平台用户唯一ID
        public string Token;          // 平台授权token
        public string Nickname;       // 昵称
        public string AvatarUrl;      // 头像URL
        public string ErrorMessage;   // 错误信息

        public static LoginResult Fail(string platform, string error)
        {
            return new LoginResult
            {
                Success = false,
                Platform = platform,
                ErrorMessage = error
            };
        }

        public static LoginResult Success(string platform, string openId, string token, string nickname = "", string avatarUrl = "")
        {
            return new LoginResult
            {
                Success = true,
                Platform = platform,
                OpenId = openId,
                Token = token,
                Nickname = nickname,
                AvatarUrl = avatarUrl
            };
        }
    }

    /// <summary>
    /// 登录状态
    /// </summary>
    public enum LoginState
    {
        None,           // 未登录
        LoggingIn,      // 登录中
        LoggedIn,       // 已登录
        LoginFailed,     // 登录失败
        TokenExpired,   // Token过期
    }

    /// <summary>
    /// 登录平台接口
    /// 所有平台登录实现需遵循此接口
    /// </summary>
    public interface ILoginPlatform
    {
        /// <summary>
        /// 平台名称
        /// </summary>
        string PlatformName { get; }

        /// <summary>
        /// 当前登录状态
        /// </summary>
        LoginState State { get; }

        /// <summary>
        /// 登录结果
        /// </summary>
        LoginResult LastResult { get; }

        /// <summary>
        /// 初始化平台SDK
        /// </summary>
        void Init();

        /// <summary>
        /// 登录
        /// </summary>
        /// <param name="callback">登录结果回调</param>
        void Login(Action<LoginResult> callback);

        /// <summary>
        /// 静默登录（自动尝试token登录）
        /// </summary>
        void SilentLogin(Action<LoginResult> callback);

        /// <summary>
        /// 登出
        /// </summary>
        void Logout();

        /// <summary>
        /// 检查是否已授权
        /// </summary>
        bool IsAuthorized();
    }
}