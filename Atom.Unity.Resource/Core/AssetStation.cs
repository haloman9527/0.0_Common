using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityObject = UnityEngine.Object;

namespace Atom
{
    // 主线程资源域允许业务提前释放句柄，清空时倒序释放剩余引用。
    public sealed class AssetStation : IDisposable
    {
        private readonly IAssetLoader m_Loader;
        private readonly List<ReleasableAssetHandleBase> m_Handles = new List<ReleasableAssetHandleBase>();
        private TaskCompletionSource<bool> m_Batch = NewBatch();
        private bool m_Releasing;
        public bool IsDisposed { get; private set; }
        public int Count => m_Handles.Count;

        public AssetStation(IAssetLoader loader)
        {
            m_Loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        private static TaskCompletionSource<bool> NewBatch() =>
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseAll()
        {
            if (m_Releasing || m_Batch.Task.IsCompleted) return;
            m_Releasing = true;
            var handles = m_Handles.ToArray();
            m_Handles.Clear();
            m_Batch.TrySetResult(true);
            List<Exception> errors = null;
            try
            {
                for (var i = handles.Length - 1; i >= 0; i--)
                {
                    try { handles[i].Dispose(); }
                    catch (Exception error) { (errors ??= new List<Exception>()).Add(error); }
                }
            }
            finally
            {
                if (!IsDisposed) m_Batch = NewBatch();
                m_Releasing = false;
            }
            if (errors != null) throw new AggregateException("资源域释放失败。", errors);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            ReleaseAll();
        }

        private T Track<T>(Func<T> load) where T : ReleasableAssetHandleBase
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(AssetStation));
            if (m_Releasing) throw new InvalidOperationException("资源域清理期间不能加载资源。");
            var batch = m_Batch.Task;
            var handle = load() ?? throw new InvalidOperationException("资源加载器返回空句柄。");
            handle.Bind(this);
            // 加载器可能在返回前同步触发清空或关闭。
            if (batch.IsCompleted)
            {
                handle.Dispose();
                throw new OperationCanceledException("资源域已清空。");
            }
            m_Handles.Add(handle);
            return handle;
        }

        internal void Untrack(ReleasableAssetHandleBase handle)
        {
            if (m_Releasing) return;
            for (var i = m_Handles.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(m_Handles[i], handle)) continue;
                m_Handles.RemoveAt(i);
                return;
            }
        }

        // 带 Handle 的入口立即返回句柄，业务可读取进度并提前释放。
        public AssetHandleBase<T> LoadAssetHandle<T>(string location) where T : UnityObject =>
            Track(() => m_Loader.LoadAsset<T>(location));

        public AssetHandleBase<T> LoadAssetHandleAsync<T>(string location) where T : UnityObject =>
            Track(() => m_Loader.LoadAssetAsync<T>(location));

        public AssetsHandleBase<T> LoadAssetsHandle<T>(string location) where T : UnityObject =>
            Track(() => m_Loader.LoadAssets<T>(location));

        public AssetsHandleBase<T> LoadAssetsHandleAsync<T>(string location) where T : UnityObject =>
            Track(() => m_Loader.LoadAssetsAsync<T>(location));

        // 全托管模式只借出对象。失败或取消时立即回收本次引用。
        public T LoadAsset<T>(string location) where T : UnityObject
        {
            var handle = LoadAssetHandle<T>(location);
            try { return handle.Require(location); }
            catch { handle.Release(); throw; }
        }

        public async Task<T> LoadAssetAsync<T>(string location, CancellationToken cancellationToken = default) where T : UnityObject
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = m_Batch.Task;
            var handle = LoadAssetHandleAsync<T>(location);
            try
            {
                await handle.WaitAsync(cancellationToken, batch);
                cancellationToken.ThrowIfCancellationRequested();
                if (batch.IsCompleted) throw new OperationCanceledException("资源域已清空。");
                return handle.Require(location);
            }
            catch { handle.Release(); throw; }
        }

        public IReadOnlyList<T> LoadAssets<T>(string location) where T : UnityObject
        {
            var handle = LoadAssetsHandle<T>(location);
            try { handle.EnsureSucceeded(location); return handle.Assets; }
            catch { handle.Release(); throw; }
        }

        public async Task<IReadOnlyList<T>> LoadAssetsAsync<T>(string location, CancellationToken token = default) where T : UnityObject
        {
            token.ThrowIfCancellationRequested();
            var batch = m_Batch.Task;
            var handle = LoadAssetsHandleAsync<T>(location);
            try
            {
                await handle.WaitAsync(token, batch);
                token.ThrowIfCancellationRequested();
                if (batch.IsCompleted) throw new OperationCanceledException("资源域已清空。");
                handle.EnsureSucceeded(location);
                return handle.Assets;
            }
            catch { handle.Release(); throw; }
        }
    }
}
