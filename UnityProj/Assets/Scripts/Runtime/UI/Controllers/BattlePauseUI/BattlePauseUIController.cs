using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 局内战斗暂停弹窗控制器：展示本局实时属性、全部已选强化技能网格、音视频快捷开关以及退出/继续操作。
    /// </summary>
    public sealed class BattlePauseUIController : UIController<BattlePauseUIView>
    {
        private const string SKILLATLASLOCATION = "Atlas/UI/SkillChoiceUI"; // 技能卡片底框与图标图集地址。
        private const string COMMONATLASLOCATION = "Atlas/UI/Common"; // 通用开关图标图集地址。
        private const string FALLBACKSKILLICON = "Skill_Attack"; // 技能图标缺失时的兜底精灵名。
        private const string TOGGLEONSPRITE = "Toggle_On"; // 开关开启状态精灵名。
        private const string TOGGLEOFFSPRITE = "Toggle_Off"; // 开关关闭状态精灵名。

        private readonly List<SkillCandidate> m_pickedSkills = new List<SkillCandidate>(16); // 本局已选强化缓存。
        private readonly List<GameObject> m_spawnedSlots = new List<GameObject>(16); // 动态克隆的技能展示槽位。
        private readonly List<BattlePauseSkillSlotItem> m_spawnedSlotItems =
            new List<BattlePauseSkillSlotItem>(16); // 绑定点击详情事件的强化槽位组件缓存。

        private IAssetHandle<SpriteAtlas> m_skillAtlasHandle; // 三选一技能图集句柄。
        private SpriteAtlas m_skillAtlas; // 已加载的技能图集。
        private IAssetHandle<SpriteAtlas> m_commonAtlasHandle; // 通用 UI 图集句柄。
        private SpriteAtlas m_commonAtlas; // 已加载的通用 UI 图集。

        /// <inheritdoc/>
        protected override void OnCreate()
        {
            View.BtnResumeBattle?.onClick.AddListener(HandleResumeClicked);
            View.BtnExitBattle?.onClick.AddListener(HandleExitClicked);
            View.BtnMusicToggle?.onClick.AddListener(HandleMusicToggleClicked);
            View.BtnSfxToggle?.onClick.AddListener(HandleSfxToggleClicked);
            View.BtnSkillDetailBackdrop?.onClick.AddListener(HandleCloseSkillDetailClicked);
            HideSkillDetailPopup();
        }

        /// <inheritdoc/>
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await EnsureAtlasesLoadedAsync(cancellationToken);
        }

        /// <inheritdoc/>
        protected override void OnInitData(UIEmptyData data)
        {
            RefreshAllContent();
        }

        /// <inheritdoc/>
        protected override void OnRefresh(UIEmptyData data)
        {
            RefreshAllContent();
        }

        /// <inheritdoc/>
        protected override void OnClose()
        {
            HideSkillDetailPopup();
            ClearSpawnedSkillSlots();
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            View.BtnResumeBattle?.onClick.RemoveListener(HandleResumeClicked);
            View.BtnExitBattle?.onClick.RemoveListener(HandleExitClicked);
            View.BtnMusicToggle?.onClick.RemoveListener(HandleMusicToggleClicked);
            View.BtnSfxToggle?.onClick.RemoveListener(HandleSfxToggleClicked);
            View.BtnSkillDetailBackdrop?.onClick.RemoveListener(HandleCloseSkillDetailClicked);

            HideSkillDetailPopup();
            ClearSpawnedSkillSlots();

            m_skillAtlasHandle?.Dispose();
            m_skillAtlasHandle = null;
            m_skillAtlas = null;

            m_commonAtlasHandle?.Dispose();
            m_commonAtlasHandle = null;
            m_commonAtlas = null;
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

        private async UniTask EnsureAtlasesLoadedAsync(CancellationToken cancellationToken)
        {
            if (!ResourceManager.Instance.IsReady)
            {
                return;
            }

            if (m_skillAtlas == null)
            {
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
                    AlloyDebug.Warning($"[BattlePauseUI] 加载技能图集失败：{exception.Message}");
                }
            }

            if (m_commonAtlas == null)
            {
                try
                {
                    IAssetHandle<SpriteAtlas> handle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                        COMMONATLASLOCATION,
                        cancellationToken: cancellationToken);
                    if (cancellationToken.IsCancellationRequested)
                    {
                        handle.Dispose();
                        return;
                    }

                    m_commonAtlasHandle = handle;
                    m_commonAtlas = handle.Asset;
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception exception)
                {
                    AlloyDebug.Warning($"[BattlePauseUI] 加载通用图集失败：{exception.Message}");
                }
            }
        }

        private void RefreshAllContent()
        {
            HideSkillDetailPopup();
            BattleContext context = BattleFlowManager.Instance.Context;
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "战斗暂停";
            }

            RefreshStageAndStats(context);
            RefreshPickedSkills(context);
            RefreshAudioToggles();
        }

        private void RefreshStageAndStats(BattleContext context)
        {
            if (context == null)
            {
                return;
            }

            int levelNum = context.LevelID >= GameDefine.LevelID.FIRST
                ? context.LevelID - GameDefine.LevelID.FIRST + 1
                : Math.Max(1, context.LevelID);
            int totalWaves = Math.Max(1, context.TotalWaveCount);
            int currentWave = Mathf.Clamp(context.CurrentWaveIndex + 1, 1, totalWaves);
            if (View.TmpStageWave != null)
            {
                View.TmpStageWave.text = $"第 {levelNum} 关  ·  波次 {currentWave} / {totalWaves}";
            }

            PlayerUnit playerUnit = context.PlayerUnit;
            if (playerUnit == null)
            {
                return;
            }

            float atk = playerUnit.Attr.Get(EAttrType.Atk);
            float attackSpeedMul = Mathf.Max(0.1f, playerUnit.Attr.Get(EAttrType.AttackSpeed));
            float fireInterval = playerUnit.EquippedWeapon != null && playerUnit.EquippedWeapon.FireInterval > 0.05f
                ? playerUnit.EquippedWeapon.FireInterval
                : 0.6f;
            float shotsPerSecond = attackSpeedMul / fireInterval;
            float critRate = Mathf.Clamp01(playerUnit.Attr.Get(EAttrType.CritRate));
            int currentHp = Mathf.Max(0, Mathf.CeilToInt(playerUnit.Attr.CurrentHp));
            int maxHp = Mathf.Max(1, Mathf.CeilToInt(playerUnit.Attr.Get(EAttrType.MaxHp)));

            if (View.TmpStatAtk != null)
            {
                View.TmpStatAtk.text = $"{Mathf.RoundToInt(atk)}";
            }

            if (View.TmpStatSpeed != null)
            {
                View.TmpStatSpeed.text = $"{shotsPerSecond:F1}/秒";
            }

            if (View.TmpStatCrit != null)
            {
                View.TmpStatCrit.text = $"{Mathf.RoundToInt(critRate * 100f)}%";
            }

            if (View.TmpStatWallHp != null)
            {
                View.TmpStatWallHp.text = $"{currentHp}/{maxHp}";
            }
        }

        private void RefreshPickedSkills(BattleContext context)
        {
            ClearSpawnedSkillSlots();
            m_pickedSkills.Clear();
            if (context != null && context.SkillSelector != null)
            {
                context.SkillSelector.CollectAcquiredSkills(m_pickedSkills);
            }

            int count = m_pickedSkills.Count;
            if (View.TmpSkillCount != null)
            {
                View.TmpSkillCount.text = $"已选 {count} 项";
            }

            if (View.TmpEmptySkills != null)
            {
                View.TmpEmptySkills.gameObject.SetActive(count == 0);
            }

            if (count == 0 || View.GoSkillSlotTemplate == null || View.RtSkillGrid == null)
            {
                return;
            }

            for (int index = 0; index < count; index++)
            {
                SkillCandidate item = m_pickedSkills[index];
                if (item.Config == null)
                {
                    continue;
                }

                GameObject slot = UnityEngine.Object.Instantiate(View.GoSkillSlotTemplate, View.RtSkillGrid);
                slot.name = $"SkillSlot_{item.SkillID}";
                slot.SetActive(true);
                Image frameImage = BindSkillSlotVisual(slot.transform, item);
                BattlePauseSkillSlotItem slotItem = slot.GetComponent<BattlePauseSkillSlotItem>();
                if (slotItem == null)
                {
                    slotItem = slot.AddComponent<BattlePauseSkillSlotItem>();
                }

                slotItem.Bind(item, frameImage);
                slotItem.Clicked += HandleSkillSlotClicked;
                m_spawnedSlotItems.Add(slotItem);
                m_spawnedSlots.Add(slot);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(View.RtSkillGrid);
        }

        private Image BindSkillSlotVisual(Transform slotRoot, SkillCandidate item)
        {
            SkillConfig config = item.Config;
            Image frameImage = FindChildComponent<Image>(slotRoot, "Frame");
            if (frameImage != null && m_skillAtlas != null)
            {
                string frameName = SkillDisplayCatalog.GetCardFrameSpriteName(config.Rarity);
                Sprite frameSprite = m_skillAtlas.GetSprite(frameName);
                if (frameSprite != null)
                {
                    frameImage.sprite = frameSprite;
                }
            }

            Image iconImage = FindChildComponent<Image>(slotRoot, "Icon");
            if (iconImage != null && m_skillAtlas != null)
            {
                string iconName = ExtractSpriteName(config.Icon);
                Sprite iconSprite = m_skillAtlas.GetSprite(iconName) ?? m_skillAtlas.GetSprite(FALLBACKSKILLICON);
                if (iconSprite != null)
                {
                    iconImage.sprite = iconSprite;
                }
            }

            TMP_Text nameText = FindChildComponent<TMP_Text>(slotRoot, "Name");
            if (nameText != null)
            {
                nameText.text = SkillDisplayCatalog.GetTitle(config);
            }

            TMP_Text levelText = FindChildComponent<TMP_Text>(slotRoot, "Level");
            if (levelText != null)
            {
                levelText.text = $"Lv.{item.CurrentLevel}";
            }

            return frameImage;
        }

        private void ShowSkillDetailPopup(SkillCandidate candidate)
        {
            SkillConfig config = candidate.Config;
            if (config == null || View.GoSkillDetailPopup == null)
            {
                return;
            }

            if (View.ImgDetailFrame != null && m_skillAtlas != null)
            {
                string frameName = SkillDisplayCatalog.GetCardFrameSpriteName(config.Rarity);
                Sprite frameSprite = m_skillAtlas.GetSprite(frameName);
                if (frameSprite != null)
                {
                    View.ImgDetailFrame.sprite = frameSprite;
                }
            }

            if (View.ImgDetailIcon != null && m_skillAtlas != null)
            {
                string iconName = ExtractSpriteName(config.Icon);
                Sprite iconSprite = m_skillAtlas.GetSprite(iconName) ?? m_skillAtlas.GetSprite(FALLBACKSKILLICON);
                if (iconSprite != null)
                {
                    View.ImgDetailIcon.sprite = iconSprite;
                }
            }

            if (View.TmpDetailName != null)
            {
                View.TmpDetailName.text = SkillDisplayCatalog.GetTitle(config);
            }

            if (View.TmpDetailMeta != null)
            {
                int maxLevel = Math.Max(candidate.CurrentLevel, config.MaxLevel);
                string rarityName = SkillDisplayCatalog.GetRarityDisplayName(config.Rarity);
                View.TmpDetailMeta.text = $"等级：Lv.{candidate.CurrentLevel} / {maxLevel}   ·   {rarityName}";
            }

            if (View.TmpDetailDesc != null)
            {
                View.TmpDetailDesc.text = SkillDisplayCatalog.GetDescription(config);
            }

            View.GoSkillDetailPopup.SetActive(true);
        }

        private void HideSkillDetailPopup()
        {
            if (View != null && View.GoSkillDetailPopup != null)
            {
                View.GoSkillDetailPopup.SetActive(false);
            }
        }

        private void RefreshAudioToggles()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SettingsModel settings = ModelManager.Instance.Get<SettingsModel>();
            if (settings == null)
            {
                return;
            }

            ApplySwitchSprite(View.ImgMusicSwitch, settings.IsMusicEnabled);
            ApplySwitchSprite(View.ImgSfxSwitch, settings.IsSfxEnabled);
        }

        private void ApplySwitchSprite(Image targetImage, bool isEnabled)
        {
            if (targetImage == null || m_commonAtlas == null)
            {
                return;
            }

            Sprite sprite = m_commonAtlas.GetSprite(isEnabled ? TOGGLEONSPRITE : TOGGLEOFFSPRITE);
            if (sprite != null)
            {
                targetImage.sprite = sprite;
            }
        }

        private void ClearSpawnedSkillSlots()
        {
            for (int index = 0; index < m_spawnedSlotItems.Count; index++)
            {
                if (m_spawnedSlotItems[index] != null)
                {
                    m_spawnedSlotItems[index].Clicked -= HandleSkillSlotClicked;
                }
            }

            m_spawnedSlotItems.Clear();

            for (int index = 0; index < m_spawnedSlots.Count; index++)
            {
                if (m_spawnedSlots[index] != null)
                {
                    UnityEngine.Object.Destroy(m_spawnedSlots[index]);
                }
            }

            m_spawnedSlots.Clear();
        }

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            if (parent == null)
            {
                return null;
            }

            Transform child = parent.Find(childName);
            return child != null ? child.GetComponent<T>() : null;
        }

        private static string ExtractSpriteName(string iconSpec)
        {
            if (string.IsNullOrWhiteSpace(iconSpec))
            {
                return FALLBACKSKILLICON;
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

        private void HandleMusicToggleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SettingsModel settings = ModelManager.Instance.Get<SettingsModel>();
            if (settings != null)
            {
                settings.SetMusicEnabled(!settings.IsMusicEnabled);
                RefreshAudioToggles();
            }
        }

        private void HandleSfxToggleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SettingsModel settings = ModelManager.Instance.Get<SettingsModel>();
            if (settings != null)
            {
                settings.SetSfxEnabled(!settings.IsSfxEnabled);
                RefreshAudioToggles();
            }
        }

        private void HandleSkillSlotClicked(SkillCandidate candidate)
        {
            ShowSkillDetailPopup(candidate);
        }

        private void HandleCloseSkillDetailClicked()
        {
            HideSkillDetailPopup();
        }

        private void HandleResumeClicked()
        {
            BattleFlowManager.Instance.ResumeBattle();
        }

        private void HandleExitClicked()
        {
            BattleFlowManager.Instance.QuitBattle();
        }
    }
}
