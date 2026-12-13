using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 局内紫装 3 阶觉醒与持续焦土区域调度系统（纯 C# 驱动，归属 BattleSimulation，无渲染也可独立运行）。
    /// </summary>
    public sealed class BattleAwakeningSystem
    {
        private struct ScorchedZoneState
        {
            public PlayerUnit Owner; // 施放该焦土区域的玩家单位。
            public Vector2 Center; // 焦土圆心逻辑坐标。
            public float Radius; // 焦土作用半径。
            public float RemainingDuration; // 剩余持续秒数。
            public float TickAccumulator; // 距离下次灼烧跳伤的累计秒数。
        }

        private const int EMWEAPONID = 5; // 紫·电磁脉冲炮武器 ID。
        private const int FLAMEWEAPONID = 6; // 紫·烈焰榴弹炮武器 ID。
        private const int FROSTWEAPONID = 7; // 紫·寒霜水晶炮武器 ID。
        private const int BURNBUFFID = 301; // 烈焰灼烧 Buff ID。
        private const int FREEZEBUFFID = 307; // 极寒冰冻 Buff ID。
        private const int BOSSSLOWFALLBACKBUFFID = 105; // 首领免疫硬控时的强力减速回退 Buff ID。

        private const int EMBEAMSHOTINTERVAL = 4; // 电磁脉冲炮每发射 4 枪触发 1 次全屏雷束。
        private const float EMBEAMLENGTH = 24f; // 贯穿全屏紫金雷束逻辑长度。
        private const float EMBEAMHALFWIDTH = 1.15f; // 紫金雷束路径命中半宽。
        private const float EMBEAMATKRATIO = 2.6f; // 紫金雷束基础攻击倍率。

        private const int MAXSCORCHEDZONES = 6; // 同屏允许同时存在的焦土圈上限，防止连射堆叠掉帧。
        private const float FLAMEZONERADIUS = 2.6f; // 烈焰焦土圈作用半径。
        private const float FLAMEZONEDURATION = 3.0f; // 烈焰焦土圈持续秒数。
        private const float FLAMEZONETICKINTERVAL = 0.5f; // 烈焰焦土圈周期跳伤间隔秒数。
        private const float FLAMEZONEATKRATIO = 0.55f; // 烈焰焦土圈单次跳伤攻击倍率。

        private const int FROSTNOVAFREEZETHRESHOLD = 5; // 累计冰冻敌人 5 次触发全场寒霜冲击波。
        private const float FROSTNOVARADIUS = 30f; // 全场寒霜冲击波覆盖逻辑半径。
        private const float FROSTNOVAATKRATIO = 2.2f; // 全场寒霜冲击波伤害攻击倍率。

        private const float GLOVESCRITSURGEDURATION = 3.0f; // 紫手套暴击增伤持续秒数。
        private const float GLOVESCRITSURGEBONUS = 0.35f; // 紫手套暴击增伤额外暴伤倍率。
        private const int BATTERYOVERCHARGESHOTS = 8; // 紫电池每射击 8 次触发超载攻速增幅。
        private const float BATTERYOVERCHARGEDURATION = 4.0f; // 紫电池超载攻速持续秒数。
        private const float BATTERYOVERCHARGEBONUS = 0.35f; // 紫电池超载攻速额外百分比增幅。

        private readonly BattleSimulation m_simulation; // 所属纯 C# 战斗模拟世界。
        private readonly List<ScorchedZoneState> m_scorchedZones =
            new List<ScorchedZoneState>(MAXSCORCHEDZONES); // 当前活跃的 3 秒燃烧焦土圈列表。
        private readonly List<CombatUnitBase> m_queryBuffer =
            new List<CombatUnitBase>(32); // 复用敌方单位查询缓冲区（零 GC）。

        private int m_emShotCounter; // 紫·电磁脉冲炮累计开火轮次计数。
        private int m_freezeCounter; // 紫·寒霜水晶炮累计冰冻敌人次数计数。
        private int m_batteryShotCounter; // 紫·核能电池累计射击充能计数。
        private float m_glovesCritSurgeRemaining; // 紫·雷霆手套暴伤增幅剩余秒数。
        private float m_batteryOverchargeRemaining; // 紫·核能电池超载攻速剩余秒数。

        /// <summary>
        /// 构造局内紫装觉醒调度系统。
        /// </summary>
        /// <param name="simulation">所属纯 C# 战斗模拟世界。</param>
        public BattleAwakeningSystem(BattleSimulation simulation)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        /// <summary>紫·电磁脉冲炮 3 阶觉醒雷束释放事件（起点、单位方向、长度）。</summary>
        public event Action<Vector2, Vector2, float> EmBeamTriggered;

        /// <summary>紫·烈焰榴弹炮 3 阶觉醒焦土圈生成事件（圆心、半径、持续秒数）。</summary>
        public event Action<Vector2, float, float> FlameZoneTriggered;

        /// <summary>紫·寒霜水晶炮 3 阶觉醒全场冲击波触发事件（中心、视觉扩散半径）。</summary>
        public event Action<Vector2, float> FrostNovaTriggered;

        /// <summary>获取当前活跃焦土区域数量（供验证与调试观察）。</summary>
        public int ActiveScorchedZoneCount => m_scorchedZones.Count;

        /// <summary>
        /// 玩家完成一轮主武器开火时调用：驱动电磁脉冲炮 4 枪雷束与核能电池 8 枪超载充能。
        /// </summary>
        /// <param name="player">开火的玩家单位。</param>
        /// <param name="weapon">本轮开火使用的武器配置。</param>
        /// <param name="origin">枪口逻辑发射坐标。</param>
        /// <param name="direction">本轮基准瞄准单位方向。</param>
        public void NotifyWeaponFired(
            PlayerUnit player,
            WeaponConfig weapon,
            Vector2 origin,
            Vector2 direction)
        {
            if (player == null || !player.IsAlive || weapon == null)
            {
                return;
            }

            // 1. 紫·核能电池 3 阶觉醒：持续射击充能，每 8 轮开火触发 4 秒 +35% 超载攻速。
            if (player.HasAwakening(EEquipmentAwakeningFlags.BatteryOvercharge))
            {
                m_batteryShotCounter++;
                if (m_batteryShotCounter >= BATTERYOVERCHARGESHOTS)
                {
                    m_batteryShotCounter = 0;
                    m_batteryOverchargeRemaining = BATTERYOVERCHARGEDURATION;
                }
            }

            // 2. 紫·电磁脉冲炮 3 阶觉醒：手持自身 3 阶电磁脉冲炮时，每 4 枪释放贯穿全屏紫金雷束。
            if (weapon.Id == EMWEAPONID &&
                player.HasAwakening(EEquipmentAwakeningFlags.WeaponEmBeam) &&
                player.GetActiveWeaponAscendTier(EMWEAPONID) >= 3)
            {
                m_emShotCounter++;
                if (m_emShotCounter >= EMBEAMSHOTINTERVAL)
                {
                    m_emShotCounter = 0;
                    TriggerEmPiercingBeam(player, origin, direction);
                }
            }
        }

        /// <summary>
        /// 紫·烈焰榴弹炮落点爆炸时调用：若已激活 3 阶觉醒则在落点生成 3 秒燃烧焦土圈。
        /// </summary>
        /// <param name="player">发射榴弹的玩家单位。</param>
        /// <param name="impactPoint">榴弹爆炸落点逻辑坐标。</param>
        public void NotifyFlameGrenadeExploded(PlayerUnit player, Vector2 impactPoint)
        {
            if (player == null ||
                !player.IsAlive ||
                !player.HasAwakening(EEquipmentAwakeningFlags.WeaponFlameZone) ||
                player.GetActiveWeaponAscendTier(FLAMEWEAPONID) < 3)
            {
                return;
            }

            if (m_scorchedZones.Count >= MAXSCORCHEDZONES)
            {
                m_scorchedZones.RemoveAt(0);
            }

            m_scorchedZones.Add(new ScorchedZoneState
            {
                Owner = player,
                Center = impactPoint,
                Radius = FLAMEZONERADIUS,
                RemainingDuration = FLAMEZONEDURATION,
                TickAccumulator = FLAMEZONETICKINTERVAL,
            });

            FlameZoneTriggered?.Invoke(impactPoint, FLAMEZONERADIUS, FLAMEZONEDURATION);
        }

        /// <summary>
        /// 玩家成功对敌人施加冰冻效果时调用：驱动紫·寒霜水晶炮累计 5 次冰冻触发全场寒霜冲击波。
        /// </summary>
        /// <param name="player">施加冰冻的玩家单位。</param>
        public void NotifyEnemyFrozen(PlayerUnit player)
        {
            if (player == null ||
                !player.IsAlive ||
                !player.HasAwakening(EEquipmentAwakeningFlags.WeaponFrostNova) ||
                player.GetActiveWeaponAscendTier(FROSTWEAPONID) < 3)
            {
                return;
            }

            m_freezeCounter++;
            if (m_freezeCounter < FROSTNOVAFREEZETHRESHOLD)
            {
                return;
            }

            m_freezeCounter = 0;
            TriggerFrostNova(player);
        }

        /// <summary>
        /// 玩家对敌方命中暴击时调用：触发或刷新紫·雷霆手套 3 阶觉醒短时暴伤增幅。
        /// </summary>
        /// <param name="player">打出暴击的玩家单位。</param>
        public void NotifyPlayerCritLanded(PlayerUnit player)
        {
            if (player == null ||
                !player.IsAlive ||
                !player.HasAwakening(EEquipmentAwakeningFlags.GlovesCritSurge))
            {
                return;
            }

            m_glovesCritSurgeRemaining = GLOVESCRITSURGEDURATION;
        }

        /// <summary>
        /// 查询当前生效的紫·核能电池超载攻速额外加成（未激活时返回 0）。
        /// </summary>
        /// <param name="player">玩家单位。</param>
        /// <returns>额外攻速百分比加成。</returns>
        public float GetTemporaryAttackSpeedBonus(PlayerUnit player)
        {
            if (player == null || m_batteryOverchargeRemaining <= 0f)
            {
                return 0f;
            }

            return BATTERYOVERCHARGEBONUS;
        }

        /// <summary>
        /// 查询当前生效的紫·雷霆手套短时暴伤额外加成（未激活时返回 0）。
        /// </summary>
        /// <param name="player">玩家单位。</param>
        /// <returns>额外暴击伤害倍率加成。</returns>
        public float GetTemporaryCritDamageBonus(PlayerUnit player)
        {
            if (player == null || m_glovesCritSurgeRemaining <= 0f)
            {
                return 0f;
            }

            return GLOVESCRITSURGEBONUS;
        }

        /// <summary>
        /// 推进一帧觉醒计时器与燃烧焦土圈周期灼烧结算。
        /// </summary>
        /// <param name="deltaTime">战斗逻辑增量秒数。</param>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (m_glovesCritSurgeRemaining > 0f)
            {
                m_glovesCritSurgeRemaining = Mathf.Max(0f, m_glovesCritSurgeRemaining - deltaTime);
            }

            if (m_batteryOverchargeRemaining > 0f)
            {
                m_batteryOverchargeRemaining = Mathf.Max(0f, m_batteryOverchargeRemaining - deltaTime);
            }

            for (int index = m_scorchedZones.Count - 1; index >= 0; index--)
            {
                ScorchedZoneState zone = m_scorchedZones[index];
                zone.RemainingDuration -= deltaTime;
                zone.TickAccumulator += deltaTime;

                if (zone.Owner != null && zone.Owner.IsAlive && zone.TickAccumulator >= FLAMEZONETICKINTERVAL)
                {
                    zone.TickAccumulator -= FLAMEZONETICKINTERVAL;
                    TickScorchedZone(zone);
                }

                if (zone.RemainingDuration <= 0f || zone.Owner == null || !zone.Owner.IsAlive)
                {
                    m_scorchedZones.RemoveAt(index);
                }
                else
                {
                    m_scorchedZones[index] = zone;
                }
            }
        }

        /// <summary>
        /// 清空单局全部觉醒计数、临时增幅与活跃焦土圈。
        /// </summary>
        public void Clear()
        {
            m_scorchedZones.Clear();
            m_queryBuffer.Clear();
            m_emShotCounter = 0;
            m_freezeCounter = 0;
            m_batteryShotCounter = 0;
            m_glovesCritSurgeRemaining = 0f;
            m_batteryOverchargeRemaining = 0f;
            EmBeamTriggered = null;
            FlameZoneTriggered = null;
            FrostNovaTriggered = null;
        }

        private void TriggerEmPiercingBeam(PlayerUnit player, Vector2 origin, Vector2 direction)
        {
            Vector2 unitDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            float beamDamage = player.Attr.Get(EAttrType.Atk) * EMBEAMATKRATIO;

            // 沿枪口发射射线检测路径半宽内的全部存活敌怪并贯穿造成高额伤害。
            m_queryBuffer.Clear();
            m_simulation.UnitManager.QueryEnemiesInRadius(
                player,
                origin + unitDir * (EMBEAMLENGTH * 0.5f),
                EMBEAMLENGTH * 0.6f,
                EUnitTag.None,
                EUnitTag.None,
                m_queryBuffer);

            for (int index = 0; index < m_queryBuffer.Count; index++)
            {
                CombatUnitBase enemy = m_queryBuffer[index];
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                Vector2 toEnemy = enemy.Position - origin;
                float projection = Vector2.Dot(toEnemy, unitDir);
                if (projection < -0.5f || projection > EMBEAMLENGTH)
                {
                    continue;
                }

                Vector2 closestPoint = origin + unitDir * Mathf.Clamp(projection, 0f, EMBEAMLENGTH);
                float perpDist = (enemy.Position - closestPoint).magnitude;
                if (perpDist <= EMBEAMHALFWIDTH + enemy.Radius)
                {
                    enemy.TakeDamage(player, beamDamage);
                }
            }

            m_queryBuffer.Clear();
            EmBeamTriggered?.Invoke(origin, unitDir, EMBEAMLENGTH);
            m_simulation.DisplayBus.Publish(player, "camera_shake");
        }

        private void TickScorchedZone(ScorchedZoneState zone)
        {
            float tickDamage = zone.Owner.Attr.Get(EAttrType.Atk) * FLAMEZONEATKRATIO;
            m_queryBuffer.Clear();
            m_simulation.UnitManager.QueryEnemiesInRadius(
                zone.Owner,
                zone.Center,
                zone.Radius,
                EUnitTag.None,
                EUnitTag.None,
                m_queryBuffer);

            for (int index = 0; index < m_queryBuffer.Count; index++)
            {
                CombatUnitBase enemy = m_queryBuffer[index];
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                DamageRequest dotRequest = new DamageRequest(
                    zone.Owner,
                    enemy,
                    tickDamage,
                    forceCrit: false,
                    ignoreDefense: false,
                    ignoreCrit: true,
                    isDot: true);
                enemy.TakeDamage(dotRequest);

                if (enemy.IsAlive)
                {
                    enemy.Buffs.AddBuff(BURNBUFFID, zone.Owner, 1);
                }
            }

            m_queryBuffer.Clear();
        }

        private void TriggerFrostNova(PlayerUnit player)
        {
            Vector2 novaCenter = new Vector2(0f, 0.5f);
            float novaDamage = player.Attr.Get(EAttrType.Atk) * FROSTNOVAATKRATIO;

            m_queryBuffer.Clear();
            m_simulation.UnitManager.QueryEnemiesInRadius(
                player,
                novaCenter,
                FROSTNOVARADIUS,
                EUnitTag.None,
                EUnitTag.None,
                m_queryBuffer);

            for (int index = 0; index < m_queryBuffer.Count; index++)
            {
                CombatUnitBase enemy = m_queryBuffer[index];
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                enemy.TakeDamage(player, novaDamage);
                if (enemy.IsAlive)
                {
                    int controlBuffID = enemy.HasTag(EUnitTag.StunImmune)
                        ? BOSSSLOWFALLBACKBUFFID
                        : FREEZEBUFFID;
                    enemy.Buffs.AddBuff(controlBuffID, player, 1);
                }
            }

            m_queryBuffer.Clear();
            FrostNovaTriggered?.Invoke(novaCenter, 11f);
            m_simulation.DisplayBus.Publish(player, "camera_shake");
        }
    }
}
