using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using UnityEngine;
using UnityEngine.U2D;

namespace Game.Battle
{
    /// <summary>
    /// 子弹与效果表现层绑定器（可整体拔插）：订阅 BulletManager 出生/回收/效果事件，维护子弹与特效独立对象池，逻辑回收绝不等待表现特效。
    /// </summary>
    public sealed class BattleBulletViewBinder : IDisposable
    {
        private const string DEFAULTTOYROOMATLAS = "Atlas/Battle/ToyRoom"; // 玩具房默认战斗图集地址。
        private const string DEFAULTDARTSPRITESPEC = "Atlas/Battle/ToyRoom:Dart"; // 默认玩具弹精灵规格。
        private const string DEFAULTMUZZLESPRITESPEC = "Atlas/Battle/ToyRoom:MuzzleFlash"; // 默认枪口闪光精灵规格。
        private const string DEFAULTIMPACTSPRITESPEC = "Atlas/Battle/ToyRoom:Impact"; // 默认命中事件配置回退规格。
        private const string PARABOLAWARNINGSPRITESPEC = "Textures/Battle/Fx/Fx_Status_Vuln"; // 抛物线落点预警环贴图地址。
        private const string AWAKEEMBEAMSPRITESPEC = "Textures/Battle/Fx/Fx_Awake_EmBeam"; // 紫电磁炮 3 阶觉醒雷束贴图地址。
        private const string AWAKESCORCHEDPUDDLESPRITESPEC = "Textures/Battle/Fx/Fx_ScorchedPuddle"; // 紫烈焰熔岩焦土贴图。
        private const string AWAKEFROSTNOVASPRITESPEC = "Textures/Battle/Fx/Fx_Awake_FrostNova"; // 紫寒霜 3 阶觉醒冰环贴图地址。
        private const string BOSSREXFIREBALLSPRITESPEC = "Textures/Battle/Fx/Fx_BossRex_Fireball"; // 霸王龙烈焰火球贴图。
        private const int BOSSREXFIREBALLARTID = 2011; // 霸王龙专属烈焰火球弹美术 ID。
        private const int PARABOLAWARNINGSORTINGORDER = -4; // 抛物线落点预警环渲染层级（贴合地面，严格低于怪物）。
        private const int FROSTNOVASORTINGORDER = 13; // 全场寒霜冲击波渲染层级。
        private const int EMBEAMSORTINGORDER = 15; // 紫金贯穿电磁雷束渲染层级（盖在子弹与枪口闪光之上）。
        private const int BULLETSORTINGORDER = 12; // 子弹精灵渲染层级。
        private const int TRAILSORTINGORDER = 11; // 子弹拖尾渲染层级。
        private const int MUZZLEFXSORTINGORDER = 14; // 枪口闪光渲染层级（盖在枪口与弹尾之上）。
        private const float DEFAULTBODYCENTEROFFSETY = 0.72f; // 普通怪受击躯干中心相对脚底原点的纵向高度偏移。
        private const float ELITEBODYCENTEROFFSETY = 0.92f; // 精英怪受击躯干中心高度偏移。
        private const float BOSSBODYCENTEROFFSETY = 1.28f; // 首领受击躯干中心高度偏移。
        private const float IMPACTUNITMATCHRADIUS = 1.35f; // 命中特效匹配附近受击怪物躯干高度的检索半径。
        private const int EXPLOSIONFXARTID = 3002; // 爆炸特效美术 ID。

        private static readonly Color m_muzzleColor = new Color(1f, 0.98f, 0.90f, 1f); // 枪口闪光亮暖色。

        private readonly BattleSimulation m_simulation; // 监听的纯 C# 战斗世界。
        private readonly BattleConfigRepository m_repository; // 美术配置仓库。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步特效倍速与暂停）。
        private readonly Transform m_viewRoot; // 视图挂点父节点（无渲染或纯日志模式可为空）。
        private readonly Dictionary<Bullet, BulletViewItem> m_activeViews =
            new Dictionary<Bullet, BulletViewItem>(); // 活跃逻辑子弹到渲染对象的映射。
        private readonly Dictionary<int, Stack<BulletViewItem>> m_viewPools =
            new Dictionary<int, Stack<BulletViewItem>>(); // 按 artId 分隔的独立表现层对象池（与逻辑池解耦）。
        private readonly Stack<BattleFxPlayer> m_idleFxPool =
            new Stack<BattleFxPlayer>(16); // 可复用的独立特效对象池（避免连射频繁创建销毁）。
        private readonly List<BattleFxPlayer> m_activeFxPlayers =
            new List<BattleFxPlayer>(16); // 当前活跃播放中的独立特效列表。
        private readonly Dictionary<string, Sprite> m_spriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal); // 精灵路径到已加载 Sprite 的缓存。
        private readonly HashSet<string> m_loadingSpecs =
            new HashSet<string>(StringComparer.Ordinal); // 正在异步加载中的精灵规格去重表。
        private readonly List<IDisposable> m_assetHandles =
            new List<IDisposable>(); // 已持有的资源句柄列表（Dispose 时统一释放）。
        private readonly Dictionary<Bullet, SpriteRenderer> m_activeLandingWarnings =
            new Dictionary<Bullet, SpriteRenderer>(); // 活跃抛物线弹体对应的地面预警红圈。
        private readonly Stack<SpriteRenderer> m_idleWarningPool =
            new Stack<SpriteRenderer>(8); // 可复用的抛物线地面预警红圈池。
        private readonly CancellationTokenSource m_disposeCancellation =
            new CancellationTokenSource(); // 异步资源加载取消源。

        private ChainLightningVfxRenderer m_chainLightningVfx; // 连锁闪电电弧 LineRenderer 渲染器。
        private BattleExplosionVfxRenderer m_explosionVfx; // 多层程序化范围爆炸特效渲染器。
        private BattleScorchedZoneVfxRenderer m_scorchedZoneVfx; // 紫榴弹 3 阶觉醒动态多层燃烧焦土渲染器。
        private int m_viewPoolCreatedCount; // 表现层累计新建视图节点总数（用于验证视图池复用）。
        private int m_fxSequence; // 特效生成序号（用于轻微随机化旋转与缩放）。
        private bool m_isDisposed; // 是否已彻底拔除释放。

        /// <summary>
        /// 构造子弹表现层绑定器并开始订阅 BulletManager 语义事件，同时预加载常用弹体与枪口/命中特效图集。
        /// </summary>
        /// <param name="simulation">纯 C# 战斗逻辑世界。</param>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        /// <param name="viewRoot">视图挂点根节点（为空时仅转发表现事件，不创建 Unity 对象）。</param>
        public BattleBulletViewBinder(
            BattleSimulation simulation,
            BattleConfigRepository repository,
            IBattleTimeSource timeSource = null,
            Transform viewRoot = null)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_timeSource = timeSource;
            m_viewRoot = viewRoot;

            m_simulation.BulletManager.BulletSpawned += HandleBulletSpawned;
            m_simulation.BulletManager.BulletRecycled += HandleBulletRecycled;
            m_simulation.BulletManager.EffectTriggered += HandleEffectTriggered;
            m_simulation.BulletManager.ChainLightningArcTriggered += HandleChainLightningArcTriggered;
            m_simulation.AwakeningSystem.EmBeamTriggered += HandleAwakeningEmBeamTriggered;
            m_simulation.AwakeningSystem.FlameZoneTriggered += HandleAwakeningFlameZoneTriggered;
            m_simulation.AwakeningSystem.FrostNovaTriggered += HandleAwakeningFrostNovaTriggered;

            if (m_viewRoot != null)
            {
                m_chainLightningVfx = new ChainLightningVfxRenderer(m_viewRoot, m_timeSource);
                m_explosionVfx = new BattleExplosionVfxRenderer(m_viewRoot, m_timeSource);
                m_scorchedZoneVfx = new BattleScorchedZoneVfxRenderer(m_viewRoot, m_timeSource);
            }

            if (m_viewRoot != null && ResourceManager.Instance.IsReady)
            {
                PreloadDefaultToyRoomSpritesAsync().Forget();
            }
        }

        /// <summary>子弹发射时触发枪口闪光通知（发射者、枪口特效名、发射坐标）。</summary>
        public event Action<CombatUnitBase, string, Vector2> MuzzleFxTriggered;

        /// <summary>子弹效果结算时触发命中/爆炸特效通知（效果美术 ID、特效名、命中/落点坐标）。</summary>
        public event Action<int, string, Vector2> EffectFxTriggered;

        /// <summary>获取当前活跃渲染视图数量。</summary>
        public int ActiveViewCount => m_activeViews.Count;

        /// <summary>获取表现层累计新建视图对象总数。</summary>
        public int TotalViewCreatedCount => m_viewPoolCreatedCount;

        /// <summary>
        /// 每渲染帧同步全部活跃子弹的逻辑坐标、抛物线拱起高度与飞行朝向。
        /// </summary>
        public void SyncTransforms()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_chainLightningVfx?.Tick(Time.deltaTime);
            m_explosionVfx?.Tick(Time.deltaTime);
            m_scorchedZoneVfx?.Tick(Time.deltaTime);

            foreach (KeyValuePair<Bullet, BulletViewItem> pair in m_activeViews)
            {
                Bullet bullet = pair.Key;
                BulletViewItem view = pair.Value;
                if (view.Transform == null)
                {
                    continue;
                }

                SyncSingleTransform(bullet, view.Transform);
                if (bullet.ArtID == BOSSREXFIREBALLARTID)
                {
                    float phase = (Time.time * 24f) + (view.Transform.GetInstanceID() & 255);
                    float pulse = 1f + 0.12f * Mathf.Sin(phase);
                    float stretch = 1f + 0.08f * Mathf.Cos(phase * 0.75f);
                    view.Transform.localScale = new Vector3(0.72f * pulse, 0.72f * stretch, 1f);
                }
            }

            if (m_activeLandingWarnings.Count > 0)
            {
                float pulse = 0.88f + 0.14f * Mathf.Sin(Time.time * 10f);
                foreach (KeyValuePair<Bullet, SpriteRenderer> pair in m_activeLandingWarnings)
                {
                    SpriteRenderer ring = pair.Value;
                    if (ring != null)
                    {
                        ring.transform.localScale = new Vector3(1.15f * pulse, 0.62f * pulse, 1f);
                    }
                }
            }
        }

        /// <summary>
        /// 立刻中止并回收全部正在播放的枪口/命中/爆炸特效回对象池（供波次清空清场使用，不影响对象池与订阅）。
        /// </summary>
        public void ClearActiveFx()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_chainLightningVfx?.ClearActiveBolts();
            m_explosionVfx?.ClearActive();
            m_scorchedZoneVfx?.ClearActive();

            foreach (KeyValuePair<Bullet, SpriteRenderer> pair in m_activeLandingWarnings)
            {
                if (pair.Value != null)
                {
                    pair.Value.gameObject.SetActive(false);
                    m_idleWarningPool.Push(pair.Value);
                }
            }

            m_activeLandingWarnings.Clear();

            for (int index = m_activeFxPlayers.Count - 1; index >= 0; index--)
            {
                BattleFxPlayer fxPlayer = m_activeFxPlayers[index];
                m_activeFxPlayers.RemoveAt(index);
                if (fxPlayer == null)
                {
                    continue;
                }

                fxPlayer.StopImmediately();
                if (fxPlayer.gameObject != null)
                {
                    fxPlayer.gameObject.SetActive(false);
                    m_idleFxPool.Push(fxPlayer);
                }
            }
        }

        /// <summary>
        /// 整体拔除子弹表现层：取消订阅、回收全部视图与特效对象并释放资源句柄（绝不影响逻辑世界运行）。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_simulation.BulletManager.BulletSpawned -= HandleBulletSpawned;
            m_simulation.BulletManager.BulletRecycled -= HandleBulletRecycled;
            m_simulation.BulletManager.EffectTriggered -= HandleEffectTriggered;
            m_simulation.BulletManager.ChainLightningArcTriggered -= HandleChainLightningArcTriggered;
            m_simulation.AwakeningSystem.EmBeamTriggered -= HandleAwakeningEmBeamTriggered;
            m_simulation.AwakeningSystem.FlameZoneTriggered -= HandleAwakeningFlameZoneTriggered;
            m_simulation.AwakeningSystem.FrostNovaTriggered -= HandleAwakeningFrostNovaTriggered;

            m_chainLightningVfx?.Dispose();
            m_chainLightningVfx = null;
            m_explosionVfx?.Dispose();
            m_explosionVfx = null;
            m_scorchedZoneVfx?.Dispose();
            m_scorchedZoneVfx = null;

            foreach (KeyValuePair<Bullet, SpriteRenderer> pair in m_activeLandingWarnings)
            {
                if (pair.Value != null)
                {
                    UnityEngine.Object.Destroy(pair.Value.gameObject);
                }
            }

            m_activeLandingWarnings.Clear();

            while (m_idleWarningPool.Count > 0)
            {
                SpriteRenderer ring = m_idleWarningPool.Pop();
                if (ring != null)
                {
                    UnityEngine.Object.Destroy(ring.gameObject);
                }
            }

            if (!m_disposeCancellation.IsCancellationRequested)
            {
                m_disposeCancellation.Cancel();
            }

            m_disposeCancellation.Dispose();

            foreach (KeyValuePair<Bullet, BulletViewItem> pair in m_activeViews)
            {
                DestroyViewItem(pair.Value);
            }

            m_activeViews.Clear();

            foreach (KeyValuePair<int, Stack<BulletViewItem>> pair in m_viewPools)
            {
                Stack<BulletViewItem> pool = pair.Value;
                while (pool.Count > 0)
                {
                    DestroyViewItem(pool.Pop());
                }
            }

            m_viewPools.Clear();

            for (int index = 0; index < m_activeFxPlayers.Count; index++)
            {
                DestroyFxPlayer(m_activeFxPlayers[index]);
            }

            m_activeFxPlayers.Clear();

            while (m_idleFxPool.Count > 0)
            {
                DestroyFxPlayer(m_idleFxPool.Pop());
            }

            m_spriteCache.Clear();
            m_loadingSpecs.Clear();

            for (int index = 0; index < m_assetHandles.Count; index++)
            {
                m_assetHandles[index]?.Dispose();
            }

            m_assetHandles.Clear();
            MuzzleFxTriggered = null;
            EffectFxTriggered = null;
        }

        private void HandleBulletSpawned(Bullet bullet)
        {
            if (m_isDisposed || bullet == null)
            {
                return;
            }

            ArtConfig artConfig;
            m_repository.TryGetArt(bullet.ArtID, out artConfig);

            // 1. 发射瞬间在枪口位置沿发射方向触发枪口闪光（霸王龙火球改由程序化口焰粒子承接，避免静态星爆贴图）。
            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.MuzzleFx))
            {
                MuzzleFxTriggered?.Invoke(bullet.Owner, artConfig.MuzzleFx, bullet.Position);
                if (bullet.ArtID != BOSSREXFIREBALLARTID)
                {
                    SpawnMuzzleFx(artConfig.MuzzleFx, bullet.Position, bullet.Direction, 1f);
                }
            }

            // 2. 无视图挂点时以纯事件模式运行，不创建 Unity 对象。
            if (m_viewRoot == null)
            {
                return;
            }

            BulletViewItem view = AcquireViewItem(bullet.ArtID, artConfig);
            m_activeViews[bullet] = view;
            SyncSingleTransform(bullet, view.Transform);
            view.Root.SetActive(true);

            // 3. 飞行拖尾按配置启停并清零历史轨迹点，避免对象池复用出现拉丝。
            if (view.TrailRenderer != null)
            {
                bool hasTrail = artConfig != null && !string.IsNullOrWhiteSpace(artConfig.TrailFx);
                view.TrailRenderer.Clear();
                view.TrailRenderer.emitting = hasTrail;
            }

            string spriteSpec = ResolveBulletSpriteSpec(artConfig);
            ApplyOrLoadSprite(view, spriteSpec);
            float visualScale = ResolveBulletVisualScale(bullet.ArtID, spriteSpec);
            view.Transform.localScale = new Vector3(visualScale, visualScale, 1f);

            // 4. 抛物线炸弹/榴弹在锁定落点铺设地面预警红圈。
            if (bullet.IsParabola)
            {
                SpawnParabolaLandingWarning(bullet);
            }
        }

        private void HandleBulletRecycled(Bullet bullet)
        {
            if (m_isDisposed || bullet == null)
            {
                return;
            }

            RecycleParabolaLandingWarning(bullet);

            // 逻辑回收立刻归还表现视图到独立视图池，绝不阻塞或等待命中/爆炸特效播完。
            BulletViewItem view;
            if (!m_activeViews.TryGetValue(bullet, out view))
            {
                return;
            }

            m_activeViews.Remove(bullet);
            if (view.TrailRenderer != null)
            {
                view.TrailRenderer.emitting = false;
                view.TrailRenderer.Clear();
            }

            if (view.Root != null)
            {
                view.Root.SetActive(false);
            }

            Stack<BulletViewItem> pool;
            if (!m_viewPools.TryGetValue(view.ArtID, out pool))
            {
                pool = new Stack<BulletViewItem>();
                m_viewPools.Add(view.ArtID, pool);
            }

            pool.Push(view);
        }

        private void HandleEffectTriggered(Bullet bullet, int effectArtID, Vector2 impactPoint)
        {
            if (m_isDisposed || effectArtID <= 0)
            {
                return;
            }

            ArtConfig artConfig;
            string fxName = string.Empty;
            string spriteSpec = DEFAULTIMPACTSPRITESPEC;
            if (m_repository.TryGetArt(effectArtID, out artConfig) && artConfig != null)
            {
                fxName = !string.IsNullOrWhiteSpace(artConfig.HitFx) ? artConfig.HitFx : artConfig.NameKey;
                if (!string.IsNullOrWhiteSpace(artConfig.Sprite))
                {
                    spriteSpec = artConfig.Sprite;
                }
            }

            // 命中/爆炸特效跟效果走，独立通过特效对象池播放（逻辑池已可立即回收子弹）。
            EffectFxTriggered?.Invoke(effectArtID, fxName, impactPoint);
            if (bullet != null && bullet.ArtID == BOSSREXFIREBALLARTID)
            {
                m_explosionVfx?.SpawnExplosion(impactPoint, 0.25f, scale: 1.25f);
                return;
            }

            SpawnImpactFx(effectArtID, spriteSpec, impactPoint);
        }

        private BulletViewItem AcquireViewItem(int artID, ArtConfig artConfig)
        {
            Stack<BulletViewItem> pool;
            if (m_viewPools.TryGetValue(artID, out pool) && pool.Count > 0)
            {
                return pool.Pop();
            }

            GameObject root = new GameObject($"BulletView_{artID}");
            root.transform.SetParent(m_viewRoot, false);
            SpriteRenderer spriteRenderer = root.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = BULLETSORTINGORDER;
            TrailRenderer trailRenderer = null;

            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.TrailFx))
            {
                trailRenderer = root.AddComponent<TrailRenderer>();
                ConfigureTrailStyle(trailRenderer, artConfig.TrailFx, spriteRenderer.sharedMaterial);
                trailRenderer.emitting = false;
            }

            m_viewPoolCreatedCount++;
            return new BulletViewItem
            {
                ArtID = artID,
                Root = root,
                Transform = root.transform,
                SpriteRenderer = spriteRenderer,
                TrailRenderer = trailRenderer,
            };
        }

        private BattleFxPlayer AcquireFxPlayer()
        {
            while (m_idleFxPool.Count > 0)
            {
                BattleFxPlayer pooled = m_idleFxPool.Pop();
                if (pooled != null)
                {
                    m_activeFxPlayers.Add(pooled);
                    return pooled;
                }
            }

            GameObject fxObject = new GameObject("BattleFx");
            fxObject.transform.SetParent(m_viewRoot, false);
            BattleFxPlayer created = fxObject.AddComponent<BattleFxPlayer>();
            m_activeFxPlayers.Add(created);
            return created;
        }

        private void HandleFxCompleted(BattleFxPlayer player)
        {
            if (player == null)
            {
                return;
            }

            m_activeFxPlayers.Remove(player);
            if (m_isDisposed)
            {
                DestroyFxPlayer(player);
                return;
            }

            m_idleFxPool.Push(player);
        }

        private void SpawnMuzzleFx(
            string muzzleSpec,
            Vector2 worldPos,
            Vector2 direction,
            float scaleMultiplier = 1f)
        {
            if (m_viewRoot == null)
            {
                return;
            }

            string spriteSpec = ResolveFxSpriteSpec(muzzleSpec, DEFAULTMUZZLESPRITESPEC);
            Sprite sprite = GetCachedOrRequestSprite(spriteSpec);
            BattleFxPlayer fxPlayer = AcquireFxPlayer();
            Transform fxTransform = fxPlayer.transform;
            fxTransform.position = new Vector3(worldPos.x, worldPos.y, -0.02f);

            // 枪口闪光资源默认朝向 +Y，按开火方向旋转并叠加微小偏角，连射观感更灵动。
            int seq = m_fxSequence++;
            float baseAngle = direction.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f
                : 0f;
            float jitterAngle = ((seq % 5) - 2) * 3.5f;
            fxTransform.rotation = Quaternion.Euler(0f, 0f, baseAngle + jitterAngle);

            float sizeJitter = (0.92f + (seq % 3) * 0.08f) * scaleMultiplier;
            float fxDuration = scaleMultiplier > 1.2f ? 0.24f : 0.13f;
            fxPlayer.PlaySprite(
                sprite: sprite,
                duration: fxDuration,
                timeSource: m_timeSource,
                color: m_muzzleColor,
                startScale: new Vector3(0.45f, 0.55f, 1f) * sizeJitter,
                peakScale: new Vector3(0.95f, 1.08f, 1f) * sizeJitter,
                endScale: new Vector3(0.72f, 0.85f, 1f) * sizeJitter,
                sortingOrder: MUZZLEFXSORTINGORDER,
                onCompleted: HandleFxCompleted,
                peakNormalizedTime: 0.25f,
                fadeStartNormalizedTime: 0.45f);
        }

        private void SpawnImpactFx(int effectArtID, string spriteSpec, Vector2 worldPos)
        {
            if (m_viewRoot == null)
            {
                return;
            }

            // 常规子弹命中改由怪物 Spine 受击闪白反馈承担，不再在怪物身上叠加静态星芒/爆炸贴图；
            // 仅范围爆炸（如紫·烈焰榴弹炮、高爆炸弹/弹头）播放多层程序化动态爆炸特效。
            if (effectArtID != EXPLOSIONFXARTID)
            {
                return;
            }

            float bodyOffsetY = ResolveImpactBodyOffsetY(worldPos);
            m_explosionVfx?.SpawnExplosion(worldPos, bodyOffsetY, scale: 1.08f);
        }

        private void HandleChainLightningArcTriggered(Vector2 fromPoint, Vector2 toPoint)
        {
            if (m_isDisposed)
            {
                return;
            }

            m_chainLightningVfx?.SpawnArc(fromPoint, toPoint);
        }

        private void HandleAwakeningEmBeamTriggered(Vector2 origin, Vector2 direction, float beamLength)
        {
            if (m_isDisposed || m_viewRoot == null)
            {
                return;
            }

            Sprite sprite = GetCachedOrRequestSprite(AWAKEEMBEAMSPRITESPEC);
            if (sprite == null)
            {
                return;
            }

            Vector2 unitDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            Vector2 center = origin + unitDir * (beamLength * 0.5f);
            Vector3 boundsSize = sprite.bounds.size;
            // 新等宽蓝色激光贴图光柱居中占画布宽约 17%，按 4.6 世界宽度缩放后峰值可见光束约 0.88 单位，利落直贯屏幕。
            float scaleX = 4.6f / Mathf.Max(0.1f, boundsSize.x);
            float scaleY = beamLength / Mathf.Max(0.1f, boundsSize.y);

            BattleFxPlayer fxPlayer = AcquireFxPlayer();
            Transform fxTf = fxPlayer.transform;
            fxTf.position = new Vector3(center.x, center.y, -0.04f);
            float angleDeg = Mathf.Atan2(unitDir.y, unitDir.x) * Mathf.Rad2Deg - 90f;
            fxTf.rotation = Quaternion.Euler(0f, 0f, angleDeg);

            fxPlayer.PlaySprite(
                sprite: sprite,
                duration: 0.36f,
                timeSource: m_timeSource,
                color: new Color(1f, 1f, 1f, 0.98f),
                startScale: new Vector3(scaleX * 0.45f, scaleY, 1f),
                peakScale: new Vector3(scaleX * 1.10f, scaleY, 1f),
                endScale: new Vector3(scaleX * 0.08f, scaleY, 1f),
                sortingOrder: EMBEAMSORTINGORDER,
                onCompleted: HandleFxCompleted,
                peakNormalizedTime: 0.16f,
                fadeStartNormalizedTime: 0.46f);
        }

        private void HandleAwakeningFlameZoneTriggered(Vector2 center, float radius, float duration)
        {
            if (m_isDisposed || m_viewRoot == null)
            {
                return;
            }

            Sprite puddleSprite = GetCachedOrRequestSprite(AWAKESCORCHEDPUDDLESPRITESPEC);
            if (puddleSprite != null)
            {
                m_scorchedZoneVfx?.SetPuddleSprite(puddleSprite);
            }

            m_scorchedZoneVfx?.SpawnZone(center, radius, duration);
        }

        private void HandleAwakeningFrostNovaTriggered(Vector2 center, float radius)
        {
            if (m_isDisposed || m_viewRoot == null)
            {
                return;
            }

            Sprite sprite = GetCachedOrRequestSprite(AWAKEFROSTNOVASPRITESPEC);
            if (sprite == null)
            {
                return;
            }

            Vector3 boundsSize = sprite.bounds.size;
            float maxExtent = Mathf.Max(0.1f, Mathf.Max(boundsSize.x, boundsSize.y));
            float startScale = 2.4f / maxExtent;
            float peakScale = (radius * 1.55f) / maxExtent;
            float endScale = (radius * 1.85f) / maxExtent;

            BattleFxPlayer fxPlayer = AcquireFxPlayer();
            Transform fxTf = fxPlayer.transform;
            fxTf.position = new Vector3(center.x, center.y, -0.03f);
            fxTf.rotation = Quaternion.identity;

            fxPlayer.PlaySprite(
                sprite: sprite,
                duration: 0.62f,
                timeSource: m_timeSource,
                color: new Color(0.92f, 0.98f, 1f, 0.95f),
                startScale: new Vector3(startScale, startScale, 1f),
                peakScale: new Vector3(peakScale, peakScale, 1f),
                endScale: new Vector3(endScale, endScale, 1f),
                sortingOrder: FROSTNOVASORTINGORDER,
                onCompleted: HandleFxCompleted,
                peakNormalizedTime: 0.55f,
                fadeStartNormalizedTime: 0.45f);
        }

        private void SpawnParabolaLandingWarning(Bullet bullet)
        {
            if (m_viewRoot == null || bullet == null)
            {
                return;
            }

            SpriteRenderer ring = null;
            while (m_idleWarningPool.Count > 0 && ring == null)
            {
                ring = m_idleWarningPool.Pop();
            }

            if (ring == null)
            {
                GameObject go = new GameObject("ParabolaLandingWarning");
                go.transform.SetParent(m_viewRoot, false);
                ring = go.AddComponent<SpriteRenderer>();
                ring.sortingOrder = PARABOLAWARNINGSORTINGORDER;
            }

            ring.sprite = GetCachedOrRequestSprite(PARABOLAWARNINGSPRITESPEC);
            ring.color = new Color(1f, 0.35f, 0.18f, 0.72f);
            ring.transform.position = new Vector3(bullet.TargetPoint.x, bullet.TargetPoint.y, 0.02f);
            ring.transform.localScale = new Vector3(1.15f, 0.62f, 1f);
            ring.gameObject.SetActive(true);
            m_activeLandingWarnings[bullet] = ring;
        }

        private void RecycleParabolaLandingWarning(Bullet bullet)
        {
            SpriteRenderer ring;
            if (!m_activeLandingWarnings.TryGetValue(bullet, out ring))
            {
                return;
            }

            m_activeLandingWarnings.Remove(bullet);
            if (ring != null)
            {
                ring.gameObject.SetActive(false);
                m_idleWarningPool.Push(ring);
            }
        }

        private float ResolveImpactBodyOffsetY(Vector2 logicalPoint)
        {
            if (m_simulation == null)
            {
                return DEFAULTBODYCENTEROFFSETY;
            }

            IReadOnlyList<CombatUnitBase> enemies =
                m_simulation.UnitManager.GetFactionBucket(EBattleFaction.Enemy);
            if (enemies == null || enemies.Count == 0)
            {
                return DEFAULTBODYCENTEROFFSETY;
            }

            float maxDistSq = IMPACTUNITMATCHRADIUS * IMPACTUNITMATCHRADIUS;
            float bestDistSq = maxDistSq;
            CombatUnitBase closest = null;
            for (int index = 0; index < enemies.Count; index++)
            {
                CombatUnitBase candidate = enemies[index];
                if (candidate == null)
                {
                    continue;
                }

                float distSq = (candidate.Position - logicalPoint).sqrMagnitude;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    closest = candidate;
                }
            }

            if (closest == null)
            {
                return DEFAULTBODYCENTEROFFSETY;
            }

            if (closest.HasTag(EUnitTag.Boss))
            {
                return BOSSBODYCENTEROFFSETY;
            }

            if (closest.HasTag(EUnitTag.Elite))
            {
                return ELITEBODYCENTEROFFSETY;
            }

            return DEFAULTBODYCENTEROFFSETY;
        }

        private Sprite GetCachedOrRequestSprite(string spriteSpec)
        {
            if (string.IsNullOrWhiteSpace(spriteSpec))
            {
                return null;
            }

            Sprite cached;
            if (m_spriteCache.TryGetValue(spriteSpec, out cached) && cached != null)
            {
                return cached;
            }

            if (ResourceManager.Instance.IsReady && !m_loadingSpecs.Contains(spriteSpec))
            {
                LoadSpriteSpecAsync(spriteSpec, targetView: null).Forget();
            }

            return null;
        }

        private void ApplyOrLoadSprite(BulletViewItem view, string spriteSpec)
        {
            if (view == null || view.SpriteRenderer == null || string.IsNullOrWhiteSpace(spriteSpec))
            {
                return;
            }

            Sprite cached;
            if (m_spriteCache.TryGetValue(spriteSpec, out cached) && cached != null)
            {
                view.SpriteRenderer.sprite = cached;
                return;
            }

            if (ResourceManager.Instance.IsReady)
            {
                LoadSpriteSpecAsync(spriteSpec, view).Forget();
            }
        }

        private async UniTaskVoid PreloadDefaultToyRoomSpritesAsync()
        {
            CancellationToken token = m_disposeCancellation.Token;
            try
            {
                IAssetHandle<SpriteAtlas> atlasHandle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                    DEFAULTTOYROOMATLAS,
                    cancellationToken: token);
                if (m_isDisposed || token.IsCancellationRequested)
                {
                    atlasHandle.Dispose();
                    return;
                }

                m_assetHandles.Add(atlasHandle);
                SpriteAtlas atlas = atlasHandle.Asset;
                if (atlas == null)
                {
                    return;
                }

                CacheAtlasSprite(atlas, DEFAULTDARTSPRITESPEC, "Dart");
                CacheAtlasSprite(atlas, DEFAULTMUZZLESPRITESPEC, "MuzzleFlash");
                CacheAtlasSprite(atlas, DEFAULTIMPACTSPRITESPEC, "Impact");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Water", "Bullet_Water");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Slingshot", "Bullet_Slingshot");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Bubble", "Bullet_Bubble");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Sniper", "Bullet_Sniper");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_FrostArrow", "Bullet_FrostArrow");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_EM", "Bullet_EM");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Flame", "Bullet_Flame");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Frost", "Bullet_Frost");
                CacheAtlasSprite(atlas, "Atlas/Battle/ToyRoom:Bullet_Gatling", "Bullet_Gatling");

                // 同步预加载抛物线落点预警、霸王龙火球与紫武 3 阶觉醒终极特效贴图，避免首次触发缺图。
                LoadSpriteSpecAsync(PARABOLAWARNINGSPRITESPEC, targetView: null).Forget();
                LoadSpriteSpecAsync(AWAKEEMBEAMSPRITESPEC, targetView: null).Forget();
                LoadSpriteSpecAsync(AWAKESCORCHEDPUDDLESPRITESPEC, targetView: null).Forget();
                LoadSpriteSpecAsync(AWAKEFROSTNOVASPRITESPEC, targetView: null).Forget();
                LoadSpriteSpecAsync(BOSSREXFIREBALLSPRITESPEC, targetView: null).Forget();

                // 若在图集就绪前已有活跃子弹生成，立即补齐精灵显示。
                Sprite dartSprite;
                if (m_spriteCache.TryGetValue(DEFAULTDARTSPRITESPEC, out dartSprite) && dartSprite != null)
                {
                    foreach (KeyValuePair<Bullet, BulletViewItem> pair in m_activeViews)
                    {
                        if (pair.Value.SpriteRenderer != null && pair.Value.SpriteRenderer.sprite == null)
                        {
                            pair.Value.SpriteRenderer.sprite = dartSprite;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleBulletView] 预加载玩具房战斗图集失败：{exception.Message}");
            }
        }

        private void CacheAtlasSprite(SpriteAtlas atlas, string specKey, string spriteName)
        {
            Sprite sprite = atlas.GetSprite(spriteName);
            if (sprite != null)
            {
                m_spriteCache[specKey] = sprite;
            }
        }

        private async UniTaskVoid LoadSpriteSpecAsync(string spriteSpec, BulletViewItem targetView)
        {
            m_loadingSpecs.Add(spriteSpec);
            CancellationToken token = m_disposeCancellation.Token;
            try
            {
                Sprite loadedSprite = null;
                int colonIndex = spriteSpec.IndexOf(':');
                if (colonIndex > 0 && colonIndex < spriteSpec.Length - 1)
                {
                    string atlasLocation = spriteSpec.Substring(0, colonIndex);
                    string spriteName = spriteSpec.Substring(colonIndex + 1);
                    IAssetHandle<SpriteAtlas> atlasHandle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                        atlasLocation,
                        cancellationToken: token);
                    if (m_isDisposed || token.IsCancellationRequested)
                    {
                        atlasHandle.Dispose();
                        return;
                    }

                    m_assetHandles.Add(atlasHandle);
                    loadedSprite = atlasHandle.Asset != null ? atlasHandle.Asset.GetSprite(spriteName) : null;
                }
                else
                {
                    IAssetHandle<Sprite> spriteHandle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                        spriteSpec,
                        cancellationToken: token);
                    if (m_isDisposed || token.IsCancellationRequested)
                    {
                        spriteHandle.Dispose();
                        return;
                    }

                    m_assetHandles.Add(spriteHandle);
                    loadedSprite = spriteHandle.Asset;
                }

                if (loadedSprite != null)
                {
                    m_spriteCache[spriteSpec] = loadedSprite;
                    if (!m_isDisposed &&
                        string.Equals(spriteSpec, AWAKESCORCHEDPUDDLESPRITESPEC, StringComparison.Ordinal))
                    {
                        m_scorchedZoneVfx?.SetPuddleSprite(loadedSprite);
                    }

                    if (!m_isDisposed && targetView != null && targetView.SpriteRenderer != null)
                    {
                        targetView.SpriteRenderer.sprite = loadedSprite;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleBulletView] 加载战斗精灵失败 '{spriteSpec}'：{exception.Message}");
            }
            finally
            {
                m_loadingSpecs.Remove(spriteSpec);
            }
        }

        private static string ResolveBulletSpriteSpec(ArtConfig artConfig)
        {
            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.Sprite))
            {
                return artConfig.Sprite;
            }

            return DEFAULTDARTSPRITESPEC;
        }

        private static string ResolveFxSpriteSpec(string configuredSpec, string fallbackSpec)
        {
            if (!string.IsNullOrWhiteSpace(configuredSpec))
            {
                return configuredSpec;
            }

            return fallbackSpec;
        }

        private static float ResolveBulletVisualScale(int artID, string spriteSpec)
        {
            // 早期像素飞镖 Dart.png 本身尺寸较小保持 1.0；新版 256x256 手绘子弹按武器气质统一归一化缩放。
            if (string.Equals(spriteSpec, DEFAULTDARTSPRITESPEC, StringComparison.Ordinal))
            {
                return 1f;
            }

            switch (artID)
            {
                case 2003: // 狙击穿甲弹
                case 2010: // 冰晶弩箭
                    return 0.62f;
                case 2004: // 抛物线炸弹
                case 2007: // 烈焰榴弹
                    return 0.68f;
                case 2006: // 电磁脉冲闪电束
                    return 0.85f;
                case 2002: // 泡泡弹
                case 2008: // 寒霜水晶弹
                case 2009: // 玩具水枪水弹
                    return 0.56f;
                case BOSSREXFIREBALLARTID: // 霸王龙烈焰火球弹（突出 Boss 压迫感）
                    return 0.72f;
                default:
                    return 0.52f;
            }
        }

        private static void ConfigureTrailStyle(
            TrailRenderer trail,
            string trailFxKey,
            Material sharedMaterial)
        {
            trail.time = 0.10f;
            trail.startWidth = 0.13f;
            trail.endWidth = 0.02f;
            trail.sortingOrder = TRAILSORTINGORDER;
            trail.sharedMaterial = sharedMaterial;

            Color startColor = new Color(1f, 0.88f, 0.42f, 0.78f);
            switch (trailFxKey)
            {
                case "fx_trail_water":
                    startColor = new Color(0.24f, 0.84f, 1f, 0.80f);
                    trail.startWidth = 0.15f;
                    break;
                case "fx_trail_bubble":
                    startColor = new Color(0.76f, 0.92f, 1f, 0.55f);
                    trail.time = 0.08f;
                    break;
                case "fx_trail_green":
                    startColor = new Color(0.55f, 0.94f, 0.34f, 0.75f);
                    break;
                case "fx_trail_pierce":
                    startColor = new Color(1f, 0.95f, 0.56f, 0.90f);
                    trail.time = 0.14f;
                    trail.startWidth = 0.09f;
                    break;
                case "fx_trail_lightning":
                    startColor = new Color(0.45f, 0.86f, 1f, 0.92f);
                    trail.time = 0.13f;
                    trail.startWidth = 0.16f;
                    break;
                case "fx_trail_flame":
                case "fx_trail_smoke":
                    startColor = new Color(1f, 0.48f, 0.16f, 0.88f);
                    trail.time = 0.16f;
                    trail.startWidth = 0.20f;
                    break;
                case "fx_trail_frost":
                    startColor = new Color(0.48f, 0.92f, 1f, 0.86f);
                    trail.time = 0.12f;
                    trail.startWidth = 0.14f;
                    break;
            }

            trail.startColor = startColor;
            trail.endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);
        }

        private static void SyncSingleTransform(Bullet bullet, Transform targetTransform)
        {
            Vector2 pos = bullet.Position;
            targetTransform.position = new Vector3(pos.x, pos.y + bullet.VisualHeight, 0f);
            Vector2 dir = bullet.Direction;
            if (dir.sqrMagnitude > 0.0001f)
            {
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                targetTransform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            }
        }

        private static void DestroyViewItem(BulletViewItem view)
        {
            if (view != null && view.Root != null)
            {
                UnityEngine.Object.Destroy(view.Root);
                view.Root = null;
                view.Transform = null;
                view.SpriteRenderer = null;
                view.TrailRenderer = null;
            }
        }

        private static void DestroyFxPlayer(BattleFxPlayer fxPlayer)
        {
            if (fxPlayer != null)
            {
                fxPlayer.StopImmediately();
                if (fxPlayer.gameObject != null)
                {
                    UnityEngine.Object.Destroy(fxPlayer.gameObject);
                }
            }
        }

        private sealed class BulletViewItem
        {
            /// <summary>绑定的弹体美术配置 ID。</summary>
            public int ArtID;

            /// <summary>视图根节点。</summary>
            public GameObject Root;

            /// <summary>视图变换组件。</summary>
            public Transform Transform;

            /// <summary>弹体精灵渲染器。</summary>
            public SpriteRenderer SpriteRenderer;

            /// <summary>飞行拖尾渲染器（按配置启用）。</summary>
            public TrailRenderer TrailRenderer;
        }
    }
}
