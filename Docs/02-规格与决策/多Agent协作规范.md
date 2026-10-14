# 多 Agent 协作规范

2026-10-14 制定。适用于 Codex、Claude、OpenCode 等任何在本项目写代码或文档的 agent，以及人工协作者。单 agent 工作也遵守第 4、6、7 节。

优先级：用户当次指令 > `Docs/下一轮任务书.md` > 本规范 > skill `wenxin-unity-engineering` > `Docs/01-设计` 草案。发现上下级矛盾时不自行择一，记入任务书第 6 节“待裁决”并通知协调者。

## 1. 本项目的硬约束（决定了协作方式）

| 事实 | 后果 |
|---|---|
| 同一项目只能有一个 Unity 进程（Editor 或 batchmode） | 编译、验收、构建必须**串行**，用 Unity 锁（§5） |
| 无 asmdef，所有运行时代码在 Assembly-CSharp | 任何人的编译错误阻断所有人；红色编译必须最高优先修复或回退 |
| `DemoGameBootstrap` 是约3000行的 partial 类，验收代码也在该类的 `*Acceptance.cs` 里 | 同类不同文件仍可能符号冲突；主文件只允许单写者 |
| G0已提交 a6a9739（2026-10-14核对） | 保留现有基线与未提交改动；新工作独立分支，不重复初始化 |
| 存档版本 `0.6-E.1` 精确匹配，Save DTO/Mapper/Validator 三处同改 | 存档形状变更只允许一个工作流在同一时间进行 |

## 2. 角色

- **协调者（Lead）**：唯一一个。拆分任务、分配文件所有权、持有合并权、裁决冲突、维护任务书第 6 节总状态。可以兼任实施者，但不审查自己的合并。
- **实施者（Worker）**：负责一个工作流；只改自己拥有的文件；交付时附交接记录。
- **审查者（Reviewer）**：只读审查他人交付，按 §7 清单给出通过/退回；不顺手改代码，发现问题写回交接记录。

只有一个 agent 时，它依次扮演三者，但审查环节必须在实现完成后重新读一遍 diff，而不是凭记忆。

## 3. 工作流拆分与文件所有权

| 工作流 | 任务书 | 独占文件（只有本工作流可改） | 依赖 |
|---|---|---|---|
| G0 基线 | 前置 | `.gitignore`、首个提交 | 无 |
| G1 谓词重构 | P1 第0步 | 涉及 `Breakthrough != null`/`AcceptAns != null` 的全部读取点（含其他工作流文件，**因此 G1 期间其他代码工作流冻结**） | G0 |
| WS-A 突破生命周期 | P1 | 新 `Systems/BreakthroughService.cs`；`PlayerActionService.cs` 突破段；`CultivationSystem.cs`；`EventSystem.RenderBreakthrough`；主文件突破相关方法；`ExpeditionAcceptance.cs` 突破段 | G1 |
| WS-B 行迹获知 | P2 | 新获知记录类型/服务；`MemorySystem.cs`；`NpcDecisionSystem.cs` 日志段；`Interface.cs` `JournalLine`；主文件 `RefreshLog` | G1（可与 A 并行） |
| WS-C 短章与人物决定 | P3 | `LivingWorldService.cs`、`ExpeditionService.cs`、`Data/Events/living-world.json`、`LivingWorld.cs`、`Expedition.cs`、`LivingAcceptance.cs` | A 的谓词与结算接口冻结后 |
| WS-D 条件自省 | P4 | 新 partial（如 `DemoGameBootstrap.Reflection.cs`）及其数据 JSON | B、C |
| WS-E 表现统一 | P5 | `Layout.cs`、`Theme.cs`、`Windows.cs`、`SceneHub.cs`、`Nearby.cs` 及皮肤类 | A–D 功能链可走通 |

**共享热点（单写者、串行排队，改前在任务书第6节登记“持有中”）：**
`DemoGameBootstrap.cs` 主文件（非本工作流方法）、`Save/SaveDto.cs`+`SaveMapper.cs`+`SaveShapeValidator.cs`、`State/PlayerState.cs`、`State/GameState.cs`、`Data/Config/config.json`、`Core/PrototypeConfig.cs`、`Assets/Editor/HeadlessAcceptance.cs`、`BuildPlayerTool.cs`、`Docs/项目书.md`。

任务书第 6 节为**追加写**：每人只追加自己的记录，不改别人的段落；只有协调者更新总状态表。

需要改别人独占的文件：在交接记录里写“接口请求”，由所有者实现；紧急时协调者临时转移所有权并记录。

## 4. 分支、提交与合并

1. G0 之后每个工作流在独立分支（或 `git worktree`）开发，分支名 `ws-a/breakthrough-lifecycle` 这类格式。worktree 首次打开 Unity 需重新导入 Library，耗时；若不需要在该 worktree 跑 Unity，可只改代码，再到主目录排队验证。
2. 提交小而单一：一次提交只做一个可描述的变化，提交信息格式 `[WS-A] 简述` + 正文写“行为变化 / 验证”。
3. 合并到 `master` 前：rebase 到最新 master → 拿 Unity 锁 → 编译 0 错误 → 跑本工作流验收 + §6 的必跑集 → 审查通过 → 协调者合并。
4. 禁止：force push master、提交 `Library/Temp/Builds/待删除_*`、在别人分支上提交、把多个工作流挤进一个提交。
5. 文档与代码同一提交：改了行为就同时改任务书状态与必要的项目书描述。

## 5. Unity 锁

锁文件：项目根 `.agent-locks/unity.lock`（已 gitignore）。内容一行：`<agent名> | <工作流> | <开始时间ISO> | <用途：compile/acceptance/build>`。

- 拿锁前检查文件不存在，且没有 `Unity.exe` 正在使用本项目（检查 `Temp/UnityLockfile` 是否被占用；或 MCP `mcpforunity://instances` 显示 Editor 已连接）。
- 用户的 Editor 已打开时：通过 Unity MCP 刷新与读 console，**不要**另起 batchmode；需要 batchmode 验收时请用户关闭 Editor，或在用户 Editor 内跑等价菜单/MCP 测试。
- 用完立即删锁。锁超过 60 分钟且确认无 Unity 进程，可由协调者清除并记录。
- 构建（`BuildPlayerTool.BuildWindows`）只由协调者在合并后执行，避免产物来自未合并代码。

## 6. 验收分层与必跑集

| 层 | 证明什么 | 怎么跑 |
|---|---|---|
| L0 编译 | 能编译 | MCP `read_console` 或 batchmode 日志，0 error |
| L1 规则 | 纯规则输入→输出 | 在验收入口中用 `FaceRng`/固定状态直接调服务 |
| L2 接线 | 真实按钮/生命周期/存读档 | `HeadlessAcceptance.Run*`，通过实际按钮回调 |
| L3 Player | 分辨率、显示、退出码 | `Builds/WenxinMirror` 独立 Player `--acceptance` |
| L4 真人 | 理解、节奏、兴趣 | 用户安排；没有就写“待真人验证” |

**每次合并必跑**：L0 + `HeadlessAcceptance.RunAll`（基础验收及V08–V120完整合集）。`Run`仅基础验收，不等于所有专项；本轮V130实施后须接入RunAll并核查实际执行日志。
**触及存档**：再加旧档矩阵（任务书 P1）与读档续玩。
**触及 UI 布局**：再加 L3 三分辨率（1280×720、1280×800、1920×1080）。
**本轮新增验收**集中放 `RunV130` + `DemoGameBootstrap.V130Acceptance.cs`（尚未实现），按当前参赛任务书P1–P5分段返回首个失败原因；由WS-A创建骨架并接入RunAll，其余工作流各自追加方法，入口文件按热点排队。完整旧P4不是本次参赛完成标准，不得因暂缓而删除旧规格或声称已完成。

测试使用隔离内存槽位，**绝不读写玩家真实存档或偏好**。

## 7. 交接记录格式

每次结束会话、交给他人或请求合并时，追加到任务书第 6 节：

```
### [WS-x] 简题 —— 日期 · agent名
状态：进行中 / 待审查 / 已合并 / 阻塞
分支与提交：<branch> @ <hash>
改动：玩家可见变化（1–3行）；改了哪些文件
验证：L0/L1/L2/L3 各自结果 + 日志/截图路径（证据等级A才写PASS）
设计决定：选了什么 / 放弃了什么 / 理由
未完成与风险：
下一步：下一个人从哪开始，第一条命令/第一个文件
接口变化：其他工作流需要知道的签名、Flag、谓词
```

审查清单（Reviewer 逐条回答是/否）：
1. 只改了自己独占的文件或已登记的热点？
2. 结算类代码满足 skill `thinking-playbook.md` §6 一次性结算清单？
3. 改语义的状态，读取点普查完整？
4. 旧测试的修改都有“旧期望→新期望+依据”？没有删断言凑绿？
5. 存档：旧档可读、迁移有标记、失败不覆盖？
6. 证据真实对应本次提交？
7. 玩家在新流程中每一步都知道下一步可做什么？

## 8. 失败恢复

| 情况 | 处理 |
|---|---|
| master 编译变红 | 引入者 30 分钟内修复，否则协调者 `git revert` 该提交；其他人暂停合并 |
| 回归失败但非本次意图 | 视为回归，修代码；不得改断言 |
| Unity 崩溃/卡死 | 记录日志路径，结束进程，删锁，重试一次；再失败记为阻塞 |
| 会话额度/上下文耗尽 | 中断前尽量提交 WIP 到自己分支并写交接记录；接手者先读记录与 `git log`，再读代码，不重做调查 |
| 存档测试误触真实档 | 立即停止，记录槽位与时间，告知用户；不尝试“修复”玩家档 |
| 设计不可行（源码事实推翻任务书） | 停止该项，写“待裁决：任务书说X，源码事实Y，建议Z”，转做不受影响的部分 |

## 9. 冲突处理

- **文件冲突**：所有权表裁决；热点按登记先后。rebase 冲突由后合并者解决，并重跑必跑集。
- **设计冲突**：两个工作流对同一状态有不同理解 → 协调者召集，以任务书约束为准；任务书未覆盖则选可回退、改动最小的方案并写进任务书。
- **审查分歧**：实施者与审查者各写一句理由，协调者裁决；涉及游戏定位、存档不兼容、删除玩家可见内容的，交用户决定。
