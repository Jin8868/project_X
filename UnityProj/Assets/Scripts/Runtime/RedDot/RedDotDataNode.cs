using System;
using System.Collections.Generic;
using AlloyFramework;

namespace Game.RedDot
{
    /// <summary>
    /// 前缀树红点数据节点：维护自身红点数、子树汇总红点数与多监听者回调列表。
    /// </summary>
    public sealed class RedDotDataNode
    {
        private readonly string m_name; // 当前节点段名称。
        private readonly string m_path; // 从根节点起算的完整绑定路径（根节点为空字符串）。
        private readonly RedDotDataNode m_parent; // 父节点引用，根节点为空。
        private readonly Dictionary<string, RedDotDataNode> m_children =
            new Dictionary<string, RedDotDataNode>(StringComparer.Ordinal); // 子节点映射表。
        private readonly List<Action<RedDotDataNode>> m_listeners =
            new List<Action<RedDotDataNode>>(); // 已注册的状态变更回调列表。
        private readonly List<Action<RedDotDataNode>> m_invokeBuffer =
            new List<Action<RedDotDataNode>>(); // 回调派发时的快照缓冲，防止回调中增删监听引发异常。

        private int m_currentCount; // 当前节点自身的红点数量。
        private int m_allCount; // 当前节点及全部子孙节点的红点数量总和。

        /// <summary>
        /// 构造一个前缀树红点数据节点。
        /// </summary>
        /// <param name="name">当前节点段名称。</param>
        /// <param name="path">节点对应的完整业务绑定路径。</param>
        /// <param name="parent">父节点引用，根节点传入 null。</param>
        public RedDotDataNode(string name, string path, RedDotDataNode parent)
        {
            m_name = name ?? string.Empty;
            m_path = path ?? string.Empty;
            m_parent = parent;
        }

        /// <summary>
        /// 获取当前节点段名称。
        /// </summary>
        public string Name => m_name;

        /// <summary>
        /// 获取当前节点的业务绑定路径（根节点为空字符串）。
        /// </summary>
        public string Path => m_path;

        /// <summary>
        /// 获取当前节点自身的红点数量。
        /// </summary>
        public int CurrentCount => m_currentCount;

        /// <summary>
        /// 获取当前节点及其全部子节点的红点数量之和。
        /// </summary>
        public int AllCount => m_allCount;

        /// <summary>
        /// 获取当前节点是否处于有红点状态。
        /// </summary>
        public bool HasRedDot => m_allCount > 0;

        /// <summary>
        /// 获取父节点引用（根节点返回 null）。
        /// </summary>
        public RedDotDataNode Parent => m_parent;

        /// <summary>
        /// 获取当前节点的只读子节点字典。
        /// </summary>
        public IReadOnlyDictionary<string, RedDotDataNode> Children => m_children;

        /// <summary>
        /// 获取当前节点已注册的回调监听者数量。
        /// </summary>
        public int ListenerCount => m_listeners.Count;

        /// <summary>
        /// 获取或创建指定名称的直接子节点。
        /// </summary>
        /// <param name="childName">子节点段名称。</param>
        /// <returns>对应的子节点实例。</returns>
        public RedDotDataNode GetOrCreateChild(string childName)
        {
            if (m_children.TryGetValue(childName, out RedDotDataNode existing))
            {
                return existing;
            }

            string childPath = string.IsNullOrEmpty(m_path)
                ? childName
                : m_path + RedDotTree.PATHSEPARATORSTRING + childName;
            RedDotDataNode created = new RedDotDataNode(childName, childPath, this);
            m_children.Add(childName, created);
            return created;
        }

        /// <summary>
        /// 尝试按名称查找直接子节点。
        /// </summary>
        /// <param name="childName">子节点段名称。</param>
        /// <param name="child">命中时输出子节点实例。</param>
        /// <returns>存在该子节点时返回 true。</returns>
        public bool TryGetChild(string childName, out RedDotDataNode child)
        {
            return m_children.TryGetValue(childName, out child);
        }

        /// <summary>
        /// 注册一个红点变更回调（自动去重）。
        /// </summary>
        /// <param name="callback">变更时接收当前节点的回调。</param>
        public void AddListener(Action<RedDotDataNode> callback)
        {
            if (callback == null || m_listeners.Contains(callback))
            {
                return;
            }

            m_listeners.Add(callback);
        }

        /// <summary>
        /// 反注册一个已绑定的红点变更回调。
        /// </summary>
        /// <param name="callback">要移除的回调。</param>
        public void RemoveListener(Action<RedDotDataNode> callback)
        {
            if (callback == null)
            {
                return;
            }

            m_listeners.Remove(callback);
        }

        /// <summary>
        /// 幂等设置当前节点自身红点数量，并将实际差值沿父链向上增量传播至根节点。
        /// </summary>
        /// <param name="count">目标自身红点数（小于 0 时自动钳制为 0）。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool SetCurrentCount(int count)
        {
            int clamped = count < 0 ? 0 : count;
            int delta = clamped - m_currentCount;
            if (delta == 0)
            {
                return false;
            }

            m_currentCount = clamped;
            PropagateDeltaUpward(delta);
            return true;
        }

        /// <summary>
        /// 自底向上重新汇总当前节点及全部子树的红点总数，并通知所有已注册回调。
        /// </summary>
        /// <returns>重新汇总后的当前节点总红点数。</returns>
        public int RecalculateSubtree()
        {
            int sum = m_currentCount;
            foreach (RedDotDataNode child in m_children.Values)
            {
                if (child != null)
                {
                    sum += child.RecalculateSubtree();
                }
            }

            m_allCount = sum;
            NotifyListeners();
            return m_allCount;
        }

        /// <summary>
        /// 将当前节点与全部子节点的红点数量清零（保留已注册的 UI 监听者并触发刷新）。
        /// </summary>
        public void ResetCountsRecursive()
        {
            bool changed = m_currentCount != 0 || m_allCount != 0;
            m_currentCount = 0;
            m_allCount = 0;

            foreach (RedDotDataNode child in m_children.Values)
            {
                child?.ResetCountsRecursive();
            }

            if (changed)
            {
                NotifyListeners();
            }
        }

        /// <summary>
        /// 向当前节点的全部监听者派发一次状态通知。
        /// </summary>
        public void NotifyListeners()
        {
            if (m_listeners.Count == 0)
            {
                return;
            }

            // 复制回调快照，避免某个 UI 在回调内反注册监听时破坏遍历。
            m_invokeBuffer.Clear();
            for (int index = 0; index < m_listeners.Count; index++)
            {
                m_invokeBuffer.Add(m_listeners[index]);
            }

            for (int index = 0; index < m_invokeBuffer.Count; index++)
            {
                Action<RedDotDataNode> listener = m_invokeBuffer[index];
                if (listener == null)
                {
                    continue;
                }

                try
                {
                    listener.Invoke(this);
                }
                catch (Exception exception)
                {
                    AlloyDebug.Error($"[RedDot] 节点 '{m_path}' 回调执行异常：{exception}");
                }
            }

            m_invokeBuffer.Clear();
        }

        /// <summary>
        /// 递归释放全部子节点并清空回调列表。
        /// </summary>
        public void Dispose()
        {
            foreach (RedDotDataNode child in m_children.Values)
            {
                child?.Dispose();
            }

            m_children.Clear();
            m_listeners.Clear();
            m_invokeBuffer.Clear();
            m_currentCount = 0;
            m_allCount = 0;
        }

        private void PropagateDeltaUpward(int delta)
        {
            RedDotDataNode cursor = this;
            while (cursor != null)
            {
                int updated = cursor.m_allCount + delta;
                cursor.m_allCount = updated < 0 ? 0 : updated;
                cursor.NotifyListeners();
                cursor = cursor.m_parent;
            }
        }
    }
}
