# 当前项目地图（2026-10-14 源码核查）

定位线索，不是永久契约；开工时用 grep 复核。行号会漂移，以方法名为准。

## 目标与边界

本轮目标见 `Docs/下一轮任务书.md` 与 `Docs/参赛/2026数媒竞赛_参赛改写与交付计划.md`：《问心骰：雨前一诺》短篇，约15–20分钟（待测预算），闭关前望气获得与使用为待实施核心。从炼气九层到筑基，无筑基后内容；以下源码地图仍描述改造前现状。

## 文件职责

| 职责 | 位置 |
|---|---|
| 组装、共享状态、RNG | `Assets/Scripts/Core/GameRoot.cs`（`LcgRng`）、`ContentDatabase.cs`、`PrototypeConfig.cs` |
| 行动门面 | `Systems/PlayerActionService.cs`（`TryBreakthrough`、`AnswerFinalQuestion`、`ResolveEndingTitle`） |
| 突破评分/落地 | `Systems/CultivationSystem.cs`（`AttemptBreakthrough`、`ApplyBreakthroughOutcome` 按中文标题判成败） |
| 事件/判定 | `Systems/EventSystem.cs`（`RenderBreakthrough`）、`Events/CheckRegistry.cs`、`EffectAppliers.cs` |
| 人格/心魔 | `Systems/PersonalitySystem.cs`（`FinalDemon` 会写回状态） |
| 日常/修为 | `Systems/DailyActionService.cs`（`CultReady`、`AddCultProgress`、AP Flag） |
| 短章生活 | `Systems/LivingWorldService.cs`（修渠/辨药/授课/`sun_support`，Flag 前缀自有） |
| 断剑崖历练 | `Systems/ExpeditionService.cs`（stage 0–5 单程，Flag 前缀 `demo_expedition_`） |
| 世界/NPC | `WorldTickSystem.cs`、`NpcDecisionSystem.cs`（向共享 Log 写【决策】）、`ScenePresenceService.cs`、`AutomaticStoryService.cs`、`ActionSceneService.cs` |
| 记忆/关系 | `MemorySystem.cs`、`RelationshipSystem.cs` |
| 战斗 | `CombatService.cs`、`UI/BattleTurnView.cs` |
| 存档 | `Save/SaveService.cs`、`SaveMapper.cs`、`SaveDto.cs`、`SaveShapeValidator.cs`、`SlotStore.cs`、`SaveEnvelope.cs`（`Current="0.6-E.1"` 精确匹配） |
| UI 主体 | `UI/DemoGameBootstrap.cs`（约3000行）+ 约40个 partial |
| 突破 UI | 主文件 `OnCloseupBreakthrough`、`RenderBreakthroughCard`（四选一）、`OnAnswerFinalQuestion`、`ResolveEndingTitleForDisplay`（UI 里另算一份标题） |
| 行迹 | 主文件 `RefreshLog` → `Interface.cs` `JournalLine`（把【决策】改名【同门】） |
| 任务页 | `Windows.cs`（“主线 · 筑基之问”条目） |
| 验收（在 UI 类内） | `DemoGameBootstrap.*Acceptance.cs`、`Interface.cs` 的 ui-preview 分支 |
| 编辑器入口 | `Assets/Editor/HeadlessAcceptance.cs`（Run/RunAll/RunV08…V120）、`BuildPlayerTool.cs` |
| 内容 | `Assets/Data/**.json`（编辑源）→ 构建同步 StreamingAssets |
| 场景 | `Assets/Scenes/Demo.unity`（`EditorBuildSettings` 还含 SampleScene，正式构建只用 Demo） |

无 asmdef：全部运行时代码同属 Assembly-CSharp，任何编译错误阻断所有人。

## 关键状态谓词普查（改突破前必须处理）

`Player.Breakthrough != null`（约25处）当前被混用为四种含义：
- 已有待展示结果：`OnCloseupBreakthrough`、主文件 `RefreshEventArea` 一带、`Dialogue.cs`；
- 突破后禁止其他活动：`ExpeditionService.Act`/`Goal`、`ActionSceneService`、`AutomaticStoryService`、`Expedition.cs` 分药入口、`SceneHub.cs`；
- UI 模式切 Mainline：主文件多处 `_mode = ... Breakthrough != null ? Mainline : Free`、`Interface.cs`；
- 任务页：`Windows.cs`。

`AcceptAns != null`（约15处）= “旅程已结束”：`AutomaticStoryService`、`SceneHub`、`Windows`、`Dialogue`、`StoryGateOpen`、`Outcomes` 结果键等。

调用 `OnAnswerFinalQuestion` 的验收：`ExpeditionAcceptance.cs`（约110–119行）、`Interface.cs` ui-preview `ending`、主文件约2515–2523行、`StoryDiceAcceptance.cs` 突破相关段。

## 经核查的注意点

- 包：test-framework 1.1.33、ugui。新增 NUnit 前确认 asmdef/依赖；现有验收是自定义驱动，不是 UTF。
- 存档用 System.Text.Json + DTO；正式 `PlayerPrefsSlotStore`，验收 `InMemorySlotStore`。RNG 不入档。
- 突破评分 = Base + 层差 + Mood 档 + 骰面映射，再与 TierFlaw/TierClear 比较；**分数不是概率**。
- `sun_support` 只检查完成/回访/忙闲/AP/历练阶段，未读人格与关系。
- `ExpeditionService` 准备只有 info（DC13→10）/medicine（损失5→1、战斗+4血）两种；绳索=采药优势一次。
- `CultivationSystem.ApplyCultivationEffect/ApplyRealmEffect` 仍是 `NotImplementedException` 骨架，未被正式路径调用；不要为消警告重写。
