using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 默认受击视觉反馈实现：通过 Spine 骨架顶点染色实现短暂受击闪红，不中断移动动画且不克隆材质。
    /// </summary>
    public sealed class SpineHitFlashFeedback : IUnitHitFeedback
    {
        private const float NORMALFLASHDURATION = 0.13f; // 普通受击闪红持续秒数。
        private const float CRITFLASHDURATION = 0.17f; // 暴击受击闪红持续秒数。

        private static readonly Color m_normalFlashColor = new Color(1f, 0.34f, 0.30f, 1f); // 普通受击闪红染色。
        private static readonly Color m_critFlashColor = new Color(1f, 0.22f, 0.20f, 1f); // 暴击受击高亮深红染色。

        private readonly List<FlashEntry> m_activeFlashes = new List<FlashEntry>(32); // 当前处于闪红状态的单位列表。

        /// <inheritdoc/>
        public void TriggerHit(SkeletonAnimation spine, CombatUnitBase unit, float damage, bool isCrit)
        {
            if (spine == null || spine.Skeleton == null)
            {
                return;
            }

            Color flashColor = isCrit ? m_critFlashColor : m_normalFlashColor;
            float duration = isCrit ? CRITFLASHDURATION : NORMALFLASHDURATION;

            // 若同一单位连续受击，直接刷新其闪红计时与颜色，避免重复入列。
            for (int index = 0; index < m_activeFlashes.Count; index++)
            {
                FlashEntry existing = m_activeFlashes[index];
                if (existing.Spine == spine)
                {
                    existing.FlashColor = flashColor;
                    existing.Duration = duration;
                    existing.RemainingSeconds = duration;
                    m_activeFlashes[index] = existing;
                    spine.Skeleton.SetColor(flashColor);
                    return;
                }
            }

            m_activeFlashes.Add(new FlashEntry
            {
                Spine = spine,
                FlashColor = flashColor,
                Duration = duration,
                RemainingSeconds = duration,
            });
            spine.Skeleton.SetColor(flashColor);
        }

        /// <inheritdoc/>
        public void Tick(float scaledDeltaTime)
        {
            if (scaledDeltaTime <= 0f || m_activeFlashes.Count == 0)
            {
                return;
            }

            for (int index = m_activeFlashes.Count - 1; index >= 0; index--)
            {
                FlashEntry entry = m_activeFlashes[index];
                if (entry.Spine == null || entry.Spine.Skeleton == null)
                {
                    m_activeFlashes.RemoveAt(index);
                    continue;
                }

                entry.RemainingSeconds -= scaledDeltaTime;
                if (entry.RemainingSeconds <= 0f)
                {
                    entry.Spine.Skeleton.SetColor(Color.white);
                    m_activeFlashes.RemoveAt(index);
                    continue;
                }

                // 前半段保持饱满闪红，后半段平滑过渡回纯白，打击反馈干脆不生硬。
                float normalizedRemaining = entry.RemainingSeconds / entry.Duration;
                float colorFactor = normalizedRemaining >= 0.5f ? 1f : normalizedRemaining * 2f;
                entry.Spine.Skeleton.SetColor(Color.Lerp(Color.white, entry.FlashColor, colorFactor));
                m_activeFlashes[index] = entry;
            }
        }

        /// <inheritdoc/>
        public void Remove(SkeletonAnimation spine)
        {
            if (spine == null)
            {
                return;
            }

            for (int index = m_activeFlashes.Count - 1; index >= 0; index--)
            {
                if (m_activeFlashes[index].Spine == spine)
                {
                    if (spine.Skeleton != null)
                    {
                        spine.Skeleton.SetColor(Color.white);
                    }

                    m_activeFlashes.RemoveAt(index);
                }
            }
        }

        /// <inheritdoc/>
        public void Clear()
        {
            for (int index = 0; index < m_activeFlashes.Count; index++)
            {
                SkeletonAnimation spine = m_activeFlashes[index].Spine;
                if (spine != null && spine.Skeleton != null)
                {
                    spine.Skeleton.SetColor(Color.white);
                }
            }

            m_activeFlashes.Clear();
        }

        private struct FlashEntry
        {
            /// <summary>目标 Spine 骨架组件。</summary>
            public SkeletonAnimation Spine;

            /// <summary>本次受击闪红目标色。</summary>
            public Color FlashColor;

            /// <summary>本次闪红总持续时长（秒）。</summary>
            public float Duration;

            /// <summary>剩余闪红时长（秒）。</summary>
            public float RemainingSeconds;
        }
    }
}
