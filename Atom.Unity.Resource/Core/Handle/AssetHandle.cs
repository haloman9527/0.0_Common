using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityObject = UnityEngine.Object;

namespace Atom
{
    public enum ResourceStatus { Loading, Succeeded, Failed, Cancelled }

    public abstract class AssetHandleBase
    {
        public abstract IEnumerator Enumerator { get; }

        public abstract Task Task { get; }

        public abstract bool IsDone { get; }

        public abstract bool IsValid { get; }

        public abstract float Progress { get; }

        // 任务结果只表示加载状态，释放不会改写已完成的结果。
        public ResourceStatus Status => Task.Status switch
        {
            TaskStatus.RanToCompletion => ResourceStatus.Succeeded,
            TaskStatus.Faulted => ResourceStatus.Failed,
            TaskStatus.Canceled => ResourceStatus.Cancelled,
            _ => ResourceStatus.Loading
        };

        public bool Succeeded => IsValid && Status == ResourceStatus.Succeeded;
        public string Error => Task.Exception?.GetBaseException().Message ??
                               (Task.IsCanceled ? "资源请求已释放或取消。" : null);

        internal void EnsureSucceeded(string location)
        {
            if (!Succeeded) throw new InvalidOperationException($"资源加载失败：{location}。{Error ?? Status.ToString()}");
        }

        // 取消只终止本次等待，引用仍由持有者释放。观察晚到的失败。
        internal async Task WaitAsync(CancellationToken token, Task batchEnded = null)
        {
            var ready = Task ?? throw new InvalidOperationException("资源句柄返回空加载任务。");
            if (!ready.IsCompleted && (token.CanBeCanceled || batchEnded != null))
            {
                _ = ready.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                if (token.CanBeCanceled)
                {
                    var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    using var registration = token.Register(() => cancelled.TrySetResult(true));
                    if (batchEnded == null) await System.Threading.Tasks.Task.WhenAny(ready, cancelled.Task);
                    else await System.Threading.Tasks.Task.WhenAny(ready, cancelled.Task, batchEnded);
                }
                else await System.Threading.Tasks.Task.WhenAny(ready, batchEnded);
            }
            if (token.IsCancellationRequested || batchEnded?.IsCompleted == true)
            {
                if (ready.IsFaulted) _ = ready.Exception;
                token.ThrowIfCancellationRequested();
                throw new OperationCanceledException("资源域已清空。");
            }
            await ready;
        }

        protected sealed class CompletionEnumerator : IEnumerator
        {
            private readonly AssetHandleBase m_Handle;

            public CompletionEnumerator(AssetHandleBase handle) => m_Handle = handle;

            public bool MoveNext() => !m_Handle.IsDone;

            public void Reset() { }

            public object Current => null;
        }
    }

    // 单个和批量资源共用释放入口。加载器直接返回的句柄也能独立释放。
    public abstract class ReleasableAssetHandleBase : AssetHandleBase, IDisposable
    {
        private AssetStation m_Owner;
        public bool IsReleased { get; private set; }

        internal void Bind(AssetStation owner)
        {
            if (IsReleased) throw new ObjectDisposedException(GetType().Name);
            if (m_Owner != null) throw new InvalidOperationException("加载器重复返回了已登记的资源句柄。");
            m_Owner = owner;
        }

        public void Release()
        {
            if (IsReleased) return;
            // 在适配器触发回调或抛出异常前解除登记，防止重入重复释放。
            IsReleased = true;
            var owner = m_Owner;
            m_Owner = null;
            owner?.Untrack(this);
            ReleaseCore();
        }

        protected abstract void ReleaseCore();
        public void Dispose() => Release();
    }

    public abstract class AssetHandleBase<T> : ReleasableAssetHandleBase where T : UnityObject
    {
        public abstract T Asset { get; }
        public abstract event Action<AssetHandleBase<T>> OnCompleted;

        public T Require(string location)
        {
            EnsureSucceeded(location);
            var asset = Asset;
            if (asset == null)
                throw new InvalidOperationException($"资源为空或类型错误：{location}，期望 {typeof(T).Name}。");
            return asset;
        }

        public async Task<T> RequireAsync(string location, CancellationToken token = default)
        {
            await WaitAsync(token);
            token.ThrowIfCancellationRequested();
            return Require(location);
        }
    }
}
