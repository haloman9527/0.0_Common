using System;
using System.Collections;
using System.Threading.Tasks;

namespace Atom
{
    public abstract class HandleBase
    {
        public abstract IEnumerator Enumerator { get; }

        public abstract Task Task { get; }

        public abstract bool IsDone { get; }

        public abstract bool IsValid { get; }

        public abstract float Progress { get; }

        // 完成、成功和有效性是三个不同维度；释放前可用此属性检查同步加载结果。
        public virtual bool Succeeded => IsValid && Task.Status == TaskStatus.RanToCompletion;

        public virtual string Error => Task.Exception?.GetBaseException().Message ??
                                       (Task.IsCanceled ? "资源请求已释放或取消。" : null);

        protected sealed class CompletionEnumerator : IEnumerator
        {
            private readonly HandleBase m_Handle;

            public CompletionEnumerator(HandleBase handle) => m_Handle = handle;

            public bool MoveNext() => !m_Handle.IsDone;

            public void Reset() { }

            public object Current => null;
        }
    }
}
