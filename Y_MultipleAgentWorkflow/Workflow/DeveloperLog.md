# Workflow 开发记录

## 维护规则

按项目约定记录带日期的任务事实、验证证据与维护计数，现行结论同步到对应 Guide。了解现状优先读取 Guide；需要任务历史时，只定位并读取最近一天或两天的相关条目，禁止整份日志载入上下文。只有任务需要追溯历史时才按日期、标题或关键词定向读取更早条目。读取范围不改变存储保留，删除具体历史条目须经用户明确确认。纯文档维护不增加业务计数。

## 2026-12-01：工作流文档去重与结构补齐

- 记录排列规则收敛为单一来源：完整条目写在本目录 `../RULES.md` 的「记录排列」，`Workflow_Guide.md` 同名章节改为引用；`Workflow_Configuration_Guide.md` 的「文档结构与上下文读取」删除与 `Workflow_Guide.md` 重复的五条要求，改为引用。
- `Workflow_Guide.md` 删除与「维护规则」重复的「### 维护」段；`Workflow/Router.md` 按业务 Router 结构补齐任务路由、下级导航、主要证据路径、并发资源与能力边界，索引补入两份模板与 `DeveloperLog.md`。
- 模板整理：`Templates/BusinessRouter.template.md` 的相对链接改为复制后不会指向错误目标的写法并补「主要证据路径」小节；`Templates/DeveloperLog.template.md` 删除与维护规则重复的排列顺序与保留策略两段。
- `WorkingAgent/README.md` 的疑似过期表述补全为删除须经用户确认。
- 本轮为纯文档维护，不改变业务实现，维护计数保持 `0/5`。

## 2026-09-20：完成项目化配置

- 五个顶层知识域获得明确路由、证据路径和并发资源。
- 项目拥有的 Router、Guide、DeveloperLog 和 WorkingAgent 说明为中文。
- `AGENTS.md` 与 `CLAUDE.md` 是权威路由入口。
- 受分发清单校验的脚本、模板和 `.gitignore` 保持原样。
- `ProjectValidationMode=None`。

## 2026-09-20：工作流协议初始化

- 创建分层路由、五层深度限制、维护周期和 WorkingAgent 并发控制。
