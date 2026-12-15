using System;

namespace Game.RedDot
{
    /// <summary>
    /// 基于前缀树（Trie）的红点核心数据结构：支持按“|”分隔的路径高效汇总、多监听者订阅与 O(深度) 增量传播。
    /// </summary>
    public sealed class RedDotTree : IDisposable
    {
        /// <summary>
        /// 红点路径段分隔符字符。
        /// </summary>
        public const char PATHSEPARATOR = '|';

        /// <summary>
        /// 红点路径段分隔符字符串。
        /// </summary>
        public const string PATHSEPARATORSTRING = "|";

        /// <summary>
        /// 红点树虚拟根节点名称。
        /// </summary>
        public const string ROOTNAME = "ROOT";

        private RedDotDataNode m_rootNode; // 前缀树根节点。

        /// <summary>
        /// 构造一棵空的红点前缀树。
        /// </summary>
        public RedDotTree()
        {
            m_rootNode = new RedDotDataNode(ROOTNAME, string.Empty, null);
        }

        /// <summary>
        /// 获取红点树根节点（供编辑器树状调试器检查）。
        /// </summary>
        public RedDotDataNode Root => m_rootNode;

        /// <summary>
        /// 幂等设置指定路径节点自身的红点数量，并自动向祖先节点汇总传播。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="count">节点自身红点数量（小于 0 时按 0 处理）。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool SetCount(string path, int count)
        {
            RedDotDataNode node = EnsureNode(path);
            if (node == null)
            {
                return false;
            }

            return node.SetCurrentCount(count);
        }

        /// <summary>
        /// 在指定路径节点自身红点数基础上增加数量，并自动向祖先节点传播。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="delta">要增加的正数数量。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool AddCount(string path, int delta)
        {
            if (delta <= 0)
            {
                return false;
            }

            RedDotDataNode node = EnsureNode(path);
            if (node == null)
            {
                return false;
            }

            return node.SetCurrentCount(node.CurrentCount + delta);
        }

        /// <summary>
        /// 在指定路径节点自身红点数基础上减少数量，并将实际变化差值准确传播给祖先节点。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="delta">要减少的正数数量。</param>
        /// <returns>数量实际发生变化时返回 true。</returns>
        public bool SubCount(string path, int delta)
        {
            if (delta <= 0)
            {
                return false;
            }

            if (!TryGetNode(path, out RedDotDataNode node) || node == null)
            {
                return false;
            }

            int nextCount = node.CurrentCount - delta;
            return node.SetCurrentCount(nextCount < 0 ? 0 : nextCount);
        }

        /// <summary>
        /// 查询指定路径节点及其全部子节点的红点总数。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <returns>汇总后的红点总数；路径不存在时返回 0。</returns>
        public int GetCount(string path)
        {
            return TryGetNode(path, out RedDotDataNode node) && node != null ? node.AllCount : 0;
        }

        /// <summary>
        /// 查询指定路径节点自身的红点数量（不含子节点）。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <returns>节点自身红点数；路径不存在时返回 0。</returns>
        public int GetSelfCount(string path)
        {
            return TryGetNode(path, out RedDotDataNode node) && node != null ? node.CurrentCount : 0;
        }

        /// <summary>
        /// 查询指定路径是否存在任意红点（总数量大于 0）。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <returns>红点总数大于 0 时返回 true。</returns>
        public bool HasRedDot(string path)
        {
            return GetCount(path) > 0;
        }

        /// <summary>
        /// 尝试按路径查找已存在的红点节点。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="node">找到时输出节点实例。</param>
        /// <returns>节点存在时返回 true。</returns>
        public bool TryGetNode(string path, out RedDotDataNode node)
        {
            node = null;
            if (m_rootNode == null || string.IsNullOrEmpty(path))
            {
                return false;
            }

            RedDotDataNode cursor = m_rootNode;
            int start = 0;
            bool matchedAnySegment = false;

            while (start <= path.Length)
            {
                int sep = path.IndexOf(PATHSEPARATOR, start);
                int end = sep < 0 ? path.Length : sep;
                if (end > start)
                {
                    string segment = (start == 0 && end == path.Length)
                        ? path
                        : path.Substring(start, end - start);
                    if (!cursor.TryGetChild(segment, out cursor) || cursor == null)
                    {
                        return false;
                    }

                    matchedAnySegment = true;
                }

                if (sep < 0)
                {
                    break;
                }

                start = sep + 1;
            }

            if (!matchedAnySegment)
            {
                return false;
            }

            node = cursor;
            return true;
        }

        /// <summary>
        /// 订阅指定红点路径的变更通知（路径不存在时自动建树，默认立即回调一次当前状态）。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="callback">红点变更时触发的回调。</param>
        /// <param name="notifyImmediately">注册后是否立即使用当前节点状态回调一次。</param>
        public void AddListener(
            string path,
            Action<RedDotDataNode> callback,
            bool notifyImmediately = true)
        {
            if (callback == null)
            {
                return;
            }

            RedDotDataNode node = EnsureNode(path);
            if (node == null)
            {
                return;
            }

            node.AddListener(callback);
            if (notifyImmediately)
            {
                callback.Invoke(node);
            }
        }

        /// <summary>
        /// 取消订阅指定红点路径的变更通知。
        /// </summary>
        /// <param name="path">以“|”分隔的红点路径。</param>
        /// <param name="callback">之前注册的回调。</param>
        public void RemoveListener(string path, Action<RedDotDataNode> callback)
        {
            if (callback == null)
            {
                return;
            }

            if (TryGetNode(path, out RedDotDataNode node) && node != null)
            {
                node.RemoveListener(callback);
            }
        }

        /// <summary>
        /// 自底向上重新计算整棵前缀树的红点总数并刷新所有已绑定 UI。
        /// </summary>
        public void RefreshAll()
        {
            m_rootNode?.RecalculateSubtree();
        }

        /// <summary>
        /// 将整棵红点树的计数清零，但保留已绑定的 UI 监听者。
        /// </summary>
        public void ResetCounts()
        {
            m_rootNode?.ResetCountsRecursive();
        }

        /// <summary>
        /// 彻底释放整棵红点树并重建空根节点。
        /// </summary>
        public void Dispose()
        {
            if (m_rootNode != null)
            {
                m_rootNode.Dispose();
                m_rootNode = new RedDotDataNode(ROOTNAME, string.Empty, null);
            }
        }

        private RedDotDataNode EnsureNode(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (m_rootNode == null)
            {
                m_rootNode = new RedDotDataNode(ROOTNAME, string.Empty, null);
            }

            // 按“|”逐段向下建树，跳过空段且避免额外分配字符串数组。
            RedDotDataNode cursor = m_rootNode;
            int start = 0;
            bool createdAnySegment = false;

            while (start <= path.Length)
            {
                int sep = path.IndexOf(PATHSEPARATOR, start);
                int end = sep < 0 ? path.Length : sep;
                if (end > start)
                {
                    string segment = (start == 0 && end == path.Length)
                        ? path
                        : path.Substring(start, end - start);
                    cursor = cursor.GetOrCreateChild(segment);
                    createdAnySegment = true;
                }

                if (sep < 0)
                {
                    break;
                }

                start = sep + 1;
            }

            return createdAnySegment ? cursor : null;
        }
    }
}
