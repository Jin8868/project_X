using System;
using UnityEngine;

namespace Game.RedDot
{
    /// <summary>
    /// 项目红点系统单例门面：严格分离数据层（RedDotTree）与表现层（RedDotViewManager），
    /// 视图的创建与删除仅签发/回收句柄并绑定/解绑监听，不影响底层红点数据。
    /// </summary>
    public sealed class GameRedDot : IDisposable
    {
        /// <summary>
        /// 通用按钮与装备格预制体内置的默认空红点挂点子节点名称。
        /// </summary>
        public const string DEFAULTMOUNTNODENAME = "RedDotMount";

        private static GameRedDot m_instance; // 全局唯一红点管理器单例。

        private readonly RedDotTree m_tree; // 红点前缀树数据层（纯数据，无 UI 依赖）。
        private readonly RedDotViewManager m_viewManager; // 红点视图层管理器（纯表现，不修改数据）。

        private GameRedDot()
        {
            m_tree = new RedDotTree();
            m_viewManager = new RedDotViewManager(m_tree);
        }

        /// <summary>
        /// 获取红点系统全局唯一单例实例。
        /// </summary>
        public static GameRedDot Instance
        {
            get
            {
                if (m_instance == null)
                {
                    m_instance = new GameRedDot();
                }

                return m_instance;
            }
        }

        /// <summary>
        /// 获取底层红点前缀树数据层实例（供调试器与高级查询使用）。
        /// </summary>
        public RedDotTree Tree => m_tree;

        /// <summary>
        /// 获取红点视图管理器实例（供调试器查询各路径活跃视图数）。
        /// </summary>
        public RedDotViewManager ViewManager => m_viewManager;

        /// <summary>
        /// 从通用按钮或组件节点下查找默认空红点挂点（RedDotMount），未找到时回退返回组件自身 Transform。
        /// </summary>
        /// <param name="hostComponent">按钮或容器组件。</param>
        /// <returns>用于传入 CreateRedDotView 的挂点 Transform；组件为空时返回 null。</returns>
        public static Transform FindMount(Component hostComponent)
        {
            if (hostComponent == null)
            {
                return null;
            }

            Transform mount = hostComponent.transform.Find(DEFAULTMOUNTNODENAME);
            return mount != null ? mount : hostComponent.transform;
        }

        /// <summary>
        /// 幂等设置指定红点路径自身的红点数量，并自动向所有父节点传播汇总。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径（推荐使用 RedDotPaths 常量）。</param>
        /// <param name="count">节点自身红点数量，小于 0 时按 0 处理。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool SetCount(string path, int count)
        {
            return m_tree.SetCount(path, count);
        }

        /// <summary>
        /// 幂等设置布尔型红点状态（点亮为 1，熄灭为 0）。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="isActive">是否点亮红点。</param>
        /// <returns>状态实际发生变化时返回 true。</returns>
        public bool SetActive(string path, bool isActive)
        {
            return m_tree.SetCount(path, isActive ? 1 : 0);
        }

        /// <summary>
        /// 为指定红点路径自身增加红点数量。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="delta">增加的数量，默认 1。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool AddCount(string path, int delta = 1)
        {
            return m_tree.AddCount(path, delta);
        }

        /// <summary>
        /// 为指定红点路径自身减少红点数量。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="delta">减少的数量，默认 1。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool SubCount(string path, int delta = 1)
        {
            return m_tree.SubCount(path, delta);
        }

        /// <summary>
        /// 获取指定路径节点及全部子节点的红点总数。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <returns>汇总后的红点总数。</returns>
        public int GetCount(string path)
        {
            return m_tree.GetCount(path);
        }

        /// <summary>
        /// 获取指定路径节点自身的红点数量（不含子节点）。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <returns>节点自身红点数量。</returns>
        public int GetSelfCount(string path)
        {
            return m_tree.GetSelfCount(path);
        }

        /// <summary>
        /// 判断指定红点路径当前是否应显示红点。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <returns>总数量大于 0 时返回 true。</returns>
        public bool HasRedDot(string path)
        {
            return m_tree.HasRedDot(path);
        }

        /// <summary>
        /// 订阅指定红点路径的数据变更回调（默认注册时立即推一次当前状态）。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="callback">变更回调（请传入具名方法，避免运行时闭包）。</param>
        /// <param name="notifyImmediately">是否立即回调一次当前状态。</param>
        public void AddListener(
            string path,
            Action<RedDotDataNode> callback,
            bool notifyImmediately = true)
        {
            m_tree.AddListener(path, callback, notifyImmediately);
        }

        /// <summary>
        /// 取消订阅指定红点路径的数据变更回调。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="callback">之前注册的回调。</param>
        public void RemoveListener(string path, Action<RedDotDataNode> callback)
        {
            m_tree.RemoveListener(path, callback);
        }

        /// <summary>
        /// 在预留的空红点挂点父节点下，按样式枚举创建通用红点视图并绑定至红点树（仅做视图绑定，不修改红点数据）。
        /// </summary>
        /// <param name="path">红点路径（推荐使用 RedDotPaths 常量）。</param>
        /// <param name="parent">界面上定位好的空红点挂点父节点。</param>
        /// <param name="style">通用红点视觉样式枚举，默认纯小红点。</param>
        /// <returns>不透明红点视图句柄，界面关闭或销毁时请配对传入 DeleteRedDotView。</returns>
        public RedDotViewHandle CreateRedDotView(
            string path,
            Transform parent,
            ERedDotStyle style = ERedDotStyle.Dot)
        {
            return m_viewManager.CreateRedDotView(path, parent, style);
        }

        /// <summary>
        /// 按句柄删除红点视图：解绑红点树监听并回收动态创建的预制体实例，不影响红点树内任何数据。
        /// </summary>
        /// <param name="handle">由 CreateRedDotView 返回的红点视图句柄。</param>
        public void DeleteRedDotView(RedDotViewHandle handle)
        {
            m_viewManager.DeleteRedDotView(handle);
        }

        /// <summary>
        /// 按路径与空挂点父节点删除红点视图：解绑监听并回收预制体实例，不影响红点树内任何数据。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="parent">创建时传入的挂点父节点。</param>
        public void DeleteRedDotView(string path, Transform parent)
        {
            m_viewManager.DeleteRedDotView(path, parent);
        }

        /// <summary>
        /// 删除指定挂点父节点下的全部红点视图，不影响红点树内任何数据。
        /// </summary>
        /// <param name="parent">挂点父节点。</param>
        public void DeleteRedDotViewsUnder(Transform parent)
        {
            m_viewManager.DeleteRedDotViewsUnder(parent);
        }

        /// <summary>
        /// 自底向上重新汇总整棵红点树并刷新全部视图与监听者。
        /// </summary>
        public void RefreshAll()
        {
            m_tree.RefreshAll();
        }

        /// <summary>
        /// 清空所有红点数据计数，同时保留已绑定的 UI 视图并自动刷新隐藏。
        /// </summary>
        public void ResetCounts()
        {
            m_tree.ResetCounts();
        }

        /// <summary>
        /// 释放全部红点视图与红点数据树（用于游戏退出或重启清理）。
        /// </summary>
        public void Dispose()
        {
            m_viewManager.Dispose();
            m_tree.Dispose();
            if (ReferenceEquals(m_instance, this))
            {
                m_instance = null;
            }
        }
    }
}
