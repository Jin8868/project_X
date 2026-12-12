using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 通用恭喜获得弹窗视图扩展：驱动顶部太阳射线底光匀速旋转，强化开奖庆典氛围。
    /// </summary>
    public sealed partial class RewardPopupUIView
    {
        private const float SUNBURSTROTATESPEED = -24f; // 太阳底光每秒旋转角度（度/秒）。

        private void Update()
        {
            if (RtSunburst != null && RtSunburst.gameObject.activeInHierarchy)
            {
                RtSunburst.Rotate(0f, 0f, SUNBURSTROTATESPEED * Time.unscaledDeltaTime);
            }
        }
    }
}
