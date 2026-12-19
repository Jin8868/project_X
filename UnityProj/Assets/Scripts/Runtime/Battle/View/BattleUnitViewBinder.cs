using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 表现层绑定器（可整体拔插）：订阅 CombatUnitBase 与 BattleDisplayBus 事件，同步位置、Spine 动画与特效。
    /// </summary>
    public sealed class BattleUnitViewBinder : IDisposable
    {
        private enum EUnitLocomotionAnim
        {
            None = 0,
            Move = 1,
            Idle = 2,
            Attack = 3,
            Death = 4,
        }

        private sealed class UnitViewBinding
        {
            public CombatUnitBase Unit; // 绑定的逻辑单位。
            public ArtConfig ArtConfig; // 美术配置引用。
            public IInstanceHandle InstanceHandle; // YooAsset 预制体实例句柄。
            public Transform ViewTransform; // 视图根节点。
            public SkeletonAnimation Spine; // 骨架动画组件（可为空）。
            public MeshFilter SpineMeshFilter; // 骨架网格过滤器缓存（供冲锋残影零开销抓帧）。
            public MeshRenderer SpineMeshRenderer; // 骨架网格渲染器缓存（供冲锋残影共享材质与排序）。
            public Spine.Bone MouthBone; // 首领口部骨骼（用于对齐吐火球发射口与蓄力光效）。
            public ToyMonsterView MonsterView; // 可选怪物血条视图组件。
            public CancellationTokenSource LoadCancellation; // 异步加载取消源。
            public Spine.TrackEntry AttackTrack; // 当前播放中的攻击轨道（用于判完切回待机）。
            public EUnitLocomotionAnim AnimState; // 当前 Spine 动画状态，避免每帧重复重启轨道。
            public float BaseScale; // 单位默认视觉缩放值。
            public int SlashMirrorToggle; // 首领近战爪击左右镜像翻转计数。
            public float BossSwipeDir; // 首领当前近战挥爪方向（+1 左向右，-1 右向左）。
            public float BossMeleeFxDelay; // 首领近战爪痕对齐 Spine 打击帧的剩余延迟秒数（<=0 表示无待触发）。
            public float BossDashVfxRemaining; // 首领冲锋残影与烟尘持续发射的剩余秒数。
            public float BossDashEmitTimer; // 首领冲锋下一次发射残影与烟尘的计时器（秒）。
            public Vector2 BossDashDirection; // 首领当前冲锋方向缓存。
            public SpriteRenderer FreezeRenderer; // 怪物冰冻冰块笼渲染器。
            public GameObject BurnBadgeRoot; // 怪物头顶灼烧 Debuff 徽章槽位根节点。
            public SpriteRenderer BurnRenderer; // 怪物灼烧图标渲染器。
            public GameObject ArmorBreakBadgeRoot; // 怪物头顶破甲 Debuff 徽章槽位根节点。
            public SpriteRenderer ArmorBreakRenderer; // 怪物破甲图标渲染器。
            public SpriteRenderer VulnRenderer; // 怪物弱点易伤靶环渲染器。
            public SpriteRenderer SlowRenderer; // 怪物脚底减速粘液圈渲染器。
            public bool IsFrozenVisual; // 当前是否处于冰冻定身视觉态。
            public bool IsReleased; // 是否已释放，防止异步回调晚到回写。
        }

        private const float MONSTERDEPTHBASEZ = 0.20f; // 怪物基础正深度偏移，保证所有怪物严格渲染在城墙（Z=0）后方。
        private const int MONSTERSPINESORTINGORDER = 2; // 普通/精英怪物骨架渲染层级（位于城墙 4 后方）。
        private const int BOSSSPINESORTINGORDER = 5; // 首领骨架渲染层级（高于城墙 4、低于主角 6 与血条 8，防止爪击被城墙裁切）。
        private const float DEPTHSORTYSCALE = 0.01f; // 按 Y 轴换算正交深度排序的系数（越靠下 Z 越小越靠前）。
        private const float DEPTHSORTTIEBREAKERSTEP = 0.00001f; // 同坐标单位按 InstanceID 破平局的微量 Z 步长。
        private const int DEPTHSORTTIEBREAKERMOD = 1000; // InstanceID 取模周期，保证 Z 偏移留在极小安全范围内。
        private const string FALLBACKIDLEANIMNAME = "preview"; // 无独立 idle 轨时的兜底待机呼吸动画名。
        private const float DEBUFFROWBASEY = 1.78f; // 普通/精英怪头顶居中 Debuff 徽章行高度。
        private const float DEBUFFROWBOSSY = 2.54f; // Boss 头顶血条上方 Debuff 徽章行高度。
        private const float DEBUFFROWSPACINGX = 0.52f; // 头顶 Debuff 徽章行水平间距。
        private const float DEBUFFBADGESIZE = 0.46f; // 头顶 Debuff 圆角底框世界尺寸。
        private const float DEBUFFICONSCALE = 0.28f; // 徽章内部状态图标缩放（256px@200PPU -> 0.36 贴合 0.46 底框）。
        private const string FREEZEFXLOCATION = "Textures/Battle/Fx/Fx_Status_Freeze"; // 冰冻冰块笼贴图地址。
        private const string BURNFXLOCATION = "Textures/Battle/Fx/Fx_Status_Burn"; // 灼烧火焰贴图地址。
        private const string ARMORBREAKFXLOCATION = "Textures/Battle/Fx/Fx_Status_ArmorBreak"; // 破甲碎盾贴图地址。
        private const string VULNFXLOCATION = "Textures/Battle/Fx/Fx_Status_Vuln"; // 弱点易伤靶环贴图地址。
        private const string SLOWFXLOCATION = "Textures/Battle/Fx/Fx_Status_Slow"; // 脚底减速粘液圈贴图地址。
        private const float BOSSMELEEFXIMPACTDELAY = 0.20f; // 首领近战爪光对齐 Spine attack 挥爪打击帧的延迟秒数。
        private const float BOSSDASHVFXDURATION = 0.45f; // 首领冲锋残影与烟尘持续发射总时长（秒）。
        private const float BOSSDASHEMITINTERVAL = 0.065f; // 首领冲锋每隔多少秒生成一枚残影与一簇烟尘。
        private const float BOSSDASHWARNLENGTH = 2.75f; // 首领冲锋预警红毯默认长度（与 6*0.45 冲锋距离对齐）。

        private static readonly Color m_freezeTintColor = new Color(0.62f, 0.90f, 1f, 1f); // 冰冻时怪物骨架偏冰蓝着色。

        private readonly BattleSimulation m_simulation; // 监听的纯 C# 战斗世界。
        private readonly BattleConfigRepository m_repository; // 美术配置与 animMap 查询仓库。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步 Spine 倍速与冻结）。
        private readonly Transform m_viewRoot; // 战斗视图父节点。
        private readonly BattleResourceCache m_resourceCache; // 预加载资源缓存（用于按怪替换 Spine 骨骼数据）。
        private readonly bool m_skipPlayerUnitView; // 是否跳过己方主控单位预制体实例化（由场景内士兵与城墙承接）。
        private readonly Dictionary<CombatUnitBase, UnitViewBinding> m_bindings =
            new Dictionary<CombatUnitBase, UnitViewBinding>(); // 逻辑单位到视图绑定的映射。
        private readonly List<IAssetHandle<Sprite>> m_statusSpriteHandles =
            new List<IAssetHandle<Sprite>>(6); // 怪物状态贴图的资源句柄。
        private readonly CancellationTokenSource m_statusLoadCancellation =
            new CancellationTokenSource(); // 状态贴图异步加载取消源。
        private BattleBossSkillVfxRenderer m_bossSkillVfx; // 霸王龙 Boss 技能多层程序化特效渲染器。
        private Sprite m_freezeSprite; // 冰冻冰块笼精灵。
        private Sprite m_burnSprite; // 灼烧火焰精灵。
        private Sprite m_armorBreakSprite; // 破甲碎盾精灵。
        private Sprite m_vulnSprite; // 弱点易伤靶环精灵。
        private Sprite m_slowSprite; // 脚底减速粘液圈精灵。
        private Texture2D m_debuffBadgeTexture; // 头顶 Debuff 圆角徽章程序化底框纹理。
        private Sprite m_debuffBadgeSprite; // 头顶 Debuff 圆角徽章底框精灵。
        private IUnitHitFeedback m_hitFeedback; // 可替换的单位受击视觉反馈策略（默认闪红）。
        private bool m_isDisposed; // 是否已彻底解绑释放。

        /// <summary>
        /// 构造表现层绑定器并开始订阅战斗世界事件。
        /// </summary>
        /// <param name="simulation">纯 C# 战斗逻辑世界。</param>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="timeSource">单一战斗时间源。</param>
        /// <param name="viewRoot">视图节点挂点（可为空）。</param>
        /// <param name="resourceCache">可选关卡预加载资源缓存（用于替换怪物 SkeletonDataAsset）。</param>
        /// <param name="skipPlayerUnitView">是否跳过 PlayerUnit 的预制体实例化。</param>
        /// <param name="hitFeedback">可选受击视觉反馈策略实现（为空时使用默认 Spine 闪红）。</param>
        public BattleUnitViewBinder(
            BattleSimulation simulation,
            BattleConfigRepository repository,
            IBattleTimeSource timeSource,
            Transform viewRoot = null,
            BattleResourceCache resourceCache = null,
            bool skipPlayerUnitView = false,
            IUnitHitFeedback hitFeedback = null)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_timeSource = timeSource;
            m_viewRoot = viewRoot;
            m_resourceCache = resourceCache;
            m_skipPlayerUnitView = skipPlayerUnitView;
            m_hitFeedback = hitFeedback ?? new SpineHitFlashFeedback();

            m_simulation.UnitManager.UnitRegistered += HandleUnitRegistered;
            m_simulation.UnitManager.UnitUnregistered += HandleUnitUnregistered;
            m_simulation.DisplayBus.DisplayEventRaised += HandleGlobalDisplayEvent;
            if (m_timeSource != null)
            {
                m_timeSource.EffectiveTimeScaleChanged += HandleEffectiveTimeScaleChanged;
            }

            if (m_viewRoot != null)
            {
                BuildDebuffBadgeSprite();
                m_bossSkillVfx = new BattleBossSkillVfxRenderer(m_viewRoot, m_timeSource);
            }

            if (m_viewRoot != null && ResourceManager.Instance.IsReady)
            {
                PreloadStatusFxSpritesAsync().Forget();
            }
        }

        /// <summary>
        /// 当表现层收到语义表现事件（如震屏、吼叫、红圈）时对外转发给镜头/音效/特效表现系统。
        /// </summary>
        public event Action<CombatUnitBase, string> DisplayCueTriggered;

        /// <summary>
        /// 当任意已绑定战斗单位受击掉血时触发（参数：受击单位、攻击者、最终伤害、是否暴击）。
        /// </summary>
        public event Action<CombatUnitBase, CombatUnitBase, float, bool> UnitDamaged;

        /// <summary>
        /// 当任意已绑定战斗单位获得治疗回血时触发（参数：受治疗单位、实际回血量）。
        /// </summary>
        public event Action<CombatUnitBase, float> UnitHealed;

        /// <summary>
        /// 替换运行时的单位受击视觉反馈策略（自动清理旧策略残留状态）。
        /// </summary>
        /// <param name="hitFeedback">新的受击反馈实现；传 null 表示禁用受击反馈。</param>
        public void SetHitFeedback(IUnitHitFeedback hitFeedback)
        {
            m_hitFeedback?.Clear();
            m_hitFeedback = hitFeedback;
        }

        /// <summary>
        /// 每渲染帧同步全部已绑定逻辑单位的坐标到表现节点（附带确定性深度排序消除重叠闪烁）。
        /// </summary>
        public void SyncTransforms()
        {
            if (m_isDisposed)
            {
                return;
            }

            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                UnitViewBinding binding = pair.Value;
                if (binding.ViewTransform == null)
                {
                    continue;
                }

                Vector3 renderPos = ComputeRenderPosition(binding.Unit);
                Vector3 renderScale = Vector3.one * (binding.BaseScale > 0f ? binding.BaseScale : 1f);
                binding.ViewTransform.position = renderPos;
                binding.ViewTransform.localScale = renderScale;
                binding.ViewTransform.localRotation = Quaternion.identity;

                // 首领动作与待机姿态完全由 Spine 动画驱动，表现层仅同步口部骨骼发射点与蓄力特效锚点。
                if (binding.Unit.HasTag(EUnitTag.Boss))
                {
                    Vector2 mouthPos = ComputeBossMouthWorldPosition(binding);
                    binding.Unit.SetLaunchOrigin(mouthPos);
                    m_bossSkillVfx?.UpdateMouthChargeAnchor(binding.Unit, mouthPos);
                }

                SyncLocomotionAnimation(binding);
            }
        }

        /// <summary>
        /// 每渲染帧推进受击视觉反馈状态（如闪红淡出还原）。
        /// </summary>
        /// <param name="scaledDeltaTime">受战斗时间源缩放后的帧间隔（秒）。</param>
        public void TickFeedback(float scaledDeltaTime)
        {
            if (m_isDisposed)
            {
                return;
            }

            m_hitFeedback?.Tick(scaledDeltaTime);

            if (scaledDeltaTime > 0f)
            {
                TickStatusVisualAnimations(scaledDeltaTime);
                TickBossPendingVfx(scaledDeltaTime);
                m_bossSkillVfx?.Tick(scaledDeltaTime);
            }
        }

        /// <summary>
        /// 整体拔除表现层：取消全部订阅并释放已加载的视图实例句柄（不影响逻辑世界运行）。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_statusLoadCancellation.Cancel();
            m_statusLoadCancellation.Dispose();
            m_simulation.UnitManager.UnitRegistered -= HandleUnitRegistered;
            m_simulation.UnitManager.UnitUnregistered -= HandleUnitUnregistered;
            m_simulation.DisplayBus.DisplayEventRaised -= HandleGlobalDisplayEvent;
            if (m_timeSource != null)
            {
                m_timeSource.EffectiveTimeScaleChanged -= HandleEffectiveTimeScaleChanged;
            }

            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                ReleaseBinding(pair.Value);
            }

            for (int index = 0; index < m_statusSpriteHandles.Count; index++)
            {
                m_statusSpriteHandles[index]?.Dispose();
            }

            m_statusSpriteHandles.Clear();
            m_freezeSprite = null;
            m_burnSprite = null;
            m_armorBreakSprite = null;
            m_vulnSprite = null;
            m_slowSprite = null;
            m_bossSkillVfx?.Dispose();
            m_bossSkillVfx = null;
            if (m_debuffBadgeSprite != null)
            {
                UnityEngine.Object.Destroy(m_debuffBadgeSprite);
                m_debuffBadgeSprite = null;
            }

            if (m_debuffBadgeTexture != null)
            {
                UnityEngine.Object.Destroy(m_debuffBadgeTexture);
                m_debuffBadgeTexture = null;
            }

            m_hitFeedback?.Clear();
            m_bindings.Clear();
            DisplayCueTriggered = null;
            UnitDamaged = null;
            UnitHealed = null;
        }

        private void HandleUnitRegistered(CombatUnitBase unit)
        {
            if (m_isDisposed || unit == null || m_bindings.ContainsKey(unit))
            {
                return;
            }

            ArtConfig artConfig;
            m_repository.TryGetArt(unit.ArtID, out artConfig);

            UnitViewBinding binding = new UnitViewBinding
            {
                Unit = unit,
                ArtConfig = artConfig,
                LoadCancellation = new CancellationTokenSource(),
            };
            m_bindings.Add(unit, binding);

            unit.OnHurtDetailed += HandleUnitHurtDetailed;
            unit.OnHealed += HandleUnitHealed;
            unit.OnDeath += HandleUnitDeath;
            unit.OnCastStart += HandleUnitCastStart;
            unit.Buffs.OnBuffAdded += HandleUnitBuffChanged;
            unit.Buffs.OnBuffRemoved += HandleUnitBuffChanged;

            if (m_skipPlayerUnitView && unit is PlayerUnit)
            {
                return;
            }

            if (artConfig != null &&
                !string.IsNullOrWhiteSpace(artConfig.PrefabPath) &&
                ResourceManager.Instance.IsReady)
            {
                LoadUnitViewAsync(binding).Forget();
            }
        }

        private void HandleUnitUnregistered(CombatUnitBase unit)
        {
            UnitViewBinding binding;
            if (unit == null || !m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            m_bindings.Remove(unit);
            ReleaseBinding(binding);
        }

        private async UniTaskVoid LoadUnitViewAsync(UnitViewBinding binding)
        {
            CancellationToken token = binding.LoadCancellation.Token;
            IInstanceHandle instanceHandle = null;
            try
            {
                instanceHandle = await ResourceManager.Instance.InstantiateAsync(
                    binding.ArtConfig.PrefabPath,
                    m_viewRoot,
                    cancellationToken: token);

                if (binding.IsReleased || m_isDisposed || token.IsCancellationRequested)
                {
                    instanceHandle.Dispose();
                    return;
                }

                binding.InstanceHandle = instanceHandle;
                binding.ViewTransform = instanceHandle.Instance.transform;
                binding.BaseScale = ResolveUnitScale(binding.Unit);
                binding.ViewTransform.position = ComputeRenderPosition(binding.Unit);
                binding.ViewTransform.localScale = Vector3.one * binding.BaseScale;
                binding.MonsterView = instanceHandle.Instance.GetComponent<ToyMonsterView>();
                binding.Spine = binding.MonsterView != null
                    ? binding.MonsterView.Spine
                    : instanceHandle.Instance.GetComponentInChildren<SkeletonAnimation>(true);

                // 按 art 配置绑定 Spine 骨骼数据并播放常态动画，同步当前战斗倍速。
                if (binding.Spine != null)
                {
                    ApplySkeletonDataIfPreloaded(binding);
                    binding.SpineMeshFilter = binding.Spine.GetComponent<MeshFilter>();
                    binding.SpineMeshRenderer = binding.Spine.GetComponent<MeshRenderer>();
                    ApplyBossOrMonsterSortingOrder(binding);
                    ApplyTimeScaleToSpine(binding.Spine);
                    CacheBossMouthBone(binding);
                    binding.AnimState = EUnitLocomotionAnim.None;
                    SyncLocomotionAnimation(binding);
                }

                if (binding.Unit.HasTag(EUnitTag.Boss))
                {
                    binding.Unit.SetLaunchOrigin(ComputeBossMouthWorldPosition(binding));
                }

                RefreshUnitStatusVisuals(binding);

                if (binding.MonsterView != null)
                {
                    binding.MonsterView.SyncHealth(
                        binding.Unit.Attr.CurrentHp,
                        binding.Unit.Attr.Get(EAttrType.MaxHp),
                        showHealthBar: binding.Unit.HasTag(EUnitTag.Boss));
                }
            }
            catch (OperationCanceledException)
            {
                instanceHandle?.Dispose();
            }
            catch (Exception exception)
            {
                instanceHandle?.Dispose();
                AlloyDebug.Error($"[BattleView] 加载单位视图失败 artId={binding.Unit.ArtID}：{exception}");
            }
        }

        private void HandleUnitHurtDetailed(
            CombatUnitBase unit,
            CombatUnitBase attacker,
            float damage,
            bool isCrit)
        {
            UnitViewBinding binding;
            if (!m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            if (binding.MonsterView != null)
            {
                binding.MonsterView.SyncHealth(
                    unit.Attr.CurrentHp,
                    unit.Attr.Get(EAttrType.MaxHp),
                    showHealthBar: unit.HasTag(EUnitTag.Boss));
            }

            UnitDamaged?.Invoke(unit, attacker, damage, isCrit);

            // 怪物受击不再打断移动动画播放硬直受击动作，统一交由可替换的受击视觉反馈策略处理。
            if (binding.Spine != null)
            {
                m_hitFeedback?.TriggerHit(binding.Spine, unit, damage, isCrit);
            }

            if (binding.ArtConfig != null && !string.IsNullOrWhiteSpace(binding.ArtConfig.HitFx))
            {
                DisplayCueTriggered?.Invoke(unit, binding.ArtConfig.HitFx);
            }
        }

        private void HandleUnitHealed(CombatUnitBase unit, float healAmount)
        {
            UnitViewBinding binding;
            if (!m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            if (binding.MonsterView != null)
            {
                binding.MonsterView.SyncHealth(
                    unit.Attr.CurrentHp,
                    unit.Attr.Get(EAttrType.MaxHp),
                    showHealthBar: unit.HasTag(EUnitTag.Boss));
            }

            UnitHealed?.Invoke(unit, healAmount);
        }

        private void HandleUnitDeath(CombatUnitBase unit, CombatUnitBase killer)
        {
            UnitViewBinding binding;
            if (!m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            binding.AnimState = EUnitLocomotionAnim.Death;
            binding.AttackTrack = null;
            binding.BossDashVfxRemaining = 0f;
            m_bossSkillVfx?.CancelMouthCharge(unit);
            ClearUnitStatusVisuals(binding);
            if (binding.Spine != null && binding.ArtConfig != null &&
                !string.IsNullOrWhiteSpace(binding.ArtConfig.AnimDeath))
            {
                PlaySpineAnimation(binding.Spine, binding.ArtConfig.AnimDeath, loop: false);
            }

            if (binding.ArtConfig != null && !string.IsNullOrWhiteSpace(binding.ArtConfig.DeathFx))
            {
                DisplayCueTriggered?.Invoke(unit, binding.ArtConfig.DeathFx);
            }
        }

        private void HandleUnitCastStart(CombatUnitBase unit, string semanticAnimKey)
        {
            UnitViewBinding binding;
            if (!m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            // recover 语义表示技能收招回归常态，立即释放攻击锁以便下一帧无缝切回 move 或 idle（绝不卡住滑步）。
            if (string.Equals(semanticAnimKey, "recover", StringComparison.Ordinal))
            {
                binding.AttackTrack = null;
                binding.AnimState = EUnitLocomotionAnim.None;
                SyncLocomotionAnimation(binding);
                return;
            }

            // 行为只传语义名（如 attack / skill1 / roar），表现层经 ArtConfig.anim_map 映射直接播放 Spine 动画。
            string spineAnimName = m_repository.ResolveSpineAnimationName(unit.ArtID, semanticAnimKey);
            if (binding.Spine != null && !string.IsNullOrWhiteSpace(spineAnimName))
            {
                // 行进间触发的瞬发远程技（非施法停步态）叠加在轨道 1 播上半身喷吐，轨道 0 保持双腿正常走路不滑步。
                bool isMovingInstantCast = !unit.IsCasting && unit.IsAdvancing &&
                    string.Equals(semanticAnimKey, "skill3", StringComparison.Ordinal);
                if (isMovingInstantCast)
                {
                    PlaySpineOverlayAnimation(binding.Spine, spineAnimName);
                }
                else
                {
                    binding.AnimState = EUnitLocomotionAnim.Attack;
                    binding.AttackTrack = PlaySpineAnimation(binding.Spine, spineAnimName, loop: false);
                }
            }

            // 首领远程蓄力起手时在口部骨骼挂接动态聚能涡流特效（瞬发移动吐弹无需长蓄力涡流）。
            if (unit.HasTag(EUnitTag.Boss) &&
                string.Equals(semanticAnimKey, "skill1", StringComparison.Ordinal))
            {
                m_bossSkillVfx?.SpawnMouthCharge(unit, ComputeBossMouthWorldPosition(binding), 0.78f);
            }
        }

        private void HandleGlobalDisplayEvent(CombatUnitBase source, string eventName)
        {
            HandleBossDisplayCue(source, eventName);
            DisplayCueTriggered?.Invoke(source, eventName);
        }

        private void HandleEffectiveTimeScaleChanged(float effectiveTimeScale)
        {
            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                UnitViewBinding binding = pair.Value;
                if (binding.Spine != null)
                {
                    binding.Spine.timeScale = binding.IsFrozenVisual ? 0f : effectiveTimeScale;
                }
            }
        }

        private void ApplyTimeScaleToSpine(SkeletonAnimation spine)
        {
            if (spine != null && m_timeSource != null)
            {
                spine.timeScale = m_timeSource.EffectiveTimeScale;
            }
        }

        private void HandleUnitBuffChanged(CombatUnitBase unit, BuffInstance instance)
        {
            UnitViewBinding binding;
            if (m_isDisposed || unit == null || !m_bindings.TryGetValue(unit, out binding))
            {
                return;
            }

            RefreshUnitStatusVisuals(binding);
        }

        private async UniTaskVoid PreloadStatusFxSpritesAsync()
        {
            CancellationToken token = m_statusLoadCancellation.Token;
            m_freezeSprite = await LoadStatusSpriteAsync(FREEZEFXLOCATION, token);
            m_burnSprite = await LoadStatusSpriteAsync(BURNFXLOCATION, token);
            m_armorBreakSprite = await LoadStatusSpriteAsync(ARMORBREAKFXLOCATION, token);
            m_vulnSprite = await LoadStatusSpriteAsync(VULNFXLOCATION, token);
            m_slowSprite = await LoadStatusSpriteAsync(SLOWFXLOCATION, token);

            if (m_isDisposed || token.IsCancellationRequested)
            {
                return;
            }

            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                RefreshUnitStatusVisuals(pair.Value);
            }
        }

        private async UniTask<Sprite> LoadStatusSpriteAsync(string location, CancellationToken token)
        {
            try
            {
                IAssetHandle<Sprite> handle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                    location,
                    cancellationToken: token);
                if (m_isDisposed || token.IsCancellationRequested)
                {
                    handle.Dispose();
                    return null;
                }

                m_statusSpriteHandles.Add(handle);
                return handle.Asset;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleUnitView] 加载怪物状态贴图失败 '{location}'：{exception.Message}");
                return null;
            }
        }

        private void RefreshUnitStatusVisuals(UnitViewBinding binding)
        {
            if (binding == null || binding.ViewTransform == null || binding.Unit == null || !binding.Unit.IsAlive)
            {
                return;
            }

            BuffContainer buffs = binding.Unit.Buffs;
            bool isFrozen = buffs.HasStatusTag("freeze");
            bool isBurning = buffs.HasStatusTag("burn");
            bool isArmorBroken = buffs.HasStatusTag("armor_break");
            bool isVulnerable = buffs.HasStatusTag("vuln") || buffs.HasStatusTag("weaken");
            bool isSlowed = buffs.HasStatusTag("slow");

            // 1. 冰冻：半透明冰块笼 + 冻结 Spine 动画 + 骨架偏冰蓝染色。
            ToggleStatusRenderer(
                ref binding.FreezeRenderer,
                binding.ViewTransform,
                "StatusFx_Freeze",
                m_freezeSprite,
                isFrozen,
                new Vector3(0f, 0.70f, -0.020f),
                new Vector3(1.06f, 1.06f, 1f),
                10);
            if (binding.IsFrozenVisual != isFrozen)
            {
                binding.IsFrozenVisual = isFrozen;
                if (binding.Spine != null)
                {
                    float baseScale = m_timeSource != null ? m_timeSource.EffectiveTimeScale : 1f;
                    binding.Spine.timeScale = isFrozen ? 0f : baseScale;
                    ApplySkeletonTint(binding.Spine, isFrozen ? m_freezeTintColor : Color.white);
                }
            }

            // 2. 灼烧 & 3. 破甲：统一归入怪物头顶正上方居中排列的红框 Debuff 徽章栏（避免像头上冒火生气）。
            float badgeRowY = binding.Unit.HasTag(EUnitTag.Boss) ? DEBUFFROWBOSSY : DEBUFFROWBASEY;
            int activeBadgeCount = (isBurning ? 1 : 0) + (isArmorBroken ? 1 : 0);
            int badgeCursor = 0;

            float burnOffsetX = ComputeDebuffSlotOffsetX(badgeCursor, activeBadgeCount);
            if (isBurning)
            {
                badgeCursor++;
            }

            ToggleDebuffBadge(
                ref binding.BurnBadgeRoot,
                ref binding.BurnRenderer,
                binding.ViewTransform,
                "StatusBadge_Burn",
                m_burnSprite,
                isBurning,
                new Vector3(burnOffsetX, badgeRowY, -0.025f));

            float armorOffsetX = ComputeDebuffSlotOffsetX(badgeCursor, activeBadgeCount);
            ToggleDebuffBadge(
                ref binding.ArmorBreakBadgeRoot,
                ref binding.ArmorBreakRenderer,
                binding.ViewTransform,
                "StatusBadge_ArmorBreak",
                m_armorBreakSprite,
                isArmorBroken,
                new Vector3(armorOffsetX, badgeRowY, -0.025f));

            // 4. 弱点易伤：怪物躯干缓慢旋转亮红靶环。
            ToggleStatusRenderer(
                ref binding.VulnRenderer,
                binding.ViewTransform,
                "StatusFx_Vuln",
                m_vulnSprite,
                isVulnerable,
                new Vector3(0f, 0.72f, -0.018f),
                new Vector3(0.78f, 0.78f, 1f),
                9);

            // 5. 粘液减速：怪物脚底铺设冒泡粘液水洼（渲染层级 0，严格低于怪物影子 1 与骨架 2）。
            ToggleStatusRenderer(
                ref binding.SlowRenderer,
                binding.ViewTransform,
                "StatusFx_Slow",
                m_slowSprite,
                isSlowed,
                new Vector3(0f, 0.04f, 0.02f),
                new Vector3(1.05f, 1.05f, 1f),
                0);
        }

        private void ClearUnitStatusVisuals(UnitViewBinding binding)
        {
            if (binding == null)
            {
                return;
            }

            if (binding.IsFrozenVisual)
            {
                binding.IsFrozenVisual = false;
                if (binding.Spine != null)
                {
                    ApplyTimeScaleToSpine(binding.Spine);
                    ApplySkeletonTint(binding.Spine, Color.white);
                }
            }

            SetRendererActive(binding.FreezeRenderer, false);
            SetObjectActive(binding.BurnBadgeRoot, false);
            SetObjectActive(binding.ArmorBreakBadgeRoot, false);
            SetRendererActive(binding.VulnRenderer, false);
            SetRendererActive(binding.SlowRenderer, false);
        }

        private void TickStatusVisualAnimations(float scaledDeltaTime)
        {
            float vulnRotDelta = 48f * scaledDeltaTime;

            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                UnitViewBinding binding = pair.Value;
                if (binding.VulnRenderer != null && binding.VulnRenderer.gameObject.activeSelf)
                {
                    binding.VulnRenderer.transform.Rotate(0f, 0f, -vulnRotDelta);
                }
            }
        }

        private void TickBossPendingVfx(float scaledDeltaTime)
        {
            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                UnitViewBinding binding = pair.Value;
                if (binding.Unit == null || !binding.Unit.IsAlive)
                {
                    binding.BossMeleeFxDelay = 0f;
                    binding.BossDashVfxRemaining = 0f;
                    continue;
                }

                if (binding.BossMeleeFxDelay > 0f)
                {
                    binding.BossMeleeFxDelay -= scaledDeltaTime;
                    if (binding.BossMeleeFxDelay <= 0f)
                    {
                        Vector2 wallImpactPos = new Vector2(
                            binding.Unit.Position.x,
                            binding.Unit.Position.y - 0.08f);
                        m_bossSkillVfx?.SpawnClawSlash(wallImpactPos, binding.BossSwipeDir, scale: 1.22f);
                        m_simulation.DisplayBus.Publish(binding.Unit, "boss_melee_impact");
                    }
                }

                // 冲锋持续期间按固定节奏生成 Spine 实时姿势残影与脚底卷起烟尘。
                if (binding.BossDashVfxRemaining > 0f)
                {
                    binding.BossDashVfxRemaining -= scaledDeltaTime;
                    binding.BossDashEmitTimer -= scaledDeltaTime;
                    if (binding.BossDashEmitTimer <= 0f)
                    {
                        binding.BossDashEmitTimer = BOSSDASHEMITINTERVAL;
                        EmitBossDashTrailSample(binding, dustScale: 0.92f);
                    }
                }
            }
        }

        private void EmitBossDashTrailSample(UnitViewBinding binding, float dustScale)
        {
            if (binding == null || binding.Unit == null || m_bossSkillVfx == null)
            {
                return;
            }

            Vector2 dashDir = binding.BossDashDirection.sqrMagnitude > 0.0001f
                ? binding.BossDashDirection
                : Vector2.down;
            m_bossSkillVfx.SpawnDashDustBurst(binding.Unit.Position, dashDir, scale: dustScale);
            if (binding.Spine != null && binding.SpineMeshFilter != null && binding.SpineMeshRenderer != null)
            {
                m_bossSkillVfx.SpawnSpineAfterimage(
                    binding.SpineMeshFilter,
                    binding.SpineMeshRenderer,
                    binding.Spine.transform,
                    duration: 0.24f);
            }
        }

        private static void CacheBossMouthBone(UnitViewBinding binding)
        {
            if (binding == null || binding.Spine == null || binding.Spine.Skeleton == null ||
                binding.Unit == null || !binding.Unit.HasTag(EUnitTag.Boss))
            {
                return;
            }

            binding.MouthBone = binding.Spine.Skeleton.FindBone("jaw") ??
                binding.Spine.Skeleton.FindBone("skull");
        }

        private static Vector2 ComputeBossMouthWorldPosition(UnitViewBinding binding)
        {
            if (binding == null || binding.Unit == null)
            {
                return Vector2.zero;
            }

            if (binding.Spine != null && binding.MouthBone != null)
            {
                Vector3 worldPos = binding.Spine.transform.TransformPoint(
                    binding.MouthBone.AppliedPose.WorldX,
                    binding.MouthBone.AppliedPose.WorldY,
                    0f);
                return new Vector2(worldPos.x, worldPos.y - 0.12f);
            }

            return binding.Unit.Position + new Vector2(0f, 0.95f);
        }

        private void HandleBossDisplayCue(CombatUnitBase source, string eventName)
        {
            if (m_isDisposed || m_viewRoot == null || source == null || !source.HasTag(EUnitTag.Boss))
            {
                return;
            }

            UnitViewBinding binding;
            if (!m_bindings.TryGetValue(source, out binding))
            {
                return;
            }

            if (string.Equals(eventName, "boss_ranged_fire", StringComparison.Ordinal))
            {
                m_bossSkillVfx?.CancelMouthCharge(source);
                m_bossSkillVfx?.SpawnMouthFireBurst(ComputeBossMouthWorldPosition(binding), Vector2.down);
            }
            else if (string.Equals(eventName, "boss_melee_hit", StringComparison.Ordinal))
            {
                binding.BossSwipeDir = (binding.SlashMirrorToggle++ % 2) == 0 ? 1f : -1f;
                binding.BossMeleeFxDelay = BOSSMELEEFXIMPACTDELAY;
            }
            else if (string.Equals(eventName, "boss_dash_warn", StringComparison.Ordinal))
            {
                Vector2 dashDir = source.ForwardDirection.sqrMagnitude > 0.0001f
                    ? source.ForwardDirection.normalized
                    : Vector2.down;
                binding.BossDashDirection = dashDir;
                m_bossSkillVfx?.SpawnDashWarningLane(
                    source.Position,
                    dashDir,
                    laneLength: BOSSDASHWARNLENGTH,
                    duration: 0.78f);
                m_bossSkillVfx?.SpawnShockwavePulse(
                    source.Position,
                    maxRadius: 1.55f,
                    duration: 0.62f,
                    ringColor: new Color(1f, 0.24f, 0.10f, 0.94f),
                    doubleRing: false);
            }
            else if (string.Equals(eventName, "boss_dash_start", StringComparison.Ordinal))
            {
                Vector2 dashDir = source.ForwardDirection.sqrMagnitude > 0.0001f
                    ? source.ForwardDirection.normalized
                    : Vector2.down;
                binding.BossDashDirection = dashDir;
                binding.BossDashVfxRemaining = BOSSDASHVFXDURATION;
                binding.BossDashEmitTimer = BOSSDASHEMITINTERVAL;
                EmitBossDashTrailSample(binding, dustScale: 1.32f);
            }
            else if (string.Equals(eventName, "warn_circle", StringComparison.Ordinal))
            {
                Vector2 center = new Vector2(source.Position.x, source.Position.y - 0.25f);
                m_bossSkillVfx?.SpawnShockwavePulse(
                    center,
                    maxRadius: 1.55f,
                    duration: 0.58f,
                    ringColor: new Color(1f, 0.30f, 0.16f, 0.92f),
                    doubleRing: false);
            }
            else if (string.Equals(eventName, "rage_burst", StringComparison.Ordinal) ||
                string.Equals(eventName, "boss_roar", StringComparison.Ordinal))
            {
                HandleUnitCastStart(source, "roar");
                Vector2 center = new Vector2(source.Position.x, source.Position.y + 0.35f);
                m_bossSkillVfx?.SpawnShockwavePulse(
                    center,
                    maxRadius: 2.25f,
                    duration: 0.56f,
                    ringColor: new Color(1f, 0.52f, 0.16f, 0.96f),
                    doubleRing: true);
            }
        }

        private static float ComputeDebuffSlotOffsetX(int slotIndex, int totalCount)
        {
            if (totalCount <= 1)
            {
                return 0f;
            }

            return (slotIndex - (totalCount - 1) * 0.5f) * DEBUFFROWSPACINGX;
        }

        private void ToggleDebuffBadge(
            ref GameObject badgeRoot,
            ref SpriteRenderer iconRenderer,
            Transform parent,
            string nodeName,
            Sprite iconSprite,
            bool isActive,
            Vector3 localPosition)
        {
            if (!isActive)
            {
                SetObjectActive(badgeRoot, false);
                return;
            }

            if (badgeRoot == null)
            {
                badgeRoot = new GameObject(nodeName);
                badgeRoot.transform.SetParent(parent, false);

                GameObject bgObj = new GameObject("BadgeBg");
                bgObj.transform.SetParent(badgeRoot.transform, false);
                bgObj.transform.localScale = new Vector3(DEBUFFBADGESIZE, DEBUFFBADGESIZE, 1f);
                SpriteRenderer bgRenderer = bgObj.AddComponent<SpriteRenderer>();
                bgRenderer.sprite = m_debuffBadgeSprite;
                bgRenderer.sortingOrder = 10;

                GameObject iconObj = new GameObject("BadgeIcon");
                iconObj.transform.SetParent(badgeRoot.transform, false);
                iconObj.transform.localPosition = new Vector3(0f, 0f, -0.002f);
                iconObj.transform.localScale = new Vector3(DEBUFFICONSCALE, DEBUFFICONSCALE, 1f);
                iconRenderer = iconObj.AddComponent<SpriteRenderer>();
                iconRenderer.sortingOrder = 11;
            }

            badgeRoot.transform.localPosition = localPosition;
            if (iconRenderer != null && iconSprite != null && iconRenderer.sprite != iconSprite)
            {
                iconRenderer.sprite = iconSprite;
            }

            if (!badgeRoot.activeSelf)
            {
                badgeRoot.SetActive(true);
            }
        }

        private void BuildDebuffBadgeSprite()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float inv = 1f / (size - 1);

            Color outlineColor = new Color(0.16f, 0.07f, 0.05f, 0.96f);
            Color debuffRimColor = new Color(0.92f, 0.25f, 0.16f, 0.96f);
            Color fillColor = new Color(0.14f, 0.09f, 0.08f, 0.86f);

            // 绘制圆角方形 Debuff 底框：深褐外描边 + 警示暗红内描边 + 深色半透底衬，清晰传递“负面状态图标”语义。
            const float boxHalf = 0.62f;
            const float cornerRadius = 0.30f;
            for (int y = 0; y < size; y++)
            {
                float ny = Mathf.Abs(y * inv * 2f - 1f);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs(x * inv * 2f - 1f);
                    float dx = Mathf.Max(0f, nx - boxHalf);
                    float dy = Mathf.Max(0f, ny - boxHalf);
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) - cornerRadius;

                    if (sdf > 0.02f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    float aa = Mathf.Clamp01((0.02f - sdf) * 28f);
                    Color pixel;
                    if (sdf > -0.07f)
                    {
                        pixel = outlineColor;
                    }
                    else if (sdf > -0.15f)
                    {
                        pixel = debuffRimColor;
                    }
                    else
                    {
                        pixel = fillColor;
                    }

                    pixel.a *= aa;
                    pixels[y * size + x] = pixel;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            m_debuffBadgeTexture = tex;
            m_debuffBadgeSprite = Sprite.Create(
                m_debuffBadgeTexture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                size);
        }

        private static void SetObjectActive(GameObject target, bool isActive)
        {
            if (target != null && target.activeSelf != isActive)
            {
                target.SetActive(isActive);
            }
        }

        private static void ApplySkeletonTint(SkeletonAnimation spine, Color color)
        {
            if (spine != null && spine.Skeleton != null)
            {
                spine.Skeleton.SetColor(color.r, color.g, color.b, color.a);
            }
        }

        private static void ToggleStatusRenderer(
            ref SpriteRenderer renderer,
            Transform parent,
            string nodeName,
            Sprite sprite,
            bool isActive,
            Vector3 localPosition,
            Vector3 localScale,
            int sortingOrder)
        {
            if (!isActive)
            {
                SetRendererActive(renderer, false);
                return;
            }

            if (renderer == null)
            {
                GameObject go = new GameObject(nodeName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPosition;
                go.transform.localScale = localScale;
                renderer = go.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = sortingOrder;
            }

            if (sprite != null && renderer.sprite != sprite)
            {
                renderer.sprite = sprite;
            }

            if (!renderer.gameObject.activeSelf)
            {
                renderer.gameObject.SetActive(true);
            }
        }

        private static void SetRendererActive(SpriteRenderer renderer, bool isActive)
        {
            if (renderer != null && renderer.gameObject.activeSelf != isActive)
            {
                renderer.gameObject.SetActive(isActive);
            }
        }

        private void ApplySkeletonDataIfPreloaded(UnitViewBinding binding)
        {
            if (m_resourceCache == null || binding.ArtConfig == null ||
                string.IsNullOrWhiteSpace(binding.ArtConfig.SpinePath))
            {
                return;
            }

            SkeletonDataAsset skeletonData;
            if (!m_resourceCache.TryGetMonsterSkeletonData(binding.ArtConfig.SpinePath, out skeletonData) ||
                skeletonData == null)
            {
                return;
            }

            SkeletonRenderer renderer = binding.Spine.GetComponent<SkeletonRenderer>();
            if (renderer != null && renderer.skeletonDataAsset != skeletonData)
            {
                renderer.skeletonDataAsset = skeletonData;
                binding.Spine.Initialize(true);
            }
        }

        private static Vector3 ComputeRenderPosition(CombatUnitBase unit)
        {
            Vector2 logicalPosition = unit.Position;
            // 正交相机位于 -Z 看向 +Z：通过正基础深度 MONSTERDEPTHBASEZ 确保所有怪物严格处于城墙（Z=0）后方，
            // 同时 Y 越靠下 Z 越小越靠前，叠加 InstanceID 微量偏移消除同坐标半透明排序闪烁。
            int tieIndex = unit.InstanceID % DEPTHSORTTIEBREAKERMOD;
            float sortZ = MONSTERDEPTHBASEZ + logicalPosition.y * DEPTHSORTYSCALE -
                tieIndex * DEPTHSORTTIEBREAKERSTEP;
            return new Vector3(logicalPosition.x, logicalPosition.y, sortZ);
        }

        private static float ResolveUnitScale(CombatUnitBase unit)
        {
            if (unit == null)
            {
                return 1f;
            }

            if (unit.HasTag(EUnitTag.Boss))
            {
                return 1.55f;
            }

            if (unit.HasTag(EUnitTag.Elite))
            {
                return 1.15f;
            }

            return 0.74f;
        }

        private static void SyncLocomotionAnimation(UnitViewBinding binding)
        {
            if (binding == null || binding.Spine == null || binding.Unit == null || !binding.Unit.IsAlive)
            {
                return;
            }

            if (binding.AnimState == EUnitLocomotionAnim.Death)
            {
                return;
            }

            // 攻击动作播放期间保持完整出招；施法结束后若单位已恢复向前位移，立即切回走路避免滑步。
            if (binding.AnimState == EUnitLocomotionAnim.Attack)
            {
                bool resumedMoving = !binding.Unit.IsCasting && binding.Unit.IsAdvancing;
                bool attackFinished = !binding.Unit.IsCasting &&
                    (binding.AttackTrack == null || binding.AttackTrack.IsComplete);
                if (!resumedMoving && !attackFinished)
                {
                    return;
                }

                binding.AttackTrack = null;
            }

            if (binding.Unit.IsAdvancing)
            {
                if (binding.AnimState != EUnitLocomotionAnim.Move)
                {
                    string moveAnim = binding.ArtConfig != null ? binding.ArtConfig.AnimMove : "move";
                    if (PlaySpineAnimation(binding.Spine, moveAnim, loop: true) != null)
                    {
                        binding.AnimState = EUnitLocomotionAnim.Move;
                    }
                }

                return;
            }

            // 抵达攻击范围或被城墙阻挡停步后切换待机态（仅播放真正的 idle 轨，无 idle 时回静止战备姿态避免原地踩步）。
            if (binding.AnimState != EUnitLocomotionAnim.Idle)
            {
                PlayIdleOrReadyPose(binding.Spine, binding.ArtConfig, binding.Unit.HasTag(EUnitTag.Boss));
                binding.AnimState = EUnitLocomotionAnim.Idle;
            }
        }

        private static void PlayIdleOrReadyPose(SkeletonAnimation spine, ArtConfig artConfig, bool isBoss)
        {
            if (spine == null || spine.AnimationState == null || spine.Skeleton == null)
            {
                return;
            }

            if (artConfig != null &&
                !string.IsNullOrWhiteSpace(artConfig.AnimIdle) &&
                spine.Skeleton.Data.FindAnimation(artConfig.AnimIdle) != null)
            {
                spine.AnimationState.SetAnimation(0, artConfig.AnimIdle, true);
                return;
            }

            // GearRex 的 preview 含双腿迈步循环，Boss 无独立 idle 轨时直接回归静止战备姿并配合呼吸动画。
            if (!isBoss && spine.Skeleton.Data.FindAnimation(FALLBACKIDLEANIMNAME) != null)
            {
                spine.AnimationState.SetAnimation(0, FALLBACKIDLEANIMNAME, true);
                return;
            }

            // 若骨骼仅含 move/attack（或 Boss 无独立 idle），使用空轨道平滑过渡回静止待战姿势，避免原地踩空步。
            spine.AnimationState.SetEmptyAnimation(0, 0.18f);
        }

        private static void ApplyBossOrMonsterSortingOrder(UnitViewBinding binding)
        {
            if (binding == null || binding.SpineMeshRenderer == null || binding.Unit == null)
            {
                return;
            }

            binding.SpineMeshRenderer.sortingOrder = binding.Unit.HasTag(EUnitTag.Boss)
                ? BOSSSPINESORTINGORDER
                : MONSTERSPINESORTINGORDER;
        }

        private static void PlaySpineOverlayAnimation(SkeletonAnimation spine, string animationName)
        {
            if (spine == null || spine.AnimationState == null || string.IsNullOrWhiteSpace(animationName))
            {
                return;
            }

            if (spine.SkeletonDataAsset == null || spine.Skeleton == null ||
                spine.Skeleton.Data.FindAnimation(animationName) == null)
            {
                return;
            }

            Spine.TrackEntry entry = spine.AnimationState.SetAnimation(1, animationName, false);
            if (entry != null)
            {
                entry.MixDuration = 0.08f;
                spine.AnimationState.AddEmptyAnimation(1, 0.12f, 0f);
            }
        }

        private static Spine.TrackEntry PlaySpineAnimation(
            SkeletonAnimation spine,
            string animationName,
            bool loop)
        {
            if (spine == null || spine.AnimationState == null || string.IsNullOrWhiteSpace(animationName))
            {
                return null;
            }

            if (spine.SkeletonDataAsset == null || spine.Skeleton == null ||
                spine.Skeleton.Data.FindAnimation(animationName) == null)
            {
                return null;
            }

            return spine.AnimationState.SetAnimation(0, animationName, loop);
        }

        private void ReleaseBinding(UnitViewBinding binding)
        {
            binding.IsReleased = true;
            if (binding.Spine != null)
            {
                m_hitFeedback?.Remove(binding.Spine);
            }

            if (binding.Unit != null)
            {
                m_bossSkillVfx?.CancelMouthCharge(binding.Unit);
                binding.Unit.OnHurtDetailed -= HandleUnitHurtDetailed;
                binding.Unit.OnHealed -= HandleUnitHealed;
                binding.Unit.OnDeath -= HandleUnitDeath;
                binding.Unit.OnCastStart -= HandleUnitCastStart;
                binding.Unit.Buffs.OnBuffAdded -= HandleUnitBuffChanged;
                binding.Unit.Buffs.OnBuffRemoved -= HandleUnitBuffChanged;
            }

            ClearUnitStatusVisuals(binding);

            if (binding.LoadCancellation != null)
            {
                if (!binding.LoadCancellation.IsCancellationRequested)
                {
                    binding.LoadCancellation.Cancel();
                }

                binding.LoadCancellation.Dispose();
                binding.LoadCancellation = null;
            }

            binding.InstanceHandle?.Dispose();
            binding.InstanceHandle = null;
            binding.ViewTransform = null;
            binding.Spine = null;
            binding.SpineMeshFilter = null;
            binding.SpineMeshRenderer = null;
            binding.MonsterView = null;
        }
    }
}
