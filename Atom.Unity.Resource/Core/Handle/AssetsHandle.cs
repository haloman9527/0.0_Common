using System;
using System.Collections.Generic;
using UnityObject = UnityEngine.Object;

namespace Atom
{
    public abstract class AssetsHandleBase<T> : ReleasableAssetHandleBase where T : UnityObject
    {
        public abstract IReadOnlyList<T> Assets { get; }

        public abstract event Action<AssetsHandleBase<T>> OnCompleted;
    }
}
