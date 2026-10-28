using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityObject = UnityEngine.Object;

namespace Atom
{
    // 主线程资源域：ReleaseAll 清空后可复用，Dispose 永久关闭。
    public sealed class AssetStation : IAssetLoader, IDisposable
    {
        private readonly IAssetLoader m_Loader;
        private readonly List<HandleBase> m_AssetHandles = new List<HandleBase>();
        private readonly TaskCompletionSource<bool> m_Closed = new TaskCompletionSource<bool>();
        private bool m_Releasing;
        public bool IsDisposed { get; private set; }
        public int Count => m_AssetHandles.Count;

        public AssetStation(IAssetLoader loader)
        {
            m_Loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        public void Release(HandleBase handle)
        {
            if (m_AssetHandles.Remove(handle) && handle is IDisposable disposable)
                disposable.Dispose();
        }

        public void ReleaseAll()
        {
            if (m_Releasing) return;
            m_Releasing = true;
            var handles = m_AssetHandles.ToArray();
            m_AssetHandles.Clear();
            List<Exception> errors = null;
            try
            {
                for (var i = handles.Length - 1; i >= 0; i--)
                {
                    try { (handles[i] as IDisposable)?.Dispose(); }
                    catch (Exception exception) { (errors ??= new List<Exception>()).Add(exception); }
                }
            }
            finally { m_Releasing = false; }
            if (errors != null) throw new AggregateException("资源域释放失败。", errors);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            try { ReleaseAll(); }
            finally { m_Closed.TrySetResult(true); }
        }

        private T Track<T>(Func<T> load) where T : HandleBase
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(AssetStation));
            if (m_Releasing) throw new InvalidOperationException("资源域清理期间不能加载资源。");
            var handle = load() ?? throw new InvalidOperationException("资源加载器返回空句柄。");
            // 加载器可能同步触发关闭回调，不能把晚到的句柄留在已关闭的域里。
            if (IsDisposed || m_Releasing)
            {
                (handle as IDisposable)?.Dispose();
                throw new ObjectDisposedException(nameof(AssetStation));
            }
            m_AssetHandles.Add(handle);
            return handle;
        }

        public async Task<T> LoadRequiredAsync<T>(string location, CancellationToken cancellationToken = default) where T : UnityObject
        {
            cancellationToken.ThrowIfCancellationRequested();
            var handle = LoadAssetAsync<T>(location);
            try
            {
                var cancelled = new TaskCompletionSource<bool>();
                using var registration = cancellationToken.Register(() => cancelled.TrySetResult(true));
                var ready = handle.Task ?? throw new InvalidOperationException("资源句柄返回空加载任务。");
                // 取消后加载仍可能晚到失败，观察异常但不接收资源所有权。
                _ = ready.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                await Task.WhenAny(ready, cancelled.Task, m_Closed.Task);
                cancellationToken.ThrowIfCancellationRequested();
                if (IsDisposed) throw new OperationCanceledException("资源域已关闭。");
                await ready;
                cancellationToken.ThrowIfCancellationRequested();
                if (IsDisposed) throw new OperationCanceledException("资源域已关闭。");
                if (!handle.Succeeded || !(handle.Asset is T asset))
                    throw new InvalidOperationException($"资源加载失败或类型错误：{location}。{handle.Error}");
                return asset;
            }
            catch { Release(handle); throw; }
        }

        public AssetHandleBase LoadAsset<T>(string location) where T : UnityObject => Track(() => m_Loader.LoadAsset<T>(location));
        public AssetHandleBase LoadAssetAsync<T>(string location) where T : UnityObject => Track(() => m_Loader.LoadAssetAsync<T>(location));
        public AssetsHandleBase LoadAssets<T>(string location) where T : UnityObject => Track(() => m_Loader.LoadAssets<T>(location));
        public AssetsHandleBase LoadAssetsAsync<T>(string location) where T : UnityObject => Track(() => m_Loader.LoadAssetsAsync<T>(location));
        public SceneHandleBase LoadScene(string location) => Track(() => m_Loader.LoadScene(location));
        public SceneHandleBase LoadSceneAsync(string location) => Track(() => m_Loader.LoadSceneAsync(location));
        public RawFileHandleBase LoadRawFile(string location) => Track(() => m_Loader.LoadRawFile(location));
        public RawFileHandleBase LoadRawFileAsync(string location) => Track(() => m_Loader.LoadRawFileAsync(location));
    }
}
