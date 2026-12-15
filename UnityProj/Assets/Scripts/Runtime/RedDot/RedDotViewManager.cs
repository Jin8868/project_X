using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RedDot
{
    /// <summary>
    /// 红点视图管理器（View 调度层）：集中维护内部 RedDotView 生命周期，仅对外签发不透明 RedDotViewHandle。
    /// </summary>
    public sealed class RedDotViewManager : IDisposable
    {
        private const string DOTPREFABLOCATION =
            "Prefabs/UIWidgets/Common/RedDot/RedDot_Dot"; // 纯小红点通用预制体地址。
        private const string EXCLAMATIONPREFABLOCATION =
            "Prefabs/UIWidgets/Common/RedDot/RedDot_Exclamation"; // 感叹号红点通用预制体地址。
        private const string NUMBERPREFABLOCATION =
            "Prefabs/UIWidgets/Common/RedDot/RedDot_Number"; // 数字角标红点通用预制体地址。
        private const string NEWPREFABLOCATION =
            "Prefabs/UIWidgets/Common/RedDot/RedDot_New"; // NEW 角标红点通用预制体地址。

        private readonly RedDotTree m_tree; // 监听的底层红点数据树（只读引用，保持数据层与表现层解耦）。
        private readonly Dictionary<int, RedDotView> m_viewsById =
            new Dictionary<int, RedDotView>(); // 按句柄 ID 索引的全部活跃红点视图。
        private readonly Dictionary<string, PathViewBucket> m_pathBuckets =
            new Dictionary<string, PathViewBucket>(StringComparer.Ordinal); // 按路径分组管理的活跃红点视图桶。
        private readonly List<RedDotView> m_cleanupBuffer =
            new List<RedDotView>(); // 批量释放视图时复用的临时列表。

        private int m_nextViewId; // 递增分配给新红点视图的唯一句柄 ID。

        /// <summary>
        /// 构造红点视图管理器并关联目标红点数据树。
        /// </summary>
        /// <param name="tree">提供红点数据的前缀树实例。</param>
        public RedDotViewManager(RedDotTree tree)
        {
            m_tree = tree ?? throw new ArgumentNullException(nameof(tree));
        }

        /// <summary>
        /// 根据红点样式枚举解析对应的通用红点预制体资源地址。
        /// </summary>
        /// <param name="style">目标红点样式枚举。</param>
        /// <returns>YooAsset 资源定位地址。</returns>
        public static string GetStylePrefabLocation(ERedDotStyle style)
        {
            switch (style)
            {
                case ERedDotStyle.Exclamation:
                    return EXCLAMATIONPREFABLOCATION;
                case ERedDotStyle.Number:
                    return NUMBERPREFABLOCATION;
                case ERedDotStyle.New:
                    return NEWPREFABLOCATION;
                default:
                    return DOTPREFABLOCATION;
            }
        }

        /// <summary>
        /// 在预留的空红点挂点父节点下，按样式枚举创建通用红点视图并返回不透明句柄（不修改红点数据）。
        /// </summary>
        /// <param name="path">红点路径（推荐使用 RedDotPaths 常量）。</param>
        /// <param name="parent">界面上定位好的空红点挂点父节点。</param>
        /// <param name="style">通用红点视觉样式枚举。</param>
        /// <returns>红点视图句柄；参数无效时返回 RedDotViewHandle.Invalid。</returns>
        public RedDotViewHandle CreateRedDotView(
            string path,
            Transform parent,
            ERedDotStyle style = ERedDotStyle.Dot)
        {
            if (string.IsNullOrEmpty(path) || parent == null)
            {
                return RedDotViewHandle.Invalid;
            }

            // 防止同一空挂点重复创建同路径红点：样式一致直接复用句柄，样式不同则先删旧再建新。
            RedDotView existing = FindViewByMountParent(path, parent);
            if (existing != null)
            {
                if (existing.Style == style)
                {
                    existing.Refresh(m_tree.GetCount(path));
                    return existing.ToHandle();
                }

                DeleteViewInternal(existing);
            }

            int id = ++m_nextViewId;
            string location = GetStylePrefabLocation(style);
            RedDotView view = new RedDotView(id, path, parent, style, location);
            RegisterView(view);
            return view.ToHandle();
        }

        /// <summary>
        /// 按句柄删除并释放对应的红点视图，同时解绑数据层监听（不影响红点树内数据）。
        /// </summary>
        /// <param name="handle">由 CreateRedDotView 返回的红点视图句柄。</param>
        public void DeleteRedDotView(RedDotViewHandle handle)
        {
            if (!handle.IsValid)
            {
                return;
            }

            if (m_viewsById.TryGetValue(handle.Id, out RedDotView view))
            {
                DeleteViewInternal(view);
            }
        }

        /// <summary>
        /// 按红点路径与挂点父节点删除并释放对应的红点视图（不影响红点树内数据）。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <param name="parent">创建时传入的挂点父节点。</param>
        public void DeleteRedDotView(string path, Transform parent)
        {
            if (string.IsNullOrEmpty(path) || parent == null)
            {
                return;
            }

            RedDotView target = FindViewByMountParent(path, parent);
            if (target != null)
            {
                DeleteViewInternal(target);
            }
        }

        /// <summary>
        /// 删除并释放某个挂点父节点下的全部红点视图（不影响红点树内数据）。
        /// </summary>
        /// <param name="parent">挂点父节点。</param>
        public void DeleteRedDotViewsUnder(Transform parent)
        {
            if (parent == null)
            {
                return;
            }

            m_cleanupBuffer.Clear();
            foreach (PathViewBucket bucket in m_pathBuckets.Values)
            {
                bucket.CollectByMountParent(parent, m_cleanupBuffer);
            }

            for (int index = 0; index < m_cleanupBuffer.Count; index++)
            {
                DeleteViewInternal(m_cleanupBuffer[index]);
            }

            m_cleanupBuffer.Clear();
        }

        /// <summary>
        /// 获取指定路径当前挂载的活跃红点视图数量（供调试器查看）。
        /// </summary>
        /// <param name="path">红点路径。</param>
        /// <returns>当前活跃视图数量。</returns>
        public int GetViewCount(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return 0;
            }

            return m_pathBuckets.TryGetValue(path, out PathViewBucket bucket) ? bucket.Count : 0;
        }

        /// <summary>
        /// 删除并释放全部活跃红点视图并清空所有数据监听。
        /// </summary>
        public void DeleteAllViews()
        {
            m_cleanupBuffer.Clear();
            foreach (PathViewBucket bucket in m_pathBuckets.Values)
            {
                m_tree.RemoveListener(bucket.Path, bucket.HandleNodeChanged);
                bucket.CollectAll(m_cleanupBuffer);
                bucket.Clear();
            }

            m_pathBuckets.Clear();
            m_viewsById.Clear();

            for (int index = 0; index < m_cleanupBuffer.Count; index++)
            {
                m_cleanupBuffer[index]?.Release();
            }

            m_cleanupBuffer.Clear();
        }

        /// <summary>
        /// 释放视图管理器持有的全部红点视图与数据监听。
        /// </summary>
        public void Dispose()
        {
            DeleteAllViews();
        }

        private void RegisterView(RedDotView view)
        {
            m_viewsById.Add(view.Id, view);

            if (!m_pathBuckets.TryGetValue(view.Path, out PathViewBucket bucket))
            {
                bucket = new PathViewBucket(view.Path);
                m_pathBuckets.Add(view.Path, bucket);
                bucket.AddView(view);
                // 同一路径仅向数据层注册一次具名回调，并在首次注册时立即同步当前数据。
                m_tree.AddListener(view.Path, bucket.HandleNodeChanged, notifyImmediately: true);
                return;
            }

            bucket.AddView(view);
            view.Refresh(m_tree.GetCount(view.Path));
        }

        private void DeleteViewInternal(RedDotView view)
        {
            if (view == null)
            {
                return;
            }

            m_viewsById.Remove(view.Id);

            if (m_pathBuckets.TryGetValue(view.Path, out PathViewBucket bucket))
            {
                bucket.RemoveView(view);
                if (bucket.Count == 0)
                {
                    m_tree.RemoveListener(bucket.Path, bucket.HandleNodeChanged);
                    m_pathBuckets.Remove(bucket.Path);
                }
            }

            view.Release();
        }

        private RedDotView FindViewByMountParent(string path, Transform parent)
        {
            if (!m_pathBuckets.TryGetValue(path, out PathViewBucket bucket))
            {
                return null;
            }

            return bucket.FindByMountParent(parent);
        }

        private sealed class PathViewBucket
        {
            internal readonly string Path; // 桶所对应的红点路径。

            private readonly List<RedDotView> m_views =
                new List<RedDotView>(2); // 挂载在该路径下的全部红点视图。

            internal PathViewBucket(string path)
            {
                Path = path;
            }

            internal int Count => m_views.Count;

            internal void AddView(RedDotView view)
            {
                if (view != null && !m_views.Contains(view))
                {
                    m_views.Add(view);
                }
            }

            internal void RemoveView(RedDotView view)
            {
                m_views.Remove(view);
            }

            internal RedDotView FindByMountParent(Transform parent)
            {
                for (int index = 0; index < m_views.Count; index++)
                {
                    if (m_views[index].MountParent == parent)
                    {
                        return m_views[index];
                    }
                }

                return null;
            }

            internal void CollectByMountParent(Transform parent, List<RedDotView> results)
            {
                for (int index = 0; index < m_views.Count; index++)
                {
                    if (m_views[index].MountParent == parent)
                    {
                        results.Add(m_views[index]);
                    }
                }
            }

            internal void CollectAll(List<RedDotView> results)
            {
                for (int index = 0; index < m_views.Count; index++)
                {
                    results.Add(m_views[index]);
                }
            }

            internal void Clear()
            {
                m_views.Clear();
            }

            internal void HandleNodeChanged(RedDotDataNode node)
            {
                int allCount = node != null ? node.AllCount : 0;
                for (int index = m_views.Count - 1; index >= 0; index--)
                {
                    RedDotView view = m_views[index];
                    if (view == null || view.IsReleased)
                    {
                        m_views.RemoveAt(index);
                        continue;
                    }

                    view.Refresh(allCount);
                }
            }
        }
    }
}
