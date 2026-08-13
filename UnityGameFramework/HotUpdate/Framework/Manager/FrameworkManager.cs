using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 框架主管理器（MonoBehaviour驱动）
    /// 负责驱动所有IManager的OnUpdate生命周期
    /// 挂载在场景中，由Main.Entry创建
    /// </summary>
    public class FrameworkManager : MonoSingleton<FrameworkManager>
    {
        private readonly List<IManager> m_AllManagers = new List<IManager>();

        protected override void OnSingletonInit()
        {
            // 收集所有已初始化的管理器
            CollectManagers();
            Debug.Log($"[FrameworkManager] 框架主管理器初始化完成，共管理 {m_AllManagers.Count} 个管理器");
        }

        private void CollectManagers()
        {
            // 按优先级顺序收集
            m_AllManagers.Clear();

            // 基础层
            TryAddManager<ResourceManager>();
            TryAddManager<CoroutineManager>();
            TryAddManager<ObjectPoolManager>();

            // 功能层
            TryAddManager<AudioManager>();
            TryAddManager<UIManager>();
            TryAddManager<LoginManager>();
        }

        private void TryAddManager<T>() where T : class, IManager
        {
            if (Singleton<T>.HasInstance)
            {
                m_AllManagers.Add(Singleton<T>.Instance);
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            // 驱动所有管理器的OnUpdate
            foreach (var manager in m_AllManagers)
            {
                try
                {
                    manager.OnUpdate(deltaTime);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[FrameworkManager] 管理器更新异常: {manager.GetType().Name}\n{e}");
                }
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            // 逆序销毁管理器
            for (int i = m_AllManagers.Count - 1; i >= 0; i--)
            {
                try
                {
                    m_AllManagers[i].OnDestroy();
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[FrameworkManager] 管理器销毁异常: {m_AllManagers[i].GetType().Name}\n{e}");
                }
            }
            m_AllManagers.Clear();
            Debug.Log("[FrameworkManager] 框架主管理器已销毁");
        }
    }
}