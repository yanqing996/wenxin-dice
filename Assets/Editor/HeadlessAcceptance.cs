using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WenxinMirror.UI;

namespace WenxinMirror.EditorTools
{
    /// <summary>
    /// 无头验收驱动（批处理专用，非游戏系统）。
    /// 流程：打开 Demo 场景 → 进入 Play（DisableDomainReload 保留本驱动静态状态）
    /// → 等待 Bootstrap 完成启动 → 调用 DemoGameBootstrap.RunAcceptance（最终验收全流程）
    /// → 退出 Play → 按结果调用 EditorApplication.Exit(0/1)。
    /// 命令行（注意：不带 -quit，退出由本脚本完成）：
    ///   Unity.exe -batchmode -nographics -projectPath "D:\Unity6_Migration"
    ///     -executeMethod WenxinMirror.EditorTools.HeadlessAcceptance.Run
    ///     -logFile &lt;日志路径&gt;
    /// </summary>
    public static class HeadlessAcceptance
    {
        private const string ScenePath = "Assets/Scenes/Demo.unity";

        private static int _phase;
        private static int _frames;
        private static DemoGameBootstrap _bootstrap;
        private static string _result;
        private static bool _finished;
        private static bool _v08;
        private static bool _v09;
        private static bool _v095;
        private static bool _v100;
        private static bool _v110;
        private static bool _v120;
        private static bool _all;

        /// <summary>只启用一个专项入口（其余置否，避免入口间相互污染）。</summary>
        private static void UseOnly(string which)
        {
            _all = which == "all";
            _v08 = which == "v08";
            _v09 = which == "v09";
            _v095 = which == "v095";
            _v100 = which == "v100";
            _v110 = which == "v110";
            _v120 = which == "v120";
        }

        /// <summary>V0.8 日常行止专项验收入口。</summary>
        public static void RunV08() { UseOnly("v08"); Run(); }

        /// <summary>V0.9 最小 NPC 世界专项验收入口。</summary>
        public static void RunV09() { UseOnly("v09"); Run(); }

        /// <summary>V0.95 最小战斗专项验收入口。</summary>
        public static void RunV095() { UseOnly("v095"); Run(); }

        /// <summary>V1.0 第一章内容专项验收入口。</summary>
        public static void RunV100() { UseOnly("v100"); Run(); }

        /// <summary>V1.1 情境问心 / 修为门槛专项验收入口。</summary>
        public static void RunV110() { UseOnly("v110"); Run(); }

        /// <summary>V1.2 心境层次 / 阅历 / 资质 / 名声专项验收入口。</summary>
        public static void RunV120() { UseOnly("v120"); Run(); }
        public static void RunAll() { UseOnly("all"); Run(); }

        public static void Run()
        {
            _phase = 0;
            _frames = 0;
            _bootstrap = null;
            _result = null;
            _finished = false;

            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[无头验收] Demo 场景不存在，请先执行「人格引擎 Demo/搭建 Demo 场景」");
                EditorApplication.Exit(2);
                return;
            }

            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (_finished) return;
            try
            {
                switch (_phase)
                {
                    case 0: // 打开 Demo 场景
                        EditorSceneManager.OpenScene(ScenePath);
                        _phase = 1;
                        break;

                    case 1: // 进入 Play；不重载域以保留本驱动状态（场景仍重载，Awake 重新执行）
                        EditorSettings.enterPlayModeOptionsEnabled = true;
                        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                        EditorApplication.EnterPlaymode();
                        _phase = 2;
                        _frames = 0;
                        break;

                    case 2: // 等待 Play 完全进入且 Bootstrap 完成 Awake
                        if (!EditorApplication.isPlaying) return;
                        _bootstrap = UnityEngine.Object.FindObjectOfType<DemoGameBootstrap>();
                        if (_bootstrap == null) return;
                        if (++_frames < 30) return;
                        _phase = 3;
                        break;

                    case 3: // 执行验收
                        _result = _v120 ? _bootstrap.RunAcceptanceV120()
                            : _v110 ? _bootstrap.RunAcceptanceV110()
                            : _v100 ? _bootstrap.RunAcceptanceV100()
                            : _v095 ? _bootstrap.RunAcceptanceV095()
                            : _v09 ? _bootstrap.RunAcceptanceV09()
                            : _v08 ? _bootstrap.RunAcceptanceV08()
                            : _bootstrap.RunAcceptance();
                        if(_all && string.IsNullOrEmpty(_result))
                        {
                            var checks=new Func<string>[] {_bootstrap.RunAcceptanceV08,_bootstrap.RunAcceptanceV09,_bootstrap.RunAcceptanceV095,_bootstrap.RunAcceptanceV100,_bootstrap.RunAcceptanceV110,_bootstrap.RunAcceptanceV120};
                            var names=new[]{"V08","V09","V095","V100","V110","V120"};
                            for(int i=0;i<checks.Length;i++)
                            {
                                _result=checks[i]();
                                if(!string.IsNullOrEmpty(_result)){_result=names[i]+": "+_result;break;}
                                Debug.Log("[全部回归] "+names[i]+" PASS");
                            }
                        }
                        _phase = 4;
                        break;

                    case 4: // 退出 Play
                        EditorApplication.ExitPlaymode();
                        _phase = 5;
                        _frames = 0;
                        break;

                    case 5: // 等待退出完成
                        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                        if (++_frames < 20) return;
                        Finish();
                        break;
                }
            }
            catch (Exception e)
            {
                _result = "驱动异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
                try { if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode(); }
                catch { }
                _phase = 5;
                _frames = 0;
            }
        }

        private static void Finish()
        {
            _finished = true;
            EditorApplication.update -= Tick;

            // 还原 Play Mode 设置，避免改变用户日常编辑器行为
            EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;

            if (string.IsNullOrEmpty(_result))
            {
                Debug.Log(_v120
                    ? "[无头验收] V120 PASS：心境层次与境界解耦/阅历累积/资质派生与速率/名声夹取/新旗标存读档复原 全部通过"
                    : _v110
                    ? "[无头验收] V110 PASS：情境问心注入/预设问心转自由主线/服丹积修/末拍修为闸门/突破落地/修为入档复原 全部通过"
                    : _v100
                    ? "[无头验收] V100 PASS：内容注入 13/12/10/5 / 主线推进至新增事件 / 注入NPC事件结算 / 随机事件success+blocked零副作用 / 山魈战斗 / 存读档flag复原 全部通过"
                    : _v095
                    ? "[无头验收] V095 PASS：拒绝非法地点/先手骰/攻防至终局/结算落状态/技能单次/逃跑脱战/按钮可见/存读档 全部通过"
                    : _v09
                    ? "[无头验收] V09 PASS：6 NPC 块/三人个人事件/记忆与关系/推演 3 日自主行动/档案页/存读档复原 全部通过"
                    : _v08
                    ? "[无头验收] V08 PASS：地图/行动点/六行动/结束行动/交易/存读档复原/面板渲染 全部通过"
                    : "[无头验收] PASS：进入→选择→人格变化→NPC 记忆→时间推进→NPC 行动→再互动→保存→读取→继续 全流程通过");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[无头验收] FAIL：" + _result);
                EditorApplication.Exit(1);
            }
        }
    }
}
