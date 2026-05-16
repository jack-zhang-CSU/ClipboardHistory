# 历史粘贴板 项目工作指引

## 项目概述
Windows 剪贴板历史管理工具，WPF (.NET 8) 原生开发。
记录复制历史（文字+图片），支持搜索、置顶、删除、存储期限设置。

## 标准文档索引

| 文档 | 说明 |
|------|------|
| [docs/requirements.md](docs/requirements.md) | 需求规范 — 功能清单、验收标准 |
| [docs/technical.md](docs/technical.md) | 技术规范 — 技术栈、数据模型、API |
| [docs/design.md](docs/design.md) | 设计规范 — UI 布局、配色、交互 |
| [docs/implementation-steps.md](docs/implementation-steps.md) | 执行步骤 — 分阶段开发计划 |
| [经验/完整开发流程.md](经验/完整开发流程.md) | 开发经验总结 — 流程、知识点、排坑记录 |

## 开发约定

### 流程
- 每完成一个步骤，先更新 `logs/YYYY-MM-DD.md` 开发日志
- 然后更新 `docs/implementation-steps.md` 标记完成项
- 确认无误后再进入下一步

### 通信
- 保持简洁沟通，避免冗余信息
- 遇到不确定的设计选择先问用户

### 代码风格
- 遵循 C# 命名规范（PascalCase for 公开成员，_camelCase for 私有字段）
- MVVM 模式：ViewModel 通过数据绑定驱动 View
- Service 层通过构造方法注入

## 项目路径
- 根目录：`d:\vibe coding\历史粘贴\`
- 源码：`d:\vibe coding\历史粘贴\ClipboardHistory\`
- 日志：`d:\vibe coding\历史粘贴\logs\`
- 文档：`d:\vibe coding\历史粘贴\docs\`
