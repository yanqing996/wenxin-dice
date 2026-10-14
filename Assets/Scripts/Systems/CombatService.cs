using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    // 单次规则结算产生的播放事件；表现层只播放，不重掷骰或重复扣血。
    public sealed class CombatVisualEvent
    {
        public bool Player,Hit,Blocked;
        public string Action;
        public int Damage,PlayerHp,EnemyHp;
    }
    /// <summary>
    /// V0.95 最小战斗·战斗态（瞬态，不入档：战斗内进度不写存档，结算只落心境/资源/物品）。
    /// 本结构为演示层，不触碰冻结核心；HP 为战斗内独立量（战后丢弃）。
    /// </summary>
    public sealed class CombatState
    {
        public string EnemyId;
        public string EnemyName;
        public string EnemyDesc;
        public int EnemyHp;
        public int EnemyHpMax;
        public int EnemyAtk;      // 敌命中加值
        public int EnemyDef;      // 敌防御
        public int EnemyDie;      // 敌伤害骰面数（d{Die}）
        public int PlayerHp;      // 玩家战斗 HP（战斗内独立量，战后丢弃）
        public int PlayerHpMax;
        public int Round;
        public bool PlayerFirst;  // 先手骰结果（整场生效，V0.95 最小化）
        public string Style; // Optional Demo loadout; empty preserves migrated combat.
        public bool ResultApplied;
        public bool Over;
        public string Outcome;    // "win" / "lose" / "flee"；null = 进行中
        public int AtkDown;       // 【负伤】层数（玩家命中 −2/层，上限 2）
        public int DefUpTurns;    // 【凝罡】剩余回合（玩家防御 +2）
        public int BleedTurns;    // 【流血】剩余回合（敌人每回合 −1 HP）
        public bool FierceReady;  // 【罡牛劲】下次攻击 +4
        public bool DefendingThisRound;
        public bool EnemyDefendingThisRound;
        public readonly List<CombatVisualEvent> VisualEvents = new List<CombatVisualEvent>();
        public readonly List<string> Log = new List<string>();
        public readonly HashSet<string> SkillsUsed = new HashSet<string>();
    }

    /// <summary>
    /// V0.95 最小战斗（演示层门面，非冻结核心；与 DailyActionService 同范式：纯 C#，可入 Parity 编译但不新增 Parity 断言）。
    /// 1 对 1 文字战斗：先手骰 → 选择行动 → 攻击骰 → 防御骰 → 伤势 → 下一回合 → 胜负。
    /// 规模锁死：1 武器（断剑）/ 3 技能 / 3 状态 / 3 敌人。骰子走根 IRng（RNG 不入档铁律不变）。
    /// </summary>
    public static class CombatService
    {
        public const string InjuryFlag = "demo_combat_injury";
        public static int Injury(GameState st)
        {
            return st.Player.Flags.TryGetValue(InjuryFlag, out var f) && f.IsInt
                ? Math.Max(0, Math.Min(PlayerHpMax(st) / 2, f.AsInt())) : 0;
        }
        public static void Recover(GameState st) { st.Player.Flags.Remove(InjuryFlag); }
        public static string StartBlockReason(GameState st, string locId)
        {
            if (EnemyAt(locId) == null) return "此地无敌可战。";
            if (DailyActionService.ApLeft(st) < 1) return "迎战需要 1 行动；今日行动不足，结束一日后再来。";
            return null;
        }
        // ── 1 武器（演示假设：身负断剑）──
        public const int SwordAtk = 2;

        // ── 3 技能（每场各限一次）──
        public const string SkillGuard = "skill_guard"; // 御气专属：凝罡护体，两回合防御 +2
        public const string SkillSword = "skill_sword";   // 剑气斩：d20+悟性 ≥ 13 → 2d6 伤害
        public const string SkillQi = "skill_qi";         // 导引术：回复 1d6 + 根骨/2
        public const string SkillFierce = "skill_fierce"; // 罡牛劲：下次攻击 +4

        // ── 3 状态：负伤（命中降）/ 凝罡（防御升）/ 流血（敌人每回合掉 HP）──

        private const int DefendBonus = 4;   // 本回合选择「防御」的临时防御
        private const int DefUpBonus = 2;    // 凝罡状态防御加成
        private const int AtkDownPer = 2;    // 负伤每层命中惩罚

        /// <summary>敌人定义（5 名，演示层数据，零核心改动；V1.0 由 3 扩至 5）。</summary>
        public sealed class Enemy
        {
            public string Id, Name, Loc, Desc;
            public int Hp, Atk, Def, Die, LootGu, LootStone;
        }

        public static readonly Enemy[] Enemies =
        {
            new Enemy { Id = "ewolf",    Name = "饿狼",     Loc = "duanjianya",  Hp = 10, Atk = 4, Def = 1, Die = 6,
                        LootGu = 2, LootStone = 0, Desc = "断剑崖的饿狼目露凶光，压低身子朝你逼近。" },
            new Enemy { Id = "erogue",   Name = "泼皮散修", Loc = "xiaozhen",    Hp = 14, Atk = 5, Def = 2, Die = 6,
                        LootGu = 1, LootStone = 2, Desc = "小镇巷口，一名泼皮散修拦住去路：「识相的，留下灵石！」" },
            new Enemy { Id = "edemon",   Name = "入魔修士", Loc = "qingxuan_hou",Hp = 18, Atk = 6, Def = 3, Die = 8,
                        LootGu = 2, LootStone = 4, Desc = "后山深处，一名入魔修士双目赤红，周身煞气翻涌。" },
            new Enemy { Id = "esoul",    Name = "田中山魈", Loc = "lingtian",    Hp = 12, Atk = 5, Def = 2, Die = 6,
                        LootGu = 2, LootStone = 0, Desc = "灵田尽头的稻浪无风自动，一只青面山魈直起腰来，盯上了你。" },
            new Enemy { Id = "egolem",   Name = "丹房傀儡", Loc = "danfang",     Hp = 16, Atk = 6, Def = 3, Die = 8,
                        LootGu = 1, LootStone = 3, Desc = "丹房后堂，一尊失了驱使的护炉傀儡缓缓转身，铜臂上映着炉火。" }
        };

        /// <summary>该地点的敌人（无则 null）。</summary>
        public static Enemy EnemyAt(string locId)
        {
            foreach (Enemy e in Enemies)
                if (e.Loc == locId) return e;
            return null;
        }

        public static bool IsCombatZone(string locId) { return EnemyAt(locId) != null; }

        /// <summary>玩家战斗 HP 上限（演示规则：18 + 根骨）。</summary>
        public static int PlayerHpMax(GameState st) { return 18 + st.Player.Ability.GenGu; }

        /// <summary>
        /// 开战消耗 1 AP；缺行动或地点无敌人 → null，零随机/状态副作用。
        /// 先手骰：d20+神识 vs d20+敌攻，高者先手（平局玩家先）。
        /// </summary>
        public static CombatState Start(GameState st, string locId, IRng rng)
        {
            Enemy e = EnemyAt(locId);
            if (StartBlockReason(st, locId) != null) return null;
            st.Player.Flags[DailyActionService.FlagAp] = new FlagValue(DailyActionService.ApLeft(st) - 1);

            var c = new CombatState
            {
                EnemyId = e.Id,
                EnemyName = e.Name,
                EnemyDesc = e.Desc,
                EnemyHp = e.Hp,
                EnemyHpMax = e.Hp,
                EnemyAtk = e.Atk,
                EnemyDef = e.Def,
                EnemyDie = e.Die,
                PlayerHp = PlayerHpMax(st) - Injury(st),
                PlayerHpMax = PlayerHpMax(st),
                Style = ExpeditionService.Text(st,"style"),
                Round = 0
            };
            if(e.Id=="edemon" && RegionalActionService.Scouted(st)){c.EnemyAtk=Math.Max(0,c.EnemyAtk-2);st.Player.Flags[RegionalActionService.Scout]=new FlagValue(false);c.Log.Add("【后山侦察】看破发力习惯，敌人命中 −2（本场）。");}
            if (e.Id=="ewolf" && ExpeditionService.Stage(st)==3 && ExpeditionService.Int(st,"prep")==2) { c.PlayerHpMax+=4; c.PlayerHp+=4; }
            c.Log.Add("迎战消耗 1 行动；战前伤势 −" + Injury(st) + " 气血。明确休息、住店或调养可恢复；普通等待不自动治疗。");
            int p = rng.RollDie(20) + st.Player.Ability.ShenShi;
            int q = rng.RollDie(20) + e.Atk;
            c.PlayerFirst = p >= q;
            c.Log.Add("【" + e.Name + "】" + e.Desc);
            c.Log.Add("先手骰：你 " + p + "（d20+" + st.Player.Ability.ShenShi + "） 对 " + q
                + "（d20+" + e.Atk + "）→ " + (c.PlayerFirst ? "你抢占先机" : "对方抢得先手"));
            return c;
        }

        /// <summary>
        /// 玩家行动并结算整回合（行动 → 对方回应 → 回合末状态结算）。
        /// act ∈ { attack, defend, skill_sword, skill_qi, skill_fierce, flee }。
        /// 战斗已结束 / 非法行动 → null 零副作用。
        /// </summary>
        public static string PlayerAct(GameState st, CombatState c, string act, IRng rng)
        {
            if (c == null || c.Over) return null;
            bool valid = act == "attack" || act == "defend" || act == "flee"
                || act == SkillSword || act == SkillQi || act == SkillFierce || act == SkillGuard;
            if (!valid) return null;
            if (act.StartsWith("skill_") && (!CanUseSkill(c,act) || c.SkillsUsed.Contains(act))) return null;

            c.VisualEvents.Clear();
            c.EnemyDefendingThisRound=EnemyIntent(c,true)=="防御";
            c.Round++;
            c.DefendingThisRound = act == "defend" || (act == SkillFierce && c.Style == "sword") || (act == SkillGuard && c.Style == "qi");
            var lines = new List<string>();
            lines.Add("—— 第 " + c.Round + " 回合 ——");

            // 回合序：先手方行动，另一方回应
            if (c.PlayerFirst)
            {
                PlayerPhase(st, c, act, rng, lines);
                if (!c.Over) EnemyPhase(st, c, rng, lines);
            }
            else
            {
                EnemyPhase(st, c, rng, lines);
                if (!c.Over) PlayerPhase(st, c, act, rng, lines);
            }

            // 回合末：流血 / 凝罡衰减 / 状态封顶
            if (!c.Over && c.BleedTurns > 0)
            {
                c.BleedTurns--;
                c.EnemyHp -= 1;
                lines.Add("【流血】" + c.EnemyName + "血流不止（−1，余 " + Math.Max(c.EnemyHp, 0) + "）");
                if (c.EnemyHp <= 0) Win(c, lines);
            }
            if (c.DefUpTurns > 0) c.DefUpTurns--;
            if (c.AtkDown > 2) c.AtkDown = 2;

            if (!c.Over && c.PlayerHp <= 0) Lose(c, lines);

            string line = string.Join("\n", lines.ToArray());
            c.Log.Add(line);
            return line;
        }

        // ── 玩家阶段 ──────────────────────────────────────────────
        private static void Cue(CombatState c,bool player,string action,bool hit,bool blocked,int damage)
        {c.VisualEvents.Add(new CombatVisualEvent{Player=player,Action=action,Hit=hit,Blocked=blocked,Damage=damage,PlayerHp=c.PlayerHp,EnemyHp=c.EnemyHp});}
        private static void PlayerPhase(GameState st, CombatState c, string act, IRng rng, List<string> lines)
        {
            switch (act)
            {
                case "attack": PlayerAttack(st, c, rng, lines, 0); break;

                case "defend":
                    Cue(c,true,"defend",false,false,0);
                    lines.Add("你凝神守御，架势严密（本回合防御 +" + DefendBonus + "）");
                    break;

                case SkillGuard:
                    if (!c.SkillsUsed.Add(SkillGuard)) break;
                    c.DefUpTurns=3;
                    Cue(c,true,"defend",false,false,0);
                    lines.Add("凝罡护体，本回合守御 +4；护体期间防御 +2、受击减伤 3，敌人攻击后反震 2 气血。" );
                    break;

                case SkillSword:
                    if (!c.SkillsUsed.Add(SkillSword)) { lines.Add("剑气已竭，此招本场不能再施"); break; }
                    {
                        int hit = rng.RollDie(20) + st.Player.Ability.WuXing;
                        if (hit >= 13+(c.EnemyDefendingThisRound?DefendBonus:0))
                        {
                            int dmg = rng.RollDie(6) + rng.RollDie(6) + (c.Style == "sword" ? SwordAtk + st.Player.Ability.GenGu / 2 : 0);
                            c.EnemyHp -= dmg;
                            Cue(c,true,"attack",true,c.EnemyDefendingThisRound,dmg);
                            lines.Add("剑气斩！骰 " + hit + " 命中，" + c.EnemyName + " 受创 " + dmg
                                + "（余 " + Math.Max(c.EnemyHp, 0) + "）");
                            if (c.EnemyHp <= 0) Win(c, lines);
                        }
                        else {lines.Add("剑气斩落空（骰 " + hit + "）");Cue(c,true,"attack",false,c.EnemyDefendingThisRound,0);}
                    }
                    break;

                case SkillQi:
                    if (!c.SkillsUsed.Add(SkillQi)) { lines.Add("气息已乱，导引术本场不能再施"); break; }
                    {
                        int heal = rng.RollDie(6) + st.Player.Ability.GenGu / 2;
                        c.PlayerHp = Math.Min(c.PlayerHpMax, c.PlayerHp + heal);
                        Cue(c,true,"heal",true,false,-heal);
                        lines.Add("导引术运气回春，回复 " + heal + "（HP " + c.PlayerHp + "/" + c.PlayerHpMax + "）");
                    }
                    break;

                case SkillFierce:
                    if (!c.SkillsUsed.Add(SkillFierce)) { lines.Add("罡牛劲已在蓄势，本场不能再施"); break; }
                    c.FierceReady = true;
                    if(c.Style=="sword") c.DefendingThisRound = true;
                    lines.Add("罡牛劲灌入剑身，下一击命中/伤害 +4" + (c.Style=="sword"?"；本回合守御 +4。":"。"));
                    break;

                case "flee":
                    {
                        int roll = rng.RollDie(20) + st.Player.Ability.ShenShi;
                        if (roll >= 12)
                        {
                            c.Over = true;
                            c.Outcome = "flee";
                            lines.Add("你抽身而退（骰 " + roll + " ≥ 12），脱离了战斗");
                        }
                        else lines.Add("退路被截（骰 " + roll + " < 12）！");
                    }
                    break;
            }
        }

        private static void PlayerAttack(GameState st, CombatState c, IRng rng, List<string> lines, int bonus)
        {
            int fierce = c.FierceReady ? 4 : 0;
            int hit = rng.RollDie(20) + st.Player.Ability.WuXing - c.AtkDown * AtkDownPer + fierce + bonus;
            int need = 12 + c.EnemyDef+(c.EnemyDefendingThisRound?DefendBonus:0);
            if (hit >= need)
            {
                int dmg = rng.RollDie(6) + SwordAtk + st.Player.Ability.GenGu / 2 + fierce;
                c.EnemyHp -= dmg;
                Cue(c,true,"attack",true,c.EnemyDefendingThisRound,dmg);
                lines.Add("你挥剑劈斩（骰 " + hit + " ≥ " + need + "），" + c.EnemyName + " 受创 " + dmg
                    + "（余 " + Math.Max(c.EnemyHp, 0) + "）");
                if (c.EnemyHp <= 0) Win(c, lines);
            }
            else
            {
                lines.Add("你挥剑落空（骰 " + hit + " < " + need + "）");
                Cue(c,true,"attack",false,c.EnemyDefendingThisRound,0);
            }
            c.FierceReady = false;
        }

        // ── 敌人阶段 ──────────────────────────────────────────────
        private static void EnemyPhase(GameState st, CombatState c, IRng rng, List<string> lines)
        {
            int def = (c.DefendingThisRound ? DefendBonus : 0) + (c.DefUpTurns > 0 ? DefUpBonus : 0);
            string intent=EnemyIntent(c);
            if(intent=="防御"){lines.Add(c.EnemyName+"架势守御（本回合防御 +4，不主动攻击）。");Cue(c,false,"defend",false,false,0);return;}
            if (intent=="回气" || intent=="盘旋") { lines.Add(c.EnemyName+"正在"+intent+"，这一回合没有攻击。"); return; }
            int bonus=intent=="猛攻"?2:0;
            int hit = rng.RollDie(20) + c.EnemyAtk + bonus;
            int need = 12 + def;
            if (hit >= need)
            {
                int dmg = rng.RollDie(c.EnemyDie) + (intent=="猛攻"?2:0);
                if(c.Style=="qi" && c.DefUpTurns>0) dmg=Math.Max(1,dmg-3);
                c.PlayerHp -= dmg;
                Cue(c,false,"attack",true,c.DefendingThisRound,dmg);
                lines.Add(c.EnemyName + "扑击命中（骰 " + hit + " ≥ " + need + "），你受创 " + dmg
                    + "（HP " + Math.Max(c.PlayerHp, 0) + "/" + c.PlayerHpMax + "）");
                if (c.PlayerHp > 0 && c.PlayerHp <= c.PlayerHpMax / 3 && c.AtkDown < 2)
                {
                    c.AtkDown++;
                    lines.Add("【负伤】你伤势加重，命中 −" + (c.AtkDown * AtkDownPer));
                }
                if(c.PlayerHp<=0) Lose(c,lines);
                if(!c.Over && c.Style=="qi" && c.DefUpTurns>0)
                {
                    c.EnemyHp-=2;lines.Add("【凝罡反震】敌人受创 2（余 " + Math.Max(0,c.EnemyHp) + "）。");
                    if(c.EnemyHp<=0) Win(c,lines);
                }
            }
            else
            {
                lines.Add(c.EnemyName + "扑击落空（骰 " + hit + " < " + need + "）");
                Cue(c,false,"attack",false,c.DefendingThisRound,0);
                if(c.Style=="qi" && c.DefUpTurns>0)
                {
                    c.EnemyHp-=2;
                    lines.Add("【凝罡反震】敌人失手，受创 2（余 " + Math.Max(0,c.EnemyHp) + "）。");
                    if(c.EnemyHp<=0) Win(c,lines);
                }
            }
        }

        // ── 终局 ──────────────────────────────────────────────────
        private static void Win(CombatState c, List<string> lines)
        {
            c.Over = true;
            c.Outcome = "win";
            lines.Add(c.EnemyName + "轰然倒地——胜了！");
        }

        private static void Lose(CombatState c, List<string> lines)
        {
            c.Over = true;
            c.Outcome = "lose";
            lines.Add("你眼前一黑，倒了下去……不知过了多久才被人抬回。");
        }

        /// <summary>
        /// 战斗结算落状态（仅心境/资源/物品，走既有字段；每场只应调用一次）。
        /// 胜：掉落 + 心境 +2；败：心境 −4（晕倒，无其他损失）；逃：心境 −1。
        /// </summary>
        public static string ApplyResult(GameState st, CombatState c)
        {
            if (c == null || !c.Over || c.ResultApplied) return null;
            Enemy e = null;
            foreach (Enemy x in Enemies) if (x.Id == c.EnemyId) { e = x; break; }
            if (e == null) return null;
            c.ResultApplied=true;
            // Persist only the bounded aftermath, never the live combat/HP or RNG stream.
            int injury = Math.Min(PlayerHpMax(st)/2, Math.Max(0,c.PlayerHpMax-Math.Max(0,c.PlayerHp)));
            if(injury>0) st.Player.Flags[InjuryFlag]=new FlagValue(injury);
            else Recover(st);

            if (c.Outcome == "win")
            {
                if (e.LootGu > 0)
                    st.Player.Resources["lingGu"] = ResOf(st, "lingGu") + e.LootGu;
                if (e.LootStone > 0)
                    st.Player.Resources["spiritStone"] = ResOf(st, "spiritStone") + e.LootStone;
                st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood + 2), 0, 100);
                return "斩获灵谷 ×" + e.LootGu + (e.LootStone > 0 ? "、灵石 ×" + e.LootStone : "")
                    + "（心境 +2）";
            }
            if (c.Outcome == "lose")
            {
                st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood - 4), 0, 100);
                return "你被打晕了过去（心境 −4）";
            }
            st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood - 1), 0, 100);
            return "无功而返（心境 −1）";
        }

        public static bool CanUseSkill(CombatState c,string skill)
        {
            if(string.IsNullOrEmpty(c.Style)) return skill!=SkillGuard;
            return c.Style=="sword" ? skill==SkillSword || skill==SkillFierce : skill==SkillQi || skill==SkillGuard;
        }
        public static string EnemyIntent(CombatState c,bool preview=false)
        {
            int turn=preview?c.Round:c.Round-1;
            if(turn%4==2)return "防御";
            if(string.IsNullOrEmpty(c.Style)) return "攻击";
            if(c.EnemyId=="ewolf")return turn%3==1?"盘旋":"攻击";
            if(c.EnemyId=="erogue")return turn%3==0?"猛攻":turn%3==1?"回气":"攻击";
            return turn%3==2?"猛攻":"攻击";
        }

        private static int ResOf(GameState st, string key)
        {
            int v;
            return st.Player.Resources.TryGetValue(key, out v) ? v : 0;
        }
    }
}
