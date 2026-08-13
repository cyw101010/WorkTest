using System;
using System.Reflection;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 单例基类（泛型，走热更JIT）
    /// </summary>
    public abstract class Singleton<T> where T : class, new()
    {
        private static T s_Instance;
        private static readonly object s_Lock = new object();

        /// <summary>
        /// 获取单例实例
        /// </summary>
        public static T Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    lock (s_Lock)
                    {
                        if (s_Instance == null)
                        {
                            s_Instance = new T();
                            (s_Instance as ISingleton)?.OnInit();
                        }
                    }
                }
                return s_Instance;
            }
        }

        /// <summary>
        /// 手动设置实例（用于测试或特殊场景）
        /// </summary>
        public static void SetInstance(T instance)
        {
            lock (s_Lock)
            {
                s_Instance = instance;
                (s_Instance as ISingleton)?.OnInit();
            }
        }

        /// <summary>
        /// 销毁实例
        /// </summary>
        public static void DestroyInstance()
        {
            lock (s_Lock)
            {
                (s_Instance as ISingleton)?.OnDestroy();
                s_Instance = null;
            }
        }

        /// <summary>
        /// 判断是否已初始化
        /// </summary>
        public static bool HasInstance => s_Instance != null;
    }

    /// <summary>
    /// 单例生命周期接口
    /// </summary>
    public interface ISingleton
    {
        void OnInit();
        void OnDestroy();
    }

    /// <summary>
    /// 需要MonoBehaviour生命周期驱动的单例（创建在场景中）
    /// </summary>
    public abstract class MonoSingleton<T> : UnityEngine.MonoBehaviour where T : MonoSingleton<T>
    {
        private static T s_Instance;
        private static readonly object s_Lock = new object();
        private static bool s_ApplicationIsQuitting;

        /// <summary>
        /// 获取单例实例（自动创建GameObject）
        /// </summary>
        public static T Instance
        {
            get
            {
                if (s_ApplicationIsQuitting)
                {
                    return null;
                }

                lock (s_Lock)
                {
                    if (s_Instance == null)
                    {
                        s_Instance = FindObjectOfType<T>();
                        if (s_Instance == null)
                        {
                            var go = new GameObject(typeof(T).Name);
                            s_Instance = go.AddComponent<T>();
                            DontDestroyOnLoad(go);
                            s_Instance.OnSingletonInit();
                        }
                    }
                    return s_Instance;
                }
            }
        }

        /// <summary>
        /// 手动设置实例
        /// </summary>
        public static void SetInstance(T instance)
        {
            s_Instance = instance;
        }

        protected virtual void Awake()
        {
            if (s_Instance == null)
            {
                s_Instance = this as T;
                DontDestroyOnLoad(gameObject);
                OnSingletonInit();
            }
            else if (s_Instance != this)
            {
                Destroy(gameObject);
            }
        }

        protected virtual void OnDestroy()
        {
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        protected virtual void OnApplicationQuit()
        {
            s_ApplicationIsQuitting = true;
        }

        /// <summary>
        /// 单例初始化回调
        /// </summary>
        protected virtual void OnSingletonInit() { }
    }
}