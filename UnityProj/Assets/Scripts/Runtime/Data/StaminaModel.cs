using System;
using AlloyFramework;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 体力业务模型，负责体力自然恢复、离线时间戳补算、消耗与补给增量。
    /// </summary>
    public sealed class StaminaModel : ModelBase
    {
        private const int DEFAULTSTAMINAMAX = 30; // 缺省体力自然恢复上限。
        private const int DEFAULTREGENSECONDS = 720; // 缺省每点体力自然恢复耗时（秒）。
        private const int DEFAULTPERBATTLECOST = 5; // 缺省单局进入消耗体力。

        /// <summary>
        /// 体力点数或上限发生变化时触发（参数：当前体力，自然恢复上限）。
        /// </summary>
        public event Action<int, int> StaminaChanged;

        /// <summary>
        /// 获取自然恢复上限。
        /// </summary>
        public int MaxStamina => ResolveBalanceConfig()?.StaminaMax ?? DEFAULTSTAMINAMAX;

        /// <summary>
        /// 获取每点体力自然恢复所需秒数。
        /// </summary>
        public int RegenIntervalSeconds => ResolveBalanceConfig()?.StaminaRegenSeconds ?? DEFAULTREGENSECONDS;

        /// <summary>
        /// 获取单次挑战关卡消耗的体力点数。
        /// </summary>
        public int PerBattleCost => ResolveBalanceConfig()?.StaminaPerBattle ?? DEFAULTPERBATTLECOST;

        /// <summary>
        /// 获取当前实时体力（自动结算离线/在线自然恢复）。
        /// </summary>
        public int CurrentStamina
        {
            get
            {
                SyncRegen();
                return GetSaveModel().Data.CurrentStamina;
            }
        }

        /// <summary>
        /// 获取当前体力是否已达到或超过自然恢复上限。
        /// </summary>
        public bool IsFull => CurrentStamina >= MaxStamina;

        /// <summary>
        /// 获取距离恢复下 1 点体力的剩余秒数；体力已满时返回 0。
        /// </summary>
        public int SecondsToNextRegen
        {
            get
            {
                SyncRegen();
                PlayerSaveData save = GetSaveModel().Data;
                if (save.CurrentStamina >= MaxStamina)
                {
                    return 0;
                }

                int interval = RegenIntervalSeconds;
                if (interval <= 0)
                {
                    return 0;
                }

                long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                long elapsed = nowUtc - save.LastStaminaRegenUtcSeconds;
                if (elapsed < 0)
                {
                    return interval;
                }

                long remainder = interval - (elapsed % interval);
                return (int)remainder;
            }
        }

        /// <summary>
        /// 主动触发一次基于 UTC 时间戳的体力自然恢复结算。
        /// </summary>
        /// <returns>本次结算使体力值增加时返回 true，否则返回 false。</returns>
        public bool SyncRegen()
        {
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            int maxStamina = MaxStamina;
            int interval = RegenIntervalSeconds;
            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            // 满体力时持续将锚点对齐到当前时间，避免后续扣体力瞬间误补 1 点。
            if (save.CurrentStamina >= maxStamina)
            {
                save.LastStaminaRegenUtcSeconds = nowUtc;
                return false;
            }

            if (interval <= 0 || save.LastStaminaRegenUtcSeconds <= 0)
            {
                save.LastStaminaRegenUtcSeconds = nowUtc;
                return false;
            }

            long elapsed = nowUtc - save.LastStaminaRegenUtcSeconds;
            if (elapsed < interval)
            {
                return false;
            }

            int recovered = (int)(elapsed / interval);
            int before = save.CurrentStamina;
            int target = before + recovered;
            if (target >= maxStamina)
            {
                save.CurrentStamina = maxStamina;
                save.LastStaminaRegenUtcSeconds = nowUtc;
            }
            else
            {
                save.CurrentStamina = target;
                save.LastStaminaRegenUtcSeconds += (long)recovered * interval;
            }

            if (save.CurrentStamina != before)
            {
                saveModel.RequestSave();
                NotifyStaminaChanged(save.CurrentStamina, maxStamina);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 尝试扣除指定点数体力。
        /// </summary>
        /// <param name="amount">需要扣除的正数体力值。</param>
        /// <returns>体力足够并扣除成功返回 true，否则返回 false。</returns>
        public bool TryConsume(int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            SyncRegen();
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            if (save.CurrentStamina < amount)
            {
                return false;
            }

            int maxStamina = MaxStamina;
            bool wasFull = save.CurrentStamina >= maxStamina;
            save.CurrentStamina -= amount;
            if (wasFull && save.CurrentStamina < maxStamina)
            {
                save.LastStaminaRegenUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }

            saveModel.RequestSave();
            NotifyStaminaChanged(save.CurrentStamina, maxStamina);
            return true;
        }

        /// <summary>
        /// 增加体力点数（如激励视频补给、钻石兑换或使用体力电池）。
        /// </summary>
        /// <param name="amount">增加的正数体力值。</param>
        /// <param name="allowOverflow">是否允许超出自然恢复上限。</param>
        public void AddStamina(int amount, bool allowOverflow = true)
        {
            if (amount <= 0)
            {
                return;
            }

            SyncRegen();
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            int maxStamina = MaxStamina;
            int nextValue = save.CurrentStamina + amount;
            if (!allowOverflow && nextValue > maxStamina)
            {
                nextValue = maxStamina;
            }

            if (nextValue == save.CurrentStamina)
            {
                return;
            }

            save.CurrentStamina = nextValue;
            if (save.CurrentStamina >= maxStamina)
            {
                save.LastStaminaRegenUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }

            saveModel.RequestSave();
            NotifyStaminaChanged(save.CurrentStamina, maxStamina);
        }

        protected override void OnDispose()
        {
            StaminaChanged = null;
        }

        private void NotifyStaminaChanged(int current, int max)
        {
            StaminaChanged?.Invoke(current, max);
        }

        private static PlayerSaveModel GetSaveModel()
        {
            return ModelManager.Instance.Get<PlayerSaveModel>();
        }

        private static GameBalanceConfig ResolveBalanceConfig()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.GameBalanceConfigTable.GetOrDefault(GameDefine.BalanceID.DEFAULT);
        }
    }
}
