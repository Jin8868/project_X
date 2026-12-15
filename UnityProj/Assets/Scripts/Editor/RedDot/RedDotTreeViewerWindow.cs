using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.RedDot.Editor
{
    /// <summary>
    /// 运行时红点前缀树可视化调试窗口：支持缩放平移树状图、路径筛选、实时加减调试与场景 RedDotViewNode 定位。
    /// </summary>
    public sealed class RedDotTreeViewerWindow : EditorWindow
    {
        private const float NODEWIDTH = 196f; // 树节点默认绘制宽度。
        private const float NODEHEIGHT = 78f; // 树节点默认绘制高度。
        private const float LEVELGAP = 62f; // 父子层级纵向间距。
        private const float ROWGAP = 28f; // 同层节点横向间距。
        private const float CANVASPADDING = 18f; // 画布四周留白。
        private const float MINZOOM = 0.45f; // 最小缩放倍率。
        private const float MAXZOOM = 2.2f; // 最大缩放倍率。
        private const float MINNODEDRAWWIDTH = 176f; // 缩放后节点最小宽度。
        private const float MINNODEDRAWHEIGHT = 72f; // 缩放后节点最小高度。

        private readonly HashSet<RedDotDataNode> m_expandedNodes =
            new HashSet<RedDotDataNode>(); // 当前展开的树节点集合。
        private readonly List<TreeRow> m_visibleRows =
            new List<TreeRow>(); // 经折叠与筛选后当前可见的节点列表。

        private Vector2 m_treeScroll; // 树状画布滚动偏移。
        private Vector2 m_viewNodeScroll; // 右侧绑定列表滚动偏移。
        private Vector2 m_lastDragPosition; // 上一帧拖拽鼠标位置。
        private bool m_autoRefresh = true; // 运行期是否自动刷新窗口。
        private bool m_isDraggingCanvas; // 当前是否正拖动画布。
        private float m_zoom = 1f; // 当前画布缩放倍率。
        private string m_filter = string.Empty; // 路径关键字过滤文本。
        private RedDotDataNode m_selectedNode; // 当前选中的红点数据节点。
        private string m_selectedDisplayPath = string.Empty; // 选中节点的完整展示路径（含 ROOT）。
        private GUIStyle m_nodeTitleStyle; // 节点标题样式。
        private GUIStyle m_nodePathStyle; // 节点路径样式。
        private GUIStyle m_nodeCountStyle; // 节点红点数字样式。
        private GUIStyle m_nodeMetaStyle; // 节点底部元信息样式。
        private GUIStyle m_wrappedPathStyle; // 右侧可换行路径样式。

        /// <summary>
        /// 打开红点前缀树调试器窗口。
        /// </summary>
        [MenuItem("★AlloyFramework★/红点/红点树调试器", false, 200)]
        public static void Open()
        {
            GetWindow<RedDotTreeViewerWindow>("红点树调试器");
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorApplication.update += HandleEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.update -= HandleEditorUpdate;
        }

        private void OnGUI()
        {
            DrawToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawTreePanel();
                if (m_selectedNode != null)
                {
                    DrawSelectedNodePanel();
                }
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("刷新整树", EditorStyles.toolbarButton, GUILayout.Width(68f)))
                {
                    GameRedDot.Instance.RefreshAll();
                    Repaint();
                }

                if (GUILayout.Button("全部展开", EditorStyles.toolbarButton, GUILayout.Width(68f)))
                {
                    ExpandAll();
                }

                if (GUILayout.Button("全部折叠", EditorStyles.toolbarButton, GUILayout.Width(68f)))
                {
                    m_expandedNodes.Clear();
                }

                GUILayout.Space(8f);
                m_autoRefresh = GUILayout.Toggle(
                    m_autoRefresh,
                    "自动刷新",
                    EditorStyles.toolbarButton,
                    GUILayout.Width(64f));

                if (GUILayout.Button("重置视图", EditorStyles.toolbarButton, GUILayout.Width(68f)))
                {
                    m_treeScroll = Vector2.zero;
                    m_zoom = 1f;
                }

                GUILayout.Label(
                    "缩放 " + Mathf.RoundToInt(m_zoom * 100f) + "%",
                    EditorStyles.miniLabel,
                    GUILayout.Width(64f));
                GUILayout.Space(8f);
                GUILayout.Label("筛选", GUILayout.Width(32f));
                m_filter = GUILayout.TextField(m_filter, EditorStyles.toolbarTextField, GUILayout.MinWidth(120f));
                GUILayout.FlexibleSpace();
                GUILayout.Label(EditorApplication.isPlaying ? "运行中" : "编辑模式", EditorStyles.miniLabel);
            }
        }

        private void DrawTreePanel()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                EditorGUILayout.LabelField("运行时红点前缀树", EditorStyles.boldLabel);

                RedDotDataNode rootNode = GameRedDot.Instance.Tree.Root;
                if (rootNode == null)
                {
                    EditorGUILayout.HelpBox("未找到红点根节点，请进入 Play Mode 初始化业务红点树。", MessageType.Info);
                    return;
                }

                EnsureExpanded(rootNode);
                BuildVisibleRows(rootNode);

                m_treeScroll = EditorGUILayout.BeginScrollView(
                    m_treeScroll,
                    GUILayout.ExpandWidth(true),
                    GUILayout.ExpandHeight(true));
                DrawTreeGraph();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedNodePanel()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(308f)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("选中节点详情", EditorStyles.boldLabel);
                    if (GUILayout.Button("关闭", GUILayout.Width(52f)))
                    {
                        m_selectedNode = null;
                        m_selectedDisplayPath = string.Empty;
                        return;
                    }
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    string bindingPath = m_selectedNode.Path;
                    DrawCopyablePath(
                        "完整路径",
                        string.IsNullOrEmpty(m_selectedDisplayPath) ? "<Empty>" : m_selectedDisplayPath,
                        m_selectedDisplayPath);
                    DrawCopyablePath(
                        "业务绑定路径",
                        string.IsNullOrEmpty(bindingPath) ? "<Root>" : bindingPath,
                        bindingPath);
                    EditorGUILayout.LabelField("节点名称", m_selectedNode.Name);
                    EditorGUILayout.LabelField("自身红点数", m_selectedNode.CurrentCount.ToString());
                    EditorGUILayout.LabelField("汇总红点数", m_selectedNode.AllCount.ToString());
                    EditorGUILayout.LabelField("子节点数", m_selectedNode.Children.Count.ToString());
                    EditorGUILayout.LabelField(
                        "活跃视图数",
                        GameRedDot.Instance.ViewManager.GetViewCount(bindingPath).ToString());
                    EditorGUILayout.LabelField("监听者数", m_selectedNode.ListenerCount.ToString());

                    // 非根节点提供快捷加减与清零按钮，方便直接联调红点传播。
                    if (!string.IsNullOrEmpty(bindingPath))
                    {
                        EditorGUILayout.Space(4f);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("+1"))
                            {
                                GameRedDot.Instance.AddCount(bindingPath, 1);
                                Repaint();
                            }

                            if (GUILayout.Button("-1"))
                            {
                                GameRedDot.Instance.SubCount(bindingPath, 1);
                                Repaint();
                            }

                            if (GUILayout.Button("清零"))
                            {
                                GameRedDot.Instance.SetCount(bindingPath, 0);
                                Repaint();
                            }
                        }
                    }
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("场景 RedDotViewNode 绑定", EditorStyles.boldLabel);
                DrawSceneViewNodeBindings(m_selectedNode.Path);
            }
        }

        private void DrawSceneViewNodeBindings(string selectedBindingPath)
        {
            RedDotViewNode[] viewNodes = FindObjectsOfType<RedDotViewNode>(true);
            if (viewNodes.Length <= 0)
            {
                EditorGUILayout.HelpBox("当前场景中未挂载 RedDotViewNode 组件。", MessageType.Info);
                return;
            }

            m_viewNodeScroll = EditorGUILayout.BeginScrollView(m_viewNodeScroll);
            bool hasMatched = false;

            for (int index = 0; index < viewNodes.Length; index++)
            {
                RedDotViewNode viewNode = viewNodes[index];
                if (!string.Equals(viewNode.RedDotPath, selectedBindingPath, StringComparison.Ordinal))
                {
                    continue;
                }

                hasMatched = true;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.ObjectField(viewNode, typeof(RedDotViewNode), true);
                        }

                        if (GUILayout.Button("定位", GUILayout.Width(44f)))
                        {
                            EditorGUIUtility.PingObject(viewNode);
                            Selection.activeObject = viewNode;
                        }
                    }

                    DrawCopyablePath(
                        "绑定路径",
                        string.IsNullOrEmpty(viewNode.RedDotPath) ? "<Empty>" : viewNode.RedDotPath,
                        viewNode.RedDotPath);
                    EditorGUILayout.LabelField("节点激活", viewNode.gameObject.activeInHierarchy ? "True" : "False");
                }
            }

            if (!hasMatched)
            {
                EditorGUILayout.HelpBox(
                    "当前路径暂无对应的场景 RedDotViewNode（可能通过 GameRedDot.Instance.CreateRedDotView 代码挂载）。",
                    MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawTreeGraph()
        {
            if (m_visibleRows.Count <= 0)
            {
                EditorGUILayout.HelpBox("当前筛选条件下没有匹配的红点节点。", MessageType.Info);
                return;
            }

            int maxDepth = 0;
            Dictionary<int, int> levelCounts = new Dictionary<int, int>();
            for (int index = 0; index < m_visibleRows.Count; index++)
            {
                int depth = m_visibleRows[index].Depth;
                maxDepth = Mathf.Max(maxDepth, depth);
                if (!levelCounts.ContainsKey(depth))
                {
                    levelCounts[depth] = 0;
                }

                levelCounts[depth]++;
            }

            int maxLevelCount = 1;
            foreach (int count in levelCounts.Values)
            {
                maxLevelCount = Mathf.Max(maxLevelCount, count);
            }

            float scaledNodeWidth = Mathf.Max(MINNODEDRAWWIDTH, NODEWIDTH * m_zoom);
            float scaledNodeHeight = Mathf.Max(MINNODEDRAWHEIGHT, NODEHEIGHT * m_zoom);
            float scaledLevelGap = LEVELGAP * m_zoom;
            float scaledRowGap = ROWGAP * m_zoom;
            float scaledPadding = CANVASPADDING * m_zoom;

            float graphWidth = (scaledPadding * 2f) +
                (maxLevelCount * scaledNodeWidth) +
                (Mathf.Max(0, maxLevelCount - 1) * scaledRowGap);
            float graphHeight = (scaledPadding * 2f) +
                ((maxDepth + 1) * scaledNodeHeight) +
                (maxDepth * scaledLevelGap);
            float rightPanelWidth = m_selectedNode == null ? 0f : 320f;
            graphWidth = Mathf.Max(graphWidth, position.width - rightPanelWidth - 24f);
            graphHeight = Mathf.Max(graphHeight, position.height - 52f);

            Rect canvasRect = GUILayoutUtility.GetRect(graphWidth, graphHeight);
            HandleCanvasDrag(canvasRect);
            HandleCanvasZoom(canvasRect);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(canvasRect, new Color(0.12f, 0.12f, 0.12f, 1f));
            }

            Dictionary<RedDotDataNode, Rect> nodeRects = new Dictionary<RedDotDataNode, Rect>();
            Dictionary<int, int> levelIndices = new Dictionary<int, int>();
            for (int index = 0; index < m_visibleRows.Count; index++)
            {
                TreeRow row = m_visibleRows[index];
                int depth = row.Depth;
                if (!levelIndices.ContainsKey(depth))
                {
                    levelIndices[depth] = 0;
                }

                int indexInLevel = levelIndices[depth];
                levelIndices[depth]++;

                int countInLevel = levelCounts[depth];
                float levelWidth = (countInLevel * scaledNodeWidth) +
                    (Mathf.Max(0, countInLevel - 1) * scaledRowGap);
                float levelStartX = canvasRect.x + scaledPadding +
                    ((graphWidth - (scaledPadding * 2f) - levelWidth) * 0.5f);
                float x = levelStartX + (indexInLevel * (scaledNodeWidth + scaledRowGap));
                float y = canvasRect.y + scaledPadding + (depth * (scaledNodeHeight + scaledLevelGap));
                nodeRects[row.Node] = new Rect(x, y, scaledNodeWidth, scaledNodeHeight);
            }

            DrawTreeConnections(nodeRects);

            for (int index = 0; index < m_visibleRows.Count; index++)
            {
                TreeRow row = m_visibleRows[index];
                DrawNodeBox(row, nodeRects[row.Node]);
            }
        }

        private void DrawTreeConnections(Dictionary<RedDotDataNode, Rect> nodeRects)
        {
            Handles.BeginGUI();
            Color oldColor = Handles.color;
            Handles.color = new Color(0.55f, 0.55f, 0.55f, 1f);

            for (int index = 0; index < m_visibleRows.Count; index++)
            {
                TreeRow row = m_visibleRows[index];
                if (row.Parent == null || !nodeRects.ContainsKey(row.Parent))
                {
                    continue;
                }

                Rect parentRect = nodeRects[row.Parent];
                Rect childRect = nodeRects[row.Node];
                Vector3 start = new Vector3(parentRect.center.x, parentRect.yMax, 0f);
                Vector3 end = new Vector3(childRect.center.x, childRect.yMin, 0f);
                Vector3 startTangent = start + (Vector3.up * (LEVELGAP * m_zoom * 0.45f));
                Vector3 endTangent = end + (Vector3.down * (LEVELGAP * m_zoom * 0.45f));
                Handles.DrawBezier(start, end, startTangent, endTangent, Handles.color, null, 2f);
            }

            Handles.color = oldColor;
            Handles.EndGUI();
        }

        private void DrawNodeBox(TreeRow row, Rect rect)
        {
            EnsureStyles();

            bool hasChildren = row.Node.Children.Count > 0;
            bool hasRedDot = row.Node.AllCount > 0;
            bool isSelected = row.Node == m_selectedNode;
            int currentNum = row.Node.CurrentCount;
            int allNum = row.Node.AllCount;
            Rect foldoutRect = new Rect(rect.x + 5f, rect.y + 5f, 14f, 14f);

            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0 &&
                rect.Contains(Event.current.mousePosition) &&
                !foldoutRect.Contains(Event.current.mousePosition))
            {
                m_selectedNode = row.Node;
                m_selectedDisplayPath = row.Path;
                Event.current.Use();
            }

            if (Event.current.type == EventType.Repaint)
            {
                Color fillColor = hasRedDot
                    ? new Color(0.24f, 0.08f, 0.08f, 1f)
                    : new Color(0.17f, 0.18f, 0.19f, 1f);
                Color borderColor = isSelected
                    ? new Color(0.25f, 0.58f, 1f, 1f)
                    : hasRedDot
                        ? new Color(0.86f, 0.2f, 0.16f, 1f)
                        : new Color(0.35f, 0.36f, 0.38f, 1f);
                Color countFillColor = allNum > 0
                    ? new Color(0.9f, 0.08f, 0.06f, 1f)
                    : new Color(0.28f, 0.29f, 0.31f, 1f);

                EditorGUI.DrawRect(rect, borderColor);
                EditorGUI.DrawRect(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), fillColor);
                EditorGUI.DrawRect(new Rect(rect.x + rect.width - 55f, rect.y + 8f, 43f, 31f), countFillColor);
                EditorGUI.DrawRect(
                    new Rect(rect.x + 10f, rect.y + rect.height - 22f, rect.width - 20f, 1f),
                    new Color(1f, 1f, 1f, 0.12f));
            }

            if (hasChildren)
            {
                bool expanded = m_expandedNodes.Contains(row.Node);
                bool nextExpanded = EditorGUI.Foldout(foldoutRect, expanded, GUIContent.none);
                if (nextExpanded)
                {
                    m_expandedNodes.Add(row.Node);
                }
                else
                {
                    m_expandedNodes.Remove(row.Node);
                }
            }

            Rect titleRect = new Rect(rect.x + 22f, rect.y + 6f, rect.width - 82f, 18f);
            GUI.Label(titleRect, new GUIContent(row.DisplayName, row.Path), m_nodeTitleStyle);

            GUI.Label(
                new Rect(rect.x + rect.width - 55f, rect.y + 9f, 43f, 29f),
                allNum.ToString(),
                m_nodeCountStyle);

            Rect pathRect = new Rect(rect.x + 10f, rect.y + 28f, rect.width - 72f, 16f);
            GUI.Label(pathRect, new GUIContent(row.Path, row.Path), m_nodePathStyle);

            string dataText = string.Format(
                "Self {0}   Child {1}   Sub {2}",
                currentNum,
                row.Node.Children.Count,
                row.Node.ListenerCount);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 54f, rect.width - 20f, 16f), dataText, m_nodeMetaStyle);
        }

        private void DrawCopyablePath(string label, string displayValue, string copyValue)
        {
            EnsureStyles();

            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    displayValue,
                    m_wrappedPathStyle,
                    GUILayout.MinHeight(GetWrappedPathHeight(displayValue)));
                if (GUILayout.Button("复制", GUILayout.Width(48f), GUILayout.Height(20f)))
                {
                    EditorGUIUtility.systemCopyBuffer = copyValue ?? string.Empty;
                    ShowNotification(new GUIContent("已复制：" + label));
                }
            }
        }

        private void HandleCanvasDrag(Rect canvasRect)
        {
            Event current = Event.current;
            if (!canvasRect.Contains(current.mousePosition) && !m_isDraggingCanvas)
            {
                return;
            }

            if (current.type == EventType.MouseDown && current.button == 0)
            {
                m_isDraggingCanvas = true;
                m_lastDragPosition = current.mousePosition;
            }
            else if (current.type == EventType.MouseDrag && current.button == 0 && m_isDraggingCanvas)
            {
                Vector2 delta = current.mousePosition - m_lastDragPosition;
                m_treeScroll -= delta;
                m_treeScroll.x = Mathf.Max(0f, m_treeScroll.x);
                m_treeScroll.y = Mathf.Max(0f, m_treeScroll.y);
                m_lastDragPosition = current.mousePosition;
                current.Use();
                Repaint();
            }
            else if (current.type == EventType.MouseUp && current.button == 0)
            {
                m_isDraggingCanvas = false;
            }
        }

        private void HandleCanvasZoom(Rect canvasRect)
        {
            Event current = Event.current;
            if (current.type != EventType.ScrollWheel || !canvasRect.Contains(current.mousePosition))
            {
                return;
            }

            float oldZoom = m_zoom;
            float zoomDelta = -current.delta.y * 0.05f;
            m_zoom = Mathf.Clamp(m_zoom + zoomDelta, MINZOOM, MAXZOOM);
            if (!Mathf.Approximately(oldZoom, m_zoom))
            {
                Vector2 mouseCanvasPosition = current.mousePosition - canvasRect.position + m_treeScroll;
                float zoomRatio = m_zoom / oldZoom;
                m_treeScroll = (mouseCanvasPosition * zoomRatio) - (current.mousePosition - canvasRect.position);
                m_treeScroll.x = Mathf.Max(0f, m_treeScroll.x);
                m_treeScroll.y = Mathf.Max(0f, m_treeScroll.y);
            }

            current.Use();
            Repaint();
        }

        private float GetWrappedPathHeight(string value)
        {
            EnsureStyles();
            return Mathf.Max(28f, m_wrappedPathStyle.CalcHeight(new GUIContent(value), 220f));
        }

        private void EnsureStyles()
        {
            if (m_nodeTitleStyle != null)
            {
                return;
            }

            m_nodeTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = new Color(0.95f, 0.95f, 0.95f, 1f) },
                clipping = TextClipping.Clip,
            };

            m_nodePathStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.72f, 0.72f, 0.72f, 1f) },
                clipping = TextClipping.Clip,
            };

            m_nodeCountStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                normal = { textColor = Color.white },
            };

            m_nodeMetaStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.82f, 0.82f, 0.82f, 1f) },
                clipping = TextClipping.Clip,
            };

            m_wrappedPathStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                wordWrap = true,
                richText = false,
                normal = { textColor = new Color(0.84f, 0.84f, 0.84f, 1f) },
            };
        }

        private void BuildVisibleRows(RedDotDataNode rootNode)
        {
            m_visibleRows.Clear();
            AddVisibleRow(rootNode, null, 0, rootNode.Name);
        }

        private void AddVisibleRow(RedDotDataNode node, RedDotDataNode parent, int depth, string path)
        {
            if (MatchesFilter(path) || HasMatchedDescendant(node, path))
            {
                m_visibleRows.Add(new TreeRow(node, parent, depth, path));
            }

            if (!m_expandedNodes.Contains(node) && !HasActiveFilter())
            {
                return;
            }

            foreach (KeyValuePair<string, RedDotDataNode> child in node.Children)
            {
                if (child.Value == null)
                {
                    continue;
                }

                string childPath = string.IsNullOrEmpty(path)
                    ? child.Key
                    : path + RedDotTree.PATHSEPARATORSTRING + child.Key;
                AddVisibleRow(child.Value, node, depth + 1, childPath);
            }
        }

        private bool HasMatchedDescendant(RedDotDataNode node, string path)
        {
            if (!HasActiveFilter())
            {
                return false;
            }

            foreach (KeyValuePair<string, RedDotDataNode> child in node.Children)
            {
                if (child.Value == null)
                {
                    continue;
                }

                string childPath = string.IsNullOrEmpty(path)
                    ? child.Key
                    : path + RedDotTree.PATHSEPARATORSTRING + child.Key;
                if (MatchesFilter(childPath) || HasMatchedDescendant(child.Value, childPath))
                {
                    return true;
                }
            }

            return false;
        }

        private void ExpandAll()
        {
            RedDotDataNode rootNode = GameRedDot.Instance.Tree.Root;
            if (rootNode == null)
            {
                return;
            }

            AddNodeAndDescendants(rootNode);
        }

        private void AddNodeAndDescendants(RedDotDataNode node)
        {
            m_expandedNodes.Add(node);
            foreach (KeyValuePair<string, RedDotDataNode> child in node.Children)
            {
                if (child.Value != null)
                {
                    AddNodeAndDescendants(child.Value);
                }
            }
        }

        private void EnsureExpanded(RedDotDataNode node)
        {
            if (m_expandedNodes.Count <= 0)
            {
                m_expandedNodes.Add(node);
            }
        }

        private bool MatchesFilter(string value)
        {
            return !HasActiveFilter() ||
                (!string.IsNullOrEmpty(value) && value.IndexOf(m_filter, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private bool HasActiveFilter()
        {
            return !string.IsNullOrEmpty(m_filter.Trim());
        }

        private void HandleEditorUpdate()
        {
            if (m_autoRefresh && EditorApplication.isPlaying)
            {
                Repaint();
            }
        }

        private void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
            {
                m_expandedNodes.Clear();
                m_selectedNode = null;
                m_selectedDisplayPath = string.Empty;
            }
        }

        private readonly struct TreeRow
        {
            internal readonly RedDotDataNode Node; // 当前节点引用。
            internal readonly RedDotDataNode Parent; // 父节点引用。
            internal readonly int Depth; // 节点深度（根节点为 0）。
            internal readonly string Path; // 展示完整路径。
            internal readonly string DisplayName; // 卡片标题文本。

            internal TreeRow(RedDotDataNode node, RedDotDataNode parent, int depth, string path)
            {
                Node = node;
                Parent = parent;
                Depth = depth;
                Path = path;
                DisplayName = depth <= 0 ? path : node.Name;
            }
        }
    }
}
