using System.Threading.Tasks;
using UnityObject = UnityEngine.Object;

namespace Atom
{
    // 每次加载返回一个独立引用，由调用方释放。异步方法立即返回句柄。
    public interface IAssetLoader
    {
        AssetHandleBase<T> LoadAsset<T>(string location) where T : UnityObject;
        AssetHandleBase<T> LoadAssetAsync<T>(string location) where T : UnityObject;

        AssetsHandleBase<T> LoadAssets<T>(string location) where T : UnityObject;
        AssetsHandleBase<T> LoadAssetsAsync<T>(string location) where T : UnityObject;

        SceneHandleBase LoadScene(string location);
        SceneHandleBase LoadSceneAsync(string location);

        RawFileHandleBase LoadRawFile(string location);
        RawFileHandleBase LoadRawFileAsync(string location);
    }

    public interface IResourceMaintenance
    {
        Task UnloadUnusedAsync();
    }
}
