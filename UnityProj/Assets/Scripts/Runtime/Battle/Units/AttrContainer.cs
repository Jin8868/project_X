using System;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位属性容器：维护配置基础值、当前血量与 Buff 合成出口。
    /// </summary>
    public sealed class AttrContainer
    {
        private const int ATTRCOUNT = 5; // EAttrType 成员总数。

        private readonly float[] m_baseValues = new float[ATTRCOUNT]; // 配置表基础属性数组。
        private IAttrModifierProvider m_modifierProvider; // 预留的 Buff 属性修正提供者。
        private float m_currentHp; // 当前生命值。

        /// <summary>
        /// 获取当前生命值。
        /// </summary>
        public float CurrentHp => m_currentHp;

        /// <summary>
        /// 获取当前生命值比例（0~1）。
        /// </summary>
        public float HpRatio
        {
            get
            {
                float maxHp = Get(EAttrType.MaxHp);
                if (maxHp <= 0f)
                {
                    return 0f;
                }

                return Mathf.Clamp01(m_currentHp / maxHp);
            }
        }

        /// <summary>
        /// 绑定外部属性修正提供者（例如 Buff 管理器）。
        /// </summary>
        /// <param name="provider">属性修正提供者；传 null 表示解除绑定。</param>
        public void SetModifierProvider(IAttrModifierProvider provider)
        {
            m_modifierProvider = provider;
        }

        /// <summary>
        /// 写入配置表基础属性并将当前生命值重置满血。
        /// </summary>
        /// <param name="maxHp">基础最大生命值。</param>
        /// <param name="atk">基础攻击力。</param>
        /// <param name="attackSpeed">基础攻速（次/秒）。</param>
        /// <param name="defense">基础防御力。</param>
        /// <param name="moveSpeed">基础移动速度。</param>
        public void InitializeBaseValues(
            float maxHp,
            float atk,
            float attackSpeed,
            float defense,
            float moveSpeed)
        {
            m_baseValues[(int)EAttrType.MaxHp] = Mathf.Max(1f, maxHp);
            m_baseValues[(int)EAttrType.Atk] = Mathf.Max(0f, atk);
            m_baseValues[(int)EAttrType.AttackSpeed] = Mathf.Max(0.05f, attackSpeed);
            m_baseValues[(int)EAttrType.Defense] = Mathf.Max(0f, defense);
            m_baseValues[(int)EAttrType.MoveSpeed] = Mathf.Max(0f, moveSpeed);
            m_currentHp = Get(EAttrType.MaxHp);
        }

        /// <summary>
        /// 将当前生命值与运行时状态恢复到配置表初始值（供池化复用与满血复活调用）。
        /// </summary>
        public void Reset()
        {
            m_currentHp = Get(EAttrType.MaxHp);
        }

        /// <summary>
        /// 获取指定属性的最终合成数值（所有逻辑读取属性的唯一出口）。
        /// </summary>
        /// <param name="key">目标属性类型。</param>
        /// <returns>应用基础值与 Buff 修正后的最终属性值。</returns>
        public float Get(EAttrType key)
        {
            int index = (int)key;
            if (index < 0 || index >= m_baseValues.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(key), key, "未知的属性类型。");
            }

            float baseValue = m_baseValues[index];
            if (m_modifierProvider == null)
            {
                return baseValue;
            }

            // 合成公式：(基础值 + 加值修正) * (1 + 倍率修正)，确保非负。
            float additive = m_modifierProvider.GetAdditiveBonus(key);
            float multiplier = 1f + m_modifierProvider.GetMultiplierBonus(key);
            float synthesized = (baseValue + additive) * Mathf.Max(0f, multiplier);
            if (key == EAttrType.MaxHp)
            {
                return Mathf.Max(1f, synthesized);
            }

            if (key == EAttrType.AttackSpeed)
            {
                return Mathf.Max(0.05f, synthesized);
            }

            return Mathf.Max(0f, synthesized);
        }

        /// <summary>
        /// 获取指定属性的配置表原始基础值（不含 Buff 修正）。
        /// </summary>
        /// <param name="key">目标属性类型。</param>
        /// <returns>原始表值。</returns>
        public float GetBase(EAttrType key)
        {
            int index = (int)key;
            if (index < 0 || index >= m_baseValues.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(key), key, "未知的属性类型。");
            }

            return m_baseValues[index];
        }

        /// <summary>
        /// 增减当前生命值并自动钳制在 [0, MaxHp] 区间。
        /// </summary>
        /// <param name="delta">变化量（负数扣血，正数回血）。</param>
        /// <returns>实际生效的血量变化量。</returns>
        public float ChangeHp(float delta)
        {
            float maxHp = Get(EAttrType.MaxHp);
            float previousHp = m_currentHp;
            m_currentHp = Mathf.Clamp(m_currentHp + delta, 0f, maxHp);
            return m_currentHp - previousHp;
        }
    }
}
