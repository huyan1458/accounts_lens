# Spec Index

本目录是实现行为和验收标准的唯一事实来源。开发前必须先阅读相关 spec，实现后必须对照验收标准验证。

spec 按主题拆分为小文件。先阅读任务涉及端的通用必读文件，再按「何时阅读」选择专题，并根据「关联阅读」补齐依赖；不必通读全部。跨端契约改动即使只修改一端代码，也必须阅读两端的相关 spec。

spec 描述目标状态，不表示所有要求均已落地；当前工具和运行命令见 [AGENTS.md](../AGENTS.md)。

## 一、后端约定（backend/）

| 文件 | 内容 | 何时阅读 | 关联阅读 |
| ---- | ---- | -------- | -------- |
| [architecture.md](backend/architecture.md) | 设计原则、核心技术选型、DDD-lite 分层、事务边界、HTTP 幂等、C# 编码规范 | 任何后端任务（通用必读） | HTTP 幂等：[API 设计](backend/api-design.md) |
| [api-design.md](backend/api-design.md) | `/api` 路由、版本管理、响应 envelope、错误码、JSON/枚举契约、认证会话、开发文档 | HTTP 端点、响应结构、错误码、公开契约枚举/序列化、认证会话改动 | 公开契约枚举/序列化：[契约生成](frontend/build-and-contracts.md)；认证会话：[基础设施](backend/infrastructure.md)、[前端认证](frontend/auth.md)、[请求错误处理](frontend/state-and-data.md) |
| [infrastructure.md](backend/infrastructure.md) | PostgreSQL/EF Core、Redis、凭据、健康检查、启动 migration/Seeder | 数据库、缓存、配置、启动流程、部署改动 | 涉及日志或凭据处理：[日志与敏感数据](backend/logging-security.md)；健康路由：[API 设计](backend/api-design.md) |
| [logging-security.md](backend/logging-security.md) | 审计/安全事件受控值、敏感数据与脱敏、Serilog 运行日志 | 日志、审计、安全事件、脱敏相关改动 | 调整 API 输出：[API 设计](backend/api-design.md) |

## 二、前端约定（frontend/）

| 文件 | 内容 | 何时阅读 | 关联阅读 |
| ---- | ---- | -------- | -------- |
| [overview.md](frontend/overview.md) | 设计原则、React 19、源码命名/缩进/格式/导入约定、技术栈总结 | 任何前端任务（通用必读） | 工具配置或格式化执行方式：[构建工具](frontend/build-and-contracts.md) |
| [state-and-data.md](frontend/state-and-data.md) | Zustand、fetch、TanStack Query、请求错误处理、状态归属 | 数据获取、缓存、全局状态、错误处理改动 | 请求/响应/错误契约：[后端 API](backend/api-design.md)；会话失效：[认证](frontend/auth.md) |
| [ui-and-design.md](frontend/ui-and-design.md) | Ant Design、样式、深色模式、响应式/骨架屏/空状态/错误边界 | UI 组件、样式、视觉与交互改动 | 主题等全局状态：[状态与数据](frontend/state-and-data.md) |
| [auth.md](frontend/auth.md) | Cookie Session、会话失效、XSS/CSRF 防护 | 登录、会话、前端安全相关改动 | [后端 API](backend/api-design.md)、[状态与数据](frontend/state-and-data.md) |
| [routing-forms-i18n.md](frontend/routing-forms-i18n.md) | React Router、表单验证、i18n | 新增页面/路由、表单、多语言相关改动 | 受保护路由：[认证](frontend/auth.md)；表单提交请求：[状态与数据](frontend/state-and-data.md) |
| [build-and-contracts.md](frontend/build-and-contracts.md) | 枚举契约生成、Vite/别名配置、Prettier、性能优化 | 构建配置、格式化工具、性能，或任一端的公开契约枚举/序列化改动 | 契约生成：[后端 API](backend/api-design.md) |
| [testing.md](frontend/testing.md) | 测试分层、覆盖率目标、本地分级验证 V0–V3 | 任何前端源码或工具链改动（验证范围必读）、编写测试 | 当前测试工具和命令：[AGENTS.md](../AGENTS.md) |

## 三、业务功能 spec

| 文件 | 内容 | 何时阅读 |
| ---- | ---- | -------- |
| [vault.md](features/vault.md) | 账号、凭据版本、TOTP、解锁、加密及历史清除 | 凭据库任一功能或契约改动 |

## 四、模板约定

| 文件 | 内容 | 何时阅读 |
| ---- | ---- | -------- |
| [template.md](template.md) | 模板范围、项目初始化、独立保存和验收 | 模板复制、命名替换、工具链或首次启动流程改动 |
