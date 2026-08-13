using System;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 资源加载管理器
    /// 基于YooAsset，提供同步/异步资源加载，引用计数，缓存管理
    /// </summary>
    public class ResourceManager : Singleton<ResourceManager>, IManager
    {
        private readonly Dictionary<string, AssetHandle> m_AssetCache = new Dictionary<string, AssetHandle>();
        private readonly Dictionary<string, SubAssetsHandle> m_SubAssetCache = new Dictionary<string, SubAssetsHandle>();
        private readonly Dictionary<string, int> m_AssetRefCount = new Dictionary<string, int>();

        private ResourcePackage m_DefaultPackage;

        public ManagerPriority Priority => ManagerPriority.Resource;

        public void OnInit()
        {
            m_DefaultPackage = YooAssets.GetPackage("DefaultPackage");
            if (m_DefaultPackage == null)
            {
                Debug.LogError("[ResourceManager] 未找到DefaultPackage，请检查YooAsset初始化");
            }
            else
            {
                Debug.Log("[ResourceManager] 资源管理器初始化完成");
            }
        }

        public void OnUpdate(float deltaTime)
        {
            // 资源管理器不需要每帧更新
        }

        public void OnDestroy()
        {
            // 释放所有缓存资源
            foreach (var kv in m_AssetCache)
            {
                if (kv.Value != null)
                {
                    kv.Value.Release();
                }
            }
            m_AssetCache.Clear();
            m_AssetRefCount.Clear();
            m_SubAssetCache.Clear();
            Debug.Log("[ResourceManager] 资源管理器已销毁，所有缓存资源已释放");
        }

        #region 同步加载

        /// <summary>
        /// 同步加载资源
        /// </summary>
        public T LoadAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogError("[ResourceManager] 资源路径为空");
                return null;
            }

            // 检查缓存
            if (m_AssetCache.TryGetValue(assetPath, out var cachedHandle))
            {
                if (cachedHandle.IsValid && cachedHandle.AssetObject != null)
                {
                    AddRef(assetPath);
                    return cachedHandle.AssetObject as T;
                }
                // 缓存无效，移除
                m_AssetCache.Remove(assetPath);
                m_AssetRefCount.Remove(assetPath);
            }

            // 同步加载
            var handle = m_DefaultPackage.LoadAssetSync<T>(assetPath);
            if (handle.Status == EOperationStatus.Succeed)
            {
                m_AssetCache[assetPath] = handle;
                AddRef(assetPath);
                return handle.AssetObject as T;
            }

            Debug.LogError($"[ResourceManager] 加载资源失败: {assetPath}, Error: {handle.Error}");
            handle.Release();
            return null;
        }

        /// <summary>
        /// 同步加载GameObject并实例化
        /// </summary>
        public GameObject LoadGameObject(string assetPath, Transform parent = null)
        {
            var prefab = LoadAsset<GameObject>(assetPath);
            if (prefab != null)
            {
                return UnityEngine.Object.Instantiate(prefab, parent);
            }
            return null;
        }

        #endregion

        #region 异步加载

        /// <summary>
        /// 异步加载资源
        /// </summary>
        public AssetHandle LoadAssetAsync<T>(string assetPath, Action<T> callback = null) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogError("[ResourceManager] 资源路径为空");
                callback?.Invoke(null);
                return null;
            }

            // 检查缓存
            if (m_AssetCache.TryGetValue(assetPath, out var cachedHandle))
            {
                if (cachedHandle.IsValid && cachedHandle.AssetObject != null)
                {
                    AddRef(assetPath);
                    callback?.Invoke(cachedHandle.AssetObject as T);
                    return cachedHandle;
                }
                m_AssetCache.Remove(assetPath);
                m_AssetRefCount.Remove(assetPath);
            }

            var handle = m_DefaultPackage.LoadAssetAsync<T>(assetPath);
            handle.Completed += (result) =>
            {
                if (result.Status == EOperationStatus.Succeed)
                {
                    m_AssetCache[assetPath] = result;
                    AddRef(assetPath);
                    callback?.Invoke(result.AssetObject as T);
                }
                else
                {
                    Debug.LogError($"[ResourceManager] 异步加载资源失败: {assetPath}, Error: {result.Error}");
                    callback?.Invoke(null);
                }
            };
            return handle;
        }

        /// <summary>
        /// 异步加载GameObject并实例化
        /// </summary>
        public void LoadGameObjectAsync(string assetPath, Action<GameObject> callback, Transform parent = null)
        {
            LoadAssetAsync<GameObject>(assetPath, (prefab) =>
            {
                if (prefab != null)
                {
                    var go = UnityEngine.Object.Instantiate(prefab, parent);
                    callback?.Invoke(go);
                }
                else
                {
                    callback?.Invoke(null);
                }
            });
        }

        /// <summary>
        /// 异步加载场景
        /// </summary>
        public SceneHandle LoadSceneAsync(string scenePath, bool additive = false)
        {
            var mode = additive ? UnityEngine.SceneManagement.LoadSceneMode.Additive
                : UnityEngine.SceneManagement.LoadSceneMode.Single;
            return m_DefaultPackage.LoadSceneAsync(scenePath, mode);
        }

        #endregion

        #region 子资源加载

        /// <summary>
        /// 同步加载子资源
        /// </summary>
        public T[] LoadSubAssets<T>(string assetPath) where T : UnityEngine.Object
        {
            if (m_SubAssetCache.TryGetValue(assetPath, out var cachedHandle))
            {
                if (cachedHandle.IsValid)
                {
                    return cachedHandle.SubAssetObjects.ConvertAll(o => o as T).ToArray();
                }
                m_SubAssetCache.Remove(assetPath);
            }

            var handle = m_DefaultPackage.LoadSubAssetsSync<T>(assetPath);
            if (handle.Status == EOperationStatus.Succeed)
            {
                m_SubAssetCache[assetPath] = handle;
                return handle.SubAssetObjects.ConvertAll(o => o as T).ToArray();
            }

            Debug.LogError($"[ResourceManager] 加载子资源失败: {assetPath}");
            handle.Release();
            return null;
        }

        #endregion

        #region 引用计数管理

        private void AddRef(string assetPath)
        {
            if (m_AssetRefCount.ContainsKey(assetPath))
            {
                m_AssetRefCount[assetPath]++;
            }
            else
            {
                m_AssetRefCount[assetPath] = 1;
            }
        }

        /// <summary>
        /// 释放资源引用
        /// </summary>
        public void ReleaseAsset(string assetPath)
        {
            if (m_AssetRefCount.TryGetValue(assetPath, out var count))
            {
                count--;
                if (count <= 0)
                {
                    m_AssetRefCount.Remove(assetPath);
                    if (m_AssetCache.TryGetValue(assetPath, out var handle))
                    {
                        handle.Release();
                        m_AssetCache.Remove(assetPath);
                    }
                }
                else
                {
                    m_AssetRefCount[assetPath] = count;
                }
            }
        }

        /// <summary>
        /// 获取资源引用计数
        /// </summary>
        public int GetRefCount(string assetPath)
        {
            return m_AssetRefCount.TryGetValue(assetPath, out var count) ? count : 0;
        }

        /// <summary>
        /// 清理所有未引用的资源缓存
        /// </summary>
        public void ClearUnusedAssets()
        {
            var keysToRemove = new List<string>();
            foreach (var kv in m_AssetRefCount)
            {
                if (kv.Value <= 0)
                {
                    keysToRemove.Add(kv.Key);
                }
            }

            foreach (var key in keysToRemove)
            {
                m_AssetRefCount.Remove(key);
                if (m_AssetCache.TryGetValue(key, out var handle))
                {
                    handle.Release();
                    m_AssetCache.Remove(key);
                }
            }

            // 强制YooAsset卸载未使用资源
            if (m_DefaultPackage != null)
            {
                m_DefaultPackage.UnloadUnusedAssets();
            }

            Resources.UnloadUnusedAssets();
        }

        #endregion

        #region 预加载

        /// <summary>
        /// 预加载资源列表（批量异步加载到缓存，不实例化）
        /// </summary>
        public void PreloadAssets(List<string> assetPaths, Action onComplete = null)
        {
            if (assetPaths == null || assetPaths.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            int total = assetPaths.Count;
            int completed = 0;

            foreach (var path in assetPaths)
            {
                // 检查是否已缓存
                if (m_AssetCache.ContainsKey(path))
                {
                    completed++;
                    if (completed >= total)
                    {
                        onComplete?.Invoke();
                    }
                    continue;
                }

                var handle = m_DefaultPackage.LoadAssetAsync<UnityEngine.Object>(path);
                handle.Completed += (result) =>
                {
                    if (result.Status == EOperationStatus.Succeed)
                    {
                        m_AssetCache[path] = result;
                        AddRef(path);
                    }
                    else
                    {
                        Debug.LogWarning($"[ResourceManager] 预加载失败: {path}");
                    }

                    completed++;
                    if (completed >= total)
                    {
                        onComplete?.Invoke();
                    }
                };
            }
        }

        #endregion

        #region 下载/更新

        /// <summary>
        /// 获取资源包大小
        /// </summary>
        public long GetPackageSize(string packageName = "DefaultPackage")
        {
            var package = YooAssets.GetPackage(packageName);
            if (package == null) return 0;

            var op = package.GetPackageSizeBytesAsync();
            op.WaitForAsyncComplete();
            return op.PackageSizeBytes;
        }

        /// <summary>
        /// 更新资源清单
        /// </summary>
        public UpdatePackageVersionOperation UpdatePackageVersion(string packageName = "DefaultPackage")
        {
            var package = YooAssets.GetPackage(packageName);
            return package?.UpdatePackageVersionAsync();
        }

        /// <summary>
        /// 更新资源清单
        /// </summary>
        public UpdatePackageManifestOperation UpdatePackageManifest(string packageVersion, string packageName = "DefaultPackage")
        {
            var package = YooAssets.GetPackage(packageName);
            return package?.UpdatePackageManifestAsync(packageVersion);
        }

        /// <summary>
        /// 下载资源更新
        /// </summary>
        public DownloaderOperation CreateResourceDownloader(string packageName = "DefaultPackage")
        {
            var package = YooAssets.GetPackage(packageName);
            return package?.CreateResourceDownloader();
        }

        #endregion
    }
}