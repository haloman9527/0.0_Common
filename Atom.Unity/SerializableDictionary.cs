using System;
using System.Collections.Generic;
using UnityEngine;

namespace Atom.Unity
{
    // 运行时直接使用 Dictionary。键和值应符合 Unity 字段序列化规则。
    [Serializable]
    public class SerializableDictionary<TKey, TValue> : Dictionary<TKey, TValue>, ISerializationCallbackReceiver
    {
        [Serializable]
        private struct Entry
        {
            public TKey key;
            public TValue value;
        }

        // 只在序列化边界使用，避免绘制器同时显示字典和内部列表。
        [SerializeField, HideInInspector] private List<Entry> entries = new List<Entry>();

        public SerializableDictionary() { }
        public SerializableDictionary(int capacity) : base(capacity) { }
        public SerializableDictionary(IDictionary<TKey, TValue> source) : base(source) { }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
            entries ??= new List<Entry>(Count);
            entries.Clear();
            if (entries.Capacity < Count) entries.Capacity = Count;
            foreach (var pair in this)
                entries.Add(new Entry { key = pair.Key, value = pair.Value });
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            Clear();
            if (entries == null) return;
            // 外部合并可能产生空键或重复键。跳过空键，重复键以最后一项为准。
            foreach (var entry in entries)
                if (!(entry.key is null)) this[entry.key] = entry.value;
        }
    }
}

