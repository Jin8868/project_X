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
    /// 子弹与效果表现层绑定器（可整体拔插）：订阅 BulletManager 出生/回收/效果事件，维护独立视图对象池，逻辑回收绝不等待表现特效。
    /// </summary>
    public sealed class BattleBulletViewBinder : IDisposable
    {
        private sealed class BulletViewItem
        {
            public int ArtID; // 绑定的弹体美术配置 ID。
            public GameObject Root; // 视图根节点。
            public Transform Transform; // 视图变换组件。
            public SpriteRenderer SpriteRenderer; // 弹体精灵渲染器。
            public TrailRenderer TrailRenderer; // 飞行拖尾渲染器（按配置启用）。
        }

        private readonly BattleSimulation m_simulation; // 监听的纯 C# 战斗世界。
        private readonly BattleConfigRepository m_repository; // 美术配置仓库。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步特效倍速与暂停）。
        private readonly Transform m_viewRoot; // 视图挂点父节点（无渲染或纯日志模式可为空）。
        private readonly Dictionary<Bullet, BulletViewItem> m_activeViews =
            new Dictionary<Bullet, BulletViewItem>(); // 活跃逻辑子弹到渲染对象的映射。
        private readonly Dictionary<int, Stack<BulletViewItem>> m_viewPools =
            new Dictionary<int, Stack<BulletViewItem>>(); // 按 artId 分隔的独立表现层对象池（与逻辑池解耦）。
        private readonly Dictionary<string, Sprite> m_spriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal); // 精灵路径到已加载 Sprite 的缓存。
        private readonly List<IDisposable> m_assetHandles =
            new List<IDisposable>(); // 已持有的资源句柄列表（Dispose 时统一释放）。
        private readonly CancellationTokenSource m_disposeCancellation =
            new CancellationTokenSource(); // 异步资源加载取消源。

        private int m_viewPoolCreatedCount; // 表现层累计新建视图节点总数（用于验证视图池复用）。
        private bool m_isDisposed; // 是否已彻底拔除释放。

        /// <summary>
        /// 构造子弹表现层绑定器并开始订阅 BulletManager 语义事件。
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
            if (m_isDisposed || m_activeViews.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<Bullet, BulletViewItem> pair in m_activeViews)
            {
                Bullet bullet = pair.Key;
                BulletViewItem view = pair.Value;
                if (view.Transform == null)
                {
                    continue;
                }

                SyncSingleTransform(bullet, view.Transform);
            }
        }

        /// <summary>
        /// 整体拔除子弹表现层：取消订阅、回收全部视图对象并释放资源句柄（绝不影响逻辑世界运行）。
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
            m_spriteCache.Clear();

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

            // 1. 发射瞬间触发枪口闪光（自管生命周期，不绑定子弹对象）。
            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.MuzzleFx))
            {
                MuzzleFxTriggered?.Invoke(bullet.Owner, artConfig.MuzzleFx, bullet.Position);
                SpawnStandaloneFxPlaceholder(artConfig.MuzzleFx, bullet.Position, 0.15f);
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

            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.Sprite))
            {
                ApplyOrLoadSprite(view, artConfig.Sprite);
            }
        }

        private void HandleBulletRecycled(Bullet bullet)
        {
            if (m_isDisposed || bullet == null)
            {
                return;
            }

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
            if (m_repository.TryGetArt(effectArtID, out artConfig) && artConfig != null)
            {
                fxName = !string.IsNullOrWhiteSpace(artConfig.HitFx) ? artConfig.HitFx : artConfig.NameKey;
            }

            // 命中/爆炸特效跟效果走，独立创建自管生命周期的 BattleFxPlayer（逻辑池已可立即回收子弹）。
            EffectFxTriggered?.Invoke(effectArtID, fxName, impactPoint);
            SpawnStandaloneFxPlaceholder(fxName, impactPoint, 0.35f);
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
            spriteRenderer.sortingOrder = 12;
            TrailRenderer trailRenderer = null;

            if (artConfig != null && !string.IsNullOrWhiteSpace(artConfig.TrailFx))
            {
                trailRenderer = root.AddComponent<TrailRenderer>();
                trailRenderer.time = 0.12f;
                trailRenderer.startWidth = 0.14f;
                trailRenderer.endWidth = 0.02f;
                trailRenderer.sortingOrder = 11;
                trailRenderer.sharedMaterial = spriteRenderer.sharedMaterial;
                trailRenderer.startColor = new Color(1f, 0.85f, 0.35f, 0.85f);
                trailRenderer.endColor = new Color(1f, 0.85f, 0.35f, 0f);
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

        private void ApplyOrLoadSprite(BulletViewItem view, string spriteSpec)
        {
            Sprite cached;
            if (m_spriteCache.TryGetValue(spriteSpec, out cached) && cached != null)
            {
                view.SpriteRenderer.sprite = cached;
                return;
            }

            if (ResourceManager.Instance.IsReady)
            {
                LoadSpriteAsync(view, spriteSpec).Forget();
            }
        }

        private async UniTaskVoid LoadSpriteAsync(BulletViewItem view, string spriteSpec)
        {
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
                    if (!m_isDisposed && view.SpriteRenderer != null)
                    {
                        view.SpriteRenderer.sprite = loadedSprite;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleBulletView] 加载子弹贴图失败 '{spriteSpec}'：{exception.Message}");
            }
        }

        private void SpawnStandaloneFxPlaceholder(string fxName, Vector2 worldPos, float duration)
        {
            if (m_viewRoot == null || string.IsNullOrWhiteSpace(fxName))
            {
                return;
            }

            GameObject fxObject = new GameObject($"Fx_{fxName}");
            fxObject.transform.SetParent(m_viewRoot, false);
            fxObject.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            BattleFxPlayer fxPlayer = fxObject.AddComponent<BattleFxPlayer>();
            fxPlayer.Play(duration, m_timeSource);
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
    }
}
