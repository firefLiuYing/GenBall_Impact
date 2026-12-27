# GenBall Impact · 火力试炼

第一人称战斗原型，Windows 键鼠，Unity 2022.3.42f1c1。现在可以在测试场打三波敌人，体验从单发手枪到范围火力的过程。正式关卡和剧情见 [《假日出》设计提案](Docs/PlayableDemo.md)，接手前后的问题与验证见 [项目审视](Docs/Review-2026-12-26/README.md)。

## 开始试玩

本机打开 `Builds/WeaponTrial/GenBall.exe`，或用 Unity 打开 [Launcher](Assets/Scenes/Launcher.unity) 后按 Play。选 **开始试炼**，面朝开阔地面按 **Enter**。每波结束后可以先换弹或进化，再按 **Enter** 开始下一波。胜利或死亡后按 **Enter** 从手枪重新开始。试炼只在新游戏的 YueynTestMap 生效，进度留在内存。

| 键位 | 用法 |
|---|---|
| WASD、鼠标、空格、Shift | 移动、瞄准、跳跃、冲刺 |
| 左键、R | 开火、换弹。手枪点射，后两把枪可按住连射 |
| Q | 达到累计 30 / 80 点时自愿进化一级，换上满弹匣的新枪 |
| Enter | 开始第一波、下一波或在结算后重开 |
| F6 | 开发模式下的额外练习怪，只用于测试场调试 |

三波分别有 3、5、6 只怪，每只 10 点。第一波用手枪两发打掉一只。第二波可以边横移边扫射。第三波试着把机炮打在怪群中间。蓝球转橙时准备侧移，避开扑击。也可以一直用手枪，通关不检查装备。场地里原有的敌人也会给点数，波次只统计本波生成的目标。

| 开始试炼 | 第三波 · 脉冲机炮 |
|---|---|
| ![标题界面](Docs/Review-2026-12-26/Title.png) | ![第三波战斗](Docs/Review-2026-12-26/Wave3.png) |

## 接手开发

第一次摆怪或调触发区域，先看[编辑器上手与排错](Docs/EditorWorkflow.md)。用 **Tools → Map Scene Editor** 选择场景对象，检查通过后再烘焙。新游戏使用该场景配置的出生点。

- 改阶段名、顺序和门槛用 [EvolutionConfig](Assets/AssetBundles/Config/EvolutionConfig.asset)。改射击间隔、弹匣和枪身回弹用 [武器预制体](Assets/AssetBundles/Common/Weapon)。机炮溅射在 [BulletConfigCollection](Assets/Resources/Configs/BulletConfigCollection.asset) 的第 6 号子弹。
- 改波次和出生距离用 [WeaponTrial](Assets/Scripts/GenBall/Map/WeaponTrial.cs)。蓝球的物理球体在 Colliders 下，外观和预警在 [Model](Assets/AssetBundles/Common/Orbis/NormalOrbis/Prefab/NormalOrbis.prefab) 上。
- 在 Unity 选 **Tools → AssetBundle → Build Windows Player with Bundles**，选择单独的输出目录。它会更新 Windows AB、核对资源路径、再构建程序。普通 Build Settings 不会自动执行这套校验。分发时保留 exe 同级所有目录和 DLL，构建产物不进 Git。
- 当前只建议选择“开始试炼”。旧存档、篝火写盘和特殊枪返场还没走通。测试场仍用白盒几何，通关剧情、美术和音效还在后续计划中。Windows 版暂用 Alt + F4 退出。
