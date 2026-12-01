# Workflow 知识域路由

文档 ID：`WF-ROUTER`
状态：`Active`
维护计数：`0/5`
最后更新：`2026-12-01`

## 维护规则

任务路由、权威文档或职责边界变化时更新本文，详细文档索引在所属功能域 Router 就近维护。证据记录在[开发日志](DeveloperLog.md)；计数与维护周期遵循[工作流维护规则](Workflow_Guide.md#维护规则)。

## 任务路由

| 任务 | 权威文档 |
|---|---|
| 文档结构与维护规则、路由、分类、层级和维护计数 | `Workflow_Guide.md` |
| 租约、冲突、等待、覆盖、心跳 | `Concurrency_Guide.md` |
| 工作流初始化和迁移方法 | `../Workflow_Configuration_Guide.md` |
| 新建知识域的文件骨架 | `Templates/BusinessRouter.template.md` |
| 新建知识域的开发日志骨架 | `Templates/DeveloperLog.template.md` |
| 租约操作 | `Scripts/WorkingAgent.ps1` |
| 租约回归测试 | `Scripts/Test-WorkingAgent.ps1` |
| 已完成任务、验证证据与维护计数 | `DeveloperLog.md` |

## 下级导航

| 子类 | Router |
|---|---|
| 无 | 无 |

## 主要证据路径

- `Y_MultipleAgentWorkflow/Workflow/`
- `Y_MultipleAgentWorkflow/Workflow/Scripts/WorkingAgent.ps1`
- `Y_MultipleAgentWorkflow/RULES.md`
- `Y_MultipleAgentWorkflow/Router.md`
- `Y_MultipleAgentWorkflow/WorkingAgent/README.md`

## 并发资源

- `workflow:Workflow`
- `path:Y_MultipleAgentWorkflow/Workflow`
- `path:Y_MultipleAgentWorkflow/RULES.md`
- `path:Y_MultipleAgentWorkflow/WorkingAgent/README.md`

## 能力边界

维护工作流文档路由、维护计数周期、租约脚本与模板。修改顶层知识域、项目级规则、`AGENTS.md`、`CLAUDE.md` 或等价入口前，必须获得用户明确确认。
