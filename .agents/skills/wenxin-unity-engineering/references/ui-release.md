# 界面、音频与交付

## 界面结构

沿当前国风铅笔山寨背景和 uGUI，不因工程整理重做美术或迁移 UI Toolkit。0.5.2 布局：全屏地区背景；左上头像（人物页含心境/人格/关系/行迹）；附近名单是唯一场景人物入口；左下个人行动；对话/人物菜单/骰子层通过场景 CanvasGroup 隐藏 HUD。下一轮目标：右下从左至右“任务→背包→地图→设置”（任务书 P5），移走重复入口。

日常按修行/游历/交易分类，卡片说明消耗/用途；选项与跳转按钮区分层级。长正文/更多选项超出预算时优先布局或滚动容器，不靠无限缩小中文字体。对空页提供有意义的状态/返回动作，而不是只有标题和按钮。

使用父容器锚点、统一参考分辨率与 CanvasScaler；同分辨率不同宽高比仍需验收。[Unity 多分辨率 UI 文档](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/HOWTO-UIMultiResolution.html) 是原则参考，项目本地包版本需另核对。

弹窗遮罩阻挡下层交互，明确顶层页面、焦点与返回关系。监听绑定一次或清晰解绑；切页后旧监听不提交旧 NPC/事件。测试查找 inactive 对象时使用适当 API，不能把测试遍历问题误判成按钮缺失。

设置支持分辨率、窗口化/无边框全屏、独立音量、存档、新旅程与退出；显示修改先预览再确认，15 秒未确认自动恢复，跨设置标签/关闭窗口时也验证恢复路径。退出保存失败时不假装已保存。

## 音频与资源

UI 短音效使用二维 AudioSource，避免 PlayClipAtPoint 与距离衰减造成听不到；背景音乐独立音源。增减音量与单次点击避免重复叠声；静音和低音量也验收。

维护美术/音频来源及可使用范围；资源更换保留必要 .meta/GUID，避免场景和 Resources 路径失联。长 BGM 导入方式依据平台、内存与实测决定，不一律预加载所有曲目。

## 现有验收入口

同一项目同一时间只能有一个 Unity 进程（Editor 或 batchmode）；多 agent 时遵守 `Docs/02-规格与决策/多Agent协作规范.md` 的 Unity 锁。若用户 Editor 开着（MCP 可连），优先用 MCP 读 console/刷新编译，batchmode 需先请用户关闭 Editor。下面为本机参数线索。命令使用当前 Unity 实际路径、绝对项目/日志路径；以日志和退出结果为准，不以“进程启动成功”为准。

Editor：`-batchmode -nographics -projectPath <project> -executeMethod WenxinMirror.EditorTools.HeadlessAcceptance.RunAll -logFile <log>`。不带 -quit，由验收驱动退出。RunAll是基础加V08–V120合集，Run仅基础；待实施V130应接入RunAll。专项入口为 RunV08/RunV09/RunV095/RunV100/RunV110/RunV120，按受影响系统选择。

构建：`-batchmode -projectPath <project> -executeMethod WenxinMirror.EditorTools.BuildPlayerTool.BuildWindows -logFile <log>`；工具自行退出。构建拷贝 Assets/Data → StreamingAssets/Data 并保留 meta。

实际 Player：`--acceptance --ui-preview <page> --acceptance-screenshot <absolute.png> -screen-width <w> -screen-height <h> -screen-fullscreen 0 -logFile <absolute.log>`。页面线索 game、daily-travel、settings、settings-sound、settings-saves、zhujidan；执行前核对最新 preview 分支。

--acceptance 使用隔离内存档位及测试退出策略；任何新增验收不得读写玩家真实存档或持久显示偏好。测试前后恢复静态状态、音量、分辨率和临时注入服务。

## 启动容错与版本一致性

可选设置（音乐、显示等）的持久化失败不应阻断核心初始化；按实际异常增加可诊断的回退，不静默掩盖真实存档失败。自动验收的隔离范围包含音乐、显示等全部持久偏好，除非专项测试明确使用独立测试存储。受限环境的写入异常应记录环境条件，并在普通桌面环境复验；不得直接断言所有玩家启动失败，也不得给被阻断的当前 Player 标记 PASS。

交付前确认源码/内容、运行目录、验收证据和 ZIP 属于同一构建。用程序集及关键内容哈希或构建标识核对；不同则重新构建、执行相关验收并打包。新日志保留版本与范围；资源接入后同步旧说明，避免文档与实际调用不一致。

## 交付门槛

规则/流程：受影响成功与失败分支、blocked 无非法副作用、存读档续玩、结算一次、引用一致、可到结局。布局：实际 1280×720、1920×1080、1280×800 及长正文/最多选项；检查中文、遮挡、菜单关闭和分辨率超时。播放：实际声音和切歌不能仅由 clip!=null 推断。

区分纯逻辑检查、编辑器接线、实际 Player 与人工试玩；原 test-framework 版本为 1.1.33，新增 NUnit/EditMode/PlayMode 测试前核对 asmdef 与依赖。复用已有验收，但不声称 Unity Test Framework 自动覆盖现有自定义验收。

输出可启动 Windows 包、版本/日志、已知问题与测试范围。分发整个 Builds/WenxinMirror，排除名称含 BackUpThisFolder_ButDontShipItWithYourGame 的开发备份；不要只发 exe。编译/自动流程通过后仍需要用户安排首次玩家测试：目标理解、准备收益、失败代价和重玩意愿。未经外部反馈不得标为“乐趣已验证”。

