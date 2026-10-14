# 开发效率与美术资源管线

用于迭代组织、资源制作、性能或发布预算。保留既有风格，工具选择按当前任务，不强制购买/安装新的服务。

## 迭代效率

每轮先写玩家变化与受影响状态/接口，再做最小可运行链，选对应回归和实际截图。长期计划包含假设、交付与验收门槛，不把读资料/系统数量当开发产出。

重复被改的职责逐步迁出Bootstrap；纯规则、内容验证、UI接线与Player验收分层。调整asmdef/缓存/池化/Canvas前先确认依赖或测量瓶颈。禁用domain reload必须验证静态状态与监听清理，测试隔离不因省时间而省略。

记录一次编译/进入Play/关键验收/打包耗时作为迭代基线。已有基线没有失败/新改动时不反复全跑；规则或存档契约改变再扩大检查。

## 资源标准

当前批准风格：低饱和铅笔、朴素蓝宗门服、青灰高崖云雾、山寨暖灯、小远景人物、地面少碎石噪点。新资源对照定稿与人物标准图，轮廓/线密度/色板/光线统一。角色参考用于设计一致性，不把截图本身当可发行资源。

优先一级主背景/主角与核心NPC，二级有限地点变体，三级可复用物品/UI图标。明确运行尺寸、裁切和文字留白，先小构图再细化；最终放进UI看文字可读性。不要通过生成数量弥补风格不一致。

源稿与运行导出分开；保留可编辑层/版本/提示词/参考/授权证据。扁平AI图不自动拥有独立雾层和人物层。导出色彩/压缩/最大尺寸按用途和实测设定，资源替换保留meta/GUID。

资源台账最少：路径、角色/场景用途、来源、日期、授权状态与证据、源稿位置、版本、导入参数。已知原创、第三方、临时/待确认分开标注，不猜授权。Kenney/Noto/Krita等仅作为候选；具体包/字体许可需保存，不一概认定所有同类资源可再分发。

长BGM与短UI音效独立混音、加载与音量；UI用二维音源，循环接缝实际听。现有Suno曲目权利依据取得时间/账号/条款与证据核查，不能因为能下载就当可商用，也不凭研究擅自删除已选曲。

## 可读性与性能

正文别以缩小字体来容纳无上限内容，布局/滚动与信息分层优先。选项不能只靠颜色表达危险/禁用，提示成本和原因，声音不作为唯一反馈；长文、背景明暗变化与中文缺字都进验收。

[微软XAG文字](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/101)与[对比度](https://learn.microsoft.com/en-us/xbox/accessibility/xbox-accessibility-guidelines/102)作为阅读体验参考，不宣称已通过认证。性能先测实际Player，记录硬件、内容量与版本；UI重建/GC/内存根据数据处理。

参考：[Unity UI优化](https://unity.com/how-to/unity-ui-optimization-tips)、[domain reload](https://docs.unity3d.com/6000.0/Documentation/Manual/domain-reloading.html)、[音频导入](https://docs.unity3d.com/6000.0/Documentation/Manual/class-AudioClip.html)、[Krita源图](https://docs.krita.org/en/user_manual/working_with_images.html)。
