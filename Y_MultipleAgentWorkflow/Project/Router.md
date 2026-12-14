# Project 知识域路由

文档 ID：`BUS-PROJECT`
状态：`Active`
维护计数：`2/5`
最后更新：`2026-12-14`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](../Workflow/Workflow_Guide.md#维护规则)。

## 任务路由

| 任务 | 权威文档 |
|---|---|
| Unity 版本、Packages、资产目录布局 | `Project_Guide.md` |
| 渲染管线、URP 资产、三渲二着色器与调参 | `Project_Guide.md`、`Assets/Plugins/Toon/TOON_MIGRATION.md` |
| Addressables 配置与构建脚本 | `Project_Guide.md` |
| xLua、Lua 运行环境、Rider Lua 插件与依赖验证 | `Project_Guide.md`、`Assets/Plugins/XLua/README.md` |
| Player Settings、输入系统开关与旧输入 API 边界 | `Project_Guide.md` |
| 音效请求与攻击表现事件、空间坐标和播放器对象池 | `Project_Guide.md`、`../Multiplayer/Sync_Protocol.md` |
| 音频片段选取模式、顺序跑步片段与命中/拾取音效本地播放 | `Project_Guide.md`、`../Multiplayer/Sync_Protocol.md`，并读取 `Assets/Core/Scripts/Audio/` 与 `Assets/Core/Scripts/Gameplay/Inventory/InventoryManager.cs` |
| 爆炸图集、Blender 导出、空间音效和一次性表现 Prefab | [Project_Guide.md](Project_Guide.md#爆炸特效与音效导入) |
| Prefab 组件组成 | `Project_Guide.md` |
| 范围掉落物基类、Blender 立体字、攻击范围倍率与脚底箭头资产 | `Project_Guide.md`、`../Character/Character_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/Inventory/`、`Assets/Core/Editor/RangeLoot/` 与 `Tools/RangeLoot/` |
| 经典石材、Blender、Cell Fracture、不规则预切 Cube 与粒子材质 | `Project_Guide.md`；资源预览同时读取 `../Scene/Scene_Guide.md` |
| 圆形平台、编辑器烘焙、轻量方块、合并碰撞、相邻面剔除、纯碎块 Prefab 与碎块实例池 | `Project_Guide.md`、`../Scene/Scene_Guide.md` |
| 平台职责目录、命中定位、源布局采集、烘焙剥离与碎块表现脚本接入 | `Project_Guide.md` |
| 平台运行状态、本地攻击检测配置与平台注册归属 | `Project_Guide.md`、`../Scene/Scene_Guide.md`，并读取 `Assets/Core/Scripts/VoxelPlatform/` 与 `Assets/Core/Scenes/PersistentScene.unity` |
| 攻击组件、相机组件与 Inspector 配置 | `Project_Guide.md`、`../Character/Character_Guide.md`，并读取 `Assets/Core/Scripts/Gameplay/Interactions/`、`Assets/Core/Scripts/Camera/` 与 `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab` |
| 按体积批量破坏、标记碰撞体与触发器结算 | `Project_Guide.md`，并读取 `Assets/Core/Scripts/VoxelPlatform/Destruction/` |
| 平台局部保留独立方块、排除烘焙与中央区域编辑 | `Project_Guide.md`、`../Scene/Scene_Guide.md` |
| 共用 Animator Controller、角色覆盖资产与 Prefab 动画绑定 | `Project_Guide.md`、`../Character/Character_Guide.md`，核对共用 Controller 与 `Assets/Core/Animations/Characters/` |
| 角色 FBX 导入、Humanoid Avatar 与骨骼映射 | `Project_Guide.md`、`../Character/Character_Guide.md` |
| 学园之星裙摆起点、动态骨骼与大腿碰撞器 | `Project_Guide.md`，核对完整角色 Prefab |
| Mirror 参数、玩家 Prefab、联机验证和构建产物 | `Mirror_KCP_Config.md` |
| 场景列表与场景职责 | `../Scene/Scene_Guide.md` |
| 角色 Prefab 与移动配置 | `../Character/Character_Guide.md` |
| 网络组件布局与同步字段 | `../Multiplayer/Multiplayer_Guide.md` |
| 画布与按钮组件的必填引用校验、Awake 断言与单例访问 | `../Architecture/Composition/Composition_Guide.md` |

## 下级导航

| 子类 | Router |
|---|---|
| 无 | 无 |

## 主要证据路径

- `ProjectSettings/ProjectVersion.txt`
- `ProjectSettings/EditorBuildSettings.asset`
- `ProjectSettings/GraphicsSettings.asset`
- `ProjectSettings/QualitySettings.asset`
- `Packages/manifest.json`
- `Packages/packages-lock.json`
- `Assets/Plugins/XLua/`
- `Assets/Plugins/x86_64/xlua.dll`
- `Assets/Plugins/Toon/`
- `Assets/Core/Scripts/Audio/`
- `Assets/Core/Scripts/Character/StateMachine/`
- `Assets/Rendering/`
- `Assets/Tests/`
- `Assets/Materials/Terrain/`
- `Assets/Core/Prefabs/Lights/`
- `Assets/Plugins/Mirror/version.txt`
- `Assets/Plugins/AddressableAssetsData/`
- `Assets/Core/Scenes/PersistentScene.unity`
- `Assets/Core/Prefabs/System/NetworkPlayer.prefab`
- `Assets/Core/Prefabs/Characters/`
- `Assets/Core/Prefabs/Characters/CharacterRig.prefab`
- `Assets/Core/Prefabs/Voxel/`
- `Assets/Core/Scripts/Scene/`
- `Assets/Core/Scripts/Gameplay/Interactions/`
- `Assets/Core/Scripts/Camera/`
- `Assets/Core/Scripts/VoxelPlatform/`
- `Assets/Core/Prefabs/Characters/LocalGamePlayModule.prefab`
- `Assets/Core/Scripts/VoxelPlatform/Baking/`
- `Assets/Materials/Models/MinecraftClassic/`
- `Assets/Materials/Particles/`
- `C:/Users/12248/.codex/tools/blender-platform-setup/`
- `Assets/Materials/Models/Resources/CharacterLocomotion.controller`
- `Assets/Core/Animations/Characters/`
- `Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`
- `Assets/Materials/`
- `D:/Unity/Releases/3D_MultiplayerGame/`

## 并发资源

- `workflow:Project`
- `path:ProjectSettings`
- `path:Packages/manifest.json`
- `path:Assets/Plugins/Toon`
- `path:Assets/Core/Scripts/Audio`
- `path:Assets/Core/Scripts/Character/StateMachine`
- `path:Assets/Materials/Models/Resources/CharacterLocomotion.controller`
- `path:Assets/Core/Animations/Characters`
- `path:Assets/Core/Prefabs/Voxel`
- `path:Assets/Core/Scripts/Scene`
- `path:Assets/Editor`
- `path:Assets/Materials/Models/MinecraftClassic`
- `path:Assets/Materials/Particles`
- `path:C:/Users/12248/.codex/tools/blender-platform-setup`
- `path:Assets/Rendering`
- `path:Assets/Tests`
- `path:Assets/Materials/Terrain`
- `path:Assets/Materials/Models/Character/异环_娜娜莉（华丽飞踢）/Model/娜娜莉（华丽飞踢）.fbx.meta`
- `path:Assets/Plugins/AddressableAssetsData`
- `path:Assets/Materials`
- `path:D:/Unity/Releases/3D_MultiplayerGame`

## 能力边界

维护 Unity 工程配置、包依赖、Addressables、Prefab 序列化状态、资产目录布局、Blender 预切资源制作入口、环境表现资源和构建产物路径。场景内容归 `../Scene/Scene_Guide.md`，联机参数归 `Mirror_KCP_Config.md`。
