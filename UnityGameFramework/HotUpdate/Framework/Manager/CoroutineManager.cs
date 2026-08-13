using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework.HotUpdate
{
    /// <summary>
    /// 协程管理器
    /// 封装Unity协程，提供协程的启动、停止、延迟回调等能力
    /// 在热更侧通过MonoBehaviour驱动
    /// </summary>
    public class CoroutineManager : MonoSingleton<CoroutineManager>, IManager
    {
        private readonly Dictionary<string, Coroutine> m_RunningCoroutines = new Dictionary<string, Coroutine>();
        private readonly List<Coroutine> m_PendingStop = new List<Coroutine>();

        public ManagerPriority Priority => ManagerPriority.Coroutine;

        /// <summary>
        /// 初始化
        /// </summary>
        protected override void OnSingletonInit()
        {
            Debug.Log("[CoroutineManager] 协程管理器初始化完成");
        }

        public void OnInit()
        {
            // 由MonoSingleton自动初始化
        }

        public void OnUpdate(float deltaTime)
        {
            // 协程由Unity引擎驱动，不需要手动更新
        }

        public void OnDestroy()
        {
            StopAllCoroutines();
            m_RunningCoroutines.Clear();
            Debug.Log("[CoroutineManager] 协程管理器已销毁");
        }

        #region 协程基础操作

        /// <summary>
        /// 启动协程
        /// </summary>
        public new Coroutine StartCoroutine(IEnumerator routine)
        {
            if (routine == null)
            {
                Debug.LogError("[CoroutineManager] 启动协程失败：routine为空");
                return null;
            }
            return base.StartCoroutine(routine);
        }

        /// <summary>
        /// 启动带标识的协程（同名协程只有一个运行）
        /// </summary>
        public Coroutine StartCoroutine(string key, IEnumerator routine)
        {
            if (string.IsNullOrEmpty(key))
            {
                return StartCoroutine(routine);
            }

            // 如果有同名协程在运行，先停止
            if (m_RunningCoroutines.TryGetValue(key, out var existing))
            {
                if (existing != null)
                {
                    StopCoroutine(existing);
                }
                m_RunningCoroutines.Remove(key);
            }

            var coroutine = StartCoroutine(WrapCoroutine(key, routine));
            m_RunningCoroutines[key] = coroutine;
            return coroutine;
        }

        /// <summary>
        /// 停止协程（通过标识）
        /// </summary>
        public void StopCoroutine(string key)
        {
            if (!string.IsNullOrEmpty(key) && m_RunningCoroutines.TryGetValue(key, out var coroutine))
            {
                if (coroutine != null)
                {
                    StopCoroutine(coroutine);
                }
                m_RunningCoroutines.Remove(key);
            }
        }

        /// <summary>
        /// 停止所有协程
        /// </summary>
        public new void StopAllCoroutines()
        {
            base.StopAllCoroutines();
            m_RunningCoroutines.Clear();
        }

        /// <summary>
        /// 判断指定标识的协程是否正在运行
        /// </summary>
        public bool IsRunning(string key)
        {
            return m_RunningCoroutines.ContainsKey(key);
        }

        private IEnumerator WrapCoroutine(string key, IEnumerator routine)
        {
            yield return routine;
            if (!string.IsNullOrEmpty(key))
            {
                m_RunningCoroutines.Remove(key);
            }
        }

        #endregion

        #region 实用工具

        /// <summary>
        /// 延迟执行（秒）
        /// </summary>
        public Coroutine Delay(float seconds, System.Action callback)
        {
            return StartCoroutine(DelayCoroutine(seconds, callback));
        }

        private IEnumerator DelayCoroutine(float seconds, System.Action callback)
        {
            yield return new WaitForSeconds(seconds);
            callback?.Invoke();
        }

        /// <summary>
        /// 延迟执行（帧数）
        /// </summary>
        public Coroutine DelayFrames(int frames, System.Action callback)
        {
            return StartCoroutine(DelayFramesCoroutine(frames, callback));
        }

        private IEnumerator DelayFramesCoroutine(int frames, System.Action callback)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }
            callback?.Invoke();
        }

        /// <summary>
        /// 延迟执行（使用真实时间，不受Time.timeScale影响）
        /// </summary>
        public Coroutine DelayRealtime(float seconds, System.Action callback)
        {
            return StartCoroutine(DelayRealtimeCoroutine(seconds, callback));
        }

        private IEnumerator DelayRealtimeCoroutine(float seconds, System.Action callback)
        {
            yield return new WaitForSecondsRealtime(seconds);
            callback?.Invoke();
        }

        /// <summary>
        /// 等待条件满足后执行
        /// </summary>
        public Coroutine WaitUntil(System.Func<bool> condition, System.Action callback)
        {
            return StartCoroutine(WaitUntilCoroutine(condition, callback));
        }

        private IEnumerator WaitUntilCoroutine(System.Func<bool> condition, System.Action callback)
        {
            yield return new WaitUntil(condition);
            callback?.Invoke();
        }

        /// <summary>
        /// 每帧执行（持续）
        /// </summary>
        public Coroutine EveryFrame(System.Action<float> onUpdate, System.Func<bool> stopCondition = null)
        {
            return StartCoroutine(EveryFrameCoroutine(onUpdate, stopCondition));
        }

        private IEnumerator EveryFrameCoroutine(System.Action<float> onUpdate, System.Func<bool> stopCondition)
        {
            while (stopCondition == null || !stopCondition())
            {
                onUpdate?.Invoke(Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>
        /// 重复执行（间隔秒数，重复次数）
        /// </summary>
        public Coroutine Repeat(float interval, int count, System.Action<int> onTick, System.Action onComplete = null)
        {
            return StartCoroutine(RepeatCoroutine(interval, count, onTick, onComplete));
        }

        private IEnumerator RepeatCoroutine(float interval, int count, System.Action<int> onTick, System.Action onComplete)
        {
            var wait = new WaitForSeconds(interval);
            for (int i = 0; i < count; i++)
            {
                onTick?.Invoke(i);
                yield return wait;
            }
            onComplete?.Invoke();
        }

        /// <summary>
        /// 渐变值（从from到to，持续duration秒）
        /// </summary>
        public Coroutine Tween(float from, float to, float duration, System.Action<float> onValue, System.Action onComplete = null)
        {
            return StartCoroutine(TweenCoroutine(from, to, duration, onValue, onComplete));
        }

        private IEnumerator TweenCoroutine(float from, float to, float duration, System.Action<float> onValue, System.Action onComplete)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                onValue?.Invoke(Mathf.Lerp(from, to, t));
                yield return null;
            }
            onValue?.Invoke(to);
            onComplete?.Invoke();
        }

        #endregion
    }
}