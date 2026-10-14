# 来源与取舍

检索日期：2026-10-11。仅提炼方法，不复制教程。以下区分原始来源与本项目应用判断；网页/API 会变化，实施时以本地版本和官方文档复核。

| 原始来源 | 学到的方法 | 对本项目的取舍（工程判断） |
|---|---|---|
| [Unity：随规模演进的代码架构](https://unity.com/how-to/how-architect-code-your-project-scales) | 区分配置、运行时状态、引擎生命周期与普通 C# 职责 | 保留已有纯规则层，按改动逐步提取 UI 编排，不重建全部系统 |
| [Unity：ScriptableObject 架构](https://unity.com/how-to/architect-game-code-scriptable-objects) | 用共享定义与清晰消息边界改善模块编辑和调试 | JSON 继续做现有权威内容；只有有用的作者工具需要时才引入 SO，不制造双份定义 |
| [Bob Nystrom：State 原书源码](https://github.com/munificent/game-programming-patterns/blob/master/book/state.markdown) | 用明确状态与转移替代互相矛盾的布尔组合 | 先把选择/结算/继续的生命周期收敛，不为每种窗口创建复杂状态类 |
| [Ink 官方运行时文档](https://github.com/inkle/ink/blob/master/Documentation/RunningYourInk.md) | 内容呈现、选择提交、故事状态保存与外层封装各有接口 | 借鉴状态归属和作者预览；工具迁移需证明收益，当前不安装 Ink |
| [Unity：多分辨率 uGUI](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/HOWTO-UIMultiResolution.html) | 锚点与 CanvasScaler 配合，检查宽高比 | 既有窗口与布局继续迭代，多分辨率截图是交付证据 |
| [Unity Test Framework 文档](https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/index.html) | 支持编辑器与 PlayMode 测试 | 本地 1.1.33 不直接照抄 1.4 API；已有自定义验收仍有效，Player 检查单独保留 |
| [Unity 6.6 字典序列化](https://docs.unity.com/en-us/engine/6000.6/manual/scripting/compilation-and-code-reload/script-serialization/dictionaries) | 新字典序列化需要 opt-in SerializeField | 版本敏感，不把旧 Unity 限制当永久事实；存档仍由现有 DTO 和 System.Text.Json 处理 |

存档原子写入、行动快照、防重复提交、概率预览不消耗随机数、阶段预算与缺陷优先级，是结合当前源码/历史缺陷/既有开发计划的建议；不宣称这些网页都直接规定了这套项目方案。

追加研究（2026-10-11）：玩法方法见gameplay-design.md，开发与资源见production-pipeline.md，长期恢复见learning-checkpoints.md。来源和应用判断分别标注；原本机报告已归档到 `旧版与历史素材_20261014/Docs/00-项目管理/研究档案_2026-10-11/`（按用户要求保留，可作溯源参考），不作为依赖。
