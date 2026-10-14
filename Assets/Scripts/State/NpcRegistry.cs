using System.Collections;
using System.Collections.Generic;

namespace WenxinMirror.State
{
    /// <summary>
    /// NPC 注册表，对应冻结件 NPCS（迁移规格 §2.1 #4、D1 / §8.4）。
    /// 插入序 = reset() 声明序；必须同时提供「按插入序遍历」与「按 id 查找」。
    /// 底层用 List&lt;KeyValuePair&lt;string,NpcState&gt;&gt; 保序 + Dictionary&lt;string,int&gt; 做 O(1) 查找；
    /// 禁止用 Dictionary 的枚举顺序充当插入序。
    /// 纯容器，无业务方法。
    /// </summary>
    public sealed class NpcRegistry : IReadOnlyDictionary<string, NpcState>
    {
        private readonly List<KeyValuePair<string, NpcState>> _order = new List<KeyValuePair<string, NpcState>>();
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>();

        public int Count { get { return _order.Count; } }

        public void Add(string id, NpcState npc)
        {
            if (_index.ContainsKey(id))
                throw new System.InvalidOperationException("NPC id 重复：" + id);
            _index[id] = _order.Count;
            _order.Add(new KeyValuePair<string, NpcState>(id, npc));
        }

        public bool ContainsKey(string id)
        {
            return _index.ContainsKey(id);
        }

        public bool TryGetValue(string id, out NpcState value)
        {
            int i;
            if (_index.TryGetValue(id, out i))
            {
                value = _order[i].Value;
                return true;
            }
            value = null;
            return false;
        }

        public NpcState this[string id]
        {
            get { return _order[_index[id]].Value; }
        }

        public IEnumerable<string> Keys
        {
            get
            {
                for (int i = 0; i < _order.Count; i++) yield return _order[i].Key;
            }
        }

        public IEnumerable<NpcState> Values
        {
            get
            {
                for (int i = 0; i < _order.Count; i++) yield return _order[i].Value;
            }
        }

        /// <summary>按插入序枚举（禁止改用字典遍历顺序）。</summary>
        public IEnumerator<KeyValuePair<string, NpcState>> GetEnumerator()
        {
            return _order.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return _order.GetEnumerator();
        }
    }
}
