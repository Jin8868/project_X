using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 提升装备界面视觉反馈扩展：升级或升阶成功时播放金光闪爆与属性跳涨弹性缩放动效。
    /// </summary>
    public sealed partial class EquipmentUpgradeUIView
    {
        private const float PULSEDURATION = 0.36f; // 提升金光闪爆与属性跳涨总时长（秒）。

        private float m_pulseElapsed = -1f; // 当前动效已播放秒数，负数表示空闲。

        /// <summary>
        /// 触发一次提升/升阶成功的金光闪爆与属性跳涨动效。
        /// </summary>
        public void PlayUpgradePulse()
        {
            m_pulseElapsed = 0f;
            if (ImgUpgradeBurst != null)
            {
                ImgUpgradeBurst.gameObject.SetActive(true);
                ImgUpgradeBurst.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
                ImgUpgradeBurst.color = new Color(1f, 0.92f, 0.45f, 0.95f);
            }
        }

        /// <summary>
        /// 立即重置动效状态（界面关闭时调用）。
        /// </summary>
        public void ResetUpgradePulse()
        {
            m_pulseElapsed = -1f;
            if (ImgUpgradeBurst != null)
            {
                ImgUpgradeBurst.gameObject.SetActive(false);
                ImgUpgradeBurst.transform.localScale = Vector3.one;
            }

            if (ImgIcon != null)
            {
                ImgIcon.transform.localScale = Vector3.one;
            }

            if (TmpPrimaryNext != null)
            {
                TmpPrimaryNext.transform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (m_pulseElapsed < 0f)
            {
                return;
            }

            m_pulseElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(m_pulseElapsed / PULSEDURATION);
            float punch = Mathf.Sin(progress * Mathf.PI);

            if (ImgIcon != null)
            {
                float iconScale = 1f + 0.14f * punch;
                ImgIcon.transform.localScale = new Vector3(iconScale, iconScale, 1f);
            }

            if (TmpPrimaryNext != null)
            {
                float statScale = 1f + 0.12f * punch;
                TmpPrimaryNext.transform.localScale = new Vector3(statScale, statScale, 1f);
            }

            if (ImgUpgradeBurst != null)
            {
                float burstScale = Mathf.Lerp(0.55f, 1.48f, progress);
                ImgUpgradeBurst.transform.localScale = new Vector3(burstScale, burstScale, 1f);
                ImgUpgradeBurst.transform.Rotate(0f, 0f, -120f * Time.unscaledDeltaTime);
                Color color = ImgUpgradeBurst.color;
                color.a = Mathf.Lerp(0.95f, 0f, progress);
                ImgUpgradeBurst.color = color;
            }

            if (progress >= 1f)
            {
                ResetUpgradePulse();
            }
        }
    }
}
