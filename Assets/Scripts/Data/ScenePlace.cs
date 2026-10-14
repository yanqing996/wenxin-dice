using System;
namespace WenxinMirror.Data
{
    [Serializable]
    public sealed class ScenePlace
    {
        public string Id;
        public SceneContact[] Contacts;
    }
    [Serializable]
    public sealed class SceneContact
    {
        public string Id, Name, Role, Portrait, Intro, Npc;
        public string[] Actions;
    }
}
