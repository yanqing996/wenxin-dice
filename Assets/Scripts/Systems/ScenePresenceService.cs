using System;
using System.Collections.Generic;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    public sealed class ScenePresenceService
    {
        private readonly Dictionary<string,string> _homes=new Dictionary<string,string>();
        private readonly List<SceneContact> _people=new List<SceneContact>();
        public ScenePresenceService(IReadOnlyList<ScenePlace> places)
        {
            var actors=new HashSet<string>();
            foreach(var place in places)foreach(var person in place.Contacts)
            {
                if(person.Npc!=null&&!actors.Add(person.Npc))throw new InvalidOperationException("NPC配置了多个驻地："+person.Npc);
                _homes.Add(person.Id,place.Id);_people.Add(person);
            }
        }
        public SceneContact Person(string npc)
        {
            foreach(var person in _people)if(person.Npc==npc)return person;
            throw new InvalidOperationException("NPC没有驻地："+npc);
        }
        public string Home(SceneContact person)=>_homes[person.Id];
        public static bool Participates(GameState state,EventDefinition story,string npc)
        {
            if(npc==null||story==null)return false;
            if(story.Npc==npc)return true;
            if(story.Dialogue!=null)foreach(var line in story.Dialogue)
            {
                if(line.Speaker!=npc)continue;
                if(!string.IsNullOrEmpty(line.RequiredFlag))
                {
                    bool flag=state.Player.Flags.TryGetValue(line.RequiredFlag,out var value)&&value.IsBool&&value.AsBool();
                    if(flag!=(line.FlagValue??true))continue;
                }
                return true;
            }
            return false;
        }
        public string Location(GameState state,SceneContact person,EventDefinition story,bool gate,EventDefinition scene)
        {
            if(Participates(state,scene,person.Npc))return scene.ActionTrigger?.Location??scene.Guide?.Location??state.Player.Location;
            if(AutomaticStoryService.Eligible(state,story,gate)&&Participates(state,story,person.Npc)&&story.Guide?.Location!=null)return story.Guide.Location;
            return Home(person);
        }
        public List<SceneContact> At(string location,GameState state,EventDefinition story,bool gate,EventDefinition scene)
        {
            var people=new List<SceneContact>();
            foreach(var person in _people)if(Location(state,person,story,gate,scene)==location)people.Add(person);
            return people;
        }
    }
}
