namespace Game.Battle
{
    /// <summary>
    /// 战斗逻辑对象统一生命周期接口（Init ↔ OnDestroy、OnEnable ↔ OnDisable 对称）。
    /// </summary>
    public interface ILifecycle
    {
        /// <summary>
        /// 获取当前对象是否已启用并处于活跃调度状态。
        /// </summary>
        bool IsEnabled { get; }

        /// <summary>
        /// 获取当前对象是否已被打上帧末清扫（死亡/回收）标记。
        /// </summary>
        bool IsMarkedForRemoval { get; }

        /// <summary>
        /// 首次构造完成后的初始化钩子（与 OnDestroy 对称）。
        /// </summary>
        void Init();

        /// <summary>
        /// 启用或从对象池复用时调用（与 OnDisable 对称）。
        /// </summary>
        void OnEnable();

        /// <summary>
        /// 每帧由调度器统一驱动的逻辑更新钩子。
        /// </summary>
        /// <param name="deltaTime">当前逻辑步长（秒）。</param>
        void OnUpdate(float deltaTime);

        /// <summary>
        /// 帧末清扫或主动停用时调用，用于解绑事件与归还引用。
        /// </summary>
        void OnDisable();

        /// <summary>
        /// 对象彻底销毁时调用，释放持久资源。
        /// </summary>
        void OnDestroy();

        /// <summary>
        /// 打上死亡/移除标记，等待调度器在帧末 mark &amp; sweep 统一清扫。
        /// </summary>
        void MarkForRemoval();
    }

    /// <summary>
    /// 提供全部生命周期空虚方法的纯 C# 基类，兼容 Unity 2022.3（避免 CS8701）且子类只需覆写关心的钩子。
    /// </summary>
    public abstract class LifecycleEntity : ILifecycle
    {
        private bool m_isInitialized; // 是否已执行过 Init。
        private bool m_isEnabled; // 当前是否处于激活状态。
        private bool m_isMarkedForRemoval; // 是否已打上帧末清扫标记。
        private bool m_isDestroyed; // 是否已彻底销毁。

        /// <summary>
        /// 获取当前对象是否已完成初始化。
        /// </summary>
        public bool IsInitialized => m_isInitialized;

        /// <summary>
        /// 获取当前对象是否已启用。
        /// </summary>
        public bool IsEnabled => m_isEnabled;

        /// <summary>
        /// 获取当前对象是否已被打上帧末清扫标记。
        /// </summary>
        public bool IsMarkedForRemoval => m_isMarkedForRemoval;

        /// <summary>
        /// 获取当前对象是否已被彻底销毁。
        /// </summary>
        public bool IsDestroyed => m_isDestroyed;

        /// <inheritdoc/>
        public void Init()
        {
            if (m_isInitialized || m_isDestroyed)
            {
                return;
            }

            m_isInitialized = true;
            OnInitInternal();
        }

        /// <inheritdoc/>
        public void OnEnable()
        {
            if (m_isDestroyed)
            {
                return;
            }

            if (!m_isInitialized)
            {
                Init();
            }

            m_isMarkedForRemoval = false;
            m_isEnabled = true;
            OnEnableInternal();
        }

        /// <inheritdoc/>
        public void OnUpdate(float deltaTime)
        {
            if (!m_isEnabled || m_isMarkedForRemoval || m_isDestroyed)
            {
                return;
            }

            OnUpdateInternal(deltaTime);
        }

        /// <inheritdoc/>
        public void OnDisable()
        {
            if (!m_isEnabled)
            {
                return;
            }

            m_isEnabled = false;
            OnDisableInternal();
        }

        /// <inheritdoc/>
        public void OnDestroy()
        {
            if (m_isDestroyed)
            {
                return;
            }

            if (m_isEnabled)
            {
                OnDisable();
            }

            m_isDestroyed = true;
            m_isMarkedForRemoval = false;
            OnDestroyInternal();
        }

        /// <inheritdoc/>
        public void MarkForRemoval()
        {
            m_isMarkedForRemoval = true;
        }

        /// <summary>子类按需覆写的初始化钩子。</summary>
        protected virtual void OnInitInternal()
        {
        }

        /// <summary>子类按需覆写的启用/复用重置钩子。</summary>
        protected virtual void OnEnableInternal()
        {
        }

        /// <summary>子类按需覆写的每帧更新钩子。</summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        protected virtual void OnUpdateInternal(float deltaTime)
        {
        }

        /// <summary>子类按需覆写的停用清理钩子。</summary>
        protected virtual void OnDisableInternal()
        {
        }

        /// <summary>子类按需覆写的永久销毁钩子。</summary>
        protected virtual void OnDestroyInternal()
        {
        }
    }
}
