using System;
using System.Collections.Generic;

namespace WenxinMirror.Save
{
    /// <summary>档位存储抽象（对应 JS localStorage 的 SAVE_SLOT_KEY）。纯存储，无业务逻辑。</summary>
    public interface ISlotStore
    {
        bool Has(int slot);
        string Get(int slot);
        void Set(int slot, string json);
        void Remove(int slot);
    }

    /// <summary>档位常量（对应 JS SAVE_SLOT_COUNT / SAVE_SLOT_KEY）。</summary>
    public static class SaveSlot
    {
        public const int Count = 3;

        public static string Key(int slot)
        {
            return "renge_save_slot_" + slot;
        }
    }

    /// <summary>内存档位实现（供无浏览器环境与测试使用）。</summary>
    public sealed class InMemorySlotStore : ISlotStore
    {
        private readonly Dictionary<int, string> _slots = new Dictionary<int, string>();

        public bool Has(int slot)
        {
            return _slots.ContainsKey(slot);
        }

        public string Get(int slot)
        {
            string json;
            return _slots.TryGetValue(slot, out json) ? json : null;
        }

        public void Set(int slot, string json)
        {
            _slots[slot] = json;
        }

        public void Remove(int slot)
        {
            _slots.Remove(slot);
        }
    }
}
