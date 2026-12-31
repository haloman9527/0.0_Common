using System;
using System.Threading.Tasks;

namespace Atom
{
    public abstract class SceneHandleBase : AssetHandleBase, IDisposable
    {
        public abstract string SceneName { get; }

        public abstract UnityEngine.SceneManagement.Scene SceneObject { get; }

        public abstract event Action<SceneHandleBase> OnCompleted;

        public abstract Task UnloadAsync();

        // 需要等待卸载或处理失败时，直接等待 UnloadAsync。
        public void Dispose()
        {
            var unload = UnloadAsync();
            if (unload.IsCompleted) unload.GetAwaiter().GetResult();
            else _ = ObserveUnloadAsync(unload);
        }

        private static async Task ObserveUnloadAsync(Task unload)
        {
            try { await unload; }
            catch (Exception error) { UnityEngine.Debug.LogException(error); }
        }
    }
}
