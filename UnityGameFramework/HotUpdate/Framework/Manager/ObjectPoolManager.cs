using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 对象池管理器
    /// 支持GameObject对象池和任意C#对象池
    /// </summary>
    public class ObjectPoolManager : Singleton<ObjectPoolManager>, IManager
    {
        private readonly Dictionary<string, GameObjectPool> m_GameObjectPools = new Dictionary<string, GameObjectPool>();
        private readonly Dictionary<Type, object> m_ClassPools = new Dictionary<Type, object>();

        public ManagerPriority Priority => ManagerPriority.ObjectPool;

        public void OnInit()
        {
            Debug.Log("[ObjectPoolManager] 对象池管理器初始化完成");
        }

        public void OnUpdate(float deltaTime)
        {
            // 对象池不需要每帧更新
        }

        public void OnDestroy()
        {
            // 销毁所有GameObject对象池
            foreach (var kv in m_GameObjectPools)
            {
                kv.Value.Dispose();
            }
            m_GameObjectPools.Clear();
            m_ClassPools.Clear();
            Debug.Log("[ObjectPoolManager] 对象池管理器已销毁");
        }

        #region GameObject对象池

        /// <summary>
        /// 创建GameObject对象池
        /// </summary>
        /// <param name="poolKey">池标识</param>
        /// <param name="prefab">预制体</param>
        /// <param name="preloadCount">预加载数量</param>
        /// <param name="maxCount">最大数量（0表示不限制）</param>
        /// <param name="root">挂载根节点</param>
        /// <returns>对象池</returns>
        public GameObjectPool CreateGameObjectPool(string poolKey, GameObject prefab, int preloadCount = 0,
            int maxCount = 0, Transform root = null)
        {
            if (m_GameObjectPools.TryGetValue(poolKey, out var existing))
            {
                Debug.LogWarning($"[ObjectPoolManager] 对象池已存在: {poolKey}，返回现有池");
                return existing;
            }

            var pool = new GameObjectPool(poolKey, prefab, preloadCount, maxCount, root);
            m_GameObjectPools[poolKey] = pool;
            return pool;
        }

        /// <summary>
        /// 获取GameObject对象池，不存在则创建
        /// </summary>
        public GameObjectPool GetGameObjectPool(string poolKey, GameObject prefab = null, int preloadCount = 0,
            int maxCount = 0, Transform root = null)
        {
            if (m_GameObjectPools.TryGetValue(poolKey, out var pool))
            {
                return pool;
            }

            if (prefab != null)
            {
                return CreateGameObjectPool(poolKey, prefab, preloadCount, maxCount, root);
            }

            Debug.LogError($"[ObjectPoolManager] 对象池不存在且未提供预制体: {poolKey}");
            return null;
        }

        /// <summary>
        /// 从对象池获取对象
        /// </summary>
        public GameObject Spawn(string poolKey, Transform parent = null)
        {
            if (m_GameObjectPools.TryGetValue(poolKey, out var pool))
            {
                return pool.Spawn(parent);
            }
            Debug.LogError($"[ObjectPoolManager] 对象池不存在: {poolKey}");
            return null;
        }

        /// <summary>
        /// 回收对象到对象池
        /// </summary>
        public bool Despawn(string poolKey, GameObject obj)
        {
            if (m_GameObjectPools.TryGetValue(poolKey, out var pool))
            {
                pool.Despawn(obj);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 销毁对象池
        /// </summary>
        public void DestroyGameObjectPool(string poolKey)
        {
            if (m_GameObjectPools.TryGetValue(poolKey, out var pool))
            {
                pool.Dispose();
                m_GameObjectPools.Remove(poolKey);
            }
        }

        /// <summary>
        /// 清理所有空闲对象
        /// </summary>
        public void ClearAllFree()
        {
            foreach (var kv in m_GameObjectPools)
            {
                kv.Value.ClearFree();
            }
        }

        #endregion

        #region C#对象池

        /// <summary>
        /// 获取或创建C#对象池
        /// </summary>
        public ClassPool<T> GetClassPool<T>() where T : class, new()
        {
            var type = typeof(T);
            if (m_ClassPools.TryGetValue(type, out var pool))
            {
                return (ClassPool<T>)pool;
            }

            var newPool = new ClassPool<T>();
            m_ClassPools[type] = newPool;
            return newPool;
        }

        /// <summary>
        /// 从C#对象池获取对象
        /// </summary>
        public T SpawnClass<T>() where T : class, new()
        {
            return GetClassPool<T>().Spawn();
        }

        /// <summary>
        /// 回收对象到C#对象池
        /// </summary>
        public void DespawnClass<T>(T obj) where T : class, new()
        {
            GetClassPool<T>().Despawn(obj);
        }

        #endregion
    }

    #region GameObject对象池实现

    /// <summary>
    /// GameObject对象池
    /// </summary>
    public class GameObjectPool : IDisposable
    {
        public string PoolKey { get; private set; }
        public int TotalCount => m_Active.Count + m_Free.Count;
        public int ActiveCount => m_Active.Count;
        public int FreeCount => m_Free.Count;
        public int MaxCount { get; private set; }

        private readonly GameObject m_Prefab;
        private readonly Stack<GameObject> m_Free = new Stack<GameObject>();
        private readonly HashSet<GameObject> m_Active = new HashSet<GameObject>();
        private readonly Transform m_Root;

        public GameObjectPool(string poolKey, GameObject prefab, int preloadCount = 0, int maxCount = 0, Transform root = null)
        {
            PoolKey = poolKey;
            m_Prefab = prefab;
            MaxCount = maxCount;

            // 创建挂载根节点
            if (root != null)
            {
                m_Root = root;
            }
            else
            {
                var rootGo = new GameObject($"[Pool]{poolKey}");
                m_Root = rootGo.transform;
                UnityEngine.Object.DontDestroyOnLoad(rootGo);
            }

            // 预加载
            for (int i = 0; i < preloadCount; i++)
            {
                var obj = CreateNew();
                obj.SetActive(false);
                m_Free.Push(obj);
            }

            Debug.Log($"[GameObjectPool] 创建对象池: {poolKey}, 预加载: {preloadCount}, 最大: {(maxCount > 0 ? maxCount.ToString() : "不限")}");
        }

        /// <summary>
        /// 从池中获取对象
        /// </summary>
        public GameObject Spawn(Transform parent = null)
        {
            GameObject obj;

            if (m_Free.Count > 0)
            {
                obj = m_Free.Pop();
            }
            else if (MaxCount <= 0 || TotalCount < MaxCount)
            {
                obj = CreateNew();
            }
            else
            {
                Debug.LogWarning($"[GameObjectPool] 对象池已达上限: {PoolKey}, MaxCount: {MaxCount}");
                return null;
            }

            obj.SetActive(true);
            if (parent != null)
            {
                obj.transform.SetParent(parent, false);
            }
            m_Active.Add(obj);

            // 调用IPoolable接口
            var poolable = obj.GetComponent<IPoolable>();
            poolable?.OnSpawn();

            return obj;
        }

        /// <summary>
        /// 回收对象到池中
        /// </summary>
        public void Despawn(GameObject obj)
        {
            if (obj == null) return;

            if (!m_Active.Remove(obj))
            {
                // 对象不在活跃列表中，直接销毁
                UnityEngine.Object.Destroy(obj);
                return;
            }

            // 调用IPoolable接口
            var poolable = obj.GetComponent<IPoolable>();
            poolable?.OnDespawn();

            obj.SetActive(false);
            obj.transform.SetParent(m_Root, false);
            m_Free.Push(obj);
        }

        /// <summary>
        /// 清理所有空闲对象
        /// </summary>
        public void ClearFree()
        {
            while (m_Free.Count > 0)
            {
                var obj = m_Free.Pop();
                UnityEngine.Object.Destroy(obj);
            }
        }

        /// <summary>
        /// 销毁所有对象
        /// </summary>
        public void Dispose()
        {
            ClearFree();
            foreach (var obj in m_Active)
            {
                if (obj != null)
                {
                    UnityEngine.Object.Destroy(obj);
                }
            }
            m_Active.Clear();

            if (m_Root != null)
            {
                UnityEngine.Object.Destroy(m_Root.gameObject);
            }
        }

        private GameObject CreateNew()
        {
            var obj = UnityEngine.Object.Instantiate(m_Prefab, m_Root);
            obj.name = $"{m_Prefab.name}_{TotalCount}";
            return obj;
        }
    }

    #endregion

    #region C#对象池实现

    /// <summary>
    /// C#对象池（任意class）
    /// </summary>
    public class ClassPool<T> where T : class, new()
    {
        private readonly Stack<T> m_Free = new Stack<T>();
        private int m_TotalCreated;

        public int FreeCount => m_Free.Count;
        public int TotalCreated => m_TotalCreated;

        /// <summary>
        /// 获取对象
        /// </summary>
        public T Spawn()
        {
            T obj;
            if (m_Free.Count > 0)
            {
                obj = m_Free.Pop();
            }
            else
            {
                obj = new T();
                m_TotalCreated++;
            }

            // 调用IPoolable接口
            if (obj is IPoolable poolable)
            {
                poolable.OnSpawn();
            }

            return obj;
        }

        /// <summary>
        /// 回收对象
        /// </summary>
        public void Despawn(T obj)
        {
            if (obj == null) return;

            // 调用IPoolable接口
            if (obj is IPoolable poolable)
            {
                poolable.OnDespawn();
            }

            m_Free.Push(obj);
        }

        /// <summary>
        /// 清理空闲对象
        /// </summary>
        public void Clear()
        {
            m_Free.Clear();
        }
    }

    #endregion

    #region 对象池接口

    /// <summary>
    /// 对象池生命周期接口
    /// 实现此接口的对象在Spawn/Despawn时会收到回调
    /// </summary>
    public interface IPoolable
    {
        /// <summary>
        /// 从池中取出时调用
        /// </summary>
        void OnSpawn();

        /// <summary>
        /// 回收到池中时调用（用于重置状态）
        /// </summary>
        void OnDespawn();
    }

    #endregion
}