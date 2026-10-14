# Unity + C# 迁移规格（HTML/JS 规则原型 → 正式实现）

**日期**：2026-09-30
**性质**：**架构规格文档** —— 只定义结构、职责、边界、风险与验收方案，不含正式实现代码
**唯一行为基准**：`人格引擎实验-v0.6-F-FREEZE.html`（183145 字节 / SHA256 `0BD05F090E7859F0E6D4CA221B86FBBDA9BB6936B8051B9373CCFBC83697B5E8`）
**状态**：Framework FREEZE 已成立；HTML/JS 自此只读
**本阶段禁止**：修改 HTML/JS、修改任何冻结规则、开始制作正式玩法、自行增加系统、自行调整参数、开始大量编写 C# 实现代码

> 本规格的唯一职责：把"冻结的 JS 行为"翻译成"可执行的 C# 架构约束"。
> **迁移的正确性判据不是"看起来对"，而是"与冻结件逐字段一致"。**

---

## 0. 规格范围与硬前提

### 0.1 冻结件参照

| 项 | 值 |
|---|---|
| 基准文件 | `人格引擎实验-v0.6-F-FREEZE.html` |
| 字节数 | 183145 |
| SHA256 | `0BD05F090E7859F0E6D4CA221B86FBBDA9BB6936B8051B9373CCFBC83697B5E8` |
| 存档版本号 | `SAVE_VERSION = "0.6-E.1"` |
| 等价性基线哈希 | 30 天 `7DBCACC36DF4` ｜ 90 天 `BF26981F85C8` ｜ 360 天 `B237E7CA3CA0` |
| v0.4 回归值 | `finalDemon=14.4` ｜ `conflicted.慈悲=67` ｜ 过程心魔 `7.9` |
| 玩家全流程 LCG 种子 | `987654`；v0.4 结局种子 `555` |

### 0.2 本阶段产出边界

- ✅ 阅读冻结代码与决策文档、建立 JS→C# 映射、定死目录与类职责、识别风险、设计验收方案
- ❌ 不建 Unity 工程、不写运行时实现、不新增玩法/数值/状态字段、不"顺手优化"冻结规则
- 本规格**不修改** 冻结 HTML/JS 的任何一个字节

### 0.3 架构层级归属（全文术语统一）

| 层 | 含义 | C# 载体 | 是否入档 |
|---|---|---|---|
| **配置层** | 内容与参数，"世界里有什么" | ScriptableObject / JSON 资产 → 只读 DTO | 否（随版本走） |
| **状态层** | 运行时可变世界状态 | POCO `class`（纯数据，无逻辑） | 是 |
| **系统层** | 规则执行者，无状态服务 | `static`/单例服务，读写状态层 | 否 |
| **存档层** | 序列化 / 校验 / 恢复 | SaveDto + SaveService | —— |

**铁则**：状态层不得依赖系统层；系统层之间只允许按 §1.3 的方向依赖；配置层不得被系统层修改。

---

## 1. 总体架构

### 1.1 目标结构

```text
GameState
├─ PlayerState
├─ WorldState
└─ NPCState[]

Systems
├─ PersonalitySystem
├─ MemorySystem
├─ RelationshipSystem
├─ WorldTimeSystem
├─ WorldTickSystem
├─ EventSystem
├─ DiceSystem
├─ CultivationSystem
└─ SaveSystem
```

### 1.2 组装根（唯一持有者）

```text
GameRoot（场景级组装根 / 对应 JS 顶层 let S, LOG, NPCS）
├─ GameState State          ← 唯一实例，唯一赋值点（对应 JS reset() 是唯一赋值点）
├─ PrototypeConfig Config   ← 只读配置（对应 JS CFG）
├─ ContentDatabase Content  ← 只读内容表（EVENTS/QUIZ/REALMS/RESOURCES/ITEMS/LOCATIONS/PLAYER_INIT/NPC 初始）
└─ DiceSystem Rng           ← 唯一随机源（注入，不入档）

每个 System 都是无状态服务：方法签名一律 (GameState, ...) → 结果，
不持有跨调用的可变字段（除缓存/索引等派生物，见 §3.6）。
```

**理由**：JS 中 `reset()` 是 `S / NPCS / MEM_INDEX` 的唯一赋值点，`S.world.actors = NPCS` 只在此处建立引用同一性。C# 必须把这个"唯一赋值点"显式化为 `GameRoot.Reset()` / `SaveSystem.Load()`，否则会出现多份真相。

### 1.3 依赖方向（单向，禁止回环）

```text
配置层 Content / Config
        │ (只读)
        ▼
系统层  WorldTickSystem ──调度──▶ 其余系统
        │
        ▼
状态层  GameState (Player / World / Npc[])
```

- **WorldTickSystem 是唯一调度者**，其余系统互不调用（除下方明列的允许边）。
- 允许的额外依赖边（其余一律禁止）：
  - `RelationshipSystem` → `MemorySystem`（关系只能由记忆派生）
  - `EventSystem` → `PersonalitySystem`（effects 中的 evidence）
  - `EventSystem` → `CultivationSystem`（effects 中的 cultivation / realm；`check.type=breakthrough`）
  - `MemorySystem` → `WorldTimeSystem`（记忆权重按当前时间计算）
  - `SaveSystem` → 全部状态层（只读/整体替换，不调用业务系统）

### 1.4 一次世界推进的固定阶段（与 JS `worldTick()` 一字对应）

```text
WorldTickSystem.Tick(state)          // = JS worldTick()
  ① WorldTimeSystem.AdvanceDay       // S.world.time.day++（含月/年进位）
  ② PersonalitySystem.RecoverMood(player)        // 玩家心境 +1
  ③ PersonalitySystem.RecoverMood(npc, all)      // NPC 心境 +1
  ④ CurrentActionSystem.UpdateActions            // 到期行动 → 完成 → 结果 + 记忆
  ⑤ RelationshipSystem.DeriveAll                 // 所有 NPC 对（含 player）关系重算
  ⑥ NpcNpcEventSystem.Process                    // 信息传播 / 互动结算
  ⑦ NpcDecisionSystem.DecideAll                  // 为 idle 的 NPC 决策并启动行动
```

**阶段顺序是冻结规则的一部分**（"当日关系变化影响当日决策"），C# 不得重排。

---

## 2. JS → C# 映射表

### 2.1 总表

| # | JS 结构 | JS 形态 | C# 类型 | 种类 | 运行时/配置分离 | 备注 |
|---|---|---|---|---|---|---|
| 1 | `S` | 顶层 `let` 字面量 | `GameState` | class | 运行时聚合 | 含流程态，见 §3.1 |
| 2 | `S.player` | 嵌套对象 | `PlayerState` | class | 运行时 | 与 `PlayerInitConfig` 分离 |
| 3 | `S.world` | 嵌套对象 | `WorldState` | class | 运行时 | `Actors` 为非序列化引用 |
| 4 | `NPCS` / `S.world.actors` | 对象字典 | `NpcRegistry`（有序）+ `WorldState.Actors` 引用 | class | 运行时 | 同一引用，非副本 |
| 5 | `reset()` 内嵌 NPC 初始数据 | 字面量 | `NpcInitData` | class（可序列化）/ SO | **必须分离** | 配置 → 运行时 |
| 6 | `EventMemory` | 对象 | `EventMemory` | class | 运行时（入档） | `id` 含时间戳，见 §8.3 |
| 7 | `relationships[targetId]` | 对象 | `RelationshipState` | class | 运行时 | 引用可变，不可用 struct |
| 8 | `currentAction` | 对象 | `CurrentAction` | class | 运行时 | 行动模板来自配置 |
| 9 | `goals.primary / secondary[]` | 对象数组 | `Goal` + `GoalType` | class + enum | 运行时（源自配置） | 类型枚举见 §3.5 |
| 10 | 玩家人格 `personality.axes[a]` | 对象 | `PlayerPersonality` + `AxisState` + `PersonalityAxis` | class + enum | 运行时 | 含 T/C/doubt |
| 11 | NPC 静态人格 `personality.{慈悲,谨慎,世故}` | 对象 | `NpcPersonality` | class | 配置 + 运行时 | 初始配置，运行中通常不变 |
| 12 | `makeActionResult()` 返回值 | 对象 | `ActionResult` + `ResultStatus` + `ResultTier` | class + enum | 运行时 | 玩家事件与 NPC 行动共用 |
| 13 | EvidenceRecord（决策文档 §7 证据追溯） | 对象 | `EvidenceRecord` | class | 运行时（可入档） | 冻结件用 LOG 文本承载，C# 结构化为可选增强，**不得改变判定** |
| 14 | `S.world.time` | 对象 | `GameTime` | struct | 运行时 | 值语义 + 纯函数推进 |
| 15 | `rollDie / rollCheck / Math.random` | 函数 | `IRng` + `RollExpr` + `RollResult` | interface + class/struct | 服务 | **唯一随机源**，不入档 |
| 16 | `S.player.cultivation` | 对象 | `CultivationState` + `RealmDefinition` | class + SO/DTO | **必须分离** | `level` 为 `int?` |
| 17 | `REALMS` | 有序数组 | `RealmTable`（有序数组） | SO / DTO 列表 | 配置 | 铁律⑩ |
| 18 | `serializeWorld / loadWorld` | 函数 | `SaveEnvelope` + `SaveDto` + `SaveService` | class + service | 存档层 | 与运行时对象分离 |
| 19 | `EVENTS / QUIZ` | 对象数组 | `EventDefinition` / `EventOption` / `EffectDef` / `CheckDef` / `MemorySpec` | SO + class | **必须分离** | 唯一执行点 |
| 20 | `applyEventEffect` 的 kind 分派 | switch | `IEffectApplier` 注册表（按 kind） | service + 多态 | 服务 | 新增 effect 不改执行器 |
| 21 | `CFG` | 对象 | `PrototypeConfig` | SO | 配置 | 参数表，禁止写死在系统里 |
| 22 | `S.player.flags` | 对象 | `Dictionary<string, FlagValue>` | 运行时 | —— | `FlagValue` = 变体/JSON 值 |
| 23 | `trajectory[]` | 对象数组 | `List<NpcTraceEntry>` | 运行时（诊断，入档） | —— | 归一化签名要求见 §9.4 |
| 24 | `lastDecision` | 对象 | `NpcDecisionSnapshot` | 运行时（诊断） | —— | 可解释性追溯用 |
| 25 | `LOG` | 字符串数组 | `List<string>` | 运行时（诊断，入档） | —— | 不参与等价比对 |
| 26 | `step/phase/feedback/diceResult/choiceConflict/choiceHeal/currentNpcReaction` | 顶层字段 | 保留在 `GameState` 内（同构） | 运行时 | —— | 见 §3.1 说明 |
| 27 | `RESOURCES / LOCATIONS / ITEMS / PLAYER_INIT` | 对象 | `ResourceDef / LocationDef / ItemDef / PlayerInitConfig` | SO / DTO | 配置 | 新增一行数据 ≠ 改代码 |
| 28 | `CHECKS` 注册表 | 对象 | `CheckRegistry`（按 `type` 字符串） | service | 服务 | 目前仅 `breakthrough` |
| 29 | `AXES` | 字符串数组 | `PersonalityAxis` enum（顺序固定） | enum | 配置常量 | 顺序参与渲染与比对 |

### 2.2 逐项说明（关键项）

#### PlayerState
- **JS 结构**：`S.player`，13 个嵌套容器 + `mood/location/items` + 人格核心输出（`axes{axis:{T,C,doubt}}`、`demon`、`conflicted{axis:int}`）+ 流程收尾字段（`breakthrough/finalDemon/transformed/acceptAns`）。
- **C# 对应**：`PlayerState`（class，纯数据、无方法）。
- **种类**：class（必须引用语义：`deriveRelationship(S.player, id, "playerRelationEffect")` 会就地写入 `player.relationships[id]`）。
- **分离**：`PlayerState` 与 `PlayerInitConfig`（identity/ability/cultivation/innateTraits/resources/location/items 的初值）**必须分离**。

#### NPCState
- **JS 结构**：`identity / ability / cultivation / innateTraits / personality / mood / life / goals / resources / memory / relationships / currentAction / trajectory`，运行期追加 `lastDecision`。
- **C# 对应**：`NpcState`（class）。
- **种类**：class。**绝不可用 struct**：`NPCS[id]` 被多处按引用读写，且 `S.world.actors` 与之同引用。
- **分离**：`NpcInitData`（配置）→ `NpcState`（运行时）。工厂 `NpcFactory.Create(NpcInitData init)` 对应 JS `makeNpc()`。

#### WorldState
- **JS 结构**：`time{year,month,day}`、`memory{eventMemories[], worldMemories[]}`、`actors`（= `NPCS` 同一引用）。
- **C# 对应**：`WorldState`（class）。
- **种类**：class。
- **关键**：`Actors` 不作为可序列化字段；实现为指向 `GameState.Npcs` 的引用（见 §7 铁律⑪）。

#### EventData
- **JS 结构**：`{ id, title, text(string|function), npc?, condition?, check?, options[] }`；选项 `{ id, text, tag, condition?, ctx|ctxFn, check, effects[], effectsOnSuccess?, effectsOnFail?, memory? }`。
- **C# 对应**：`EventDefinition`（ScriptableObject）→ 启动时转为只读 `EventRuntime`（求值闭包/条件委托）；`EventOption`、`EffectDef`、`CheckDef`、`MemorySpec` 为可序列化 class。
- **种类**：SO（作者载体）+ class（运行时解析）。
- **分离**：**必须**。`text`/`ctx`/`condition` 在 JS 中可为函数（依赖 `S`）；C# 用 `IConditionEvaluator` / `IContextProvider` 接口承载，数据资产只存 id 与静态文本。

#### ActionResult（统一 Result）
- **JS 结构**：`{ source, actorId, type, optionId, status, reason, check, tier, score, effects, memoryIds, at }`。
- **C# 对应**：`ActionResult` + `ResultStatus{Succeeded,Blocked,Failed}` + `ResultTier{None,Clear,Flaw}`。
- **种类**：class + enum。**禁止**用 bool 表达成败。

#### EvidenceRecord
- **JS 结构**：冻结件中人格证据以 `LOG` 文本 + `applyEvidence` 参数承载（决策文档 §7 规定字段：事件/情境/代价/方向/权重）。
- **C# 对应**：`EvidenceRecord`（class，可选结构）。
- **种类**：class。
- **约束**：**引入结构化记录不得改变任何判定数值**；记录是"事后可追溯"，不是"参与计算"。

#### WorldTime
- **JS 结构**：`{ year, month, day }`，`day++` 就地修改；`toDays()` 绝对日计数；`addDays()` 返回新对象。
- **C# 对应**：`GameTime`（`readonly struct`）+ `WorldTimeSystem` 纯函数 `ToDays / AddDays / AdvanceOneDay`。
- **种类**：struct（值语义）。
- **约束**：`ToDays(t) = year*360 + (month-1)*30 + day`；`AddDays` 的进位循环条件必须是 `d > daysPerMonth`（**严格大于**），保持与 JS 逐位一致。

#### Memory
- **JS 结构**：`{ id, time, text, importance, involved[], type, knownBy[], relationEffect|null, playerRelationEffect|null }`；`MEM_INDEX` 为派生 id→mem 索引。
- **C# 对应**：`EventMemory`（class）；`MemoryIndex`（`Dictionary<string,EventMemory>`，派生、重建、不入档）。
- **种类**：class。
- **分离**：记忆的**定义**（事件作者声明的 `memory` 规格）属配置；记忆**实例**属运行时。

#### Relationship
- **JS 结构**：`{ attitude, trust, familiarity, debt, grievance, keyMemoryIds[] }`，全部由 `deriveRelationship` 从记忆重算（无独立衰减）。
- **C# 对应**：`RelationshipState`（class）。
- **种类**：class。**禁止**缓存派生结果到配置或存档之外的地方（存档中的关系是快照，读档后仍会被重算）。

#### CurrentAction
- **JS 结构**：`{ type, status:"idle"|"active", targetId, locationId, startedAt, endsAt, data{}, result }`。
- **C# 对应**：`CurrentAction` + `ActionStatus`（enum）+ `ActionTemplate`（配置，来自 `CFG.npcAction`）。
- **种类**：class + enum。
- **约束**：只有 `CurrentActionSystem.StartAction` 写 `CurrentAction`（对应 JS 唯一写点 `startNpcAction`）。

#### Goal
- **JS 结构**：`{ id, type, priority, target }`；`primary` 单值 + `secondary[]`。
- **C# 对应**：`Goal`（class）+ `GoalType{Cultivation,Resource,Recovery,Social}`（enum）。
- **种类**：class + enum。
- **约束**：Goal 表示"想达成什么"，Action 表示"具体做什么"，两者**不可合并**（铁律②）。

#### Personality
- **JS 结构**：玩家 `{ axes:{axis:{T,C,doubt}}, demon, conflicted{} }`；NPC `{ 慈悲, 谨慎, 世故 }`（静态整数值，三轴）。
- **C# 对应**：`PlayerPersonality` + `AxisState`（class）；`NpcPersonality`（class）；`PersonalityAxis`（enum，顺序 = `AXES`）。
- **种类**：class + enum。
- **约束**：`PersonalitySystem.ApplyEvidence` 是 v0.4-FREEZE 冻结算法，**逐行对应，禁止改写**。

#### Dice / RollCheck
- **JS 结构**：`rollDie(sides) = 1 + floor(random()*sides)`；`rollCheck("2d6")` 支持 `NdM`；`Math.random` 被验证脚本替换为 LCG。
- **C# 对应**：`IRng`（`double NextUnit()`、`int RollDie(int sides)`、`RollResult Roll(RollExpr)`、`int RollCheck(string expr)`）；实现 `LcgRng`（验收用）、`UnityRandomRng`（正式用）。
- **种类**：interface + class。
- **约束**：**唯一随机源**，禁止散落 `UnityEngine.Random`；RNG 状态**不入档**（铁律⑫）。

#### Cultivation
- **JS 结构**：玩家 `{ realmId, realm(派生显示串), level(int|null) }`；NPC 仅 `{ realm, level }`（无 realmId，见 §8.9）。
- **C# 对应**：`CultivationState`（class，`int? Level`）+ `RealmDefinition`（SO/DTO）+ `RealmTable`（有序数组）。
- **种类**：class + SO/DTO。
- **分离**：**必须**。境界表是配置；当前修为是状态。

#### Save / Load
- **JS 结构**：`serializeWorld()` → `{ saveVersion, savedAt, S(剔除 world.actors), NPCS, LOG }`；`loadWorld()` = 解析 → 版本 → 结构校验 → 整体替换 + 引用重绑 + 索引重建。
- **C# 对应**：`SaveEnvelope`（顶层）+ `SaveDto`（`PlayerDto`/`WorldDto`/`NpcDto` 或直接同构映射）+ `SaveService`（序列化/校验/加载）。
- **种类**：class（DTO）。
- **分离**：**必须**。存档 DTO 与运行时 POCO 分离，避免序列化器直接写运行时对象图（引用同一性会被复制成两份）。

#### Flag / Trajectory / lastDecision / LOG
- **JS 结构**：`flags{}` 任意值；`trajectory[]{day,absDay,kind,detail{}}`；`lastDecision{}`；`LOG[]`。
- **C# 对应**：`Dictionary<string,FlagValue>`；`List<NpcTraceEntry>`（`Kind` enum + 分型 payload）；`NpcDecisionSnapshot`；`List<string>`。
- **种类**：运行时数据。
- **约束**：诊断类数据**不参与任何判定**；`trajectory` 的归一化签名需与 `b6Snapshot` 对齐（§9.4）。

#### 流程态字段
- **JS 结构**：`step / phase / feedback / diceResult / choiceConflict / choiceHeal / currentNpcReaction` 与实体状态同层（都在 `S` 内）。
- **C# 对应**：保留在 `GameState` 内（同构），不另拆 `FlowState`。
- **理由**：`serializeWorld` 序列化整个 `S`，包括这些字段；拆分会造成 C# 存档格式与 JS 结构分歧，增加无谓的映射风险。**这是"表示层差异最小化"的选择，不改变任何规则。**

### 2.3 本规格定死的架构选择（消除歧义）

| # | 决策 | 理由 |
|---|---|---|
| D1 | NPC 注册表使用**有序**映射（插入序 = `reset()` 中的声明序） | JS `for (const id in NPCS)` 与 `Object.keys(NPCS)` 依赖插入序；`chooseNpcAction` 用严格 `>` 比较，平局取先出现者，顺序不同 → 决策不同 |
| D2 | `RelationshipState` / `CurrentAction` / `EventMemory` / `NpcState` 一律 **class** | 存在就地修改与多引用共享 |
| D3 | `GameTime` 用 **struct**，由 `WorldTimeSystem` 纯函数推进 | 避免"半修改"的时间值；`AddDays`/`ToDays` 天然纯函数 |
| D4 | 内容数据（EVENTS/QUIZ/REALMS/RESOURCES/ITEMS/LOCATIONS/NPC 初始/CFG/PLAYER_INIT）以 **ScriptableObject 编辑 + 规范化 JSON 导出**双形态存在 | SO 便于编辑器作业；JSON 是与 JS 数据逐字节比对的唯一形态 |
| D5 | 效果（effect）分派走**注册表**（`kind → IEffectApplier`），不用 `switch` 硬编码在系统内 | 对应"新增事件原则上只改数据" |
| D6 | `RNG`、`MEM_INDEX`、任何缓存**均不入档** | 派生物不入档（v0.6-E 已确立） |
| D7 | 流程态保留在 `GameState` 内，不拆层 | §2.2 已述 |
| D8 | 所有数值计算沿用 **double**，不使用 `decimal`/`float` | 与 JS IEEE754 双精度对齐；`float` 会造成哈希分歧 |

---

## 3. State 数据结构（精确字段清单）

> 以下字段清单逐项来自冻结件，**不得增删**。新增字段 = 改冻结规则 = 迁移缺陷。

### 3.1 GameState

```text
GameState
├─ Step            int              // S.step
├─ Phase           string           // "quiz" | "event"
├─ Feedback        FeedbackNote?    // S.feedback  {type,text}
├─ DiceResult      string?          // S.diceResult（显示串；不参与等价比对）
├─ ChoiceConflict  bool             // S.choiceConflict（单次判定用，非持久语义）
├─ ChoiceHeal      bool             // S.choiceHeal
├─ CurrentNpcReaction NpcReaction?  // S.currentNpcReaction（缓存，render 只读）
├─ Player          PlayerState
├─ World           WorldState
└─ Npcs            NpcRegistry      // = JS NPCS；World.Actors 指向它
```

### 3.2 PlayerState

```text
PlayerState
├─ Identity       { Name, Gender, Faction, Occupation }
├─ Ability        { GenGu:int, ShenShi:int, WuXing:int }
├─ Cultivation    { RealmId:string, Realm:string(派生显示串), Level:int? }
├─ InnateTraits   { SpiritRoot:string, SpecialTraits:List<string> }
├─ Personality    PlayerPersonality
│                 ├─ Axes: Dictionary<PersonalityAxis, AxisState{T:double, C:double, Doubt:int}>
│                 ├─ Demon: double
│                 └─ Conflicted: Dictionary<PersonalityAxis, int>   // 记录矛盾发生时的 C（整数）
├─ Mood           double      // 0..100
├─ Life           { Age:int?, Lifespan:int? }
├─ Goals          { Primary: Goal?, Secondary: List<Goal> }
├─ Resources      Dictionary<string, int>      // { lingGu, spiritStone }
├─ Location       string                        // locationId
├─ Items          Dictionary<string, int>       // { itemId: quantity }
├─ Memory         { EventMemoryIds:List<string>, KnownWorldMemoryIds:List<string> }
├─ Relationships  Dictionary<string, RelationshipState>   // player → npcId
├─ CurrentAction  CurrentAction
├─ Flags          Dictionary<string, FlagValue>
├─ QuizT          Dictionary<PersonalityAxis, double>
├─ Breakthrough   BreakthroughSnapshot?
└─ FinalDemon     double   ｜ Transformed:int ｜ AcceptAns:string?
```

`BreakthroughSnapshot = { D:int, CultBonus:double, MoodBonus:double, DiceBonus:double, Score:double, Gate:int, CultDiff:int, Status:ResultStatus, Tier:ResultTier? }`

### 3.3 WorldState

```text
WorldState
├─ Time    GameTime { Year:int, Month:int, Day:int }
├─ Memory  { EventMemories:List<EventMemory>, WorldMemories:List<WorldMemory> }
└─ Actors  IReadOnlyDictionary<string, NpcState>   // 引用 GameState.Npcs，非副本、非序列化字段
```

### 3.4 NpcState

```text
NpcState
├─ Identity       { Name, Gender, Faction, Occupation }
├─ Ability        { GenGu, ShenShi, WuXing }
├─ Cultivation    { Realm:string, Level:int }        // 注意：NPC 无 realmId（见 §8.9）
├─ InnateTraits   { SpiritRoot, SpecialTraits[] }
├─ Personality    NpcPersonality { Compassion:int, Caution:int, Worldliness:int }
│                 // 对应 CFG.npcSelection.personality 的键「慈悲/谨慎/世故」
├─ Mood           double
├─ Life           { Age:int, Lifespan:int }
├─ Goals          { Primary:Goal?, Secondary:List<Goal> }
├─ Resources      { LingGu:int, SpiritStone:int }
├─ Memory         { EventMemoryIds[], KnownWorldMemoryIds[] }
├─ Relationships  Dictionary<string, RelationshipState>   // 键含 "player" 与其它 npcId
├─ CurrentAction  CurrentAction
├─ Trajectory     List<NpcTraceEntry>
└─ LastDecision   NpcDecisionSnapshot?    // 运行期追加（JS 中为隐式字段）
```

### 3.5 枚举与值对象

```text
GoalType        = Cultivation | Resource | Recovery | Social
                  // 来源：CFG.npcSelection.actionGoalMap 的值集

ActionType      = Cultivate | Gather | Travel | Rest | Visit | Trade | ShareInfo
                  // 来源：CFG.npcAction 的键集（getCandidateActions 返回 Object.keys(CFG.npcAction)）

ActionStatus    = Idle | Active
ResultStatus    = Succeeded | Blocked | Failed      // JS 字符串 "success"/"blocked"/"failed"
ResultTier      = Clear | Flaw                       // 仅突破使用
PersonalityAxis = Compassion | Caution | Worldliness // 顺序 = AXES = ["慈悲","谨慎","世故"]
TraceKind       = Decision | Complete | Relation | Learn | Blocked | Failed
```

### 3.6 EventMemory / RelationshipState / CurrentAction / ActionResult

```text
EventMemory
├─ Id                  string        // JS: "em_{count}_{Date.now()}"（时间戳部分不确定，见 §8.3）
├─ Time                GameTime
├─ Text                string
├─ Importance          int
├─ Involved            List<string>  // 直接参与者
├─ Type                string
├─ KnownBy             List<string>  // 知道者（默认 = Involved；share_info 可扩展）
├─ RelationEffect      RelationEffect?          // NPC 视角
└─ PlayerRelationEffect RelationEffect?          // 玩家视角（不镜像）

RelationEffect   = { Trust:double?, Familiarity:double?, Debt:double?, Grievance:double? }
RelationshipState= { Attitude:double, Trust:double, Familiarity:double, Debt:double,
                     Grievance:double, KeyMemoryIds:List<string> }

CurrentAction
├─ Type        string        // "idle" 或 ActionType
├─ Status      ActionStatus
├─ TargetId    string?
├─ LocationId  string?
├─ StartedAt   GameTime?
├─ EndsAt      GameTime?
├─ Data        ActionData    // { RelationEffect? }
└─ Result      ActionResult? // 完成后保留，供 recentActionPenalty 读取 .Type

ActionResult
├─ Source      string        // "event" | "npcAction" | "breakthrough"
├─ ActorId     string?
├─ Type        string        // 行动类型 / 事件 id / "zhuji"
├─ OptionId    string?
├─ Status      ResultStatus
├─ Reason      string?
├─ Check       CheckResult?  // { Dice, Roll, Dc, Ability, Label, Ok, Score?, Components? }
├─ Tier        ResultTier?
├─ Score       double?
├─ Effects     Dictionary<string, FlagValue>
├─ MemoryIds   List<string>
└─ At          GameTime
```

`MemoryIndex`（`Dictionary<string,EventMemory>`）是**派生物**：每次记忆新增时写入，读档后由 `World.Memory.EventMemories` 重建，**不入档**。

---

## 4. System 职责边界

> 每个系统给出：职责 / 输入 / 输出 / 可改状态 / 禁改状态 / 依赖。
> **通用禁令**：任何系统不得直接写 `RelationshipState` 的 trust/debt/grievance/familiarity —— 只能写记忆，由 `RelationshipSystem` 派生。

### 4.1 PersonalitySystem（对应 JS `applyEvidence` / 心境恢复 / 终局心魔）

| 项 | 内容 |
|---|---|
| 职责 | 证据 → 画像（T/C/doubt）、心魔累计、心境加减、怀疑期、冲突分级、终局心魔计算 |
| 输入 | `PlayerState`、`EvidenceDef{axis,dir,w}`、`ctx`、`label`、`isQuiz`、`PrototypeConfig` |
| 输出 | 就地更新 T/C/doubt/demon/conflicted/mood；发出 `FeedbackNote`（旁白/NPC/心魔） |
| 可改状态 | `Player.Personality.*`、`Player.Mood`、`GameState.Feedback/ChoiceConflict/ChoiceHeal` |
| 禁改状态 | `World`、`Npcs`、`Player.Memory/Relationships`、任何 NPC 人格 |
| 依赖 | `PrototypeConfig`（CFG 人格核心参数） |
| **冻结** | v0.4-FREEZE：公式、阈值、舍入与执行顺序**逐行不可改** |

### 4.2 MemorySystem（对应 `addEventMemory / getMemoryWeight / getMemById / daysBetween`）

| 项 | 内容 |
|---|---|
| 职责 | 写入事件记忆、维护 id→记忆索引、按当前时间计算有效权重 |
| 输入 | `WorldState`、`GameState`（id 计数）、文本/重要度/参与者/类型/关系语义 |
| 输出 | 新增 `EventMemory`；写入 `MemoryIndex`；返回 `memoryId` |
| 可改状态 | `World.Memory.EventMemories`、`MemoryIndex` |
| 禁改状态 | `Importance`（永久不变）、任何关系数字、任何实体状态 |
| 依赖 | `WorldTimeSystem`（权重按当前时间） |
| 约束 | `Involved` 与 `KnownBy` **分离**（铁律④）；`GetMemById` 必须走索引 + 回退线性查找（等价） |

### 4.3 RelationshipSystem（对应 `deriveRelationship`）

| 项 | 内容 |
|---|---|
| 职责 | 从记忆（按 `effectKey` 选视角）重算六维关系；维护 `keyMemoryIds` |
| 输入 | `actor`（`PlayerState` 或 `NpcState`）、`targetId`、`effectKey`（`"relationEffect"` / `"playerRelationEffect"`）、`PrototypeConfig` |
| 输出 | 就地写入 `actor.Relationships[targetId]` |
| 可改状态 | 仅该 `actor` 的 `Relationships[targetId]` |
| 禁改状态 | 记忆、时间、人格、资源、任何其他 actor |
| 依赖 | `MemorySystem`、`WorldTimeSystem` |
| 约束 | **无独立时间衰减**（铁律③）；trust/familiarity/debt/grievance 各自 clamp 0..100，attitude 线性组合 clamp -100..100 |

### 4.4 WorldTimeSystem（对应 `daysBetween / toDays / addDays`）

| 项 | 内容 |
|---|---|
| 职责 | 绝对日计数、日期加天、单日推进（含月/年进位） |
| 输入 | `GameTime`、天数 |
| 输出 | 新 `GameTime` / `int absDay` |
| 可改状态 | 仅 `World.Time`（经 `AdvanceOneDay`） |
| 禁改状态 | 其余一切 |
| 依赖 | `PrototypeConfig.time`（30 天/月、12 月/年、360 天/年） |

### 4.5 WorldTickSystem（调度器）

| 项 | 内容 |
|---|---|
| 职责 | **只**按 §1.4 固定顺序调度；`AdvanceTime(N)` = 循环 N 次 `Tick()` |
| 输入 | `GameState`、N |
| 输出 | 世界状态推进；`LOG` 追加一行"推进 N 天" |
| 可改状态 | 无自身状态；通过被调系统间接修改 |
| 禁改状态 | **不承载任何业务规则**（铁律⑧） |
| 依赖 | 全部系统（作为唯一调度者） |
| 约束 | `AdvanceTime(N)` ≡ N 次 `Tick()`（铁律⑨）；不得在循环外做批处理优化 |

### 4.6 EventSystem（对应 `runEventOption / resolveCheck / applyEventEffect / writeEventMemory / activeSeq`）

| 项 | 内容 |
|---|---|
| 职责 | 事件执行唯一入口：条件 → 全量预检 → 判定 → 应用 → 记忆；生成统一 `ActionResult` |
| 输入 | `GameState`、`EventDefinition`、`EventOption`、`PrototypeConfig`、`ContentDatabase` |
| 输出 | `ActionResult` |
| 可改状态 | `Player.*`（effects 覆盖范围）、`World.Memory`（经 `MemorySystem`）、`Relationships`（经 `RelationshipSystem`） |
| 禁改状态 | 不得绕过预检写入状态；不得在 `Blocked` 时留下任何副作用 |
| 依赖 | `PersonalitySystem`、`CultivationSystem`、`MemorySystem`、`RelationshipSystem`、`CheckRegistry`、`IEffectApplier` 注册表 |
| 约束 | 执行顺序固定：① condition → ② 全量预检（影子账本）→ ③ 判定 → ④ 应用 → ⑤ 记忆；`effects` 恒生效，`effectsOnSuccess/Fail` 二选一；`Succeeded/Blocked/Failed` 三态；**失败仍写共有效果与证据**（铁律⑤⑥） |

### 4.7 DiceSystem（对应 `rollDie / rollCheck`）

| 项 | 内容 |
|---|---|
| 职责 | 唯一随机源；解析 `NdM` 表达式；骰子结果结构 |
| 输入 | 骰式字符串（`d20`/`2d6`/`d100`）、sides |
| 输出 | `RollResult{ Expr, Rolls[], Total }` |
| 可改状态 | 自身 RNG 状态 |
| 禁改状态 | **一切世界状态**；不得修改 attitude/willingness（骰子只影响 tone 与判定结果） |
| 依赖 | 无 |
| 约束 | RNG 状态**不入档**（铁律⑫）；正式实现用 `UnityRandomRng`，验收用 `LcgRng` |

### 4.8 CultivationSystem（对应 `cultDisplay / attemptBreakthrough` + effects `cultivation`/`realm`）

| 项 | 内容 |
|---|---|
| 职责 | 修为增量、境界跃迁、突破判定、突破落地（成功跃迁 / 失败心境打击 / 写突破记忆） |
| 输入 | `PlayerState`、`RealmTable`、`PrototypeConfig.breakthrough`、`IRng` |
| 输出 | `ActionResult`（`Blocked` / `Succeeded(tier=Clear|Flaw)` / `Failed`）；落地后境界与心境 |
| 可改状态 | `Player.Cultivation`、`Player.Mood`（仅失败落地）、`World.Memory`（经 `MemorySystem`） |
| 禁改状态 | 不得在其他地方"顺手加修为"；**心魔不直接进突破评分**（v0.4 铁律） |
| 依赖 | `MemorySystem`、`WorldTimeSystem`、`DiceSystem`、`RealmTable` |
| 约束 | 修为封顶策略 = **阻止增长并在预检拦下**；`realm` 效果只允许跳到 `Realm.Next` |

### 4.9 SaveSystem（对应 `serializeWorld / validateSaveShape / loadWorld / slot* / inspectSlot`）

| 项 | 内容 |
|---|---|
| 职责 | 序列化 → 版本校验 → 结构校验 → 整体替换 + 引用重绑 + 索引重建；档位只读检查 |
| 输入 | `GameState`（存）/ `string json`（读） |
| 输出 | `SaveResult{Status,Reason}` |
| 可改状态 | 仅在**校验全部通过后**整体替换 `GameState` |
| 禁改状态 | 四类非法存档（版本不符 / JSON 损坏 / 结构缺字段 / 字段类型错误）下**零副作用** |
| 依赖 | 全部状态层（只读）+ `RealmTable`（校验 realmId 合法性） |
| 约束 | 只序列化一份 actors（铁律⑪）；RNG 不入档（铁律⑫）；`inspectSlot` 与 `loadWorld` **完全分离实现路径** |

### 4.10 边界归属的补充说明（避免歧义）

- `CurrentActionSystem`（`startNpcAction / updateNpcActions / completeNpcAction`）**只执行**，不做选择 → 归属 `Systems/`，与 `NpcDecisionSystem`（`getCandidateActions / canStartNpcAction / scoreNpcAction / chooseNpcAction`）**分离为两个类**，只有前者的 `StartAction` 写 `CurrentAction`。
- `NpcReactionSystem`（`npcReact`）**纯只读**：不修改任何四地基，只产出 `NpcReaction{Attitude,Willingness,Tone,Conceal,Text,Breakdown}`；骰子仅参与 `Tone`。
- `NpcNpcEventSystem`（`processNpcNpcEvents`）在冻结件中是**空实现占位**；C# 同样保留空实现，互动结算实际发生在 `completeNpcAction` 内。**这是冻结事实，不作为迁移改进点。**

---

## 5. 数据与配置分离

### 5.1 三分法

| 类别 | 内容 | 载体 | 生命周期 |
|---|---|---|---|
| **静态配置数据** | `EVENTS`、`QUIZ`、`REALMS`、`RESOURCES`、`ITEMS`、`LOCATIONS`、`PLAYER_INIT`、`NPC 初始数据`、`CFG`、`AXES`、`CULT_NUM_CN`、效果/判定注册表 | ScriptableObject（编辑）+ 规范化 JSON（比对/加载） | 随构建版本，不随存档 |
| **运行时状态** | `PlayerState`、`WorldState`、`NpcState[]`、`EventMemory`、`RelationshipState`、`CurrentAction`、`Trajectory`、`LastDecision`、`Flags`、流程态、`LOG` | POCO class 实例 | 内存，入档 |
| **存档数据** | 上述运行时状态的**快照 DTO**（剔除 `Actors`、剔除 `MemoryIndex`、剔除 RNG） | `SaveEnvelope` + `SaveDto` | localStorage / 文件 |

### 5.2 各项处理

| 数据 | 归属 | C# 载体 | 运行时对象与配置对象是否分离 |
|---|---|---|---|
| `EVENTS` | 静态配置 | `EventDefinition`（SO）→ `EventRuntime` | **必须分离** |
| `QUIZ` | 静态配置 | 同上（同一类型，标记 `IsQuiz`） | **必须分离** |
| `REALMS` | 静态配置 | `RealmTable`（**有序数组**，非字典） | **必须分离** |
| `RESOURCES` | 静态配置 | `ResourceDef`（SO/DTO） | 分离 |
| `ITEMS` | 静态配置 | `ItemDef`（SO/DTO） | 分离 |
| `LOCATIONS` | 静态配置 | `LocationDef`（SO/DTO） | 分离 |
| `PLAYER_INIT` | 静态配置 | `PlayerInitConfig` | 与 `PlayerState` 分离 |
| `NPC 初始数据` | 静态配置 | `NpcInitData`（列表，**顺序即插入序**） | 与 `NpcState` 分离 |
| `CFG` | 静态配置 | `PrototypeConfig`（SO，分节：Core/Breakthrough/Time/Npc/NpcAction/NpcSelection/NpcReaction/CtxAdd） | 分离（所有系统只读引用） |

### 5.3 原则（照录并落点）

> **内容数据不写死在系统代码中。**

落点：
1. 新增一种 `effect.kind` → 在 `IEffectApplier` 注册表加一条实现，**不改 `EventSystem`**。
2. 新增一个事件/选项 → 只加 `EventDefinition` 资产，**不改任何系统**。
3. 新增资源/物品/地点/境界 → 只加数据表一行，**不改核心**。
4. 调整原型参数 → 只改 `PrototypeConfig`，**不改代码**（且必须重新过等价性验收，见 §9）。
5. 玩家/NPC 初始数据 → 只改配置，**不改 `Reset()`**。

---

## 6. Unity 工程目录

### 6.1 目录设计（沿用给定结构，不扩展）

```text
Assets/
├─ Scripts/
│  ├─ Core/       // 组装根与基础设施
│  │              //   GameRoot、PrototypeConfig、ContentDatabase、
│  │              //   IRng/LcgRng/UnityRandomRng、R1/Clamp 数值工具、PersonalityAxis 等枚举
│  ├─ State/      // 纯数据（POCO，无方法）
│  │              //   GameState、PlayerState、WorldState、NpcState、NpcRegistry、
│  │              //   EventMemory、RelationshipState、CurrentAction、ActionResult、
│  │              //   GameTime、Goal、NpcTraceEntry、NpcDecisionSnapshot
│  ├─ Systems/    // 无状态服务（9 个系统 + 边界类）
│  │              //   PersonalitySystem、MemorySystem、RelationshipSystem、
│  │              //   WorldTimeSystem、WorldTickSystem、EventSystem、DiceSystem、
│  │              //   CultivationSystem、SaveSystem、
│  │              //   CurrentActionSystem、NpcDecisionSystem、NpcReactionSystem、NpcNpcEventSystem
│  ├─ Data/       // 配置类型定义（SO/DTO）+ 规范化 JSON 导入导出
│  │              //   EventDefinition、EffectDef、CheckDef、MemorySpec、
│  │              //   RealmDefinition、ResourceDef、ItemDef、LocationDef、
│  │              //   NpcInitData、PlayerInitConfig、JsonContentImporter/Exporter
│  ├─ Events/     // 事件运行时：条件求值、上下文提供、效果分派注册表、CheckRegistry
│  ├─ NPC/        // NpcFactory（= makeNpc）、行动模板解析、轨迹文本化（traceText）
│  ├─ Save/       // SaveEnvelope/SaveDto、SaveService、SaveShapeValidator、SlotStore
│  └─ Debug/      // 开发期只读工具：数据引用校验（= F-1）、一键总回归入口（= F-2）、
│                 //   存档检查器（= F-3）、等价性快照导出器（ParitySnapshot，= b6Snapshot）
├─ Data/
│  ├─ Events/     // 事件内容资产（EventDefinition .asset）
│  ├─ NPC/        // NPC 初始数据（NpcInitData 列表）
│  ├─ Items/      // ItemDef
│  ├─ Resources/  // ResourceDef
│  ├─ Locations/  // LocationDef
│  └─ Realms/     // RealmTable（有序）
├─ Scenes/
├─ UI/
└─ Art/
```

### 6.2 关于目录的两点澄清（非修改）

1. **`Scripts/Events/` 与 `Data/Events/` 分工必须明确**，否则会出现"事件逻辑与事件数据混放"：
   - `Data/Events/` = **内容**（作者写的资产，纯数据）；
   - `Scripts/Events/` = **机制**（如何解释与执行这些数据，通用代码）。
   两者的关系是"机制解释内容"，正是"新增事件只改数据"这条验收线的物理保证。

2. **`Scripts/Core/` 承担组装根与数值工具**，不新增目录。`R1/Clamp/ToDays` 等与 JS 逐位对齐的工具必须集中一处，便于审计（§8.2）。

---

## 7. 冻结铁律（迁移期强约束）

> 以下 13 条自冻结日起对 C# 实现同等生效。**任何一条被违反，即判定迁移缺陷，不作"优化"解释。**

| # | 铁律 | C# 落点与防违反手段 |
|---|---|---|
| ① | 人格核心算法不得改写 | `PersonalitySystem.ApplyEvidence` 逐行对照 `applyEvidence`；建立"单函数输入输出比对"单元测试（§9.3）；舍入用 `R1` 工具（§8.2） |
| ② | Goal → Action → Execution → Result 四层分离 | `Goal`/`NpcDecisionSystem`/`CurrentActionSystem`/`ActionResult` 四个独立类型；**只有 `CurrentActionSystem.StartAction` 写 `CurrentAction`**；代码审查项 |
| ③ | Relationship 只能由 Memory 派生 | `RelationshipState` 无任何公开 setter 供外部写；只暴露 `RelationshipSystem.Derive`；禁止在 `NpcState`/`PlayerState` 上提供"直接加 trust"的 API |
| ④ | EventMemory 与 knownBy 分离 | `EventMemory.Involved` 与 `EventMemory.KnownBy` 为两个独立列表；构造函数默认 `KnownBy = Involved` 的**副本**（非引用共享）；扩宽只能经 `ShareInfo` 路径 |
| ⑤ | `success / blocked / failed` 三态语义 | `ResultStatus` 枚举，**禁止用 bool**；`Blocked`/`Failed` 分支必须提前返回且不写"成功"记忆 |
| ⑥ | 玩家事件失败仍记录行为证据 | `EventSystem` 中 `effects`（恒生效）与 `effectsOnSuccess/Fail`（二选一）三组分离；`Failed` 不阻断 `effects` 与共有记忆 |
| ⑦ | NPC 行动 blocked/failed 不伪造成功效果 | `CurrentActionSystem.Complete` 中资源不足 → `Blocked`，目标缺失 → `Failed`；两分支**不转移资源、不写记忆、不写关系、不记"完成"**；日志/轨迹记为受阻/失败 |
| ⑧ | `WorldTick` 是调度器，不承载业务规则 | `WorldTickSystem.Tick` 方法体内**只允许出现 7 次系统调用**；禁止 if/计算分支；代码审查项 |
| ⑨ | `advanceTime(N)` ≡ N 次单日 Tick | `AdvanceTime(N)` 只写 `for(i<N) Tick()`；禁止批量捷径；必须通过"批量 vs 逐天"快照等价测试（§9.3） |
| ⑩ | `REALMS` 使用有序数组，不依赖字典迭代 | `RealmTable` 以 `List<RealmDefinition>` 存储，`RealmById` 用线性查找/显式 id→index 映射，**禁止 `Dictionary` 迭代序推断境界归属** |
| ⑪ | 保存只序列化一份 actors，加载后重建 `WorldState.actors` 引用 | `SaveDto` **不包含** `Actors` 字段；`Actors` 标记为不序列化；`Load` 最后一步 `World.Actors = Npcs`；校验器显式拒绝含 `actors` 的存档 |
| ⑫ | RNG 不进入存档 | `IRng` 实例挂在 `GameRoot`，不进 `GameState`；`SaveDto` 无任何 RNG 字段；校验器拒绝额外字段或忽略并告警（按 §9.5 定死：**忽略且不报错**，与 JS 行为一致） |
| ⑬ | HTML/JS 冻结版是行为基准，不一致即迁移缺陷 | 所有争议以冻结件为准；"看起来更合理"不构成修改理由；改动必须走 §9 全量验收并留下哈希证据 |

### 7.1 两条衍生硬规则（源自铁律，单独强调）

- **禁止把心魔作为道德惩罚**：心魔只经"自我矛盾 → 心境 → 突破读心境"链条影响结果，C# 不得新增"心魔直接扣突破分"的逻辑。
- **骰子不得推翻长期关系**：`NpcReactionSystem` 中 attitude/willingness/conceal 的计算路径**不得接受 `IRng` 参数**（编译期即防违反）。

---

## 8. 迁移风险清单

> 每项给出：风险 → 后果 → 对策 → 验证方式。

### 8.1 JS 动态对象 → C# 强类型

- **风险**：JS 对象可任意加字段（`n.lastDecision`、`ca.result.type`、`trajectory.detail` 为异构对象）。
- **后果**：C# 若字段不全，会在运行时抛异常或静默丢数据，且丢的是**参与判定**的字段（如 `currentAction.result.type` 被 `recentActionPenalty` 依赖）。
- **对策**：以 §3 清单为唯一依据建类型；诊断类异构 payload 用 `NpcTracePayload` 分型 class（按 `TraceKind` 取用），不用 `object`。
- **验证**：C# 侧对每次 `Tick` 做"必填字段非空"断言；`Debug/` 下提供 `TrajectoryDumper` 与 JS `traceText` 输出比对。

### 8.2 数值舍入（**最高优先级隐患**）

- **风险**：JS `Math.round(x)` 对 `.5` **向上取整**（`Math.round(-0.5) === -0`，`Math.round(-1.5) === -1`）；C# `Math.Round(x)` 默认 **银行家舍入**（`ToEven`），`Math.Round(0.5)=0`、`Math.Round(1.5)=2`、`Math.Round(2.5)=2`。
- **后果**：`r1()` 在大量中间量上产生 ±0.1 偏差 → 关系/评分/心境逐日漂移 → 360 天快照哈希必然不同。
- **对策**：`R1(v) => Math.Floor(v * 10 + 0.5) / 10`（等价于 JS `Math.round` 对全部实数）；另建 `RoundHalfUp` 覆盖 `Math.round(int)` 场景（`conflicted` 写入、`C` 显示）。**禁止使用 `Math.Round` 默认重载。**
- **验证**：随机抽样 10 万个 double 值，比对 JS `r1` 与 C# `R1` 的字符串表示完全一致。

### 8.3 记忆 id 含时间戳

- **风险**：`id = "em_" + count + "_" + Date.now()`，`Date.now()` 不可复现。
- **后果**：任何"逐字节比对记忆对象"的方案都会失败；若 C# 改为确定性 id，则与 JS 不一致的字段被误判为缺陷。
- **对策**：`ParitySnapshot` 中**剔除 id 的时间戳段**，只比对 `em_{count}_` 前缀与 `count` 单调性；要求 C# 也使用同构 id 方案（`"em_{count}_{ticks}"`）以保持"id 是元数据"这一事实。
- **验证**：快照投影中显式列出被剔除字段（§9.4），任何未列出的差异即 FAIL。

### 8.4 数组/字典顺序依赖

- **风险**：`for (const id in NPCS)`、`Object.keys(NPCS).filter(...)`、`Object.keys(CFG.npcAction)`、`getNpcGoals` 合并顺序、`Object.entries(ctx)`。
- **后果**：`chooseNpcAction` 使用严格 `>` 比较，**平局取先出现者**；插入序不同 → 选中的行动/目标不同 → 长期世界分叉。
- **对策**：D1 定死 NPC 注册表为插入有序结构；`CFG.npcAction` 的候选顺序固定为配置声明序；C# 侧**不得使用无序遍历的哈希容器**参与候选遍历。
- **验证**：构造"多 NPC 平局"场景，JS 与 C# 选中同一 `(action, target)`。

### 8.5 引用关系（双份真相）

- **风险**：`S.world.actors === NPCS` 是引用同一性；朴素序列化/反序列化会复制成两份。
- **后果**：读档后出现两套 NPC 数据，`worldTick` 遍历 `NPCS` 而面板读 `actors`，状态分裂且难以排查。
- **对策**：铁律⑪；`Actors` 为非序列化只读引用；`GameState.Npcs` 是唯一真实容器；`Load` 末尾显式重绑。
- **验证**：读档后断言 `ReferenceEquals(World.Actors, GameState.Npcs)`；round-trip 快照等价。

### 8.6 Save / Load

- **风险**：JS 校验"只查结构不查语义"，四类拒绝（版本 / JSON 损坏 / 缺字段 / 类型错误）各有一处措辞；C# 若把 `null` 与缺字段混为一谈，拒绝口径会不一致。
- **后果**：损坏存档可能被部分加载，污染当前世界（JS 明确要求零副作用）。
- **对策**：`SaveShapeValidator` 逐条对齐 14 个 `player` 容器 + `mood`/`location` 类型 + `realmId` 合法性 + `world.time` 数值 + `memory` 结构 + `actors` 冗余拒绝 + 每个 NPC 11 容器 + `mood` 数值 + `trajectory` 数组 + `memory` 结构；**先校验后替换**，校验期不触碰当前状态。
- **验证**：四类拒绝用例 + 拒绝后世界快照不变（复用 v0.6-E 用例）。

### 8.7 RNG

- **风险**：JS 冻结件用 `Math.random`（不可种子化）；验证靠"注入 LCG 覆写 `Math.random`"。
- **后果**：C# 若直接调用 `UnityEngine.Random`，无法与任何 JS 运行结果对齐。
- **对策**：`IRng` 注入；验收时使用与验证脚本**完全同参数**的 `LcgRng`；正式运行使用 `UnityRandomRng`。LCG 定义见 §9.2。
- **验证**：同一 seed 下，C# 与 JS 的骰子序列逐项相等；`nextUnit()` 序列抽样比对。

### 8.8 时间计算

- **风险**：`addDays` 的进位条件为 `d > daysPerMonth`（严格大于，允许 `d == daysPerMonth`）；`toDays` 为 `year*360 + (month-1)*30 + day`（1 基）。
- **后果**：写成 `>=` 或 `year*360+month*30+day` 会在跨月边界产生整日偏移，长期模拟大幅分叉。
- **对策**：`AddDays`/`ToDays` 作为**唯一实现**放在 `WorldTimeSystem`，附 JS 源码注释对照。
- **验证**：对 1..3 年区间逐日 `ToDays` 与 JS 比对；`AddDays` 边界用例（第 30/31 天、12 月末）。

### 8.9 null / default（**注意 NPC 与玩家不同构**）

- **风险**：`cultivation.level` 在无层级境界下为 `null`；`cultDisplay` 据此显示纯境界名。**玩家有 `realmId`，NPC 只有 `realm`（显示串）与 `level`**，`applyEventEffect` 的 `cultivation` 分支读的是 `S.player.cultivation.realmId` —— 玩家路径与 NPC 路径**不是同一段代码**。
- **后果**：若把 NPC 也接上 `realmId`/realm 效果，会改变冻结行为（NPC 修为封顶静默空转是既有 backlog #8，**迁移期不得顺手修复**）。
- **对策**：`CultivationState.Level` 用 `int?`；NPC 修为路径保持 `Math.Min(9, level + delta)` 的既有语义（注意此处是硬编码 9，不是 `realm.maxLevel`）；玩家路径严格按 `RealmTable` + 封顶阻止。
- **验证**：NPC 修为上限行为与 JS 一致（到 9 层不再增长且不报错）；玩家封顶返回 `Blocked`。

### 8.10 blocked 三态

- **风险**：三态在交易、事件效果、存档加载、突破四处复用，措辞与副作用规则一致但实现点分散。
- **后果**：任一处漏掉"零副作用"，就会出现"扣了一半"或"伪造成功"。
- **对策**：统一 `ActionResult` + `ResultStatus`；任何 `Blocked`/`Failed` 分支必须满足：不写成功记忆、不产生关系影响、不推进流程（分别对应三处的既有语义）。
- **验证**：复用 B-6.1 交易回归 10 项 + 事件效果原子性用例 + 四类存档拒绝。

### 8.11 EventData 数据驱动

- **风险**：JS 的 `text`/`ctxFn` 可为函数（读 `S`、`flags`）；`resolveCheck` 支持 `check === true` 继承事件级 `check`、对象合并、`type` 命名判定三种形态。
- **后果**：C# 若只支持静态文本/单一判定形态，将无法表达既有事件，或被迫改事件数据（= 改规则）。
- **对策**：`IConditionEvaluator` / `IContextProvider` 接口承载动态部分；`CheckDef` 用联合类型含"继承事件级判定"分支；`CheckRegistry` 以字符串注册（当前仅 `breakthrough`）。
- **验证**：导出全部事件为规范化 JSON，与 JS 侧导出逐字段比对（§9.2 阶段 A）。

### 8.12 NPC 长期模拟

- **风险**：360 天 × 13 NPC 产生 60 万字节级轨迹；`getMemById` 若不建索引退化为 O(n) 线性扫描，`deriveRelationship` 每次遍历全部记忆。
- **后果**：正式实现卡顿，或为性能做"等价但不相同"的优化（如跳过部分重算）→ 行为漂移。
- **对策**：`MemoryIndex` 保留（等价加速，不改变取值）；关系重算范围与 JS 完全一致（所有 NPC 对 + 每 NPC `player`）；性能优化只允许做**取值等价**的重构，并必须通过 §9.3 全量哈希。
- **验证**：360 天快照哈希 `B237E7CA3CA0` 复现；耗时作为观察项记录，不改变语义。

### 8.13 人格算法精度与舍入

- **风险**：`applyEvidence` 中 `clamp(r1(a.T + dir*E*kT), -10, 10)` 等复合表达式的**求值顺序**与中间舍入位置影响结果；`Math.abs(a.T) < 2` 与 `a.T*dir >= 0` 的判定阈值。
- **后果**：T/C 出现 0.1 级偏差 → 决策评分偏移 → NPC 选择改变 → 世界分叉。
- **对策**：逐表达式转写，`clamp`/`r1` 调用位置与 JS **一一对应**（先 `r1` 后 `clamp`，不得合并）；不使用 `Math.Clamp` 默认重载以外的自定义实现差异（`Math.Clamp(v,a,b)` 与 JS 手写 clamp 在 `a>b` 时行为不同，但本工程 `a<b` 恒成立，需在工具中注释断言）。
- **验证**：单函数比对（给定输入 → 输出 T/C/demon 的字符串表示）。

---

## 9. C# ↔ JS 一致性验收方案

### 9.1 等价性定义

```text
相同初始状态（ContentDatabase + PlayerInit + NpcInit 一致）
+ 相同 RNG seed（LCG，同一算法与初值）
+ 相同事件输入（同一事件、同一选项序列）
↓
比较投影：ParitySnapshot（规范化、剔除元数据）
↓
SHA256 相等 = PASS
```

### 9.2 验证分层（五阶段）

| 阶段 | 名称 | 内容 | 判据 |
|---|---|---|---|
| A | 静态数据等价 | JS 导出 `EVENTS/QUIZ/REALMS/RESOURCES/ITEMS/LOCATIONS/PLAYER_INIT/NPC 初始/CFG/PLAYER_INIT` 规范化 JSON ↔ C# 导出同名 JSON | 逐字节相等（键序规范化后） |
| B | 单位函数等价 | `R1/Clamp/CtxAddSum/DaysBetween/ToDays/AddDays/GetMemoryWeight/DeriveRelationship/ScoreNpcActionParts/ApplyEvidence/AttemptBreakthrough` 逐函数给定输入比对 | 输出字符串表示逐项相等 |
| C | 集成等价 | NPC 世界 30/90/360 天快照哈希；`AdvanceTime(N)` vs N 次 `Tick()`；玩家全流程（seed 987654）；v0.4 结局（seed 555）；B-6.1 交易回归 10 项 | 哈希 `7DBCACC36DF4`/`BF26981F85C8`/`B237E7CA3CA0` 复现；`finalDemon=14.4`、`conflicted.慈悲=67`、过程心魔 `7.9`；交易 10/10 |
| D | 存档等价 | round-trip（30 天 + 5 天）快照等价；四类拒绝（版本/损坏/缺字段/类型错误）均为 `Blocked` 且世界不变；档位闭环 | 全 PASS |
| E | 数据引用校验 | C# 版 `validateDataRefs`（QUIZ/EVENTS/REALMS/PLAYER_INIT + `REALMS.Next` 链） | 错误数 0；**只读不修复** |

### 9.2.1 LCG 规范（**写死，双方必须一致**）

来自既有验证门禁 `.trae/skills/freeze-parity-check/scripts/freeze-parity.js`：

```text
state = seed                       // 默认 12345；玩家全流程 987654；v0.4 结局 555
next() {
    state = (state * 1103515245 + 12345) % 2147483648
    return state / 2147483648
}
RollDie(sides) = 1 + floor(next() * sides)
```

C# 实现注意：`state` 用 `long`（`long * int` 不会溢出，因 `state < 2^31` 且 `1103515245 < 2^31`，乘积 < 2^62）；模数 `2147483648L`；返回 `double`。

### 9.3 字节级一致 vs 允许表示层差异

**必须字节级一致（数值与结构语义）**

| 类别 | 字段 |
|---|---|
| WorldTime | `year/month/month`、`ToDays` |
| PlayerState | `mood`、`location`、`resources`、`items`、`cultivation.{realmId,level}`、`personality.axes.{T,C,doubt}`、`personality.demon`、`personality.conflicted[*]`、`flags`、`quizT`、`step`、`phase`、`finalDemon`、`transformed`、`acceptAns`、`breakthrough.*` |
| NpcState | `cultivation.level`、`mood`、`resources`、`memory` 计数、`currentAction.{type,status,endsAt→absDay}`、`trajectory` 归一化签名、`lastDecision` 归一化签名 |
| Relationship | 全部 NPC 对（含 `player`）的 `trust/familiarity/debt/grievance`（排序后按固定顺序输出，`r1` 后比较） |
| Memory | 记忆**总数**、每条 `{time, importance, involved(排序), type, knownBy(排序), relationEffect, playerRelationEffect, text}` |
| ActionResult | `source/actorId/type/optionId/status/reason/tier/score/check/effects`、`memoryIds` 的**数量与前缀** |
| NPCReaction | `attitude/willingness/conceal/helpScore/breakdown.relationship.*`（`tone` 与 `text` 见下） |
| 轨迹 | `absDay|kind|action|sig` 拼接串（`sig` 取 `effects/scores/effect/text/reason` 之一；`sharedMemory` 归一化为 `true`） |

**允许表示层差异（不计入 FAIL，但需在投影中显式标注为"已剔除"）**

| 字段 | 原因 |
|---|---|
| `EventMemory.Id` 的时间戳段 | `Date.now()` 不可复现（只比对 `em_{count}_` 前缀） |
| `SaveEnvelope.savedAt` | 人类可读展示串，不参与加载 |
| `LOG` 全部内容 | 人类可读日志（可为 C# 本地化措辞，但**不得省略**，仅不比对） |
| `Trajectory.Detail` 的 JSON 键序 | 序列化器差异 |
| `GameState.DiceResult` / `CurrentNpcReaction.Text` | 表现层文案（`tone` 的**取值**仍须一致：`爽快地`/`犹豫了一下，`/空） |
| `FeedbackNote` 文案 | 表现层（但 `type` 与触发**时机**须一致） |

> **判据**：`ParitySnapshot` 由 `Debug/` 下的导出器生成，**剔除字段必须写在投影代码里**，不允许"比对时人工忽略"。

### 9.4 ParitySnapshot 定义（= C# 版 `b6Snapshot` + 玩家投影）

```text
ParitySnapshot {
  time:      "{year}年{month}月{day}日"
  absDay:    ToDays(time)
  memTotal:  World.Memory.EventMemories.Count
  playerStep: Step
  player:    { mood, location, resources, items, cultivation{realmId,level},
               axes{axis:{T,C,doubt}}, demon, conflicted, flags, quizT,
               finalDemon, transformed, acceptAns, breakthrough }
  npcs:      { id: { level, mood, lingGu, mem,
                     rel: [ [key, trust, familiarity, debt, grievance], ... ](按 key 排序),
                     action, status, ends(absDay|null), traj[] } }
  memories:  [ { time, importance, involved(sorted), type, knownBy(sorted),
                 relationEffect, playerRelationEffect, text } ](按创建序)
  logCount:  LOG.Count          // 只比数量，不比内容
}
```

### 9.5 验收执行与门禁

- 在 `freeze-parity-check` 技能下**新增**一个 C# 侧脚本（例如 `scripts/freeze-parity-cs.js` / Unity 编辑器命令行导出），**不改动现有 JS 门禁脚本**。
- 输出口径与既有门禁一致：`ALL PASS / FAILED`，失败项列出原因，`exit 0/1`。
- 门禁条件（全部满足才允许宣布"迁移等价"）：
  1. 阶段 A~E 全 PASS；
  2. 三个世界哈希、两个 v0.4 值、交易 10/10 复现；
  3. 冻结件 SHA256 仍为 `0BD05F09…97B5E8`（证明过程未改基准件）；
  4. `SAVE_VERSION` 口径与 C# 存档格式版本登记在案（C# 可启用独立版本号，但**必须显式声明与 JS `0.6-E.1` 的映射关系**）。

### 9.6 差异定位策略（出现 FAIL 时）

按"从下往上"定位，避免在大集成上盲猜：

1. 阶段 B 单函数比对 → 锁定是哪个函数漂移；
2. 阶段 A 数据比对 → 排除"数据录入错"；
3. 缩短模拟天数（1 / 7 / 30 天）二分定位首个分叉日；
4. 输出分叉日的 `ParitySnapshot` 全量 diff（含 NPC 逐字段）；
5. 用 `explainAction` 等价的因果链导出比对决策来源（Goal→评分分项→资源/心境/关系→记忆）。

---

## 10. 后续正式开发顺序

> 顺序原则：**地基 → 数据 → 派生 → 调度 → 执行 → 决策 → 事件 → 修仙 → 存档 → 验收 → 才进玩法**。
> 每一步结束都必须跑一次对应门禁；**未通过不得进入下一步**。

| 步 | 内容 | 门禁 / 验收 |
|---|---|---|
| S0 | 建 Unity 工程与 §6 目录骨架（空实现） | 目录与规格一致；无业务代码 |
| S1 | `Core`：枚举、`PrototypeConfig`、`ContentDatabase` 接口、`IRng`/`LcgRng`、`R1/Clamp` 数值工具 | 阶段 B 之 `R1/Clamp`；LCG 序列与 JS 一致 |
| S2 | `State`：全部 POCO + `GameRoot.Reset()`（对应 JS `reset()`）+ `NpcFactory` | 初始状态投影与 JS `reset()` 后快照一致（含 `Actors` 引用断言） |
| S3 | `Data`：内容资产 + 规范化 JSON 导入导出 + 数据引用校验（= F-1） | **阶段 A 全 PASS**；引用错误 0 |
| S4 | `PersonalitySystem`（含心境恢复、终局心魔） | **阶段 B 之 `ApplyEvidence`**；v0.4 结局 14.4/67（seed 555） |
| S5 | `MemorySystem` + `RelationshipSystem` | 阶段 B 之 `GetMemoryWeight/DeriveRelationship`；NPC 关系字段与 JS 一致 |
| S6 | `WorldTimeSystem` + `WorldTickSystem`（含空 `NpcNpcEventSystem`） | 阶段 B 之 `ToDays/AddDays`；`AdvanceTime(N)` ≡ N 次 Tick |
| S7 | `CurrentActionSystem`（`Start/Update/Complete`） | B-6.1 交易回归 10 项；`Blocked/Failed` 零副作用 |
| S8 | `NpcDecisionSystem`（五函数链）+ `NpcReactionSystem` | 决策分数逐项一致；平局目标选取一致；30 天哈希 `7DBCACC36DF4` |
| S9 | NPC-NPC 互动与信息传播（`visit/trade/share_info`） | 90 天哈希 `BF26981F85C8`；`knownBy` 传播边界一致 |
| S10 | `EventSystem` + 效果分派注册表 + `CheckRegistry` + 统一 `ActionResult` | 玩家全流程（seed 987654）逐字节一致；事件系统自检 11 项等价 |
| S11 | `CultivationSystem`（`cultivation`/`realm` 效果 + `AttemptBreakthrough` + 落地） | 360 天哈希 `B237E7CA3CA0`；突破三态与 tier 一致 |
| S12 | `SaveSystem`（序列化/校验/加载/档位/只读检查器） | **阶段 D 全 PASS**；四类拒绝零副作用 |
| S13 | `Debug` 工具（数据校验、总回归入口、存档检查器、快照导出器）+ 阶段 E | **A~E 全 PASS → 宣布迁移等价** |
| S14 | 才进入正式玩法层（UI/场景/美术/内容量产） | 此后新增内容仍须遵守铁律②③⑤⑦⑧ 与数据驱动原则 |

### 10.1 迁移期禁止事项（与 v0.6-F 冻结口径一致）

1. 不修改 HTML/JS 任何字节；
2. 不为"迁移方便"调整任何数值、阈值、公式、执行顺序；
3. 不借迁移修复 backlog（#7 familiarity 饱和 / social target 集中；#8 NPC 修为封顶静默空转）；
4. 不新增系统、状态字段、效果种类；
5. 不在 S13 通过前开始玩法层实现。

---

## 附录 A：本规格内的"已定死"项汇总（无开放问题）

| 编号 | 定死内容 | 出处 |
|---|---|---|
| D1 | NPC 注册表插入有序；候选遍历严格有序 | §2.3 / §8.4 |
| D2 | `NpcState/RelationshipState/CurrentAction/EventMemory` 用 class | §2.3 |
| D3 | `GameTime` 用 struct + 纯函数推进 | §2.3 |
| D4 | 内容数据 = SO 编辑 + JSON 比对双形态 | §5.1 |
| D5 | effect 分派走注册表，不用 switch | §5.3 |
| D6 | RNG / MemoryIndex / 缓存不入档 | §7 铁律⑫ |
| D7 | 流程态保留在 `GameState` 内，不拆层 | §2.2 |
| D8 | 全链路使用 `double`，禁用 `float`/`decimal` | §2.3 |
| D9 | `R1` 用 `Floor(v*10+0.5)/10`，禁用 `Math.Round` 默认重载 | §8.2 |
| D10 | NPC 修为路径保持既有硬编码上限语义（`Math.Min(9, …)`），不接 `RealmTable` | §8.9 |
| D11 | 存档额外字段（如残留 `actors`）按 JS 口径处理：`actors` 拒绝，其余忽略 | §7 铁律⑫ / §8.6 |
| D12 | 差异定位顺序：单函数 → 数据 → 二分天数 → 全量 diff → 因果链 | §9.6 |

## 附录 B：本阶段自审结论

| 检查项 | 结果 |
|---|---|
| 冻结 HTML/JS 是否被修改 | 否（哈希复核 `0BD05F090E7859F0E6D4CA221B86FBBDA9BB6936B8051B9373CCFBC83697B5E8`，字节 183145 未变） |
| 冻结规则是否被改动 | 否（本文件不含规则变更，仅转译与约束） |
| 是否新增系统 | 否（系统清单 = 用户给定 9 项 + 冻结件既有边界类；未新增玩法系统） |
| 是否调整参数 | 否（`CFG` 全部原样引用，未给出新数值） |
| 是否编写大量 C# 实现代码 | 否（仅类型/枚举/字段声明层面的映射描述） |
| 是否创建 Unity 工程 | 否 |
| 架构歧义项 | 无（全部选择见附录 A） |
| 覆盖用户要求 | 10 节全覆盖（§1~§10）；13 条铁律全覆盖（§7）；映射表覆盖全部 15 项指定结构（§2） |

---

**HTML/JS 原型 = 规则基准；Unity + C# = 正式实现。**
本规格是两者的**唯一翻译契约**：任何 C# 行为与冻结件不一致，一律以冻结件为准，判定为迁移缺陷。
