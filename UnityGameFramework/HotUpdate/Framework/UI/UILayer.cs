using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// UI层级定义
    /// 控制UI的显示顺序
    /// </summary>
    public enum UILayer : int
    {
        /// <summary>
        /// 底层（游戏主界面）
        /// </summary>
        Bottom = 0,

        /// <summary>
        /// 中层（通用功能界面）
        /// </summary>
        Middle = 100,

        /// <summary>
        /// 顶层（弹窗、提示）
        /// </summary>
        Top = 200,

        /// <summary>
        /// 系统层（加载、网络等系统提示）
        /// </summary>
        System = 300,

        /// <summary>
        /// 引导层（新手引导）
        /// </summary>
        Guide = 400,

        /// <summary>
        /// 调试层（仅开发用）
        /// </summary>
        Debug = 500,
    }

    /// <summary>
    /// UI层级管理工具
    /// </summary>
    public static class UILayerHelper
    {
        /// <summary>
        /// 获取层级根节点名称
        /// </summary>
        public static string GetLayerRootName(UILayer layer)
        {
            return $"[UI_{layer}]";
        }

        /// <summary>
        /// 获取层级的排序基准值
        /// </summary>
        public static int GetLayerSortingOrder(UILayer layer)
        {
            return (int)layer;
        }
    }
}