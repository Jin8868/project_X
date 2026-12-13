using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Ads;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using TMPro;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 局内波间三选一技能强化界面控制器：展示 3 张品质分色技能卡、支持看视频刷新与看视频全部获得并提交结果给战斗状态机。
    /// </summary>
    public sealed class SkillChoiceUIController : UIController<SkillChoiceUIView>
    {
        private const string SKILLATLASLOCATION = "Atlas/UI/SkillChoiceUI"; // 三选一界面专属图集地址。
        private const string FALLBACKICONNAME = "Skill_Attack"; // 技能图标缺失时的默认兜底图标名。
        private const int CARDCOUNT = 3; // 界面固定技能卡槽数量。

        private static readonly Color m_newTagColor = new Color(0.24f, 0.72f, 0.25f, 1f); // 新获得技能角标文字色。
        private static readonly Color m_upgradeTagColor = new Color(0.16f, 0.52f, 0.88f, 1f); // 升级技能角标文字色。
        private static readonly Color m_trialTagColor = new Color(0.86f, 0.24f, 0.20f, 1f); // 紫武体验卡角标文字色。

        private readonly int[] m_cardSkillIDs = new int[CARDCOUNT]; // 各卡槽当前绑定的技能配置 ID。

        private IAssetHandle<SpriteAtlas> m_skillAtlasHandle; // 三选一图集资源句柄。
        private SpriteAtlas m_skillAtlas; // 已加载的三选一图集引用。
        private bool m_hasSubmittedSelection; // 防止玩家快速双击导致重复提交选卡。
        private bool m_isWatchingAd; // 是否正在播放刷新或全部获得的激励视频广告。

        /// <inheritdoc/>
        protected override void OnCreate()
        {
            View.BtnCard0?.onClick.AddListener(HandleCard0Clicked);
            View.BtnCard1?.onClick.AddListener(HandleCard1Clicked);
            View.BtnCard2?.onClick.AddListener(HandleCard2Clicked);
            View.BtnRefresh?.onClick.AddListener(HandleRefreshClicked);
            View.BtnClaimAll?.onClick.AddListener(HandleClaimAllClicked);
        }

        /// <inheritdoc/>
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await EnsureSkillAtlasLoadedAsync(cancellationToken);
        }

        /// <inheritdoc/>
        protected override void OnInitData(UIEmptyData data)
        {
            m_hasSubmittedSelection = false;
            m_isWatchingAd = false;
            RefreshViewContent();
        }

        /// <inheritdoc/>
        protected override void OnRefresh(UIEmptyData data)
        {
            m_hasSubmittedSelection = false;
            m_isWatchingAd = false;
            RefreshViewContent();
        }

        /// <inheritdoc/>
        protected override void OnStartOpenAnimation()
        {
        }

        /// <inheritdoc/>
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        protected override void OnEndOpenAnimation()
        {
        }

        /// <inheritdoc/>
        protected override void OnOpen()
        {
        }

        /// <inheritdoc/>
        protected override void OnPause()
        {
        }

        /// <inheritdoc/>
        protected override void OnResume()
        {
        }

        /// <inheritdoc/>
        protected override void OnClose()
        {
            m_hasSubmittedSelection = false;
            m_isWatchingAd = false;
        }

        /// <inheritdoc/>
        protected override void OnStartCloseAnimation()
        {
        }

        /// <inheritdoc/>
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        protected override void OnEndCloseAnimation()
        {
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            View.BtnCard0?.onClick.RemoveListener(HandleCard0Clicked);
            View.BtnCard1?.onClick.RemoveListener(HandleCard1Clicked);
            View.BtnCard2?.onClick.RemoveListener(HandleCard2Clicked);
            View.BtnRefresh?.onClick.RemoveListener(HandleRefreshClicked);
            View.BtnClaimAll?.onClick.RemoveListener(HandleClaimAllClicked);

            m_skillAtlasHandle?.Dispose();
            m_skillAtlasHandle = null;
            m_skillAtlas = null;
        }

        private async UniTask EnsureSkillAtlasLoadedAsync(CancellationToken cancellationToken)
        {
            if (m_skillAtlas != null || !ResourceManager.Instance.IsReady)
            {
                return;
            }

            try
            {
                IAssetHandle<SpriteAtlas> handle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                    SKILLATLASLOCATION,
                    cancellationToken: cancellationToken);
                if (cancellationToken.IsCancellationRequested)
                {
                    handle.Dispose();
                    return;
                }

                m_skillAtlasHandle = handle;
                m_skillAtlas = handle.Asset;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[SkillChoiceUI] 加载三选一图集失败：{exception.Message}");
            }
        }

        private void RefreshViewContent()
        {
            BattleContext context = BattleFlowManager.Instance.Context;
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "选择强化";
            }

            if (View.TmpSubtitle != null)
            {
                int clearedWave = context.CurrentWaveIndex + 1;
                View.TmpSubtitle.text = $"第 {clearedWave} 波完成 · 请选择一项能力强化";
            }

            IReadOnlyList<SkillCandidate> candidates = context.CurrentSkillCandidates;
            for (int slotIndex = 0; slotIndex < CARDCOUNT; slotIndex++)
            {
                bool hasCandidate = candidates != null && slotIndex < candidates.Count;
                SkillCandidate candidate = hasCandidate ? candidates[slotIndex] : default;
                BindCardSlot(slotIndex, hasCandidate, candidate);
            }

            RefreshActionButtons(context);
        }

        private void BindCardSlot(int slotIndex, bool hasCandidate, SkillCandidate candidate)
        {
            Button cardButton;
            Image frameImage;
            Image iconImage;
            TMP_Text tagText;
            TMP_Text nameText;
            TMP_Text descText;
            ResolveCardWidgets(
                slotIndex,
                out cardButton,
                out frameImage,
                out iconImage,
                out tagText,
                out nameText,
                out descText);

            if (!hasCandidate || candidate.Config == null)
            {
                m_cardSkillIDs[slotIndex] = 0;
                if (cardButton != null)
                {
                    cardButton.gameObject.SetActive(false);
                }

                return;
            }

            SkillConfig config = candidate.Config;
            m_cardSkillIDs[slotIndex] = config.Id;
            if (cardButton != null)
            {
                cardButton.gameObject.SetActive(true);
                cardButton.interactable = true;
            }

            if (frameImage != null)
            {
                string frameSpriteName = SkillDisplayCatalog.GetCardFrameSpriteName(config.Rarity);
                Sprite frameSprite = ResolveAtlasSprite(frameSpriteName);
                if (frameSprite != null)
                {
                    frameImage.sprite = frameSprite;
                }
            }

            if (iconImage != null)
            {
                Sprite iconSprite = ResolveSkillIconSprite(config.Icon);
                if (iconSprite != null)
                {
                    iconImage.sprite = iconSprite;
                }
            }

            if (tagText != null)
            {
                if (config.TrialWeaponId > 0)
                {
                    tagText.text = "紫武体验";
                    tagText.color = m_trialTagColor;
                }
                else if (candidate.CurrentLevel <= 0)
                {
                    tagText.text = "新获得";
                    tagText.color = m_newTagColor;
                }
                else
                {
                    tagText.text = $"Lv.{candidate.CurrentLevel} -> Lv.{candidate.NextLevel}";
                    tagText.color = m_upgradeTagColor;
                }
            }

            if (nameText != null)
            {
                nameText.text = SkillDisplayCatalog.GetTitle(config);
            }

            if (descText != null)
            {
                descText.text = SkillDisplayCatalog.GetDescription(config);
            }
        }

        private void RefreshActionButtons(BattleContext context)
        {
            int remaining = context != null ? context.SkillRerollRemaining : 0;
            bool canReroll = !m_isWatchingAd && remaining > 0;
            if (View.BtnRefresh != null)
            {
                View.BtnRefresh.interactable = canReroll;
            }

            if (View.TmpRefreshLabel != null)
            {
                View.TmpRefreshLabel.text = remaining > 0
                    ? $"刷新 ({remaining}/1)"
                    : "本波已刷新";
            }

            int candidateCount = context?.CurrentSkillCandidates != null ? context.CurrentSkillCandidates.Count : 0;
            bool showClaimAll = candidateCount > 1;
            if (View.BtnClaimAll != null)
            {
                View.BtnClaimAll.gameObject.SetActive(showClaimAll);
                View.BtnClaimAll.interactable = showClaimAll && !m_isWatchingAd;
            }

            if (View.TmpClaimAllLabel != null)
            {
                View.TmpClaimAllLabel.text = "全部获得";
            }
        }

        private void SetAllInteractive(bool interactable)
        {
            if (View.BtnCard0 != null)
            {
                View.BtnCard0.interactable = interactable;
            }

            if (View.BtnCard1 != null)
            {
                View.BtnCard1.interactable = interactable;
            }

            if (View.BtnCard2 != null)
            {
                View.BtnCard2.interactable = interactable;
            }

            if (View.BtnRefresh != null)
            {
                View.BtnRefresh.interactable = interactable;
            }

            if (View.BtnClaimAll != null)
            {
                View.BtnClaimAll.interactable = interactable;
            }
        }

        private void ResolveCardWidgets(
            int slotIndex,
            out Button cardButton,
            out Image frameImage,
            out Image iconImage,
            out TMP_Text tagText,
            out TMP_Text nameText,
            out TMP_Text descText)
        {
            if (slotIndex == 0)
            {
                cardButton = View.BtnCard0;
                frameImage = View.ImgCardFrame0;
                iconImage = View.ImgCardIcon0;
                tagText = View.TmpCardTag0;
                nameText = View.TmpCardName0;
                descText = View.TmpCardDesc0;
                return;
            }

            if (slotIndex == 1)
            {
                cardButton = View.BtnCard1;
                frameImage = View.ImgCardFrame1;
                iconImage = View.ImgCardIcon1;
                tagText = View.TmpCardTag1;
                nameText = View.TmpCardName1;
                descText = View.TmpCardDesc1;
                return;
            }

            cardButton = View.BtnCard2;
            frameImage = View.ImgCardFrame2;
            iconImage = View.ImgCardIcon2;
            tagText = View.TmpCardTag2;
            nameText = View.TmpCardName2;
            descText = View.TmpCardDesc2;
        }

        private Sprite ResolveSkillIconSprite(string iconSpec)
        {
            if (m_skillAtlas == null)
            {
                return null;
            }

            string spriteName = ExtractSpriteName(iconSpec);
            Sprite resolved = !string.IsNullOrEmpty(spriteName) ? m_skillAtlas.GetSprite(spriteName) : null;
            return resolved != null ? resolved : m_skillAtlas.GetSprite(FALLBACKICONNAME);
        }

        private Sprite ResolveAtlasSprite(string spriteName)
        {
            if (m_skillAtlas == null || string.IsNullOrEmpty(spriteName))
            {
                return null;
            }

            return m_skillAtlas.GetSprite(spriteName);
        }

        private static string ExtractSpriteName(string iconSpec)
        {
            if (string.IsNullOrWhiteSpace(iconSpec))
            {
                return FALLBACKICONNAME;
            }

            int colonIndex = iconSpec.LastIndexOf(':');
            if (colonIndex >= 0 && colonIndex < iconSpec.Length - 1)
            {
                return iconSpec.Substring(colonIndex + 1);
            }

            int slashIndex = iconSpec.LastIndexOf('/');
            if (slashIndex >= 0 && slashIndex < iconSpec.Length - 1)
            {
                return iconSpec.Substring(slashIndex + 1);
            }

            return iconSpec;
        }

        private void HandleCard0Clicked()
        {
            SubmitCardSelection(0);
        }

        private void HandleCard1Clicked()
        {
            SubmitCardSelection(1);
        }

        private void HandleCard2Clicked()
        {
            SubmitCardSelection(2);
        }

        private void SubmitCardSelection(int slotIndex)
        {
            if (m_hasSubmittedSelection || m_isWatchingAd || slotIndex < 0 || slotIndex >= m_cardSkillIDs.Length)
            {
                return;
            }

            int skillID = m_cardSkillIDs[slotIndex];
            if (skillID <= 0)
            {
                return;
            }

            m_hasSubmittedSelection = true;
            if (!BattleFlowManager.Instance.SelectSkill(skillID))
            {
                m_hasSubmittedSelection = false;
            }
        }

        private void HandleRefreshClicked()
        {
            if (m_hasSubmittedSelection || m_isWatchingAd)
            {
                return;
            }

            BattleContext context = BattleFlowManager.Instance.Context;
            if (context == null || context.SkillRerollRemaining <= 0)
            {
                return;
            }

            if (AdManager.Instance == null)
            {
                if (BattleFlowManager.Instance.TryRerollSkillChoices())
                {
                    RefreshViewContent();
                }

                return;
            }

            m_isWatchingAd = true;
            SetAllInteractive(false);
            AdManager.Instance.ShowRewardedVideo(
                GameDefine.AdPlacement.SKILLREROLL,
                HandleRerollAdFinished);
        }

        private void HandleRerollAdFinished(bool isCompleted)
        {
            m_isWatchingAd = false;
            if (m_hasSubmittedSelection)
            {
                return;
            }

            if (isCompleted && BattleFlowManager.Instance.TryRerollSkillChoices())
            {
                RefreshViewContent();
                return;
            }

            RefreshViewContent();
        }

        private void HandleClaimAllClicked()
        {
            if (m_hasSubmittedSelection || m_isWatchingAd)
            {
                return;
            }

            BattleContext context = BattleFlowManager.Instance.Context;
            if (context == null || context.CurrentSkillCandidates == null || context.CurrentSkillCandidates.Count <= 0)
            {
                return;
            }

            if (AdManager.Instance == null)
            {
                SubmitClaimAllSelection();
                return;
            }

            m_isWatchingAd = true;
            SetAllInteractive(false);
            AdManager.Instance.ShowRewardedVideo(
                GameDefine.AdPlacement.SKILLCLAIMALL,
                HandleClaimAllAdFinished);
        }

        private void HandleClaimAllAdFinished(bool isCompleted)
        {
            m_isWatchingAd = false;
            if (m_hasSubmittedSelection)
            {
                return;
            }

            if (isCompleted)
            {
                SubmitClaimAllSelection();
                return;
            }

            RefreshViewContent();
        }

        private void SubmitClaimAllSelection()
        {
            if (m_hasSubmittedSelection)
            {
                return;
            }

            m_hasSubmittedSelection = true;
            if (!BattleFlowManager.Instance.SelectAllSkills())
            {
                m_hasSubmittedSelection = false;
                RefreshViewContent();
            }
        }
    }
}
