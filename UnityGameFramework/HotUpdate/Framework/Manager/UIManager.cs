using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// UI管理器
    /// 负责UI的加载、显示、隐藏、层级管理、生命周期
    /// </summary>
    public class UIManager : MonoSingleton<UIManager>, IManager
    {
        // ===== UI层级根节点 =====
        private readonly Dictionary<UILayer, Transform> m_LayerRoots = new Dictionary<UILayer, Transform>();

        // ===== 已打开的UI =====
        private readonly Dictionary<string, UIBase> m_OpenUIs = new Dictionary<string, UIBase>();
        private readonly Stack<UIBase> m_UIStack = new Stack<UIBase>();

        // ===== UI预制体缓存 =====
        private readonly Dictionary<string, GameObject> m_UIPrefabCache = new Dictionary<string, GameObject>();

        // ===== UI路径配置 =====
        private const string UI_PREFAB_PATH_PREFIX = "UI/";

        private Transform m_UIRoot;

        public ManagerPriority Priority => ManagerPriority.UI;

        protected override void OnSingletonInit()
        {
            CreateUIRoot();
            CreateLayerRoots();
            Debug.Log("[UIManager] UI管理器初始化完成");
        }

        public void OnInit()
        {
            // 由MonoSingleton自动初始化
        }

        public void OnUpdate(float deltaTime)
        {
            // 更新所有打开的UI
            foreach (var kv in m_OpenUIs)
            {
                if (kv.Value.IsVisible)
                {
                    kv.Value.OnUIUpdate(deltaTime);
                }
            }
        }

        public void OnDestroy()
        {
            // 关闭所有UI
            foreach (var kv in m_OpenUIs)
            {
                kv.Value.DestroyUI();
            }
            m_OpenUIs.Clear();
            m_UIStack.Clear();
            m_UIPrefabCache.Clear();

            Debug.Log("[UIManager] UI管理器已销毁");
        }

        #region 初始化

        private void CreateUIRoot()
        {
            if (m_UIRoot != null) return;

            m_UIRoot = new GameObject("[UIRoot]").transform;
            DontDestroyOnLoad(m_UIRoot.gameObject);

            // 添加Canvas组件
            var canvas = m_UIRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            // 添加CanvasScaler（自适应）
            var scaler = m_UIRoot.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

            // 添加GraphicRaycaster
            m_UIRoot.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }

        private void CreateLayerRoots()
        {
            foreach (UILayer layer in Enum.GetValues(typeof(UILayer)))
            {
                var go = new GameObject(UILayerHelper.GetLayerRootName(layer));
                go.transform.SetParent(m_UIRoot, false);

                var rect = go.AddComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                rect.localScale = Vector3.one;

                m_LayerRoots[layer] = go.transform;
            }
        }

        #endregion

        #region 打开UI

        /// <summary>
        /// 同步打开UI
        /// </summary>
        /// <typeparam name="T">UI类型</typeparam>
        /// <param name="uiName">UI名称（同时也是预制体路径）</param>
        /// <param name="layer">UI层级</param>
        /// <param name="userData">自定义数据</param>
        /// <returns>UI实例</returns>
        public T OpenUI<T>(string uiName, UILayer layer = UILayer.Middle, object userData = null) where T : UIBase
        {
            // 如果UI已打开，直接返回
            if (m_OpenUIs.TryGetValue(uiName, out var existing))
            {
                if (existing is T ui)
                {
                    // 如果已打开且是可见的，将其置顶
                    if (ui.IsVisible)
                    {
                        BringToFront(ui, layer);
                        ui.Open(userData);
                        return ui;
                    }
                    // 如果已打开但不可见，重新打开
                    ui.Open(userData);
                    return ui;
                }
            }

            // 加载UI预制体
            var prefab = LoadUIPrefab(uiName);
            if (prefab == null)
            {
                Debug.LogError($"[UIManager] UI预制体加载失败: {uiName}");
                return null;
            }

            // 实例化
            var layerRoot = GetLayerRoot(layer);
            var go = Instantiate(prefab, layerRoot);
            go.name = uiName;

            // 获取或添加UI组件
            var uiComponent = go.GetComponent<T>();
            if (uiComponent == null)
            {
                Debug.LogError($"[UIManager] UI预制体缺少{typeof(T).Name}组件: {uiName}");
                Destroy(go);
                return null;
            }

            // 初始化
            uiComponent.Init(uiName, layer);
            uiComponent.Open(userData);

            // 缓存
            m_OpenUIs[uiName] = uiComponent;
            m_UIStack.Push(uiComponent);

            Debug.Log($"[UIManager] 打开UI: {uiName}, Layer: {layer}");
            return uiComponent;
        }

        /// <summary>
        /// 异步打开UI
        /// </summary>
        public void OpenUIAsync<T>(string uiName, UILayer layer, Action<T> callback, object userData = null) where T : UIBase
        {
            // 如果UI已打开
            if (m_OpenUIs.TryGetValue(uiName, out var existing))
            {
                if (existing is T ui)
                {
                    if (ui.IsVisible)
                    {
                        BringToFront(ui, layer);
                    }
                    ui.Open(userData);
                    callback?.Invoke(ui);
                    return;
                }
            }

            // 异步加载预制体
            ResourceManager.Instance.LoadGameObjectAsync(UI_PREFAB_PATH_PREFIX + uiName, (prefab) =>
            {
                if (prefab == null)
                {
                    Debug.LogError($"[UIManager] 异步加载UI预制体失败: {uiName}");
                    callback?.Invoke(null);
                    return;
                }

                var layerRoot = GetLayerRoot(layer);
                var go = Instantiate(prefab, layerRoot);
                go.name = uiName;

                var uiComponent = go.GetComponent<T>();
                if (uiComponent == null)
                {
                    Debug.LogError($"[UIManager] UI预制体缺少{typeof(T).Name}组件: {uiName}");
                    Destroy(go);
                    callback?.Invoke(null);
                    return;
                }

                uiComponent.Init(uiName, layer);
                uiComponent.Open(userData);

                m_OpenUIs[uiName] = uiComponent;
                m_UIStack.Push(uiComponent);

                Debug.Log($"[UIManager] 异步打开UI: {uiName}, Layer: {layer}");
                callback?.Invoke(uiComponent);
            }, layerRoot);
        }

        #endregion

        #region 关闭UI

        /// <summary>
        /// 关闭UI
        /// </summary>
        public void CloseUI(string uiName)
        {
            if (m_OpenUIs.TryGetValue(uiName, out var ui))
            {
                ui.Close();
                m_OpenUIs.Remove(uiName);
                Debug.Log($"[UIManager] 关闭UI: {uiName}");
            }
        }

        /// <summary>
        /// 关闭所有UI
        /// </summary>
        public void CloseAllUI()
        {
            var keys = new List<string>(m_OpenUIs.Keys);
            foreach (var key in keys)
            {
                CloseUI(key);
            }
            m_UIStack.Clear();
        }

        /// <summary>
        /// 关闭指定层级的所有UI
        /// </summary>
        public void CloseLayerUI(UILayer layer)
        {
            var keys = new List<string>(m_OpenUIs.Keys);
            foreach (var key in keys)
            {
                if (m_OpenUIs.TryGetValue(key, out var ui) && ui.Layer == layer)
                {
                    ui.Close();
                    m_OpenUIs.Remove(key);
                }
            }
        }

        /// <summary>
        /// 关闭最后一个打开的UI（返回）
        /// </summary>
        public void CloseLastUI()
        {
            if (m_UIStack.Count > 0)
            {
                var ui = m_UIStack.Pop();
                if (ui != null && m_OpenUIs.ContainsValue(ui))
                {
                    ui.Close();
                    m_OpenUIs.Remove(ui.UIName);
                }
            }
        }

        /// <summary>
        /// 销毁UI（从场景中移除）
        /// </summary>
        public void DestroyUI(string uiName)
        {
            if (m_OpenUIs.TryGetValue(uiName, out var ui))
            {
                ui.DestroyUI();
                m_OpenUIs.Remove(uiName);
                Debug.Log($"[UIManager] 销毁UI: {uiName}");
            }
        }

        #endregion

        #region 查询

        /// <summary>
        /// 获取已打开的UI
        /// </summary>
        public T GetUI<T>(string uiName) where T : UIBase
        {
            if (m_OpenUIs.TryGetValue(uiName, out var ui))
            {
                return ui as T;
            }
            return null;
        }

        /// <summary>
        /// 判断UI是否已打开
        /// </summary>
        public bool IsUIOpen(string uiName)
        {
            return m_OpenUIs.ContainsKey(uiName) && m_OpenUIs[uiName].IsVisible;
        }

        /// <summary>
        /// 获取当前打开的UI数量
        /// </summary>
        public int OpenUICount => m_OpenUIs.Count;

        #endregion

        #region 层级管理

        /// <summary>
        /// 将UI置顶
        /// </summary>
        private void BringToFront(UIBase ui, UILayer layer)
        {
            var layerRoot = GetLayerRoot(layer);
            ui.transform.SetParent(layerRoot, false);
            ui.transform.SetAsLastSibling();
        }

        /// <summary>
        /// 获取层级根节点
        /// </summary>
        private Transform GetLayerRoot(UILayer layer)
        {
            if (m_LayerRoots.TryGetValue(layer, out var root))
            {
                return root;
            }

            // 如果层级根节点不存在，创建
            CreateLayerRoots();
            return m_LayerRoots[layer];
        }

        #endregion

        #region 加载UI预制体

        private GameObject LoadUIPrefab(string uiName)
        {
            // 检查缓存
            if (m_UIPrefabCache.TryGetValue(uiName, out var prefab))
            {
                return prefab;
            }

            // 通过资源管理器加载
            var resMgr = ResourceManager.Instance;
            prefab = resMgr.LoadAsset<GameObject>(UI_PREFAB_PATH_PREFIX + uiName);

            if (prefab != null)
            {
                m_UIPrefabCache[uiName] = prefab;
            }

            return prefab;
        }

        /// <summary>
        /// 清理UI预制体缓存
        /// </summary>
        public void ClearPrefabCache()
        {
            m_UIPrefabCache.Clear();
        }

        #endregion
    }
}