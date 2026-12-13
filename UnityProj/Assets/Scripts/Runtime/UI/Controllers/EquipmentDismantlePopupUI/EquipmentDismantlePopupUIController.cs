using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 批量分解装备选择弹窗控制器：按品质勾选未穿戴装备，实时预览配置表返还的金币与强化零件数量并一键分解。
    /// </summary>
    public sealed class EquipmentDismantlePopupUIController :
        UIController<EquipmentDismantlePopupUIView>
    {
        private const string TOGGLEONLOCATION = "Atlas/UI/Common/Toggle_On"; // 勾选开启贴图地址。
        private const string TOGGLEOFFLOCATION = "Atlas/UI/Common/Toggle_Off"; // 勾选关闭贴图地址。

        private bool m_selectGreen; // 是否勾选普通（绿装）。
        private bool m_selectBlue; // 是否勾选精良（蓝装）。
        private bool m_selectPurple; // 是否勾选史诗（紫装）。
        private bool m_isSubmitting; // 是否正在执行分解并打开奖励弹窗。
        private Sprite m_toggleOnSprite; // 缓存开启开关精灵。
        private Sprite m_toggleOffSprite; // 缓存关闭开关精灵。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            View.BtnCancel?.onClick.AddListener(HandleCloseClicked);
            View.BtnConfirm?.onClick.AddListener(HandleConfirmClicked);
            View.BtnGreenToggle?.onClick.AddListener(HandleGreenToggleClicked);
            View.BtnBlueToggle?.onClick.AddListener(HandleBlueToggleClicked);
            View.BtnPurpleToggle?.onClick.AddListener(HandlePurpleToggleClicked);
        }

        // 每次打开前预加载开关贴图。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            if (m_toggleOnSprite == null)
            {
                m_toggleOnSprite = await CurrencyIconCache.TryLoadSpriteAsync(TOGGLEONLOCATION, cancellationToken);
            }

            if (m_toggleOffSprite == null)
            {
                m_toggleOffSprite = await CurrencyIconCache.TryLoadSpriteAsync(TOGGLEOFFLOCATION, cancellationToken);
            }
        }

        // 每次打开时默认勾选普通（绿装），避免误拆蓝紫装备。
        protected override void OnInitData(UIEmptyData data)
        {
            m_selectGreen = true;
            m_selectBlue = false;
            m_selectPurple = false;
            m_isSubmitting = false;
            SetStatusTip(string.Empty);
            RefreshView();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSubmitting = false;
            SetStatusTip(string.Empty);
            RefreshView();
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 打开动画执行完成后调用。
        protected override void OnEndOpenAnimation()
        {
        }

        // 界面完成打开并可以交互后调用。
        protected override void OnOpen()
        {
        }

        // 界面被更高层界面暂停时调用。
        protected override void OnPause()
        {
        }

        // 界面从暂停状态恢复时调用。
        protected override void OnResume()
        {
            RefreshView();
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            m_isSubmitting = false;
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 关闭动画执行完成后调用。
        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时调用。
        protected override void OnDispose()
        {
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnCancel?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnConfirm?.onClick.RemoveListener(HandleConfirmClicked);
            View.BtnGreenToggle?.onClick.RemoveListener(HandleGreenToggleClicked);
            View.BtnBlueToggle?.onClick.RemoveListener(HandleBlueToggleClicked);
            View.BtnPurpleToggle?.onClick.RemoveListener(HandlePurpleToggleClicked);
        }

        private void RefreshView()
        {
            if (View == null || ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            int greenCount = equipmentModel.CountUnequippedByQuality(EEquipmentQuality.Green);
            int blueCount = equipmentModel.CountUnequippedByQuality(EEquipmentQuality.Blue);
            int purpleCount = equipmentModel.CountUnequippedByQuality(EEquipmentQuality.Purple);

            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "分解装备";
            }

            if (View.TmpGreenCount != null)
            {
                View.TmpGreenCount.text = $"可分解：{greenCount} 件";
            }

            if (View.TmpBlueCount != null)
            {
                View.TmpBlueCount.text = $"可分解：{blueCount} 件";
            }

            if (View.TmpPurpleCount != null)
            {
                View.TmpPurpleCount.text = $"可分解：{purpleCount} 件";
            }

            ApplyToggleSprite(View.ImgGreenToggle, m_selectGreen);
            ApplyToggleSprite(View.ImgBlueToggle, m_selectBlue);
            ApplyToggleSprite(View.ImgPurpleToggle, m_selectPurple);

            equipmentModel.CalculateBatchDismantlePreview(
                m_selectGreen,
                m_selectBlue,
                m_selectPurple,
                out int selectedCount,
                out long previewGold,
                out long previewParts);

            if (View.TmpPreviewTitle != null)
            {
                View.TmpPreviewTitle.text = selectedCount > 0
                    ? $"预计获得（共分解 {selectedCount} 件）"
                    : "预计获得（当前无可分解装备）";
            }

            if (View.TmpGoldPreview != null)
            {
                View.TmpGoldPreview.text = $"+{CurrencyNumberFormatter.FormatAmount(previewGold)}";
            }

            if (View.TmpPartPreview != null)
            {
                View.TmpPartPreview.text = $"+{CurrencyNumberFormatter.FormatAmount(previewParts)}";
            }

            if (View.BtnConfirm != null)
            {
                View.BtnConfirm.interactable = selectedCount > 0;
            }
        }

        private void ApplyToggleSprite(UnityEngine.UI.Image targetImage, bool isOn)
        {
            if (targetImage == null)
            {
                return;
            }

            Sprite sprite = isOn ? m_toggleOnSprite : m_toggleOffSprite;
            if (sprite != null)
            {
                targetImage.sprite = sprite;
            }
        }

        private void SetStatusTip(string message)
        {
            if (View == null || View.TmpStatusTip == null)
            {
                return;
            }

            bool hasMessage = !string.IsNullOrEmpty(message);
            View.TmpStatusTip.gameObject.SetActive(hasMessage);
            if (hasMessage)
            {
                View.TmpStatusTip.text = message;
            }
        }

        private void HandleGreenToggleClicked()
        {
            m_selectGreen = !m_selectGreen;
            SetStatusTip(string.Empty);
            RefreshView();
        }

        private void HandleBlueToggleClicked()
        {
            m_selectBlue = !m_selectBlue;
            SetStatusTip(string.Empty);
            RefreshView();
        }

        private void HandlePurpleToggleClicked()
        {
            m_selectPurple = !m_selectPurple;
            SetStatusTip(string.Empty);
            RefreshView();
        }

        private void HandleConfirmClicked()
        {
            if (m_isSubmitting || ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            EquipmentOperationResult result = equipmentModel.TryBatchDismantleByQualities(
                m_selectGreen,
                m_selectBlue,
                m_selectPurple);
            if (!result.Succeeded)
            {
                SetStatusTip(result.Message);
                RefreshView();
                return;
            }

            OpenRewardAndCloseAsync(result.Message, result.RefundGold, result.RefundParts).Forget();
        }

        private async UniTaskVoid OpenRewardAndCloseAsync(string subtitle, long gold, long parts)
        {
            m_isSubmitting = true;
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(2);
            if (gold > 0)
            {
                entries.Add(new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GOLD, gold));
            }

            if (parts > 0)
            {
                entries.Add(new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GEARPART, parts));
            }

            await CloseAsync();
            if (entries.Count > 0 && UIManager.Instance != null)
            {
                try
                {
                    await UIManager.Instance.OpenAsync(
                        GameUI.RewardPopupUI,
                        new RewardPopupUIData(entries, "分解获得", subtitle));
                }
                catch (Exception exception)
                {
                    AlloyDebug.Error($"[EquipmentDismantlePopupUI] 打开分解奖励弹窗失败：{exception}");
                }
            }
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }
    }
}
