namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 管理器优先级（决定初始化/销毁顺序）
    /// </summary>
    public enum ManagerPriority
    {
        Lowest = 0,
        Resource = 10,     // 资源管理器最先初始化
        Coroutine = 20,    // 协程管理器
        ObjectPool = 30,   // 对象池
        Audio = 40,        // 音效管理器
        UI = 50,           // UI管理器
        Login = 60,        // 登录模块
        Game = 100,        // 游戏逻辑
        Highest = 999,
    }

    /// <summary>
    /// 管理器接口
    /// 所有框架管理器均应实现此接口，统一生命周期
    /// </summary>
    public interface IManager
    {
        /// <summary>
        /// 管理器优先级
        /// </summary>
        ManagerPriority Priority { get; }

        /// <summary>
        /// 初始化管理器
        /// </summary>
        void OnInit();

        /// <summary>
        /// 每帧更新
        /// </summary>
        void OnUpdate(float deltaTime);

        /// <summary>
        /// 销毁管理器
        /// </summary>
        void OnDestroy();
    }
}