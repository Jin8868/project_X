using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 玩具房卡通画风受击视觉反馈实现：结合 Spine/Skeleton Fill 材质属性块高光闪白（暴击暖金）
    /// 与 Q 弹受击挤压回弹及轻微震颤，不打断移动动画、不克隆材质。
    /// </summary>
    public sealed class SpineHitFlashFeedback : IUnitHitFeedback
    {
        private const float NORMALFLASHDURATION = 0.11f; // 普通受击高光闪白持续秒数。
        private const float CRITFLASHDURATION = 0.15f; // 暴击受击暖金高光持续秒数。
        private const float NORMALFLASHPEAK = 0.80f; // 普通受击最高闪白权重。
        private const float CRITFLASHPEAK = 0.94f; // 暴击受击最高暖金权重。
        private const float NORMALSQUASHDURATION = 0.17f; // 普通受击 Q 弹挤压回弹总时长。
        private const float CRITSQUASHDURATION = 0.22f; // 暴击受击 Q 弹挤压回弹总时长。
        private const float NORMALSQUASHX = 0.13f; // 普通受击横向鼓胀幅度。
        private const float NORMALSQUASHY = 0.12f; // 普通受击纵向压扁幅度。
        private const float CRITSQUASHX = 0.20f; // 暴击受击横向鼓胀幅度。
        private const float CRITSQUASHY = 0.18f; // 暴击受击纵向压扁幅度。
        private const float CRITJITTERDURATION = 0.08f; // 暴击受击短促水平震颤时长。
        private const float CRITJITTERAMPLITUDE = 0.06f; // 暴击受击水平震颤幅度。

        private static readonly int m_fillColorPropertyID =
            Shader.PropertyToID("_FillColor"); // Spine/Skeleton Fill 填充颜色属性 ID。
        private static readonly int m_fillPhasePropertyID =
            Shader.PropertyToID("_FillPhase"); // Spine/Skeleton Fill 填充强度属性 ID。
        private static readonly Color m_normalFlashColor =
            new Color(1f, 0.99f, 0.94f, 1f); // 普通受击暖白高光。
        private static readonly Color m_critFlashColor =
            new Color(1f, 0.91f, 0.56f, 1f); // 暴击受击玩具暖金高光。

        private readonly List<HitEntry> m_activeEntries =
            new List<HitEntry>(32); // 当前处于受击反馈中的单位列表。
        private readonly MaterialPropertyBlock m_propertyBlock =
            new MaterialPropertyBlock(); // 复用的材质属性块（零材质克隆与零 GC）。

        private int m_hitSequence; // 受击序号，用于交替暴击震颤方向。

        /// <inheritdoc/>
        public void TriggerHit(SkeletonAnimation spine, CombatUnitBase unit, float damage, bool isCrit)
        {
            if (spine == null)
            {
                return;
            }

            Color flashColor = isCrit ? m_critFlashColor : m_normalFlashColor;
            float flashDuration = isCrit ? CRITFLASHDURATION : NORMALFLASHDURATION;
            float flashPeak = isCrit ? CRITFLASHPEAK : NORMALFLASHPEAK;
            float squashDuration = isCrit ? CRITSQUASHDURATION : NORMALSQUASHDURATION;
            float squashX = isCrit ? CRITSQUASHX : NORMALSQUASHX;
            float squashY = isCrit ? CRITSQUASHY : NORMALSQUASHY;
            float jitterDirection = (m_hitSequence++ % 2 == 0) ? 1f : -1f;

            // 若同一单位连续受击，刷新计时并保留其原始静息缩放与局部坐标，避免缩放飘移。
            for (int index = 0; index < m_activeEntries.Count; index++)
            {
                HitEntry existing = m_activeEntries[index];
                if (existing.Spine == spine)
                {
                    existing.FlashColor = flashColor;
                    existing.FlashDuration = flashDuration;
                    existing.FlashPeak = flashPeak;
                    existing.SquashDuration = squashDuration;
                    existing.SquashX = squashX;
                    existing.SquashY = squashY;
                    existing.IsCrit = isCrit;
                    existing.JitterDirection = jitterDirection;
                    existing.Elapsed = 0f;
                    m_activeEntries[index] = existing;
                    ApplyFeedbackState(existing, 0f);
                    return;
                }
            }

            MeshRenderer renderer = spine.GetComponent<MeshRenderer>();
            Transform spineTransform = spine.transform;
            HitEntry entry = new HitEntry
            {
                Spine = spine,
                Renderer = renderer,
                Transform = spineTransform,
                BaseLocalScale = spineTransform.localScale,
                BaseLocalPosition = spineTransform.localPosition,
                FlashColor = flashColor,
                FlashDuration = flashDuration,
                FlashPeak = flashPeak,
                SquashDuration = squashDuration,
                SquashX = squashX,
                SquashY = squashY,
                IsCrit = isCrit,
                JitterDirection = jitterDirection,
                Elapsed = 0f,
            };

            m_activeEntries.Add(entry);
            ApplyFeedbackState(entry, 0f);
        }

        /// <inheritdoc/>
        public void Tick(float scaledDeltaTime)
        {
            if (scaledDeltaTime <= 0f || m_activeEntries.Count == 0)
            {
                return;
            }

            for (int index = m_activeEntries.Count - 1; index >= 0; index--)
            {
                HitEntry entry = m_activeEntries[index];
                if (entry.Spine == null || entry.Transform == null)
                {
                    m_activeEntries.RemoveAt(index);
                    continue;
                }

                entry.Elapsed += scaledDeltaTime;
                float totalDuration = Mathf.Max(entry.FlashDuration, entry.SquashDuration);
                if (entry.Elapsed >= totalDuration)
                {
                    RestoreEntry(entry);
                    m_activeEntries.RemoveAt(index);
                    continue;
                }

                ApplyFeedbackState(entry, entry.Elapsed);
                m_activeEntries[index] = entry;
            }
        }

        /// <inheritdoc/>
        public void Remove(SkeletonAnimation spine)
        {
            if (spine == null)
            {
                return;
            }

            for (int index = m_activeEntries.Count - 1; index >= 0; index--)
            {
                if (m_activeEntries[index].Spine == spine)
                {
                    RestoreEntry(m_activeEntries[index]);
                    m_activeEntries.RemoveAt(index);
                }
            }
        }

        /// <inheritdoc/>
        public void Clear()
        {
            for (int index = 0; index < m_activeEntries.Count; index++)
            {
                RestoreEntry(m_activeEntries[index]);
            }

            m_activeEntries.Clear();
        }

        private void ApplyFeedbackState(HitEntry entry, float elapsed)
        {
            // 1. 通过 MaterialPropertyBlock 驱动 Spine/Skeleton Fill 闪白/闪金，不克隆材质。
            float flashPhase = 0f;
            if (elapsed < entry.FlashDuration && entry.FlashDuration > 0f)
            {
                float progress = elapsed / entry.FlashDuration;
                float envelope = progress < 0.35f ? 1f : 1f - (progress - 0.35f) / 0.65f;
                flashPhase = entry.FlashPeak * Mathf.Clamp01(envelope);
            }

            ApplyFillBlock(entry.Renderer, entry.FlashColor, flashPhase);

            // 2. Q 弹受击挤压回弹：受击瞬间横向鼓胀压扁 -> 弹性拉高回弹 -> 平滑回正。
            if (entry.Transform != null)
            {
                float scaleOffsetX = 0f;
                float scaleOffsetY = 0f;
                if (elapsed < entry.SquashDuration && entry.SquashDuration > 0f)
                {
                    float progress = elapsed / entry.SquashDuration;
                    float wave = EvaluateToySquashWave(progress);
                    scaleOffsetX = entry.SquashX * wave;
                    scaleOffsetY = -entry.SquashY * wave;
                }

                entry.Transform.localScale = new Vector3(
                    entry.BaseLocalScale.x * (1f + scaleOffsetX),
                    entry.BaseLocalScale.y * (1f + scaleOffsetY),
                    entry.BaseLocalScale.z);

                // 暴击时叠加短促水平微震，强化玩具受击打击感。
                float jitterX = 0f;
                if (entry.IsCrit && elapsed < CRITJITTERDURATION)
                {
                    float decay = 1f - elapsed / CRITJITTERDURATION;
                    jitterX = Mathf.Sin(elapsed * 95f) * CRITJITTERAMPLITUDE * decay * entry.JitterDirection;
                }

                entry.Transform.localPosition = new Vector3(
                    entry.BaseLocalPosition.x + jitterX,
                    entry.BaseLocalPosition.y,
                    entry.BaseLocalPosition.z);
            }
        }

        private void RestoreEntry(HitEntry entry)
        {
            ApplyFillBlock(entry.Renderer, Color.white, 0f);
            if (entry.Spine != null && entry.Spine.Skeleton != null)
            {
                entry.Spine.Skeleton.SetColor(Color.white);
            }

            if (entry.Transform != null)
            {
                entry.Transform.localScale = entry.BaseLocalScale;
                entry.Transform.localPosition = entry.BaseLocalPosition;
            }
        }

        private void ApplyFillBlock(MeshRenderer renderer, Color fillColor, float fillPhase)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.GetPropertyBlock(m_propertyBlock);
            m_propertyBlock.SetColor(m_fillColorPropertyID, fillColor);
            m_propertyBlock.SetFloat(m_fillPhasePropertyID, fillPhase);
            renderer.SetPropertyBlock(m_propertyBlock);
        }

        private static float EvaluateToySquashWave(float progress)
        {
            // 0..0.28 快速压扁，0.28..0.68 反向拉高回弹，0.68..1.0 阻尼归零。
            if (progress < 0.28f)
            {
                float t = progress / 0.28f;
                return Mathf.Lerp(1f, 0.85f, t);
            }

            if (progress < 0.68f)
            {
                float t = (progress - 0.28f) / 0.40f;
                return Mathf.Lerp(0.85f, -0.32f, t);
            }

            float tail = (progress - 0.68f) / 0.32f;
            return Mathf.Lerp(-0.32f, 0f, tail);
        }

        private struct HitEntry
        {
            /// <summary>目标 Spine 骨架组件。</summary>
            public SkeletonAnimation Spine;

            /// <summary>目标 Spine 网格渲染器。</summary>
            public MeshRenderer Renderer;

            /// <summary>目标 Spine 变换节点。</summary>
            public Transform Transform;

            /// <summary>受击前的原始局部缩放。</summary>
            public Vector3 BaseLocalScale;

            /// <summary>受击前的原始局部坐标。</summary>
            public Vector3 BaseLocalPosition;

            /// <summary>本次受击填充高光颜色。</summary>
            public Color FlashColor;

            /// <summary>闪白/闪金持续时长（秒）。</summary>
            public float FlashDuration;

            /// <summary>最高填充强度（0~1）。</summary>
            public float FlashPeak;

            /// <summary>Q 弹挤压回弹总时长（秒）。</summary>
            public float SquashDuration;

            /// <summary>横向鼓胀幅度。</summary>
            public float SquashX;

            /// <summary>纵向压扁幅度。</summary>
            public float SquashY;

            /// <summary>本次受击是否为暴击。</summary>
            public bool IsCrit;

            /// <summary>暴击震颤方向符号（+1 或 -1）。</summary>
            public float JitterDirection;

            /// <summary>本次受击反馈已播放秒数。</summary>
            public float Elapsed;
        }
    }
}
