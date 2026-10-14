# AGENTS.md · 问心骰

Unity 6000.6.5f1 单机修仙剧情 + d20 骰子 Demo。当前交付 `0.5.2-ui-focus.20261014`。

## 开工必读（按顺序）

1. `Docs/下一轮任务书.md` —— 唯一执行入口；先看第6节实施记录，确认上次停在哪。
2. `Docs/02-规格与决策/多Agent协作规范.md` —— 文件所有权、Unity 锁、交接格式、验收分层。
3. `Docs/项目书.md` —— 已实现内容。
4. Skill `wenxin-unity-engineering`：仓库内 `.agents/skills/wenxin-unity-engineering/` 为唯一可信来源；`~/.codex/skills/` 下的是已部署副本，改 skill 时先改仓库版再同步出去。

`待删除_旧版与历史素材_20261014/` 是历史归档，不是需求来源，不要修改或从中恢复文件。

## 不可违反

- Render/Refresh/预览不得推进时间、扣资源、掷骰、写记忆。
- 测试只用隔离内存槽位，绝不读写玩家真实存档或偏好。
- 同一时间一个 Unity 进程；用户 Editor 开着时用 Unity MCP，不另起 batchmode。
- 不为让旧测试通过而恢复旧行为；不删断言凑绿；不把旧 PASS 写成本次 PASS。
- `Assets/Data` 是内容编辑源；不手改 StreamingAssets。
- 改动行为时同步更新任务书状态；结束会话前追加交接记录。
- 未经用户确认：不永久删除文件、不改存档为不兼容格式、不外部发布、不联系试玩者。

## 常用入口

- 场景 `Assets/Scenes/Demo.unity`；构建 `WenxinMirror.EditorTools.BuildPlayerTool.BuildWindows`（勿用默认 Build 列表）。
- 验收 `WenxinMirror.EditorTools.HeadlessAcceptance.Run`（完整）/ `RunV08…RunV120`（专项）；batchmode 不带 `-quit`。
- 产物 `Builds/WenxinMirror/WenxinMirror.exe`（整目录分发）。
