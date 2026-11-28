NoName_ProjectMyGO_beta1.1 技术文档
====================================

一、文件
--------
BepInEx/plugins/NoName_ProjectMyGO_beta1.1.dll
单 DLL，已合并原主插件与 AAMTune 的全部功能（内置 anonmissile AssetBundle）。

二、导弹
--------
AAM-6 "Chihaya Anon"   <- AAM2 (AAM-29 Scythe)   主动雷达
AAM-5 "Shiina Taki"    <- AAM1 (MMR-S3)          红外
AAM-7 "Nagasaki Soyo"  <- AAM4 (AAM-36 Scimitar) 主动雷达
- 克隆原版全部挂架变体并按挂点注入
- 飞行弹体沿用原版网络预制体，仅替换外观与显示名

三、模型与材质
--------------
- prefab：PL10_AnonVisual_v2 / RikkiVisual / SoyoVisual
- 运行时按材质清单重建 URP/Lit 材质
- 旧弹体只关闭 Mesh/SkinnedMesh Renderer，保留尾焰/粒子
- Soyo_belt_1 已在导出时剔除
- 统一缩放 1.4 倍

四、音效
--------
anon_01  <- anon_Launch01   -> AAM-6
rikki_01 <- rikki_Launch01  -> AAM-5
Soyo_01  <- soyo_Launch01   -> AAM-7 5% 概率
Soyo_03  <- soyo_Launch02   -> AAM-7 常规
Soyo_02  <- soyo_special    -> AAM-7 核弹彩蛋
- Unity 内转 22.05kHz 单声道 WAV 打包
- 启动预加载；发射时挂循环 AudioSource（doppler=0）
- F10 试听独占播放，支持暂停/继续/停止

五、数值
--------
价格（百万）：Anon 0.98 | Taki 0.089 | Soyo 0.527
射程（米）：55560 / 18520 / 111120
AAM-7 发动机：复制 AAM-29 的 thrust/fuelMass，burnTime=60s，
              delayTimer=60s，topSpeed=1286 m/s（2500kt）

六、F10
-------
- 发射计数 / 强制核弹 / 立即核爆 / 彩蛋开关 / 菜单保存
- 数据监测：全部 / 本机 / 具体类型
- 试听：Soyo_01/02/03，独占播放，可暂停

七、已知限制
------------
- 百科全书内展示模型仍为原版导弹
- 内部弹舱抛离可能表现为直接点火

