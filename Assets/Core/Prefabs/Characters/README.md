# 角色 Prefab 维护

角色资产由一份共享骨架和两份角色 Variant 组成：

- `CharacterRig.prefab`：共享骨架，保存 `CharacterController`、`CharacterVisual`、`PlayerCharacterController`、`PlayerSpawnPointReceiver`，以及 `Main Camera` 与 `LocalGamePlayModule` 两个嵌套 Prefab 实例。
- `娜娜莉（华丽飞踢）.prefab`：`CharacterRig` 的 Variant，保存该角色的模型层级、Animator、发辫骨骼与碰撞体中心。
- `娜娜莉（学园之星）.prefab`：`CharacterRig` 的 Variant，保存该角色的模型层级、Animator、发辫骨骼与碰撞体中心。

相机、控制器、出生点接收与模块接线只在 `CharacterRig` 维护一份，两份角色 Prefab 通过 Variant 覆盖模型相关引用。

## 日常修改

修改相机、控制器、出生点接收或模块接线时，打开 `CharacterRig.prefab` 修改并保存，两份角色 Variant 同步生效。

修改模型外观、材质、骨骼物理、Animator 或碰撞体中心时，打开对应角色 Variant，在 Inspector 中修改并保存。

修改动画片段时，打开 `Assets/Core/Animations/Characters/` 下对应的 `AnimatorOverrideController`，替换 Inspector 中的动画槽位。

修改混合树、Animator 参数或跳跃转换时，打开 `Assets/Materials/Models/Resources/CharacterLocomotion.controller`，修改共用 Animator Controller。

## 角色编号

`Assets/Core/Scenes/PersistentScene.unity` 中的 `NetworkCharacterManager.characters` 数组下标就是角色编号：

- `0` 对应 `娜娜莉（华丽飞踢）.prefab`
- `1` 对应 `娜娜莉（学园之星）.prefab`

新增角色时新增一份完整角色 Prefab，并把它放入数组对应下标。角色选择按钮的 `characterId` 使用同一个下标。

## 运行时职责

运行时从数组中读取同一份角色 Prefab：

- 单机保留控制器、碰撞体和相机。
- 本地网络角色启用相机和输入，停用视觉子对象的移动控制器与碰撞体。
- 远程网络角色停用相机、监听器、移动控制器与碰撞体，只保留视觉和动画。

不要为同一个角色再创建 Local、NetworkLocal、Sync 或 CharacterVisuals Prefab。身份差异由 `NetworkCharacterManager` 的组件启停处理。
