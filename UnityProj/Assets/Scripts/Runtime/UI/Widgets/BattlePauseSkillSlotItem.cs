using System;
using Game.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 战斗暂停界面已选强化技能槽位组件：负责承载单个强化数据并响应点击弹出详情，零闭包。
    /// </summary>
    public sealed class BattlePauseSkillSlotItem : MonoBehaviour
    {
        private Button m_button; // 槽位点击交互按钮。
        private SkillCandidate m_candidate; // 当前槽位绑定的已选强化快照。
        private bool m_hasData; // 当前槽位是否已绑定有效强化数据。

        /// <summary>
        /// 玩家点击该强化槽位查看详情时触发（参数：绑定的强化快照）。
        /// </summary>
        public event Action<SkillCandidate> Clicked;

        /// <summary>
        /// 绑定已选强化数据并确保点击按钮与射线命中区域就绪。
        /// </summary>
        /// <param name="candidate">已选强化快照。</param>
        /// <param name="targetGraphic">用作按钮点击高亮与命中的底框图片。</param>
        public void Bind(SkillCandidate candidate, Graphic targetGraphic)
        {
            m_candidate = candidate;
            m_hasData = candidate.Config != null;
            EnsureButton(targetGraphic);
        }

        private void OnDestroy()
        {
            if (m_button != null)
            {
                m_button.onClick.RemoveListener(HandleClicked);
            }

            Clicked = null;
        }

        private void EnsureButton(Graphic targetGraphic)
        {
            if (targetGraphic != null)
            {
                targetGraphic.raycastTarget = true;
            }

            if (m_button != null)
            {
                return;
            }

            m_button = GetComponent<Button>();
            if (m_button == null)
            {
                m_button = gameObject.AddComponent<Button>();
                m_button.transition = Selectable.Transition.ColorTint;
                m_button.targetGraphic = targetGraphic;
            }

            m_button.onClick.AddListener(HandleClicked);
        }

        private void HandleClicked()
        {
            if (m_hasData)
            {
                Clicked?.Invoke(m_candidate);
            }
        }
    }
}
