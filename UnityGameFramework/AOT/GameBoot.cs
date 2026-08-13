using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using YooAsset;
using HybridCLR;

namespace GameFramework.AOT
{
    /// <summary>
    /// 游戏启动入口（AOT侧）
    /// 职责：初始化HybridCLR + YooAsset，然后跳转到热更代码
    /// 尽量精简，只做必要的事
    /// </summary>
    public static class GameBoot
    {
        // ===== 配置 =====
        private static string s_HotUpdateAssemblyName = "HotUpdate";
        private static string s_HotUpdateEntryClass = "HotUpdate.Main";
        private static string s_HotUpdateEntryMethod = "Entry";

        // ===== 热更程序集数据 =====
        private static readonly System.Collections.Generic.List<byte[]> s_AOTMetaData = new System.Collections.Generic.List<byte[]>();
        private static readonly System.Collections.Generic.List<byte[]> s_HotUpdateAssemblies = new System.Collections.Generic.List<byte[]>();

        /// <summary>
        /// 游戏启动入口（由Unity场景中的GameObject调用）
        /// </summary>
        public static IEnumerator Startup()
        {
            Debug.Log("[GameBoot] === 游戏启动 ===");

            // 1. 注册AOT泛型类型（防止IL2CPP裁剪）
            AOTGenericTypes.Register();
            AOTDelegateTypes.Register();
            AOTBridge.Initialize();

            // 2. 初始化YooAsset
            yield return InitYooAsset();

            // 3. 加载热更DLL
            yield return LoadHotUpdateDLLs();

            // 4. 用HybridCLR加载热更程序集
            LoadHotUpdateAssemblies();

            // 5. 进入热更代码
            EnterHotUpdate();
        }

        /// <summary>
        /// 初始化YooAsset资源系统
        /// </summary>
        private static IEnumerator InitYooAsset()
        {
            Debug.Log("[GameBoot] 初始化YooAsset...");

            // 初始化YooAsset
            YooAssets.Initialize();

            // 创建默认包
            var package = YooAssets.CreatePackage("DefaultPackage");
            YooAssets.SetDefaultPackage(package);

            // 初始化资源包（根据平台选择初始化模式）
            EPlayMode playMode;

#if UNITY_EDITOR && !FORCE_RESOURCE_UPDATE
            // 编辑器下默认使用EditorSimulateMode，方便开发
            playMode = EPlayMode.EditorSimulateMode;
#else
            playMode = EPlayMode.OfflinePlayMode;
#endif

            // 根据平台选择初始化参数
            InitializationOperation initOp = null;

            switch (playMode)
            {
                case EPlayMode.EditorSimulateMode:
                {
                    var createParams = new EditorSimulateModeParameters();
                    createParams.SimulatePatchManifestPath = EditorSimulateModeHelper.SimulateBuild("DefaultPackage");
                    initOp = package.InitializeAsync(createParams);
                    break;
                }
                case EPlayMode.OfflinePlayMode:
                {
                    var createParams = new OfflinePlayModeParameters();
                    initOp = package.InitializeAsync(createParams);
                    break;
                }
                case EPlayMode.HostPlayMode:
                {
                    var createParams = new HostPlayModeParameters();
                    // 资源服务器地址（生产环境配置）
                    createParams.QueryServices = new GameQueryServices();
                    createParams.DefaultHostServer = GetHostServerURL();
                    createParams.FallbackHostServer = GetFallbackHostServerURL();
                    initOp = package.InitializeAsync(createParams);
                    break;
                }
            }

            // 等待初始化完成
            if (initOp != null)
            {
                yield return initOp;

                if (initOp.Status != EOperationStatus.Succeed)
                {
                    Debug.LogError($"[GameBoot] YooAsset初始化失败: {initOp.Error}");
                    yield break;
                }
            }

            Debug.Log("[GameBoot] YooAsset初始化完成");
        }

        /// <summary>
        /// 从资源包中加载热更DLL字节数据
        /// </summary>
        private static IEnumerator LoadHotUpdateDLLs()
        {
            Debug.Log("[GameBoot] 加载热更DLL资源...");

            var package = YooAssets.GetPackage("DefaultPackage");

            // 加载AOT补充元数据DLL列表
            string[] aotMetaAssemblies = new[]
            {
                "mscorlib.dll",
                "System.dll",
                "System.Core.dll",
                "UnityEngine.dll",
                "UnityEngine.CoreModule.dll",
                "YooAsset.dll",
                "Main.dll",
            };

            foreach (var dllName in aotMetaAssemblies)
            {
                var handle = package.LoadAssetAsync<TextAsset>(dllName);
                yield return handle;

                if (handle.Status == EOperationStatus.Succeed)
                {
                    var asset = handle.AssetObject as TextAsset;
                    if (asset != null)
                    {
                        s_AOTMetaData.Add(asset.bytes);
                        Debug.Log($"[GameBoot] 加载AOT元数据: {dllName}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[GameBoot] 未找到AOT元数据: {dllName}，跳过");
                }

                handle.Release();
            }

            // 加载热更程序集DLL列表
            string[] hotUpdateAssemblies = new[]
            {
                "HotUpdate.dll",
            };

            foreach (var dllName in hotUpdateAssemblies)
            {
                var handle = package.LoadAssetAsync<TextAsset>(dllName);
                yield return handle;

                if (handle.Status == EOperationStatus.Succeed)
                {
                    var asset = handle.AssetObject as TextAsset;
                    if (asset != null)
                    {
                        s_HotUpdateAssemblies.Add(asset.bytes);
                        Debug.Log($"[GameBoot] 加载热更程序集: {dllName}");
                    }
                }
                else
                {
                    Debug.LogError($"[GameBoot] 加载热更程序集失败: {dllName}");
                    yield break;
                }

                handle.Release();
            }
        }

        /// <summary>
        /// 用HybridCLR加载热更程序集并补充AOT元数据
        /// </summary>
        private static void LoadHotUpdateAssemblies()
        {
            Debug.Log("[GameBoot] HybridCLR加载热更程序集...");

            // 1. 加载AOT元数据补充
            foreach (var dllBytes in s_AOTMetaData)
            {
                RuntimeApi.LoadMetadataForAOTAssembly(dllBytes, HomologousImageMode.SuperSet);
            }
            Debug.Log($"[GameBoot] AOT元数据补充完成，共 {s_AOTMetaData.Count} 个");

            // 2. 加载热更程序集
            foreach (var dllBytes in s_HotUpdateAssemblies)
            {
                Assembly.Load(dllBytes);
            }
            Debug.Log($"[GameBoot] 热更程序集加载完成，共 {s_HotUpdateAssemblies.Count} 个");
        }

        /// <summary>
        /// 进入热更代码——调用HotUpdate.Main.Entry()
        /// </summary>
        private static void EnterHotUpdate()
        {
            Debug.Log("[GameBoot] 进入热更代码...");

            try
            {
                // 通过反射调用热更入口
                var hotUpdateAssembly = Assembly.Load(s_HotUpdateAssemblyName);
                var entryType = hotUpdateAssembly.GetType(s_HotUpdateEntryClass);
                var entryMethod = entryType?.GetMethod(s_HotUpdateEntryMethod,
                    BindingFlags.Public | BindingFlags.Static);

                if (entryMethod != null)
                {
                    entryMethod.Invoke(null, null);
                    Debug.Log("[GameBoot] 热更入口调用成功");
                }
                else
                {
                    Debug.LogError($"[GameBoot] 未找到热更入口方法: {s_HotUpdateEntryClass}.{s_HotUpdateEntryMethod}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameBoot] 进入热更代码失败: {e.Message}\n{e.StackTrace}");
            }
        }

        /// <summary>
        /// 获取资源服务器地址
        /// </summary>
        private static string GetHostServerURL()
        {
            // 根据平台返回不同地址
#if UNITY_IOS
            return "https://cdn.example.com/ios/";
#elif UNITY_ANDROID || UNITY_WEBGL
            return "https://cdn.example.com/android/";
#else
            return "https://cdn.example.com/standalone/";
#endif
        }

        private static string GetFallbackHostServerURL()
        {
            return "https://cdn-fallback.example.com/";
        }

        /// <summary>
        /// 资源查询服务（用于HostPlayMode下的资源版本查询）
        /// </summary>
        private class GameQueryServices : IQueryServices
        {
            public bool QueryStreamingAssets(string fileName)
            {
                // 检查内置资源包中是否存在
                return UnityEngine.Application.streamingAssetsPath + "/" + fileName != null;
            }
        }
    }
}