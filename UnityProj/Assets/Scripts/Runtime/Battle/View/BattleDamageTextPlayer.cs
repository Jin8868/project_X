using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗伤害与治疗飘字视觉分类枚举。
    /// </summary>
    public enum EDamagePopupType
    {
        /// <summary>普通伤害（白字）。</summary>
        Normal = 0,

        /// <summary>中等伤害（玩具暖黄字）。</summary>
        Medium = 1,

        /// <summary>暴击伤害（高饱和红字 + 爆发突出动效）。</summary>
        Crit = 2,

        /// <summary>治疗回血（翡翠绿字 + 加号前缀）。</summary>
        Heal = 3,

        /// <summary>己方城墙受击（朱红警告字 + 减号前缀）。</summary>
        PlayerHurt = 4,
    }

    /// <summary>
    /// 玩具房画风战斗飘字播放器：复用项目 TMP 字体与厚重深棕描边材质，区分普通白字、中等黄字、暴击红字与治疗绿字。
    /// </summary>
    public sealed class BattleDamageTextPlayer : IDisposable
    {
        private const string FONTASSETLOCATION = "Fonts/AlibabaPuHuiTi-Medium SDF"; // 项目主 TMP 字体地址。
        private const string UNIFIEDMATERIALLOCATION = "Materials/TMP/TMP_Font"; // 全项目统一顶点描边 TMP 材质地址。
        private const int NORMALSORTINGORDER = 25; // 普通/中等/治疗飘字的世界渲染层级。
        private const int CRITSORTINGORDER = 28; // 暴击红字置顶渲染层级，防止被普通白字遮挡。
        private const float CRITSHAKEDURATION = 0.14f; // 暴击命中初始微震持续秒数。
        private const float CRITSHAKEAMPLITUDE = 0.085f; // 暴击命中初始微震世界幅度。
        private const float NORMALOUTLINEWIDTH = 0.19f; // 常规飘字顶点内描边粗细。
        private const float CRITOUTLINEWIDTH = 0.22f; // 暴击红字加强版顶点内描边粗细。
        private const double THOUSANDUNIT = 1000.0; // 千级缩写阈值。
        private const double MILLIONUNIT = 1000000.0; // 百万级缩写阈值。
        private const double BILLIONUNIT = 1000000000.0; // 十亿级缩写阈值。
        private const double COMPACTDECIMALTHRESHOLD = 100.0; // 达到 100K/100M/100B 时省略小数以保持紧凑。

        private static readonly Color m_outlineColor = new Color(0.135f, 0.063f, 0.052f, 1f); // 玩具风深棕描边色。
        private static readonly Vector4 m_normalOutlineUv3 =
            PackInnerOutlineData(m_outlineColor, NORMALOUTLINEWIDTH); // 常规飘字打包后的 UV3 描边向量。
        private static readonly Vector4 m_critOutlineUv3 =
            PackInnerOutlineData(m_outlineColor, CRITOUTLINEWIDTH); // 暴击飘字打包后的 UV3 描边向量。

        private static readonly Color m_normalTopColor = new Color(1f, 1f, 1f, 1f); // 普通白字顶部纯白。
        private static readonly Color m_normalBottomColor = new Color(0.89f, 0.93f, 0.97f, 1f); // 普通白字底部柔和浅白。
        private static readonly Color m_mediumTopColor = new Color(1f, 0.97f, 0.80f, 1f); // 中等黄字顶部奶油白金。
        private static readonly Color m_mediumBottomColor = new Color(1f, 0.68f, 0.16f, 1f); // 中等黄字底部玩具琥珀金。
        private static readonly Color m_critTopColor = new Color(1f, 0.88f, 0.78f, 1f); // 暴击红字顶部亮橘白高光。
        private static readonly Color m_critBottomColor = new Color(1f, 0.10f, 0.14f, 1f); // 暴击红字底部高饱和艳红。
        private static readonly Color m_healTopColor = new Color(0.86f, 1f, 0.83f, 1f); // 治疗绿字顶部嫩薄荷白绿。
        private static readonly Color m_healBottomColor = new Color(0.14f, 0.88f, 0.35f, 1f); // 治疗绿字底部玩具翡翠绿。
        private static readonly Color m_playerHitTopColor = new Color(1f, 0.84f, 0.80f, 1f); // 城墙受击顶部浅珊瑚粉。
        private static readonly Color m_playerHitBottomColor = new Color(1f, 0.21f, 0.18f, 1f); // 城墙受击底部玩具朱红。

        private readonly Transform m_root; // 飘字对象挂载父节点。
        private readonly List<FloatingTextItem> m_activeItems =
            new List<FloatingTextItem>(); // 当前正在播放中的飘字列表。
        private readonly Stack<FloatingTextItem> m_idlePool =
            new Stack<FloatingTextItem>(); // 可复用的闲置飘字对象池。
        private readonly Dictionary<TextMeshPro, FloatingTextItem> m_labelLookup =
            new Dictionary<TextMeshPro, FloatingTextItem>(); // 按 TMP 组件反查飘字条目的字典（供 UV3 回调使用）。
        private readonly List<Vector4> m_uv3Buffer = new List<Vector4>(64); // 复用 UV3 顶点描边写入缓冲（零 GC）。
        private readonly CancellationTokenSource m_disposeCancellation =
            new CancellationTokenSource(); // 异步资源加载取消源。

        private IAssetHandle<TMP_FontAsset> m_fontHandle; // 字体资产句柄。
        private IAssetHandle<Material> m_outlineMaterialHandle; // 玩具描边材质句柄。
        private TMP_FontAsset m_fontAsset; // 已加载的 TMP 字体。
        private Material m_outlineMaterial; // 已加载的玩具描边共享材质。
        private int m_spawnSequence; // 递增序号，用于错开连续命中的横向抖动与倾角。
        private bool m_isDisposed; // 是否已销毁释放。

        /// <summary>
        /// 构造玩具房风格伤害飘字播放器，并异步预加载项目字体与粗描边材质。
        /// </summary>
        /// <param name="parent">飘字挂点父节点。</param>
        public BattleDamageTextPlayer(Transform parent)
        {
            GameObject container = new GameObject("DamageTextRoot");
            if (parent != null)
            {
                container.transform.SetParent(parent, false);
            }

            m_root = container.transform;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(HandleTextChanged);
            LoadStyleAssetsAsync().Forget();
        }

        /// <summary>
        /// 在目标世界坐标弹出一条分类伤害或治疗飘字。
        /// </summary>
        /// <param name="worldPosition">弹出世界坐标。</param>
        /// <param name="amount">最终结算的伤害或治疗数值。</param>
        /// <param name="popupType">飘字分类（普通白字/中等黄字/暴击红字/治疗绿字/城墙受击）。</param>
        public void ShowPopup(Vector3 worldPosition, float amount, EDamagePopupType popupType)
        {
            if (m_isDisposed || m_root == null || amount <= 0f)
            {
                return;
            }

            string formattedAmount = FormatDamageAmount(amount);
            int sequence = m_spawnSequence++;
            FloatingTextItem item = AcquireItem();

            ConfigureItemStyle(item, worldPosition, formattedAmount, popupType, sequence);
            ApplyFontStyle(item.Label);
            ApplyGradientAlpha(item.Label, item.TopColor, item.BottomColor, 1f);

            item.Transform.position = item.StartPosition;
            item.Transform.localRotation = Quaternion.Euler(0f, 0f, item.TiltDegrees);
            float initialScale = EvaluateScaleCurve(popupType, 0f);
            item.Transform.localScale = Vector3.one * (item.BaseScale * initialScale);
            item.Root.SetActive(true);
            item.Label.ForceMeshUpdate(true);
            m_activeItems.Add(item);
        }

        /// <summary>
        /// 将战斗伤害或治疗数值格式化为紧凑字符串（支持 K、M、B 缩写以适配后期巨额血量）。
        /// </summary>
        /// <param name="amount">待格式化的数值。</param>
        /// <returns>格式化后的紧凑文本（如 980、1.5K、120K、2.4M、1.1B）。</returns>
        public static string FormatDamageAmount(double amount)
        {
            if (double.IsNaN(amount) || double.IsInfinity(amount) || amount <= 0.0)
            {
                return "0";
            }

            double roundedValue = Math.Max(1.0, Math.Round(amount));
            if (roundedValue < THOUSANDUNIT)
            {
                return roundedValue.ToString("0", CultureInfo.InvariantCulture);
            }

            if (roundedValue < MILLIONUNIT)
            {
                double thousands = roundedValue / THOUSANDUNIT;
                if (thousands >= 999.95)
                {
                    return "1M";
                }

                return FormatWithSuffix(thousands, "K");
            }

            if (roundedValue < BILLIONUNIT)
            {
                double millions = roundedValue / MILLIONUNIT;
                if (millions >= 999.95)
                {
                    return "1B";
                }

                return FormatWithSuffix(millions, "M");
            }

            double billions = roundedValue / BILLIONUNIT;
            return FormatWithSuffix(billions, "B");
        }

        /// <summary>
        /// 每帧推进全部活跃飘字的弹跳缩放、弧线上浮、暴击微震与淡出回收。
        /// </summary>
        /// <param name="scaledDeltaTime">受战斗时间源缩放后的帧间隔（秒）。</param>
        public void Tick(float scaledDeltaTime)
        {
            if (m_isDisposed || scaledDeltaTime <= 0f || m_activeItems.Count == 0)
            {
                return;
            }

            for (int index = m_activeItems.Count - 1; index >= 0; index--)
            {
                FloatingTextItem item = m_activeItems[index];
                item.Elapsed += scaledDeltaTime;
                float progress = item.Elapsed / item.Duration;
                if (progress >= 1f)
                {
                    m_activeItems.RemoveAt(index);
                    RecycleItem(item);
                    continue;
                }

                float scaleFactor = EvaluateScaleCurve(item.PopupType, progress);
                float easeOutY = 1f - (1f - progress) * (1f - progress);
                float posX = item.StartPosition.x + item.HorizontalDrift * easeOutY;
                float posY = item.StartPosition.y + item.RiseHeight * easeOutY;
                float posZ = item.StartPosition.z;

                // 暴击命中前 0.16 秒叠加高频衰减微震，让红字暴击具备强烈打击爆发感。
                if (item.PopupType == EDamagePopupType.Crit && item.Elapsed < CRITSHAKEDURATION)
                {
                    float decay = 1f - item.Elapsed / CRITSHAKEDURATION;
                    float phase = item.Elapsed * 95f + item.ShakePhase;
                    posX += Mathf.Sin(phase) * CRITSHAKEAMPLITUDE * decay;
                    posY += Mathf.Cos(phase * 1.3f) * (CRITSHAKEAMPLITUDE * 0.55f) * decay;
                }

                item.Transform.position = new Vector3(posX, posY, posZ);
                item.Transform.localScale = Vector3.one * (item.BaseScale * scaleFactor);

                float fadeStart = item.PopupType == EDamagePopupType.Crit ? 0.72f : 0.65f;
                float alpha = progress < fadeStart
                    ? 1f
                    : Mathf.Clamp01(1f - (progress - fadeStart) / (1f - fadeStart));
                ApplyGradientAlpha(item.Label, item.TopColor, item.BottomColor, alpha);
            }
        }

        /// <summary>
        /// 立即回收全部尚未播完的活跃伤害与治疗飘字归还对象池（供波次清空清场使用）。
        /// </summary>
        public void ClearActivePopups()
        {
            if (m_isDisposed || m_activeItems.Count == 0)
            {
                return;
            }

            for (int index = m_activeItems.Count - 1; index >= 0; index--)
            {
                FloatingTextItem item = m_activeItems[index];
                m_activeItems.RemoveAt(index);
                RecycleItem(item);
            }
        }

        /// <summary>
        /// 清理全部飘字对象并释放已加载的字体与描边材质句柄。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(HandleTextChanged);
            if (!m_disposeCancellation.IsCancellationRequested)
            {
                m_disposeCancellation.Cancel();
            }

            m_disposeCancellation.Dispose();
            m_activeItems.Clear();
            m_idlePool.Clear();
            m_labelLookup.Clear();
            m_uv3Buffer.Clear();

            if (m_root != null)
            {
                UnityEngine.Object.Destroy(m_root.gameObject);
            }

            m_outlineMaterialHandle?.Dispose();
            m_outlineMaterialHandle = null;
            m_outlineMaterial = null;

            m_fontHandle?.Dispose();
            m_fontHandle = null;
            m_fontAsset = null;
        }

        private async UniTaskVoid LoadStyleAssetsAsync()
        {
            if (!ResourceManager.Instance.IsReady)
            {
                return;
            }

            CancellationToken token = m_disposeCancellation.Token;
            try
            {
                IAssetHandle<TMP_FontAsset> fontHandle =
                    await ResourceManager.Instance.LoadAssetAsync<TMP_FontAsset>(
                        FONTASSETLOCATION,
                        cancellationToken: token);
                if (m_isDisposed || token.IsCancellationRequested)
                {
                    fontHandle.Dispose();
                    return;
                }

                m_fontHandle = fontHandle;
                m_fontAsset = fontHandle.Asset;

                IAssetHandle<Material> matHandle =
                    await ResourceManager.Instance.LoadAssetAsync<Material>(
                        UNIFIEDMATERIALLOCATION,
                        cancellationToken: token);
                if (m_isDisposed || token.IsCancellationRequested)
                {
                    matHandle.Dispose();
                    return;
                }

                m_outlineMaterialHandle = matHandle;
                m_outlineMaterial = matHandle.Asset;

                // 字体与统一材质就绪后，刷新已创建的活跃飘字样式并重绘顶点 UV3 描边。
                for (int index = 0; index < m_activeItems.Count; index++)
                {
                    FloatingTextItem activeItem = m_activeItems[index];
                    ApplyFontStyle(activeItem.Label);
                    activeItem.Label.ForceMeshUpdate(true);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[DamageText] 加载玩具风字体或描边材质失败，使用默认 TMP 样式：{exception.Message}");
            }
        }

        private FloatingTextItem AcquireItem()
        {
            if (m_idlePool.Count > 0)
            {
                return m_idlePool.Pop();
            }

            GameObject go = new GameObject("DamageText");
            go.transform.SetParent(m_root, false);
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            label.fontSize = 3.5f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.enableVertexGradient = true;
            label.richText = false;
            label.sortingOrder = NORMALSORTINGORDER;
            ApplyFontStyle(label);

            FloatingTextItem created = new FloatingTextItem
            {
                Root = go,
                Transform = go.transform,
                Label = label,
                OutlineUv3 = m_normalOutlineUv3,
            };
            m_labelLookup[label] = created;
            return created;
        }

        private void HandleTextChanged(UnityEngine.Object changedObject)
        {
            TextMeshPro label = changedObject as TextMeshPro;
            if (label == null || m_isDisposed)
            {
                return;
            }

            FloatingTextItem item;
            if (!m_labelLookup.TryGetValue(label, out item))
            {
                return;
            }

            TMP_TextInfo textInfo = label.textInfo;
            if (textInfo == null || textInfo.meshInfo == null || textInfo.characterCount == 0)
            {
                return;
            }

            // 按 TMP_SDF_VertexOutline 协议将深棕描边数据写入 UV3，使飘字与全项目 UI 共用同一个 TMP_Font.mat。
            for (int materialIndex = 0; materialIndex < textInfo.materialCount; materialIndex++)
            {
                TMP_MeshInfo meshInfo = textInfo.meshInfo[materialIndex];
                Mesh mesh = meshInfo.mesh;
                if (mesh == null || mesh.vertexCount == 0)
                {
                    continue;
                }

                FillUv3Channel(mesh.vertexCount, item.OutlineUv3);
                mesh.SetUVs(2, m_uv3Buffer);
                label.UpdateGeometry(mesh, materialIndex);
            }
        }

        private void FillUv3Channel(int vertexCount, Vector4 effectData)
        {
            m_uv3Buffer.Clear();
            if (m_uv3Buffer.Capacity < vertexCount)
            {
                m_uv3Buffer.Capacity = vertexCount;
            }

            for (int index = 0; index < vertexCount; index++)
            {
                m_uv3Buffer.Add(effectData);
            }
        }

        private void RecycleItem(FloatingTextItem item)
        {
            if (item == null || item.Root == null)
            {
                return;
            }

            item.Root.SetActive(false);
            m_idlePool.Push(item);
        }

        private void ApplyFontStyle(TextMeshPro label)
        {
            if (label == null)
            {
                return;
            }

            if (m_fontAsset != null && label.font != m_fontAsset)
            {
                label.font = m_fontAsset;
            }

            if (m_outlineMaterial != null && label.fontSharedMaterial != m_outlineMaterial)
            {
                label.fontSharedMaterial = m_outlineMaterial;
            }
        }

        private static string FormatWithSuffix(double scaledValue, string suffix)
        {
            string format = scaledValue >= COMPACTDECIMALTHRESHOLD ? "0" : "0.#";
            return $"{scaledValue.ToString(format, CultureInfo.InvariantCulture)}{suffix}";
        }

        private static void ConfigureItemStyle(
            FloatingTextItem item,
            Vector3 worldPosition,
            string formattedAmount,
            EDamagePopupType popupType,
            int sequence)
        {
            float laneSpread = ((sequence % 5) - 2) * 0.22f;
            float tiltDegrees = ((sequence % 3) - 1) * 4.0f;

            item.PopupType = popupType;
            item.OutlineUv3 = popupType == EDamagePopupType.Crit ? m_critOutlineUv3 : m_normalOutlineUv3;
            item.Elapsed = 0f;
            item.ShakePhase = (sequence % 7) * 1.13f;

            switch (popupType)
            {
                case EDamagePopupType.Crit:
                    item.StartPosition = worldPosition + new Vector3(laneSpread * 0.6f, 0.26f, -0.05f);
                    item.HorizontalDrift = laneSpread * 0.50f;
                    item.TiltDegrees = (sequence % 2 == 0 ? 1f : -1f) * 5.0f;
                    item.BaseScale = 1.32f;
                    item.RiseHeight = 1.48f;
                    item.Duration = 0.88f;
                    item.TopColor = m_critTopColor;
                    item.BottomColor = m_critBottomColor;
                    item.Label.fontSize = 6.2f;
                    item.Label.sortingOrder = CRITSORTINGORDER;
                    item.Label.text = $"{formattedAmount}!";
                    break;

                case EDamagePopupType.Medium:
                    item.StartPosition = worldPosition + new Vector3(laneSpread, 0.12f, 0f);
                    item.HorizontalDrift = laneSpread * 0.78f;
                    item.TiltDegrees = tiltDegrees;
                    item.BaseScale = 1.12f;
                    item.RiseHeight = 1.22f;
                    item.Duration = 0.74f;
                    item.TopColor = m_mediumTopColor;
                    item.BottomColor = m_mediumBottomColor;
                    item.Label.fontSize = 5.3f;
                    item.Label.sortingOrder = NORMALSORTINGORDER + 1;
                    item.Label.text = formattedAmount;
                    break;

                case EDamagePopupType.Heal:
                    item.StartPosition = worldPosition + new Vector3(laneSpread * 0.35f, 0.14f, 0f);
                    item.HorizontalDrift = 0f;
                    item.TiltDegrees = 0f;
                    item.BaseScale = 1.05f;
                    item.RiseHeight = 1.24f;
                    item.Duration = 0.80f;
                    item.TopColor = m_healTopColor;
                    item.BottomColor = m_healBottomColor;
                    item.Label.fontSize = 4.8f;
                    item.Label.sortingOrder = NORMALSORTINGORDER + 1;
                    item.Label.text = $"+{formattedAmount}";
                    break;

                case EDamagePopupType.PlayerHurt:
                    item.StartPosition = worldPosition + new Vector3(laneSpread * 0.75f, 0f, 0f);
                    item.HorizontalDrift = laneSpread * 0.55f;
                    item.TiltDegrees = tiltDegrees * 0.55f;
                    item.BaseScale = 1.10f;
                    item.RiseHeight = 1.12f;
                    item.Duration = 0.74f;
                    item.TopColor = m_playerHitTopColor;
                    item.BottomColor = m_playerHitBottomColor;
                    item.Label.fontSize = 5.0f;
                    item.Label.sortingOrder = NORMALSORTINGORDER + 1;
                    item.Label.text = $"-{formattedAmount}";
                    break;

                default:
                    item.StartPosition = worldPosition + new Vector3(laneSpread, 0.04f, 0f);
                    item.HorizontalDrift = laneSpread * 0.82f;
                    item.TiltDegrees = tiltDegrees;
                    item.BaseScale = 1.02f;
                    item.RiseHeight = 1.08f;
                    item.Duration = 0.64f;
                    item.TopColor = m_normalTopColor;
                    item.BottomColor = m_normalBottomColor;
                    item.Label.fontSize = 4.8f;
                    item.Label.sortingOrder = NORMALSORTINGORDER;
                    item.Label.text = formattedAmount;
                    break;
            }
        }

        private static void ApplyGradientAlpha(
            TextMeshPro label,
            Color topColor,
            Color bottomColor,
            float alpha)
        {
            Color top = new Color(topColor.r, topColor.g, topColor.b, alpha);
            Color bottom = new Color(bottomColor.r, bottomColor.g, bottomColor.b, alpha);
            label.color = new Color(1f, 1f, 1f, alpha);
            label.colorGradient = new VertexGradient(top, top, bottom, bottom);
        }

        private static Vector4 PackInnerOutlineData(Color color, float width)
        {
            // 与 TMPVertexOutlineUGUI.PackOutlineData 保持完全一致：
            // x/y=描边 R/G，z=高8位B+低8位粗细，w=1.0（Outline 模式 + Inner 内描边方向）。
            int highByte = Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f);
            int lowByte = Mathf.RoundToInt(Mathf.Clamp01(width) * 255f);
            float packedBlueAndWidth = ((highByte << 8) | lowByte) / 65535f;
            return new Vector4(color.r, color.g, packedBlueAndWidth, 1.0f);
        }

        private static float EvaluateScaleCurve(EDamagePopupType popupType, float progress)
        {
            if (popupType == EDamagePopupType.Crit)
            {
                // 暴击红字专属二段爆发弹跳：紧凑过冲 -> 回弹 -> 微弹 -> 饱满悬停 -> 淡出微缩。
                if (progress < 0.12f)
                {
                    float t = progress / 0.12f;
                    return Mathf.Lerp(0.38f, 1.42f, 1f - (1f - t) * (1f - t));
                }

                if (progress < 0.25f)
                {
                    float t = (progress - 0.12f) / 0.13f;
                    return Mathf.Lerp(1.42f, 1.00f, t);
                }

                if (progress < 0.36f)
                {
                    float t = (progress - 0.25f) / 0.11f;
                    return Mathf.Lerp(1.00f, 1.10f, Mathf.Sin(t * Mathf.PI));
                }

                if (progress > 0.74f)
                {
                    float t = (progress - 0.74f) / 0.26f;
                    return Mathf.Lerp(1.04f, 0.88f, t);
                }

                return 1.04f;
            }

            if (popupType == EDamagePopupType.Heal)
            {
                // 治疗绿字：柔和轻盈弹起，视觉更舒缓治愈。
                if (progress < 0.20f)
                {
                    float t = progress / 0.20f;
                    return Mathf.Lerp(0.60f, 1.12f, 1f - (1f - t) * (1f - t));
                }

                if (progress < 0.36f)
                {
                    float t = (progress - 0.20f) / 0.16f;
                    return Mathf.Lerp(1.12f, 1.0f, t);
                }

                return 1.0f;
            }

            float overshoot = popupType == EDamagePopupType.Medium ? 1.32f : 1.18f;
            if (progress < 0.16f)
            {
                float t = progress / 0.16f;
                return Mathf.Lerp(0.46f, overshoot, 1f - (1f - t) * (1f - t));
            }

            if (progress < 0.32f)
            {
                float t = (progress - 0.16f) / 0.16f;
                return Mathf.Lerp(overshoot, 1.0f, t);
            }

            if (progress > 0.70f)
            {
                float t = (progress - 0.70f) / 0.30f;
                return Mathf.Lerp(1.0f, 0.86f, t);
            }

            return 1.0f;
        }

        private sealed class FloatingTextItem
        {
            /// <summary>飘字根节点。</summary>
            public GameObject Root;

            /// <summary>飘字世界变换。</summary>
            public Transform Transform;

            /// <summary>世界空间 TMP 文本组件。</summary>
            public TextMeshPro Label;

            /// <summary>飘字视觉分类。</summary>
            public EDamagePopupType PopupType;

            /// <summary>打包后的 UV3 顶点描边参数向量。</summary>
            public Vector4 OutlineUv3;

            /// <summary>弹出起始世界坐标。</summary>
            public Vector3 StartPosition;

            /// <summary>飞行期间的轻微横向散开位移。</summary>
            public float HorizontalDrift;

            /// <summary>整体倾斜角度（度）。</summary>
            public float TiltDegrees;

            /// <summary>暴击震颤相位。</summary>
            public float ShakePhase;

            /// <summary>稳定态基准缩放倍率。</summary>
            public float BaseScale;

            /// <summary>向上弹升总世界高度。</summary>
            public float RiseHeight;

            /// <summary>已播放秒数。</summary>
            public float Elapsed;

            /// <summary>本条飘字总持续秒数。</summary>
            public float Duration;

            /// <summary>顶点渐变顶部颜色。</summary>
            public Color TopColor;

            /// <summary>顶点渐变底部颜色。</summary>
            public Color BottomColor;
        }
    }
}
