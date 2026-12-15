using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 玩具房卡通画风受击视觉反馈实现：结合 Spine/Skeleton Fill 两段式“瞬时爆白 -> 炽红痛感”闪光
    /// 与强 Q 弹挤压回弹、短促后仰顿挫震颤，不打断移动动画、不克隆材质，且与红体怪物不冲突。
    /// </summary>
    public sealed class SpineHitFlashFeedback : IUnitHitFeedback
    {
        private const float NORMALFLASHDURATION = 0.20f; // 普通受击闪光持续秒数。
        private const float CRITFLASHDURATION = 0.25f; // 暴击受击闪光持续秒数。
        private const float WHITESNAPDURATION = 0.045f; // 受击首段纯白高光帧时长（确保红体小怪同样极清晰）。
        private const float NORMALREDPEAK = 0.88f; // 普通受击第二段炽红闪烁峰值强度。
        private const float CRITREDPEAK = 0.96f; // 暴击受击第二段炽红闪烁峰值强度。
        private const float NORMALSQUASHDURATION = 0.20f; // 普通受击 Q 弹挤压回弹总时长。
        private const float CRITSQUASHDURATION = 0.25f; // 暴击受击 Q 弹挤压回弹总时长。
        private const float NORMALSQUASHX = 0.22f; // 普通受击横向鼓胀幅度。
        private const float NORMALSQUASHY = 0.20f; // 普通受击纵向压扁幅度。
        private const float CRITSQUASHX = 0.30f; // 暴击受击横向鼓胀幅度。
        private const float CRITSQUASHY = 0.26f; // 暴击受击纵向压扁幅度。
        private const float NORMALJITTERDURATION = 0.08f; // 普通受击短促震颤与后仰时长。
        private const float NORMALJITTERAMPLITUDE = 0.045f; // 普通受击水平微震幅度。
        private const float NORMALRECOILY = 0.09f; // 普通受击轻微向上后仰位移。
        private const float CRITJITTERDURATION = 0.12f; // 暴击受击短促水平震颤时长。
        private const float CRITJITTERAMPLITUDE = 0.085f; // 暴击受击水平震颤幅度。
        private const float CRITRECOILY = 0.14f; // 暴击受击向上后仰位移。

        private static readonly int m_fillColorPropertyID =
            Shader.PropertyToID("_FillColor"); // Spine/Skeleton Fill 填充颜色属性 ID。
        private static readonly int m_fillPhasePropertyID =
            Shader.PropertyToID("_FillPhase"); // Spine/Skeleton Fill 填充强度属性 ID。
        private static readonly Color m_whiteSnapColor =
            new Color(1f, 0.99f, 0.96f, 1f); // 受击首段爆白高光色（适配含红色小怪在内的全部怪种）。
        private static readonly Color m_normalFlashColor =
            new Color(1f, 0.16f, 0.12f, 1f); // 普通受击第二段高饱和炽红痛感色。
        private static readonly Color m_critFlashColor =
            new Color(1f, 0.34f, 0.08f, 1f); // 暴击受击第二段炽烈橘红高光色。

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
            float flashPeak = isCrit ? CRITREDPEAK : NORMALREDPEAK;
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
            // 1. 两段式闪烁：前 0.045s 瞬时爆白（打破红怪同色干扰），随后切入炽红痛感平滑淡出。
            Color activeColor = entry.FlashColor;
            float flashPhase = 0f;
            if (elapsed < entry.FlashDuration && entry.FlashDuration > 0f)
            {
                if (elapsed < WHITESNAPDURATION)
                {
                    activeColor = m_whiteSnapColor;
                    flashPhase = 1f;
                }
                else
                {
                    float redDuration = Mathf.Max(0.01f, entry.FlashDuration - WHITESNAPDURATION);
                    float redProgress = (elapsed - WHITESNAPDURATION) / redDuration;
                    float envelope = redProgress < 0.25f ? 1f : 1f - (redProgress - 0.25f) / 0.75f;
                    activeColor = entry.FlashColor;
                    flashPhase = entry.FlashPeak * Mathf.Clamp01(envelope);
                }
            }

            ApplyFillBlock(entry.Renderer, activeColor, flashPhase);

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

                // 普通与暴击受击均叠加短促水平微震与轻微后仰顿挫，强化打击手感。
                float jitterDuration = entry.IsCrit ? CRITJITTERDURATION : NORMALJITTERDURATION;
                float jitterAmp = entry.IsCrit ? CRITJITTERAMPLITUDE : NORMALJITTERAMPLITUDE;
                float recoilY = entry.IsCrit ? CRITRECOILY : NORMALRECOILY;
                float jitterX = 0f;
                float offsetY = 0f;
                if (elapsed < jitterDuration && jitterDuration > 0f)
                {
                    float decay = 1f - elapsed / jitterDuration;
                    jitterX = Mathf.Sin(elapsed * 95f) * jitterAmp * decay * entry.JitterDirection;
                    offsetY = Mathf.Sin((elapsed / jitterDuration) * Mathf.PI) * recoilY;
                }

                entry.Transform.localPosition = new Vector3(
                    entry.BaseLocalPosition.x + jitterX,
                    entry.BaseLocalPosition.y + offsetY,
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
