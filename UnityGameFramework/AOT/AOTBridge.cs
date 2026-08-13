using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.AOT
{
    /// <summary>
    /// AOT与热更之间的桥接层
    /// 所有需要AOT预注册的泛型类型、委托、接口都在此声明
    /// </summary>
    public static class AOTBridge
    {
        private static readonly List<IAOTBridgeHandler> s_Handlers = new List<IAOTBridgeHandler>();
        private static bool s_Initialized;

        /// <summary>
        /// 注册AOT桥接处理器
        /// </summary>
        public static void RegisterHandler(IAOTBridgeHandler handler)
        {
            if (!s_Handlers.Contains(handler))
            {
                s_Handlers.Add(handler);
            }
        }

        /// <summary>
        /// 调用所有已注册的处理器
        /// </summary>
        public static void InvokeAll()
        {
            foreach (var handler in s_Handlers)
            {
                handler.OnBridgeInvoke();
            }
        }

        /// <summary>
        /// 初始化桥接层
        /// </summary>
        public static void Initialize()
        {
            if (s_Initialized) return;
            s_Initialized = true;
            Debug.Log("[AOTBridge] AOT桥接层初始化完成");
        }

        /// <summary>
        /// 清理
        /// </summary>
        public static void Dispose()
        {
            s_Handlers.Clear();
            s_Initialized = false;
        }
    }

    /// <summary>
    /// AOT桥接处理器接口
    /// 用于在AOT侧注册热更中可能需要的泛型类型
    /// </summary>
    public interface IAOTBridgeHandler
    {
        void OnBridgeInvoke();
    }

    /// <summary>
    /// 泛型类型补充注册器
    /// 在AOT侧显式实例化热更中会用到的泛型类型，避免IL2CPP裁剪
    /// </summary>
    public static class AOTGenericTypes
    {
        public static void Register()
        {
            // 常用泛型类型预注册
            _ = new List<int>();
            _ = new List<string>();
            _ = new List<float>();
            _ = new List<object>();
            _ = new List<UnityEngine.GameObject>();
            _ = new List<UnityEngine.Transform>();
            _ = new Dictionary<string, object>();
            _ = new Dictionary<string, int>();
            _ = new Dictionary<int, string>();
            _ = new Dictionary<string, string>();
            _ = new Queue<object>();
            _ = new Stack<object>();
            _ = new HashSet<string>();
        }
    }

    /// <summary>
    /// 常用委托类型预注册（防止IL2CPP裁剪）
    /// </summary>
    public static class AOTDelegateTypes
    {
        public static void Register()
        {
            _ = new System.Action(() => { });
            _ = new System.Action<int>(_ => { });
            _ = new System.Action<string>(_ => { });
            _ = new System.Action<bool>(_ => { });
            _ = new System.Action<float>(_ => { });
            _ = new System.Action<object>(_ => { });
            _ = new System.Func<int>(() => 0);
            _ = new System.Func<string>(() => null);
            _ = new System.Func<bool>(() => false);
            _ = new System.Func<object>(() => null);
            _ = new System.Func<int, int>(_ => _);
            _ = new System.Func<string, string>(_ => _);
            _ = new System.Predicate<object>(_ => true);
            _ = new System.Comparison<object>((_, _) => 0);
        }
    }
}