using System.Collections.Generic;
namespace WenxinMirror.Data
{
    public sealed class LivingWorldDefinition
    {
        public int CanalDays = 7;
        public int AssistedDays = 3;
        public int LiQingDays = 7;
        public int ZhouDays = 3;
        public int PracticeNeed = 90;
        public Dictionary<string,string> Texts = new Dictionary<string,string>();
        public string Text(string key) { string value; return Texts.TryGetValue(key,out value) ? value : "内容缺失："+key; }
    }
}
