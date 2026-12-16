using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Storage;
using Cysharp.Threading.Tasks;
using Game.Config;
using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 玩家本地存档模型，负责基于 AlloyFramework LocalStorage 读写存档与每日状态重置。
    /// </summary>
    public sealed class PlayerSaveModel : ModelBase
    {
        private const int CURRENTSCHEMAVERSION = 5; // 当前存档结构版本号。
        private const int DAILYRESETFIVEAMHOUR = 5; // 活动与转盘每日刷新时刻（凌晨 5:00）。
        private const int DEFAULTTARGETFRAMERATE = 60; // 默认目标渲染帧率。
        private const long INITIALGOLD = 1500; // 新建存档初始金币数量。
        private const long INITIALGEM = 200; // 新建存档初始钻石数量。
        private const long INITIALGEARPART = 20; // 新建存档初始通用强化零件数量。
        private const long INITIALGACHATICKET = 3; // 新建存档初始盲盒抽卡券数量。
        private const long INITIALSTAMINABATTERY = 2; // 新建存档初始体力电池数量。
        private const int DEFAULTSTAMINAMAX = 30; // 平衡配置缺失时的默认体力上限。

        private LocalStorage m_storage; // 框架提供的跨平台本地存储实例。
        private PlayerSaveData m_data; // 当前内存中的玩家存档数据。
        private int m_selectedLevelID; // 玩家在选关界面手动选中的待挑战关卡 ID（0 表示自动跟随最新可打关卡）。
        private bool m_isLoaded; // 是否已完成首次存档加载。
        private bool m_isSaving; // 当前是否正处于异步写盘过程中。
        private bool m_hasPendingSave; // 写盘期间是否产生了新的脏数据需要补存。

        /// <summary>
        /// 玩家存档被重置为默认初始状态后触发，通知各界面与业务模型同步刷新。
        /// </summary>
        public event Action SaveReset;

        /// <summary>
        /// 玩家当前关卡进度发生变化（含 GM 跳关或通关推进）时触发，通知首页同步刷新关卡显示。
        /// </summary>
        public event Action StageProgressChanged;

        /// <summary>
        /// 获取当前内存中的玩家存档对象；若尚未异步加载则先返回默认内存存档。
        /// </summary>
        public PlayerSaveData Data
        {
            get
            {
                EnsureInitializedInMemory();
                return m_data;
            }
        }

        /// <summary>
        /// 获取玩家当前选中的关卡 ID（0 表示未手动指定，由首页自动指向最新可挑战关卡）。
        /// </summary>
        public int SelectedLevelID => m_selectedLevelID;

        /// <summary>
        /// 获取存档是否已完成持久化加载。
        /// </summary>
        public bool IsLoaded => m_isLoaded;

        /// <summary>
        /// 异步读取本地存档；若本地无存档或反序列化失败则创建初始默认存档。
        /// </summary>
        /// <param name="cancellationToken">用于取消异步读取的令牌。</param>
        /// <returns>表示加载完成的异步任务。</returns>
        public async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            if (m_isLoaded)
            {
                EnsureDailyReset();
                return;
            }

            if (m_storage == null)
            {
                m_storage = new LocalStorage("projectx_");
            }

            try
            {
                string json = await m_storage.ReadTextAsync(GameDefine.SaveKey.PLAYERDATA, cancellationToken);
                if (!string.IsNullOrEmpty(json))
                {
                    PlayerSaveData loaded = JsonUtility.FromJson<PlayerSaveData>(json);
                    if (loaded != null)
                    {
                        m_data = loaded;
                        SanitizeLoadedData(m_data);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[PlayerSaveModel] 读取本地存档失败，将回退至初始存档：{exception.Message}");
            }

            if (m_data == null)
            {
                m_data = CreateDefaultSaveData();
                m_isLoaded = true;
                RequestSave();
                return;
            }

            m_isLoaded = true;
            if (EnsureDailyReset())
            {
                RequestSave();
            }
        }

        /// <summary>
        /// 获取以本地凌晨 5:00 为分界线的活动日期键（yyyyMMdd）。
        /// </summary>
        /// <returns>凌晨 5:00 偏移后的本地日期键。</returns>
        public static string GetFiveAmDateKey()
        {
            return DateTime.Now.AddHours(-DAILYRESETFIVEAMHOUR).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 检查幸运转盘是否已跨过凌晨 5:00，若已跨日则重置当日免费与看视频抽奖次数。
        /// </summary>
        /// <returns>发生重置时返回 true，否则返回 false。</returns>
        public bool EnsureWheelDailyReset()
        {
            EnsureInitializedInMemory();
            string fiveAmKey = GetFiveAmDateKey();
            if (string.Equals(m_data.WheelDailyResetDateKey, fiveAmKey, StringComparison.Ordinal))
            {
                return false;
            }

            m_data.WheelDailyResetDateKey = fiveAmKey;
            m_data.WheelDailyFreeUsed = 0;
            m_data.WheelDailyAdUsed = 0;
            return true;
        }

        /// <summary>
        /// 检查七日签到是否跨过新的一天（凌晨 5:00），若已跨天则累计登录天数加 1（上限 7 天）。
        /// </summary>
        /// <returns>登录天数发生增长时返回 true，否则返回 false。</returns>
        public bool EnsureSevenDayLoginProgress()
        {
            EnsureInitializedInMemory();
            string fiveAmKey = GetFiveAmDateKey();
            if (m_data.SevenDayLoginDays < 1)
            {
                m_data.SevenDayLoginDays = 1;
                m_data.SevenDayLastLoginDateKey = fiveAmKey;
                return true;
            }

            if (string.Equals(m_data.SevenDayLastLoginDateKey, fiveAmKey, StringComparison.Ordinal))
            {
                return false;
            }

            m_data.SevenDayLastLoginDateKey = fiveAmKey;
            if (m_data.SevenDayLoginDays < 7)
            {
                m_data.SevenDayLoginDays++;
            }

            return true;
        }

        /// <summary>
        /// 检查本地日期是否跨天，若已跨天则重置每日计数。
        /// </summary>
        /// <returns>发生跨天重置时返回 true，否则返回 false。</returns>
        public bool EnsureDailyReset()
        {
            EnsureInitializedInMemory();
            bool changed = EnsureWheelDailyReset();
            if (EnsureSevenDayLoginProgress())
            {
                changed = true;
            }

            string todayKey = GetTodayDateKey();
            if (string.Equals(m_data.DailyResetDateKey, todayKey, StringComparison.Ordinal))
            {
                return changed;
            }

            m_data.DailyResetDateKey = todayKey;
            m_data.DailySupplyUsages.Clear();
            ResetDailyGachaCounters();
            return true;
        }

        /// <summary>
        /// 获取玩家当前所处的关卡章节批次（每 10 关为 1 个批次，最小为 1）。
        /// </summary>
        /// <returns>当前章节批次编号（从 1 开始）。</returns>
        public int GetCurrentStageBatch()
        {
            EnsureInitializedInMemory();
            if (m_data.HighestClearedLevelID < GameDefine.LevelID.FIRST)
            {
                return 1;
            }

            int clearedCount = m_data.HighestClearedLevelID - GameDefine.LevelID.FIRST + 1;
            int batch = (clearedCount / GameDefine.LevelID.STAGESPERBATCH) + 1;
            return batch < 1 ? 1 : batch;
        }

        /// <summary>
        /// 记录指定关卡已通关，用于更新章节批次与解锁进度。
        /// </summary>
        /// <param name="levelID">已通关的关卡 ID。</param>
        public void RecordClearedLevel(int levelID)
        {
            EnsureInitializedInMemory();
            if (levelID <= m_data.HighestClearedLevelID)
            {
                return;
            }

            m_data.HighestClearedLevelID = levelID;
            m_selectedLevelID = 0;
            RequestSave();
            StageProgressChanged?.Invoke();
        }

        /// <summary>
        /// 设置玩家当前选中的目标挑战关卡（仅限已解锁关卡，切换后通知首页同步刷新展示）。
        /// </summary>
        /// <param name="levelID">目标已解锁关卡 ID；传 0 表示恢复自动跟随最新关卡。</param>
        public void SetSelectedLevel(int levelID)
        {
            EnsureInitializedInMemory();
            if (levelID <= 0)
            {
                if (m_selectedLevelID != 0)
                {
                    m_selectedLevelID = 0;
                    StageProgressChanged?.Invoke();
                }

                return;
            }

            int maxUnlocked = m_data.HighestClearedLevelID >= GameDefine.LevelID.FIRST
                ? m_data.HighestClearedLevelID + 1
                : GameDefine.LevelID.FIRST;
            int clamped = levelID < GameDefine.LevelID.FIRST
                ? GameDefine.LevelID.FIRST
                : (levelID > maxUnlocked ? maxUnlocked : levelID);
            if (m_selectedLevelID != clamped)
            {
                m_selectedLevelID = clamped;
                StageProgressChanged?.Invoke();
            }
        }

        /// <summary>
        /// 调试专用：将当前可挑战关卡进度直接跳转到目标关卡 ID（可往前跳也可回退，自动持久化）。
        /// </summary>
        /// <param name="targetLevelID">目标可挑战关卡配置 ID（如 1001~1200）。</param>
        public void SetCurrentStageForDebug(int targetLevelID)
        {
            EnsureInitializedInMemory();
            int safeTarget = targetLevelID < GameDefine.LevelID.FIRST
                ? GameDefine.LevelID.FIRST
                : targetLevelID;
            m_data.HighestClearedLevelID = safeTarget > GameDefine.LevelID.FIRST
                ? safeTarget - 1
                : 0;
            m_selectedLevelID = 0;
            RequestSave();
            StageProgressChanged?.Invoke();
        }

        /// <summary>
        /// 将本地存档重置为初始新号状态并立即请求写盘（供开发期设置页重置存档使用）。
        /// </summary>
        public void ResetToDefault()
        {
            m_data = CreateDefaultSaveData();
            m_selectedLevelID = 0;
            m_isLoaded = true;
            RequestSave();
            SaveReset?.Invoke();
        }

        /// <summary>
        /// 请求将当前存档异步持久化到本地存储。
        /// </summary>
        public void RequestSave()
        {
            EnsureInitializedInMemory();
            if (m_storage == null)
            {
                m_storage = new LocalStorage("projectx_");
            }

            if (m_isSaving)
            {
                m_hasPendingSave = true;
                return;
            }

            FlushSaveLoopAsync().Forget();
        }

        /// <summary>
        /// 获取指定道具在存档中的当前数量。
        /// </summary>
        /// <param name="itemID">道具配置 ID。</param>
        /// <returns>存档中记录的持有数量，未找到时返回 0。</returns>
        public long GetStoredItemCount(int itemID)
        {
            EnsureInitializedInMemory();
            List<ItemCountSaveEntry> items = m_data.Items;
            for (int index = 0; index < items.Count; index++)
            {
                ItemCountSaveEntry entry = items[index];
                if (entry != null && entry.ItemID == itemID)
                {
                    return entry.Count < 0 ? 0 : entry.Count;
                }
            }

            return 0;
        }

        /// <summary>
        /// 写入指定道具在存档中的最新数量。
        /// </summary>
        /// <param name="itemID">道具配置 ID。</param>
        /// <param name="count">更新后的非负数量。</param>
        public void SetStoredItemCount(int itemID, long count)
        {
            EnsureInitializedInMemory();
            long clampedCount = count < 0 ? 0 : count;
            List<ItemCountSaveEntry> items = m_data.Items;
            for (int index = 0; index < items.Count; index++)
            {
                ItemCountSaveEntry entry = items[index];
                if (entry != null && entry.ItemID == itemID)
                {
                    entry.Count = clampedCount;
                    return;
                }
            }

            items.Add(new ItemCountSaveEntry
            {
                ItemID = itemID,
                Count = clampedCount,
            });
        }

        /// <summary>
        /// 获取指定货币补给档位当日已使用次数。
        /// </summary>
        /// <param name="offerID">货币补给档位 ID。</param>
        /// <returns>当日已使用次数。</returns>
        public int GetDailySupplyUsedCount(int offerID)
        {
            EnsureDailyReset();
            List<DailySupplyUsageEntry> usages = m_data.DailySupplyUsages;
            for (int index = 0; index < usages.Count; index++)
            {
                DailySupplyUsageEntry entry = usages[index];
                if (entry != null && entry.OfferID == offerID)
                {
                    return entry.UsedCount < 0 ? 0 : entry.UsedCount;
                }
            }

            return 0;
        }

        /// <summary>
        /// 累加指定货币补给档位的当日使用次数并持久化。
        /// </summary>
        /// <param name="offerID">货币补给档位 ID。</param>
        public void IncrementDailySupplyUsedCount(int offerID)
        {
            EnsureDailyReset();
            List<DailySupplyUsageEntry> usages = m_data.DailySupplyUsages;
            for (int index = 0; index < usages.Count; index++)
            {
                DailySupplyUsageEntry entry = usages[index];
                if (entry != null && entry.OfferID == offerID)
                {
                    entry.UsedCount++;
                    RequestSave();
                    return;
                }
            }

            usages.Add(new DailySupplyUsageEntry
            {
                OfferID = offerID,
                UsedCount = 1,
            });
            RequestSave();
        }

        /// <summary>
        /// 获取指定抽卡卡池的持久化状态条目；若不存在则自动创建并加入存档。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>该卡池对应的持久化状态条目。</returns>
        public GachaBannerSaveEntry GetOrCreateGachaBannerEntry(int bannerID)
        {
            EnsureDailyReset();
            List<GachaBannerSaveEntry> banners = m_data.GachaBanners;
            for (int index = 0; index < banners.Count; index++)
            {
                GachaBannerSaveEntry entry = banners[index];
                if (entry != null && entry.BannerID == bannerID)
                {
                    if (entry.PityCount < 0)
                    {
                        entry.PityCount = 0;
                    }

                    if (entry.DailyAdSingleUsed < 0)
                    {
                        entry.DailyAdSingleUsed = 0;
                    }

                    if (entry.AdTenProgress < 0)
                    {
                        entry.AdTenProgress = 0;
                    }

                    return entry;
                }
            }

            GachaBannerSaveEntry created = new GachaBannerSaveEntry
            {
                BannerID = bannerID,
                PityCount = 0,
                DailyAdSingleUsed = 0,
                AdTenProgress = 0,
            };
            banners.Add(created);
            return created;
        }

        protected override void OnInitialize()
        {
            m_storage = new LocalStorage("projectx_");
        }

        protected override void OnReset()
        {
            m_data = CreateDefaultSaveData();
            m_selectedLevelID = 0;
            m_isLoaded = false;
            m_isSaving = false;
            m_hasPendingSave = false;
        }

        protected override void OnDispose()
        {
            m_hasPendingSave = false;
            m_isSaving = false;
            SaveReset = null;
            StageProgressChanged = null;
        }

        private void EnsureInitializedInMemory()
        {
            if (m_data == null)
            {
                m_data = CreateDefaultSaveData();
            }
        }

        private void ResetDailyGachaCounters()
        {
            List<GachaBannerSaveEntry> banners = m_data.GachaBanners;
            for (int index = 0; index < banners.Count; index++)
            {
                GachaBannerSaveEntry entry = banners[index];
                if (entry != null)
                {
                    // 仅重置每日广告单抽次数；50 抽保底与广告十连进度按规则跨日保留。
                    entry.DailyAdSingleUsed = 0;
                }
            }
        }

        private static PlayerSaveData CreateDefaultSaveData()
        {
            int staminaMax = ResolveDefaultStaminaMax();
            long utcNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            PlayerSaveData data = new PlayerSaveData
            {
                SchemaVersion = CURRENTSCHEMAVERSION,
                MusicEnabled = true,
                MusicVolume = 1f,
                SfxEnabled = true,
                SfxVolume = 1f,
                TargetFrameRate = DEFAULTTARGETFRAMERATE,
                HighestClearedLevelID = 0,
                CurrentStamina = staminaMax,
                LastStaminaRegenUtcSeconds = utcNow,
                DailyResetDateKey = GetTodayDateKey(),
                WheelDailyResetDateKey = GetFiveAmDateKey(),
                WheelDailyFreeUsed = 0,
                WheelDailyAdUsed = 0,
                WheelTotalSpins = 0,
                SevenDayLastLoginDateKey = GetFiveAmDateKey(),
                SevenDayLoginDays = 1,
                SevenDayClaimedMask = 0,
            };

            // 写入首启默认货币与测试用初始道具。
            data.Items.Add(new ItemCountSaveEntry { ItemID = GameDefine.ItemID.GOLD, Count = INITIALGOLD });
            data.Items.Add(new ItemCountSaveEntry { ItemID = GameDefine.ItemID.GEM, Count = INITIALGEM });
            data.Items.Add(new ItemCountSaveEntry { ItemID = GameDefine.ItemID.GEARPART, Count = INITIALGEARPART });
            data.Items.Add(
                new ItemCountSaveEntry { ItemID = GameDefine.ItemID.GACHATICKET, Count = INITIALGACHATICKET });
            data.Items.Add(
                new ItemCountSaveEntry { ItemID = GameDefine.ItemID.STAMINABATTERY, Count = INITIALSTAMINABATTERY });
            data.Items.Add(new ItemCountSaveEntry { ItemID = GameDefine.ItemID.PURPLEFRAGMENT, Count = 0 });
            return data;
        }

        private static void SanitizeLoadedData(PlayerSaveData data)
        {
            if (data.Items == null)
            {
                data.Items = new List<ItemCountSaveEntry>();
            }

            if (data.DailySupplyUsages == null)
            {
                data.DailySupplyUsages = new List<DailySupplyUsageEntry>();
            }

            if (data.GachaBanners == null)
            {
                data.GachaBanners = new List<GachaBannerSaveEntry>();
            }

            if (data.Equipments == null)
            {
                data.Equipments = new List<EquipmentSaveEntry>();
            }

            int maxUid = 0;
            for (int index = 0; index < data.Equipments.Count; index++)
            {
                EquipmentSaveEntry entry = data.Equipments[index];
                if (entry == null)
                {
                    continue;
                }

                if (entry.Level < 1)
                {
                    entry.Level = 1;
                }

                if (entry.AscendTier < 0)
                {
                    entry.AscendTier = 0;
                }

                if (entry.Uid > maxUid)
                {
                    maxUid = entry.Uid;
                }
            }

            if (data.NextEquipmentUid <= maxUid)
            {
                data.NextEquipmentUid = maxUid + 1;
            }

            if (data.SchemaVersion < 2)
            {
                data.MusicEnabled = true;
                data.MusicVolume = 1f;
                data.SfxEnabled = true;
                data.SfxVolume = 1f;
                data.TargetFrameRate = DEFAULTTARGETFRAMERATE;
                data.SchemaVersion = CURRENTSCHEMAVERSION;
            }
            else if (data.SchemaVersion < 3)
            {
                data.MusicVolume = data.MusicEnabled ? 1f : 0f;
                data.SfxVolume = data.SfxEnabled ? 1f : 0f;
                data.SchemaVersion = CURRENTSCHEMAVERSION;
            }
            else if (data.SchemaVersion < 5)
            {
                data.SchemaVersion = CURRENTSCHEMAVERSION;
            }

            if (string.IsNullOrEmpty(data.WheelDailyResetDateKey))
            {
                data.WheelDailyResetDateKey = GetFiveAmDateKey();
            }

            if (data.WheelDailyFreeUsed < 0)
            {
                data.WheelDailyFreeUsed = 0;
            }

            if (data.WheelDailyAdUsed < 0)
            {
                data.WheelDailyAdUsed = 0;
            }

            if (data.WheelTotalSpins < 0)
            {
                data.WheelTotalSpins = 0;
            }

            if (string.IsNullOrEmpty(data.SevenDayLastLoginDateKey))
            {
                data.SevenDayLastLoginDateKey = GetFiveAmDateKey();
            }

            if (data.SevenDayLoginDays < 1)
            {
                data.SevenDayLoginDays = 1;
            }
            else if (data.SevenDayLoginDays > 7)
            {
                data.SevenDayLoginDays = 7;
            }

            data.SevenDayClaimedMask &= 0x7F;

            if (data.TargetFrameRate != 30 && data.TargetFrameRate != 60)
            {
                data.TargetFrameRate = DEFAULTTARGETFRAMERATE;
            }

            data.MusicVolume = Mathf.Clamp01(data.MusicVolume);
            data.SfxVolume = Mathf.Clamp01(data.SfxVolume);

            if (data.CurrentStamina < 0)
            {
                data.CurrentStamina = 0;
            }

            if (data.LastStaminaRegenUtcSeconds <= 0)
            {
                data.LastStaminaRegenUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }

            if (string.IsNullOrEmpty(data.DailyResetDateKey))
            {
                data.DailyResetDateKey = GetTodayDateKey();
            }
        }

        private static int ResolveDefaultStaminaMax()
        {
            if (GameConfig.IsStartupLoaded && GameConfig.StartupTables != null)
            {
                GameBalanceConfig balance =
                    GameConfig.StartupTables.GameBalanceConfigTable.GetOrDefault(GameDefine.BalanceID.DEFAULT);
                if (balance != null && balance.StaminaMax > 0)
                {
                    return balance.StaminaMax;
                }
            }

            return DEFAULTSTAMINAMAX;
        }

        private static string GetTodayDateKey()
        {
            return DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        private async UniTaskVoid FlushSaveLoopAsync()
        {
            m_isSaving = true;
            try
            {
                do
                {
                    m_hasPendingSave = false;
                    string json = JsonUtility.ToJson(m_data);
                    await m_storage.WriteTextAsync(GameDefine.SaveKey.PLAYERDATA, json);
                }
                while (m_hasPendingSave);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[PlayerSaveModel] 写入本地存档失败：{exception}");
            }
            finally
            {
                m_isSaving = false;
            }
        }
    }
}
