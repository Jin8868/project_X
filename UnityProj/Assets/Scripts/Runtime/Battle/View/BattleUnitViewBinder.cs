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
        private sealed class UnitViewBinding
        {
            public CombatUnitBase Unit; // 绑定的逻辑单位。
            public ArtConfig ArtConfig; // 美术配置引用。
            public IInstanceHandle InstanceHandle; // YooAsset 预制体实例句柄。
            public Transform ViewTransform; // 视图根节点。
            public SkeletonAnimation Spine; // 骨架动画组件（可为空）。
            public ToyMonsterView MonsterView; // 可选怪物血条视图组件。
            public CancellationTokenSource LoadCancellation; // 异步加载取消源。
            public bool IsReleased; // 是否已释放，防止异步回调晚到回写。
        }

        private readonly BattleSimulation m_simulation; // 监听的纯 C# 战斗世界。
        private readonly BattleConfigRepository m_repository; // 美术配置与 animMap 查询仓库。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步 Spine 倍速与冻结）。
        private readonly Transform m_viewRoot; // 战斗视图父节点。
        private readonly BattleResourceCache m_resourceCache; // 预加载资源缓存（用于按怪替换 Spine 骨骼数据）。
        private readonly bool m_skipPlayerUnitView; // 是否跳过己方主控单位预制体实例化（由场景内士兵与城墙承接）。
        private readonly Dictionary<CombatUnitBase, UnitViewBinding> m_bindings =
            new Dictionary<CombatUnitBase, UnitViewBinding>(); // 逻辑单位到视图绑定的映射。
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
        public BattleUnitViewBinder(
            BattleSimulation simulation,
            BattleConfigRepository repository,
            IBattleTimeSource timeSource,
            Transform viewRoot = null,
            BattleResourceCache resourceCache = null,
            bool skipPlayerUnitView = false)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_timeSource = timeSource;
            m_viewRoot = viewRoot;
            m_resourceCache = resourceCache;
            m_skipPlayerUnitView = skipPlayerUnitView;

            m_simulation.UnitManager.UnitRegistered += HandleUnitRegistered;
            m_simulation.UnitManager.UnitUnregistered += HandleUnitUnregistered;
            m_simulation.DisplayBus.DisplayEventRaised += HandleGlobalDisplayEvent;
            if (m_timeSource != null)
            {
                m_timeSource.EffectiveTimeScaleChanged += HandleEffectiveTimeScaleChanged;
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
        /// 每渲染帧同步全部已绑定逻辑单位的坐标到表现节点。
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

                Vector2 logicalPosition = binding.Unit.Position;
                binding.ViewTransform.position = new Vector3(logicalPosition.x, logicalPosition.y, 0f);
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
                Vector2 position = binding.Unit.Position;
                binding.ViewTransform.position = new Vector3(position.x, position.y, 0f);
                binding.ViewTransform.localScale = Vector3.one * ResolveUnitScale(binding.Unit);
                binding.MonsterView = instanceHandle.Instance.GetComponent<ToyMonsterView>();
                binding.Spine = binding.MonsterView != null
                    ? binding.MonsterView.Spine
                    : instanceHandle.Instance.GetComponentInChildren<SkeletonAnimation>(true);

                // 按 art 配置绑定 Spine 骨骼数据并播放常态动画，同步当前战斗倍速。
                if (binding.Spine != null)
                {
                    ApplySkeletonDataIfPreloaded(binding);
                    ApplyTimeScaleToSpine(binding.Spine);
                    PlaySpineAnimation(binding.Spine, binding.ArtConfig.AnimMove, loop: true);
                }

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

            if (binding.Spine != null && binding.ArtConfig != null &&
                !string.IsNullOrWhiteSpace(binding.ArtConfig.AnimHit))
            {
                PlaySpineAnimation(binding.Spine, binding.ArtConfig.AnimHit, loop: false);
                if (!string.IsNullOrWhiteSpace(binding.ArtConfig.AnimMove) &&
                    binding.Spine.AnimationState != null)
                {
                    binding.Spine.AnimationState.AddAnimation(0, binding.ArtConfig.AnimMove, true, 0f);
                }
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

            // 行为只传语义名（如 skill1），表现层经 art 表 animMap 映射为真实 Spine 动画名。
            string spineAnimName = m_repository.ResolveSpineAnimationName(unit.ArtID, semanticAnimKey);
            if (binding.Spine != null && !string.IsNullOrWhiteSpace(spineAnimName))
            {
                PlaySpineAnimation(binding.Spine, spineAnimName, loop: false);
            }
        }

        private void HandleGlobalDisplayEvent(CombatUnitBase source, string eventName)
        {
            DisplayCueTriggered?.Invoke(source, eventName);
        }

        private void HandleEffectiveTimeScaleChanged(float effectiveTimeScale)
        {
            foreach (KeyValuePair<CombatUnitBase, UnitViewBinding> pair in m_bindings)
            {
                SkeletonAnimation spine = pair.Value.Spine;
                if (spine != null)
                {
                    spine.timeScale = effectiveTimeScale;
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

        private static float ResolveUnitScale(CombatUnitBase unit)
        {
            if (unit == null)
            {
                return 1f;
            }

            if (unit.HasTag(EUnitTag.Boss))
            {
                return 1.65f;
            }

            if (unit.HasTag(EUnitTag.Elite))
            {
                return 1.25f;
            }

            return 1.05f;
        }

        private static void PlaySpineAnimation(SkeletonAnimation spine, string animationName, bool loop)
        {
            if (spine == null || spine.AnimationState == null || string.IsNullOrWhiteSpace(animationName))
            {
                return;
            }

            if (spine.SkeletonDataAsset == null)
            {
                return;
            }

            spine.AnimationState.SetAnimation(0, animationName, loop);
        }

        private void ReleaseBinding(UnitViewBinding binding)
        {
            binding.IsReleased = true;
            if (binding.Unit != null)
            {
                binding.Unit.OnHurtDetailed -= HandleUnitHurtDetailed;
                binding.Unit.OnHealed -= HandleUnitHealed;
                binding.Unit.OnDeath -= HandleUnitDeath;
                binding.Unit.OnCastStart -= HandleUnitCastStart;
            }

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
            binding.MonsterView = null;
        }
    }
}
