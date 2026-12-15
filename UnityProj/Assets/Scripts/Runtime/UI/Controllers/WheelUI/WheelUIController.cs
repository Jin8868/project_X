using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Audio;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using Game.RedDot;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 8 格幸运转盘界面控制器：负责悬念旋转动画、
    /// 顶部指针物理拨动回弹、同步拨钉与中奖音效，以及每日凌晨 5:00 刷新的免费/视频抽奖流程。
    /// </summary>
    public sealed class WheelUIController : UIController<WheelUIView>
    {
        private const int SLOTCOUNT = 8; // 转盘固定 8 等分扇区数量。
        private const float DEGREESPERSECTOR = 45f; // 单格扇区圆心角（360 / 8）。
        private const float HALFSECTORDEGREES = DEGREESPERSECTOR * 0.5f; // 半格偏置角（用于分隔钉过顶检测）。
        private const float SPINDURATIONSECONDS = 3.6f; // 单次抽奖旋转总时长（秒）。
        private const int BASEFULLREVOLUTIONS = 6; // 单次旋转基础整圈数（总计 6~7 圈约 65 格）。
        private const float SUSPENSEPHASETIME = 3.60f; // 进入尾段慢速吊胃口悬念音效的时间点（秒）。
        private const float MINTICKSOUNDINTERVAL = 0.036f; // 高速段拨钉音效最小间隔（防音轨糊成一片）。
        private const float LANDINGPAUSESECONDS = 0.42f; // 指针停稳后展示落点的短暂停顿（秒）。
        private const int SPINLUTSAMPLES = 256; // 速度积分查找表采样数（保证全程丝滑单调）。

        private readonly float[] m_spinProgressLut =
            new float[SPINLUTSAMPLES + 1]; // 预计算的 5 秒悬念进度查找表。
        private readonly List<WheelSlotViewItem> m_slotViews =
            new List<WheelSlotViewItem>(SLOTCOUNT); // 预制体中按顺时针顺序排布的 8 个扇区视图。
        private readonly List<IAssetHandle<AudioClip>> m_audioHandles =
            new List<IAssetHandle<AudioClip>>(5); // 已预加载的转盘音效资源句柄。

        private AudioSource m_audioSource; // 转盘二维音效播放器。
        private AudioClip m_tickFastClip; // 高速段清脆拨钉音效。
        private AudioClip m_tickSlowClip; // 尾段悬念厚实拨钉音效。
        private AudioClip m_winNormalClip; // 常规中奖提示音。
        private AudioClip m_winBlueClip; // 蓝色品质中奖提示音。
        private AudioClip m_winPurpleClip; // 紫色头奖揭晓和弦音。
        private CancellationTokenSource m_lifecycleCts; // 当前界面打开周期的异步任务取消源。
        private float m_currentWheelAngle; // 转盘当前累计旋转角度（度，顺时针递减）。
        private bool m_isSpinning; // 当前是否正处于 5 秒旋转或落地停顿中。
        private bool m_isSubscribed; // 是否已订阅 WheelModel 状态事件。
        private RedDotViewHandle m_freeSpinRedDotHandle; // 免费抽奖按钮红点视图句柄。

        /// <summary>
        /// 构造幸运转盘控制器并预计算 5 秒悬念速度曲线查找表。
        /// </summary>
        public WheelUIController()
        {
            BuildSuspenseSpinLut();
        }

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnFreeSpin?.onClick.AddListener(HandleFreeSpinClicked);
            View.AdbtnAdSpin?.AddListener(HandleAdSpinCompleted);

            CacheSlotViews();
            EnsureAudioSource();
            m_freeSpinRedDotHandle = GameRedDot.Instance.CreateRedDotView(
                RedDotPaths.HOMEWHEELFREESPIN,
                GameRedDot.FindMount(View.BtnFreeSpin),
                ERedDotStyle.Dot);
        }

        // 每次打开前调用，预加载转盘音效资源。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await PreloadAudioClipsAsync(cancellationToken);
        }

        // 每次打开时初始化界面数据与 10 格奖品展示。
        protected override void OnInitData(UIEmptyData data)
        {
            ResetLifecycleCancellation();
            m_isSpinning = false;
            SubscribeModel();
            BindAllSlotsAndLoadIcons();
            RefreshControls();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            SubscribeModel();
            if (!m_isSpinning)
            {
                BindAllSlotsAndLoadIcons();
                RefreshControls();
            }
        }

        protected override void OnStartOpenAnimation()
        {
        }

        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndOpenAnimation()
        {
        }

        protected override void OnOpen()
        {
        }

        protected override void OnPause()
        {
        }

        protected override void OnResume()
        {
            if (!m_isSpinning)
            {
                RefreshControls();
            }
        }

        // 界面开始关闭时取消进行中的旋转动画与异步加载。
        protected override void OnClose()
        {
            CancelLifecycleCancellation();
            UnsubscribeModel();
            m_isSpinning = false;
            ResetPointerRotation();
            if (m_audioSource != null)
            {
                m_audioSource.Stop();
            }
        }

        protected override void OnStartCloseAnimation()
        {
        }

        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时解绑按钮并释放音效资源句柄。
        protected override void OnDispose()
        {
            CancelLifecycleCancellation();
            UnsubscribeModel();
            GameRedDot.Instance.DeleteRedDotView(m_freeSpinRedDotHandle);
            m_freeSpinRedDotHandle = RedDotViewHandle.Invalid;
            ReleaseAudioHandles();
            m_slotViews.Clear();

            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnFreeSpin?.onClick.RemoveListener(HandleFreeSpinClicked);
            View.AdbtnAdSpin?.RemoveListener(HandleAdSpinCompleted);
        }

        private void CacheSlotViews()
        {
            m_slotViews.Clear();
            if (View.RtSlotContainer == null)
            {
                return;
            }

            int childCount = View.RtSlotContainer.childCount;
            for (int index = 0; index < childCount; index++)
            {
                WheelSlotViewItem slotItem =
                    View.RtSlotContainer.GetChild(index).GetComponent<WheelSlotViewItem>();
                if (slotItem != null)
                {
                    m_slotViews.Add(slotItem);
                }
            }
        }

        private void EnsureAudioSource()
        {
            if (View == null)
            {
                return;
            }

            m_audioSource = View.GetComponent<AudioSource>();
            if (m_audioSource == null)
            {
                m_audioSource = View.gameObject.AddComponent<AudioSource>();
            }

            m_audioSource.playOnAwake = false;
            m_audioSource.loop = false;
            m_audioSource.spatialBlend = 0f;
        }

        private void SubscribeModel()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<WheelModel>().StateChanged += HandleModelStateChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModel()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<WheelModel>().StateChanged -= HandleModelStateChanged;
            m_isSubscribed = false;
        }

        private void HandleModelStateChanged()
        {
            if (!m_isSpinning)
            {
                RefreshControls();
            }
        }

        private void BindAllSlotsAndLoadIcons()
        {
            if (ModelManager.Instance == null || m_slotViews.Count == 0)
            {
                return;
            }

            WheelModel wheelModel = ModelManager.Instance.Get<WheelModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            IReadOnlyList<WheelSlotSnapshot> slots = wheelModel.GetSlots();
            CancellationToken token = m_lifecycleCts != null ? m_lifecycleCts.Token : CancellationToken.None;

            int count = Math.Min(slots.Count, m_slotViews.Count);
            for (int index = 0; index < count; index++)
            {
                WheelSlotSnapshot slot = slots[index];
                WheelSlotViewItem viewItem = m_slotViews[index];
                string label = FormatSlotLabel(slot, inventoryModel);
                viewItem.BindText(label, slot.IsPurpleJackpot);
                LoadSlotIconAsync(viewItem, slot, token).Forget();
            }

            SyncSlotUprightRotations(m_currentWheelAngle);
        }

        private static string FormatSlotLabel(WheelSlotSnapshot slot, InventoryModel inventoryModel)
        {
            if (slot.RewardType == EGachaRewardType.Equipment)
            {
                return slot.TargetID > 0 && inventoryModel != null
                    ? inventoryModel.GetEquipmentDisplayName(slot.TargetID)
                    : "装备";
            }

            return $"×{slot.Count}";
        }

        private void SyncSlotUprightRotations(float wheelAngleZ)
        {
            // 反向抵消轮盘旋转角度，确保全部 8 格图标与文字在任意角度均保持正向不倒立。
            Vector3 counterEuler = new Vector3(0f, 0f, -wheelAngleZ);
            for (int index = 0; index < m_slotViews.Count; index++)
            {
                WheelSlotViewItem slotView = m_slotViews[index];
                if (slotView != null)
                {
                    slotView.transform.localEulerAngles = counterEuler;
                }
            }
        }

        private async UniTaskVoid LoadSlotIconAsync(
            WheelSlotViewItem slotView,
            WheelSlotSnapshot slot,
            CancellationToken token)
        {
            if (slotView == null)
            {
                return;
            }

            try
            {
                CurrencyIconLoadResult result = slot.RewardType == EGachaRewardType.Equipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(slot.TargetID, token)
                    : await CurrencyIconCache.LoadItemIconAsync(slot.TargetID, token);
                if (!token.IsCancellationRequested && slotView != null)
                {
                    slotView.SetIconSprite(result.Sprite);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void RefreshControls()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            WheelStateSnapshot snapshot = ModelManager.Instance.Get<WheelModel>().GetSnapshot();
            
            bool hasFree = snapshot.FreeRemaining > 0;
            bool hasAd = snapshot.AdRemaining > 0;
            bool isBusy = m_isSpinning || snapshot.IsWatchingAd;

            if (View.BtnFreeSpin != null)
            {
                View.BtnFreeSpin.interactable = !isBusy && hasFree;
            }

            if (View.AdbtnAdSpin != null)
            {
                View.AdbtnAdSpin.Interactable = !isBusy && hasAd;
            }

            if (View.BtnClose != null)
            {
                View.BtnClose.interactable = !isBusy;
            }

            if (View.TmpFreeSpinLabel != null)
            {
                View.TmpFreeSpinLabel.text = hasFree
                    ? $"免费抽奖 ({snapshot.FreeRemaining}/{snapshot.FreeLimit})"
                    : "今日已抽";
                RebuildButtonRow(View.TmpFreeSpinLabel);
            }

            if (View.TmpAdSpinLabel != null)
            {
                View.TmpAdSpinLabel.text = hasAd
                    ? $"看视频抽奖 ({snapshot.AdRemaining}/{snapshot.AdLimit})"
                    : "今日已用完";
                RebuildButtonRow(View.TmpAdSpinLabel);
            }
        }

        private static void RebuildButtonRow(TMPro.TMP_Text label)
        {
            if (label != null && label.rectTransform.parent is RectTransform row)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            }
        }

        private void HandleCloseClicked()
        {
            if (m_isSpinning)
            {
                return;
            }

            CloseAsync().Forget();
        }

        private void HandleFreeSpinClicked()
        {
            if (m_isSpinning || ModelManager.Instance == null)
            {
                return;
            }

            WheelModel wheelModel = ModelManager.Instance.Get<WheelModel>();
            WheelStateSnapshot snapshot = wheelModel.GetSnapshot();
            if (!snapshot.IsValid || snapshot.IsWatchingAd || snapshot.FreeRemaining <= 0)
            {
                return;
            }

            WheelSpinResult freeResult = wheelModel.TrySpinFree();
            HandleSpinSettled(freeResult);
        }

        private void HandleAdSpinCompleted(bool isCompleted)
        {
            if (!isCompleted || m_isSpinning || ModelManager.Instance == null)
            {
                RefreshControls();
                return;
            }

            WheelModel wheelModel = ModelManager.Instance.Get<WheelModel>();
            WheelSpinResult adResult = wheelModel.CompleteAdSpin();
            HandleSpinSettled(adResult);
        }

        private void HandleSpinSettled(WheelSpinResult result)
        {
            if (!result.Succeeded)
            {
                RefreshControls();
                return;
            }

            CancellationToken token = m_lifecycleCts != null ? m_lifecycleCts.Token : CancellationToken.None;
            PlaySpinSequenceAsync(result, token).Forget();
        }

        private async UniTaskVoid PlaySpinSequenceAsync(WheelSpinResult result, CancellationToken token)
        {
            m_isSpinning = true;
            RefreshControls();

            try
            {
                float startAngle = NormalizeAngleNegative(m_currentWheelAngle);
                // 在目标格 ±22.5° 安全范围内增加微小悬念偏移（±9°），避免每次都呆板停在正中线。
                float suspenseJitter = UnityEngine.Random.Range(-9f, 9f);
                float targetMod = ((result.SlotIndex * DEGREESPERSECTOR) + suspenseJitter + 360f) % 360f;
                float currentMod = ((startAngle % 360f) + 360f) % 360f;
                float cwRemainder = (currentMod - targetMod + 360f) % 360f;
                if (cwRemainder < DEGREESPERSECTOR * 0.6f)
                {
                    cwRemainder += 360f;
                }

                float totalClockwiseDeg = (BASEFULLREVOLUTIONS * 360f) + cwRemainder;
                int lastPegIndex = Mathf.FloorToInt(((-startAngle) + HALFSECTORDEGREES) / DEGREESPERSECTOR);
                float lastTickSoundTime = -10f;
                int suspenseTickCount = 0;

                float pointerAngle = 0f;
                float pointerVelocity = 0f;
                float elapsed = 0f;

                // 5 秒四段悬念曲线：先慢蓄力 -> 中段全速狂飙 -> 后段明显减速 -> 最后 2~3 格极限龟爬吊足胃口。
                while (elapsed < SPINDURATIONSECONDS)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    float dt = Time.unscaledDeltaTime;
                    if (dt > 0.05f)
                    {
                        dt = 0.05f;
                    }

                    elapsed = Mathf.Min(SPINDURATIONSECONDS, elapsed + dt);
                    float normalizedTime = elapsed / SPINDURATIONSECONDS;
                    float progress = SampleSuspenseProgress(normalizedTime);
                    m_currentWheelAngle = startAngle - (totalClockwiseDeg * progress);

                    if (View.RtWheelDisc != null)
                    {
                        View.RtWheelDisc.localEulerAngles = new Vector3(0f, 0f, m_currentWheelAngle);
                    }

                    SyncSlotUprightRotations(m_currentWheelAngle);

                    // 检测每一个扇区分隔钉经过 12 点钟顶部指针，触发指针物理拨动与同步拨钉音效。
                    int currentPegIndex = Mathf.FloorToInt(
                        ((-m_currentWheelAngle) + HALFSECTORDEGREES) / DEGREESPERSECTOR);
                    if (currentPegIndex > lastPegIndex)
                    {
                        lastPegIndex = currentPegIndex;
                        bool isSuspenseTail = elapsed >= SUSPENSEPHASETIME;
                        pointerAngle = isSuspenseTail ? 28f : 20f;
                        pointerVelocity = 0f;

                        if (elapsed - lastTickSoundTime >= MINTICKSOUNDINTERVAL || isSuspenseTail)
                        {
                            lastTickSoundTime = elapsed;
                            if (isSuspenseTail)
                            {
                                suspenseTickCount++;
                                float pitch = Mathf.Min(1.22f, 0.96f + suspenseTickCount * 0.045f);
                                PlaySfx(m_tickSlowClip ?? m_tickFastClip, 1f, pitch);
                            }
                            else
                            {
                                float pitch = UnityEngine.Random.Range(0.96f, 1.05f);
                                PlaySfx(m_tickFastClip, 0.86f, pitch);
                            }
                        }
                    }

                    // 顶部指针阻尼弹簧回正。
                    float stiffness = elapsed >= SUSPENSEPHASETIME ? 140f : 260f;
                    float damping = elapsed >= SUSPENSEPHASETIME ? 13f : 18f;
                    pointerVelocity += (-stiffness * pointerAngle - damping * pointerVelocity) * dt;
                    pointerAngle += pointerVelocity * dt;
                    if (View.RtPointer != null)
                    {
                        View.RtPointer.localEulerAngles = new Vector3(0f, 0f, pointerAngle);
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }

                // 锁定最终精确停靠角度并归正指针。
                m_currentWheelAngle = NormalizeAngleNegative(startAngle - totalClockwiseDeg);
                if (View.RtWheelDisc != null)
                {
                    View.RtWheelDisc.localEulerAngles = new Vector3(0f, 0f, m_currentWheelAngle);
                }

                SyncSlotUprightRotations(m_currentWheelAngle);
                ResetPointerRotation();
                PlayWinSound(result);

                // 短暂停顿让玩家看清指针落定格位，随后弹出通用「恭喜获得」弹窗。
                await UniTask.Delay(TimeSpan.FromSeconds(LANDINGPAUSESECONDS), ignoreTimeScale: true,
                    cancellationToken: token);

                if (!token.IsCancellationRequested)
                {
                    OpenRewardPopupAsync(result).Forget();
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                m_isSpinning = false;
                ResetPointerRotation();
                RefreshControls();
            }
        }

        private void PlayWinSound(WheelSpinResult result)
        {
            if (result.RewardType == EGachaRewardType.Equipment && result.Quality == EEquipmentQuality.Purple)
            {
                PlaySfx(m_winPurpleClip ?? m_winNormalClip, 1f, 1f);
                return;
            }

            if (result.Quality == EEquipmentQuality.Blue || result.Quality == EEquipmentQuality.Purple)
            {
                PlaySfx(m_winBlueClip ?? m_winNormalClip, 1f, 1f);
                return;
            }

            PlaySfx(m_winNormalClip, 1f, 1f);
        }

        private void PlaySfx(AudioClip clip, float volumeScale, float pitch)
        {
            if (clip == null || m_audioSource == null)
            {
                return;
            }

            AudioManager audio = AudioManager.Instance;
            float volume = audio != null ? audio.GetMasterVolume() * audio.GetSFXVolume() : 1f;
            float finalVolume = Mathf.Clamp01(volume * volumeScale);
            if (finalVolume <= 0.001f)
            {
                return;
            }

            m_audioSource.pitch = pitch;
            m_audioSource.PlayOneShot(clip, finalVolume);
        }

        private static async UniTaskVoid OpenRewardPopupAsync(WheelSpinResult result)
        {
            if (UIManager.Instance == null || result.ResolvedTargetID <= 0)
            {
                return;
            }

            ERewardDisplayKind kind = result.RewardType == EGachaRewardType.Equipment
                ? ERewardDisplayKind.Equipment
                : ERewardDisplayKind.Item;
            bool hasQualityFrame = kind == ERewardDisplayKind.Equipment ||
                result.ResolvedTargetID == GameDefine.ItemID.PURPLEFRAGMENT;
            RewardPopupEntry entry = new RewardPopupEntry(
                kind,
                result.ResolvedTargetID,
                result.Count,
                hasQualityFrame,
                result.Quality);
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(1) { entry };
            string subtitle = result.Quality == EEquipmentQuality.Purple && kind == ERewardDisplayKind.Equipment
                ? "幸运大爆发 · 稀有紫武！"
                : "幸运转盘奖励已发放";

            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.RewardPopupUI,
                    new RewardPopupUIData(entries, "恭喜获得", subtitle));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[WheelUI] 打开中奖恭喜获得弹窗失败：{exception}");
            }
        }

        private async UniTask PreloadAudioClipsAsync(CancellationToken token)
        {
            if (m_audioHandles.Count > 0 || !ResourceManager.Instance.IsReady)
            {
                return;
            }

            m_tickFastClip = await LoadAudioClipSafeAsync(GameDefine.AssetPath.WHEELTICKSFX, token);
            m_tickSlowClip = await LoadAudioClipSafeAsync(GameDefine.AssetPath.WHEELTICKSLOWSFX, token);
            m_winNormalClip = await LoadAudioClipSafeAsync(GameDefine.AssetPath.WHEELWINSFX, token);
            m_winBlueClip = await LoadAudioClipSafeAsync(GameDefine.AssetPath.REVEALBLUESFX, token);
            m_winPurpleClip = await LoadAudioClipSafeAsync(GameDefine.AssetPath.REVEALPURPLESFX, token);
        }

        private async UniTask<AudioClip> LoadAudioClipSafeAsync(string location, CancellationToken token)
        {
            try
            {
                IAssetHandle<AudioClip> handle = await ResourceManager.Instance.LoadAssetAsync<AudioClip>(
                    location,
                    cancellationToken: token);
                if (token.IsCancellationRequested)
                {
                    handle.Dispose();
                    return null;
                }

                m_audioHandles.Add(handle);
                return handle.Asset;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[WheelUI] 加载转盘音效失败 '{location}'：{exception.Message}");
                return null;
            }
        }

        private void ReleaseAudioHandles()
        {
            for (int index = 0; index < m_audioHandles.Count; index++)
            {
                m_audioHandles[index]?.Dispose();
            }

            m_audioHandles.Clear();
            m_tickFastClip = null;
            m_tickSlowClip = null;
            m_winNormalClip = null;
            m_winBlueClip = null;
            m_winPurpleClip = null;
        }

        private void BuildSuspenseSpinLut()
        {
            // 数值积分归一化四段速度曲线，确保 0->1 单调递增、C1 光滑且尾段吊足玩家胃口。
            m_spinProgressLut[0] = 0f;
            float totalArea = 0f;
            float step = 1f / SPINLUTSAMPLES;

            for (int index = 1; index <= SPINLUTSAMPLES; index++)
            {
                float u0 = (index - 1) * step;
                float u1 = index * step;
                float vMid = EvaluateVelocityProfile((u0 + u1) * 0.5f);
                totalArea += vMid * step;
                m_spinProgressLut[index] = totalArea;
            }

            if (totalArea > 0.0001f)
            {
                for (int index = 1; index <= SPINLUTSAMPLES; index++)
                {
                    m_spinProgressLut[index] /= totalArea;
                }
            }

            m_spinProgressLut[SPINLUTSAMPLES] = 1f;
        }

        private static float EvaluateVelocityProfile(float u)
        {
            // 第 1 段（0.00 ~ 0.14，约 0.7s）：先慢起步蓄力，缓缓加速。
            if (u < 0.14f)
            {
                float t = u / 0.14f;
                return Mathf.Lerp(0.14f, 1.00f, t * t);
            }

            // 第 2 段（0.14 ~ 0.42，约 1.4s）：中段全速疾转。
            if (u < 0.42f)
            {
                return 1.00f;
            }

            // 第 3 段（0.42 ~ 0.72，约 1.5s）：流畅降速滑行。
            if (u < 0.72f)
            {
                float t = (u - 0.42f) / 0.30f;
                float smooth = t * t * (3f - 2f * t);
                return Mathf.Lerp(1.00f, 0.14f, smooth);
            }

            // 第 4 段（0.72 ~ 0.96，约 1.2s）：尾段极限慢爬，最后 2~3 格一步步蹭过吊足玩家胃口。
            if (u < 0.96f)
            {
                float t = (u - 0.72f) / 0.24f;
                float decay = 1f - t;
                return 0.015f + 0.125f * decay * decay;
            }

            // 第 5 段（0.96 ~ 1.00，最后 0.2s）：极柔阻尼压线停稳。
            float endT = (u - 0.96f) / 0.04f;
            return 0.015f * (1f - endT);
        }

        private float SampleSuspenseProgress(float normalizedTime)
        {
            float clamped = Mathf.Clamp01(normalizedTime);
            float scaled = clamped * SPINLUTSAMPLES;
            int low = Mathf.FloorToInt(scaled);
            if (low >= SPINLUTSAMPLES)
            {
                return 1f;
            }

            float frac = scaled - low;
            return Mathf.Lerp(m_spinProgressLut[low], m_spinProgressLut[low + 1], frac);
        }

        private static float NormalizeAngleNegative(float angle)
        {
            float mod = angle % 360f;
            return mod > 0f ? mod - 360f : mod;
        }

        private void ResetPointerRotation()
        {
            if (View != null && View.RtPointer != null)
            {
                View.RtPointer.localEulerAngles = Vector3.zero;
            }
        }

        private void ResetLifecycleCancellation()
        {
            CancelLifecycleCancellation();
            m_lifecycleCts = new CancellationTokenSource();
        }

        private void CancelLifecycleCancellation()
        {
            if (m_lifecycleCts != null)
            {
                if (!m_lifecycleCts.IsCancellationRequested)
                {
                    m_lifecycleCts.Cancel();
                }

                m_lifecycleCts.Dispose();
                m_lifecycleCts = null;
            }
        }
    }
}
