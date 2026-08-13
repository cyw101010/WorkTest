using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HotUpdate
{
    /// <summary>
    /// 热更入口
    /// 由AOT侧 GameBoot 反射调用
    /// 负责初始化所有框架管理器并启动游戏
    /// </summary>
    public static class Main
    {
        private static readonly List<GameFramework.HotUpdate.IManager> s_Managers
            = new List<GameFramework.HotUpdate.IManager>();

        /// <summary>
        /// 游戏是否已初始化
        /// </summary>
        public static bool IsInitialized { get; private set; }

        /// <summary>
        /// 热更入口方法（由AOT反射调用）
        /// </summary>
        public static void Entry()
        {
            Debug.Log("[Main] ===== 热更入口启动 =====");

            // 初始化框架
            InitializeFramework();

            // 启动游戏协程
            CoroutineManager.Instance.StartCoroutine(GameStartupRoutine());
        }

        /// <summary>
        /// 初始化框架管理器
        /// 按优先级顺序初始化
        /// </summary>
        private static void InitializeFramework()
        {
            Debug.Log("[Main] 初始化框架管理器...");

            // 按优先级排序，优先初始化低优先级的（如资源管理器）
            var managerTypes = new List<System.Type>
            {
                // 基础层
                typeof(GameFramework.HotUpdate.ResourceManager),     // 资源管理器（最先初始化）
                typeof(GameFramework.HotUpdate.CoroutineManager),    // 协程管理器
                typeof(GameFramework.HotUpdate.ObjectPoolManager),   // 对象池管理器

                // 功能层
                typeof(GameFramework.HotUpdate.AudioManager),        // 音效管理器
                typeof(GameFramework.HotUpdate.UIManager),           // UI管理器
                typeof(GameFramework.HotUpdate.LoginManager),        // 登录管理器
            };

            // 逐一初始化（使用Instance来触发单例的OnInit）
            foreach (var type in managerTypes)
            {
                var instanceProp = type.GetProperty("Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (instanceProp != null)
                {
                    var mgr = instanceProp.GetValue(null) as GameFramework.HotUpdate.IManager;
                    if (mgr != null)
                    {
                        s_Managers.Add(mgr);
                        Debug.Log($"[Main] 管理器初始化: {type.Name} (Priority: {mgr.Priority})");
                    }
                }
            }

            // 注册平台登录
            RegisterLoginPlatforms();

            // 启动框架主管理器（驱动所有IManager的Update生命周期）
            _ = FrameworkManager.Instance;

            IsInitialized = true;
            Debug.Log("[Main] 框架管理器初始化完成");
        }

        /// <summary>
        /// 注册登录平台
        /// </summary>
        private static void RegisterLoginPlatforms()
        {
            var loginMgr = GameFramework.HotUpdate.LoginManager.Instance;

            // 注册微信登录
            var wechat = new GameFramework.HotUpdate.WeChatLogin();
            loginMgr.RegisterPlatform(wechat);

            // 注册抖音登录
            var douyin = new GameFramework.HotUpdate.DouyinLogin();
            loginMgr.RegisterPlatform(douyin);

            Debug.Log("[Main] 登录平台注册完成：微信、抖音");
        }

        /// <summary>
        /// 游戏启动协程
        /// </summary>
        private static IEnumerator GameStartupRoutine()
        {
            Debug.Log("[Main] 游戏启动流程开始...");

            // 1. 等待一帧确保所有管理器就绪
            yield return null;

            // 2. 尝试静默登录
            Debug.Log("[Main] 尝试静默登录...");
            bool silentLoginDone = false;
            GameFramework.HotUpdate.LoginManager.Instance.SilentLogin((result) =>
            {
                if (result.Success)
                {
                    Debug.Log($"[Main] 静默登录成功: {result.Platform}");
                }
                else
                {
                    Debug.Log("[Main] 静默登录失败，需要手动登录");
                }
                silentLoginDone = true;
            });

            // 等待登录完成
            yield return new WaitUntil(() => silentLoginDone);

            // 3. 预加载必要资源
            Debug.Log("[Main] 预加载初始资源...");
            var resMgr = GameFramework.HotUpdate.ResourceManager.Instance;
            var preloadList = new List<string>
            {
                // 此处填写游戏启动时需要预加载的资源路径
                // "UI/LoadingPanel",
                // "UI/MainMenuPanel",
                // "Audio/BGM_MainMenu",
            };
            if (preloadList.Count > 0)
            {
                bool preloadDone = false;
                resMgr.PreloadAssets(preloadList, () =>
                {
                    preloadDone = true;
                });
                yield return new WaitUntil(() => preloadDone);
            }

            // 4. 进入游戏主循环
            Debug.Log("[Main] ===== 游戏启动完成，进入主循环 =====");

            // 打开主界面（示例）
            // UIManager.Instance.OpenUI<MainMenuPanel>("MainMenuPanel", UILayer.Bottom);

            // 播放背景音乐（示例）
            // AudioManager.Instance.PlayBGM("Audio/BGM_MainMenu", 0.5f);
        }

        /// <summary>
        /// 获取所有已初始化的管理器
        /// </summary>
        public static IReadOnlyList<GameFramework.HotUpdate.IManager> GetAllManagers()
        {
            return s_Managers.AsReadOnly();
        }

        /// <summary>
        /// 通过类型获取管理器
        /// </summary>
        public static T GetManager<T>() where T : class, GameFramework.HotUpdate.IManager
        {
            foreach (var mgr in s_Managers)
            {
                if (mgr is T t)
                    return t;
            }
            return null;
        }
    }
}