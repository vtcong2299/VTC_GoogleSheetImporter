using System;

namespace Vtcong.SheetImporter
{
    [Serializable]
    public struct SheetPair<TKey, TValue>
    {
        public TKey Key;
        public TValue Value;

        // tạo cặp key - value
        public SheetPair(TKey key, TValue value)
        {
            Key = key;
            Value = value;
        }

        // hiển thị dạng key:value
        public override string ToString() => $"{Key}:{Value}";
    }
}
