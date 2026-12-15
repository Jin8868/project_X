using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 局内战斗常驻 HUD 控制器：展示波次进度、剩余怪物、局内经验等级条、倍速/暂停按钮与底部城墙血条。
    /// </summary>
    public sealed class BattleHudUIController : UIController<BattleHudUIView>, IUpdateable
    {
        private const float LOWHPRATIO = 0.25f; // 城墙血量危险变红阈值。
        private const float MIDHPRATIO = 0.50f; // 城墙血量警戒变橙阈值。
        private const float DAMAGEFLASHDURATION = 0.22f; // 城墙受击时血条高亮闪白时长（秒）。

        private static readonly Color m_healthyHpColor = new Color(0.36f, 0.89f, 0.29f, 1f); // 城墙健康绿色。
        private static readonly Color m_warningHpColor = new Color(0.98f, 0.72f, 0.18f, 1f); // 城墙警戒琥珀色。
        private static readonly Color m_dangerHpColor = new Color(0.94f, 0.27f, 0.24f, 1f); // 城墙危险红色。
        private static readonly Color m_flashHpColor = new Color(1f, 0.88f, 0.85f, 1f); // 城墙受击瞬间闪色。
        private static readonly Color m_xpFillColor = new Color(0.14f, 0.62f, 0.92f, 1f); // 局内经验条高对比深天蓝色。
        private static readonly Color m_xpMaxFillColor = new Color(1f, 0.78f, 0.22f, 1f); // 局内满级经验条鎏金色。

        private int m_cachedWaveNumber = -1; // 上次渲染的波次编号。
        private int m_cachedTotalWaves = -1; // 上次渲染的总波次数。
        private int m_cachedRemainingEnemies = -1; // 上次渲染的剩余怪物数。
        private int m_cachedBattleLevel = -1; // 上次渲染的局内角色等级。
        private int m_cachedBattleXp = -1; // 上次渲染的局内当前经验值。
        private int m_cachedBattleXpToNext = -1; // 上次渲染的局内升级所需经验值。
        private int m_cachedWallCurrentHp = -1; // 上次渲染的城墙当前血量。
        private int m_cachedWallMaxHp = -1; // 上次渲染的城墙最大血量。
        private float m_wallDamageFlashTimer; // 城墙受击闪光剩余计时。
        private bool m_isRegisteredToLoop; // 是否已注册到全局帧循环。

        /// <inheritdoc/>
        protected override void OnCreate()
        {
            View.BtnSpeed?.onClick.AddListener(HandleSpeedClicked);
            View.BtnPause?.onClick.AddListener(HandlePauseClicked);
        }

        /// <inheritdoc/>
        protected override void OnInitData(UIEmptyData data)
        {
            ResetCachedValues();
            RefreshSpeedLabel(BattleFlowManager.Instance.BattleSpeed);
            RefreshAllHudState(0f);
        }

        /// <inheritdoc/>
        protected override void OnRefresh(UIEmptyData data)
        {
            ResetCachedValues();
            RefreshSpeedLabel(BattleFlowManager.Instance.BattleSpeed);
            RefreshAllHudState(0f);
        }

        /// <inheritdoc/>
        protected override void OnOpen()
        {
            BattleFlowManager.Instance.BattleSpeedChanged += HandleBattleSpeedChanged;
            RegisterUpdateLoop();
            RefreshSpeedLabel(BattleFlowManager.Instance.BattleSpeed);
            RefreshAllHudState(0f);
        }

        /// <inheritdoc/>
        protected override void OnClose()
        {
            BattleFlowManager.Instance.BattleSpeedChanged -= HandleBattleSpeedChanged;
            UnregisterUpdateLoop();
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            BattleFlowManager.Instance.BattleSpeedChanged -= HandleBattleSpeedChanged;
            UnregisterUpdateLoop();
            View.BtnSpeed?.onClick.RemoveListener(HandleSpeedClicked);
            View.BtnPause?.onClick.RemoveListener(HandlePauseClicked);
        }

        /// <inheritdoc/>
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// 每帧刷新波次进度、剩余怪物、倒计时横幅与城墙血条状态。
        /// </summary>
        /// <param name="deltaTime">缩放帧间隔。</param>
        /// <param name="unscaledDeltaTime">非缩放帧间隔。</param>
        public void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            RefreshAllHudState(unscaledDeltaTime);
        }

        private void ResetCachedValues()
        {
            m_cachedWaveNumber = -1;
            m_cachedTotalWaves = -1;
            m_cachedRemainingEnemies = -1;
            m_cachedBattleLevel = -1;
            m_cachedBattleXp = -1;
            m_cachedBattleXpToNext = -1;
            m_cachedWallCurrentHp = -1;
            m_cachedWallMaxHp = -1;
            m_wallDamageFlashTimer = 0f;
        }

        private void RegisterUpdateLoop()
        {
            if (m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Register(this);
            m_isRegisteredToLoop = true;
        }

        private void UnregisterUpdateLoop()
        {
            if (!m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Unregister(this);
            m_isRegisteredToLoop = false;
        }

        private void RefreshAllHudState(float unscaledDeltaTime)
        {
            BattleFlowManager flow = BattleFlowManager.Instance;
            BattleContext context = flow.Context;
            if (context == null)
            {
                return;
            }

            RefreshWaveHeader(context);
            RefreshBattleProgression(context);
            RefreshWallHealth(context, unscaledDeltaTime);
        }

        private void RefreshBattleProgression(BattleContext context)
        {
            int battleLevel = context.BattleLevel;
            int battleXp = context.BattleXp;
            int xpToNext = context.BattleXpToNextLevel;

            if (m_cachedBattleLevel == battleLevel &&
                m_cachedBattleXp == battleXp &&
                m_cachedBattleXpToNext == xpToNext)
            {
                return;
            }

            m_cachedBattleLevel = battleLevel;
            m_cachedBattleXp = battleXp;
            m_cachedBattleXpToNext = xpToNext;

            bool isMaxLevel = battleLevel >= BattleContext.MAXBATTLELEVEL;
            if (View.ImgBattleXpFill != null)
            {
                View.ImgBattleXpFill.fillAmount = context.BattleXpProgress;
                View.ImgBattleXpFill.color = isMaxLevel ? m_xpMaxFillColor : m_xpFillColor;
            }

            if (View.TmpBattleLevel != null)
            {
                View.TmpBattleLevel.text = isMaxLevel
                    ? $"Lv.{battleLevel} MAX"
                    : $"Lv.{battleLevel}  {battleXp} / {xpToNext}";
            }
        }

        private void RefreshWaveHeader(BattleContext context)
        {
            int totalWaves = Math.Max(1, context.TotalWaveCount);
            int currentWave = Mathf.Clamp(context.CurrentWaveIndex + 1, 1, totalWaves);

            if (m_cachedWaveNumber != currentWave || m_cachedTotalWaves != totalWaves)
            {
                m_cachedWaveNumber = currentWave;
                m_cachedTotalWaves = totalWaves;
                if (View.TmpWaveTitle != null)
                {
                    View.TmpWaveTitle.text = $"第 {currentWave}/{totalWaves} 波";
                }
            }

            int remainingEnemies = context.CurrentWaveRemainingEnemyCount;
            if (m_cachedRemainingEnemies != remainingEnemies)
            {
                m_cachedRemainingEnemies = remainingEnemies;
                if (View.TmpRemainingCount != null)
                {
                    View.TmpRemainingCount.text = $"剩余 {remainingEnemies}";
                }
            }
        }

        private void RefreshWallHealth(BattleContext context, float unscaledDeltaTime)
        {
            PlayerUnit playerUnit = context.PlayerUnit;
            if (playerUnit == null)
            {
                return;
            }

            int maxHp = Mathf.Max(1, Mathf.CeilToInt(playerUnit.Attr.Get(EAttrType.MaxHp)));
            int currentHp = Mathf.Clamp(Mathf.CeilToInt(playerUnit.Attr.CurrentHp), 0, maxHp);

            // 城墙扣血时触发短暂高亮闪动，强化防线受击反馈。
            if (m_cachedWallCurrentHp > 0 && currentHp < m_cachedWallCurrentHp)
            {
                m_wallDamageFlashTimer = DAMAGEFLASHDURATION;
            }

            if (m_cachedWallCurrentHp != currentHp || m_cachedWallMaxHp != maxHp)
            {
                m_cachedWallCurrentHp = currentHp;
                m_cachedWallMaxHp = maxHp;
                if (View.TmpWallHp != null)
                {
                    View.TmpWallHp.text = $"城墙  {currentHp} / {maxHp}";
                }
            }

            if (View.ImgWallHpFill != null)
            {
                float ratio = Mathf.Clamp01((float)currentHp / maxHp);
                View.ImgWallHpFill.fillAmount = ratio;

                Color baseColor = ResolveWallHpColor(ratio);
                if (m_wallDamageFlashTimer > 0f)
                {
                    m_wallDamageFlashTimer = Mathf.Max(0f, m_wallDamageFlashTimer - unscaledDeltaTime);
                    float flashWeight = m_wallDamageFlashTimer / DAMAGEFLASHDURATION;
                    View.ImgWallHpFill.color = Color.Lerp(baseColor, m_flashHpColor, flashWeight * 0.7f);
                }
                else
                {
                    View.ImgWallHpFill.color = baseColor;
                }
            }
        }

        private void RefreshSpeedLabel(float speed)
        {
            if (View.TmpSpeedLabel == null)
            {
                return;
            }

            int rounded = Mathf.RoundToInt(speed);
            View.TmpSpeedLabel.text = Mathf.Approximately(speed, rounded)
                ? $"{rounded}x"
                : $"{speed:0.#}x";
        }

        private static Color ResolveWallHpColor(float ratio)
        {
            if (ratio <= LOWHPRATIO)
            {
                return m_dangerHpColor;
            }

            if (ratio <= MIDHPRATIO)
            {
                return m_warningHpColor;
            }

            return m_healthyHpColor;
        }

        private void HandleBattleSpeedChanged(float newSpeed)
        {
            RefreshSpeedLabel(newSpeed);
        }

        private void HandleSpeedClicked()
        {
            BattleFlowManager.Instance.CycleBattleSpeed();
        }

        private void HandlePauseClicked()
        {
            BattleFlowManager.Instance.PauseBattle();
        }
    }
}
