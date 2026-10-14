namespace WenxinMirror.State
{
    /// <summary>
    /// 顶层运行时聚合，对应冻结件 S（迁移规格 §3.1 / 映射表 #1、D7）。
    /// 流程态字段同构保留在 GameState 内，不另拆 FlowState（§2.2）。
    /// 纯数据、无业务方法；字段清单逐项来自 §3.1，不得增删。
    /// </summary>
    public sealed class GameState
    {
        public int Step;                        // S.step
        public string Phase;                    // "quiz" | "event"
        public FeedbackNote Feedback;           // S.feedback { type, text }
        public string DiceResult;               // S.diceResult（显示串；不参与等价比对）
        public bool ChoiceConflict;             // S.choiceConflict（单次判定用）
        public bool ChoiceHeal;                 // S.choiceHeal
        public NpcReaction CurrentNpcReaction;  // S.currentNpcReaction（缓存，render 只读）
        public PlayerState Player = new PlayerState();
        public WorldState World = new WorldState();
        public NpcRegistry Npcs = new NpcRegistry();   // = JS NPCS；World.Actors 指向它
    }
}
