using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// UI基类
    /// 所有UI界面都会继承此类
    /// </summary>
    public abstract class UIBase : MonoBehaviour
    {
        // ===== 基础属性 =====
        public string UIName { get; private set; }
        public UILayer Layer { get; private set; }
        public bool IsVisible => gameObject.activeSelf;
        public bool IsInitialized { get; private set; }

        // ===== 回调 =====
        public event Action OnOpenEvent;
        public event Action OnCloseEvent;

        // ===== 子控件缓存 =====
        private readonly Dictionary<string, Component> m_ComponentCache = new Dictionary<string, Component>();

        #region 生命周期

        /// <summary>
        /// 初始化UI（由UIManager调用）
        /// </summary>
        public void Init(string uiName, UILayer layer)
        {
            UIName = uiName;
            Layer = layer;

            if (!IsInitialized)
            {
                OnInit();
                IsInitialized = true;
            }
        }

        /// <summary>
        /// 打开UI
        /// </summary>
        public void Open(object userData = null)
        {
            gameObject.SetActive(true);
            OnOpen(userData);
            OnOpenEvent?.Invoke();
        }

        /// <summary>
        /// 关闭UI
        /// </summary>
        public void Close()
        {
            OnClose();
            OnCloseEvent?.Invoke();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// 销毁UI
        /// </summary>
        public void DestroyUI()
        {
            OnDestroy();
            Destroy(gameObject);
        }

        /// <summary>
        /// 更新UI（每帧）
        /// </summary>
        public virtual void OnUIUpdate(float deltaTime) { }

        #endregion

        #region 可重写方法

        /// <summary>
        /// 初始化（获取组件引用，绑定事件）
        /// </summary>
        protected virtual void OnInit() { }

        /// <summary>
        /// 打开时调用（刷新数据）
        /// </summary>
        protected virtual void OnOpen(object userData = null) { }

        /// <summary>
        /// 关闭时调用
        /// </summary>
        protected virtual void OnClose() { }

        /// <summary>
        /// 销毁时调用
        /// </summary>
        protected virtual void OnDestroy() { }

        #endregion

        #region 组件查找（带缓存）

        /// <summary>
        /// 查找子控件（带缓存）
        /// </summary>
        protected T GetComponent<T>(string path) where T : Component
        {
            string cacheKey = $"{path}_{typeof(T).Name}";

            if (m_ComponentCache.TryGetValue(cacheKey, out var cached))
            {
                return cached as T;
            }

            T component;

            if (string.IsNullOrEmpty(path))
            {
                component = GetComponent<T>();
            }
            else
            {
                var trans = transform.Find(path);
                if (trans != null)
                {
                    component = trans.GetComponent<T>();
                }
                else
                {
                    Debug.LogWarning($"[UIBase] 未找到子控件: {path}, Type: {typeof(T).Name}, UI: {UIName}");
                    return null;
                }
            }

            if (component != null)
            {
                m_ComponentCache[cacheKey] = component;
            }

            return component;
        }

        /// <summary>
        /// 获取Text组件
        /// </summary>
        protected Text GetText(string path = "")
        {
            return GetComponent<Text>(path);
        }

        /// <summary>
        /// 获取Image组件
        /// </summary>
        protected Image GetImage(string path = "")
        {
            return GetComponent<Image>(path);
        }

        /// <summary>
        /// 获取Button组件
        /// </summary>
        protected Button GetButton(string path = "")
        {
            return GetComponent<Button>(path);
        }

        /// <summary>
        /// 获取Toggle组件
        /// </summary>
        protected Toggle GetToggle(string path = "")
        {
            return GetComponent<Toggle>(path);
        }

        /// <summary>
        /// 获取Slider组件
        /// </summary>
        protected Slider GetSlider(string path = "")
        {
            return GetComponent<Slider>(path);
        }

        /// <summary>
        /// 获取Transform
        /// </summary>
        protected Transform GetTransform(string path = "")
        {
            if (string.IsNullOrEmpty(path))
            {
                return transform;
            }
            return transform.Find(path);
        }

        /// <summary>
        /// 获取RectTransform
        /// </summary>
        protected RectTransform GetRectTransform(string path = "")
        {
            return GetComponent<RectTransform>(path);
        }

        /// <summary>
        /// 获取GameObject
        /// </summary>
        protected GameObject GetGameObject(string path = "")
        {
            if (string.IsNullOrEmpty(path))
            {
                return gameObject;
            }
            var t = transform.Find(path);
            return t?.gameObject;
        }

        #endregion

        #region 实用方法

        /// <summary>
        /// 设置文本
        /// </summary>
        protected void SetText(string path, string text)
        {
            var txt = GetText(path);
            if (txt != null)
            {
                txt.text = text;
            }
        }

        /// <summary>
        /// 设置按钮监听
        /// </summary>
        protected void AddButtonListener(string path, UnityEngine.Events.UnityAction onClick)
        {
            var btn = GetButton(path);
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(onClick);
            }
        }

        /// <summary>
        /// 设置按钮监听（带参数）
        /// </summary>
        protected void AddButtonListener(string path, System.Action<object> onClick, object param)
        {
            var btn = GetButton(path);
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => onClick?.Invoke(param));
            }
        }

        /// <summary>
        /// 设置显隐
        /// </summary>
        protected void SetActive(string path, bool active)
        {
            var go = GetGameObject(path);
            if (go != null)
            {
                go.SetActive(active);
            }
        }

        /// <summary>
        /// 设置本地化文本
        /// </summary>
        protected void SetLocalizedText(string path, string key)
        {
            // 预留本地化接口
            SetText(path, key);
        }

        #endregion
    }
}