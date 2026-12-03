# 通用项目模板

## 范围

- Accounts Lens 使用 `AccountsLens` 作为 .NET 项目和命名空间前缀，使用 `accounts-lens` 作为数据库、Cookie、Redis 和日志标识。
- 保留用户、Cookie Session 认证、授权策略、登录接口限流、FluentValidation 异步校验、统一异常映射、显式可信代理转发、审计/安全事件、统一 API、版本化、幂等、EF Core/PostgreSQL、显式事务执行器、Redis、健康检查和运行日志。
- 初始 migration 只包含 `users`、`audit_logs`、`security_events`；不包含具体业务领域或示例事件表。
- 前端提供中文 Ant Design 欢迎页、路由、请求封装、Query 缓存及会话失效接入点。登录页、身份恢复、受保护路由、Zustand、表单库、深色主题、E2E 属于后续扩展，当前模板不宣称已实现。
- 配置示例仅使用占位凭据；本地依赖使用 .env，应用使用 User Secrets 或环境变量。应用不自动加载 .env。
- 模板作为独立仓库保存；既有项目不切换或合并模板分支。新模板仓库只保存清理后的快照，不携带既有项目历史配置。

## 初始化和验收

- `setup-template.ps1` 根据名称和 slug 更新所有项目、命名空间、文档、环境示例、Cookie、Redis、日志及测试环境变量；保留 MSBuild XML 标签、属性名和 CLI 参数。
- 初始化跳过 Git 元数据、依赖、锁文件、标准 Git 忽略规则、构建产物、运行日志和测试专用的中性命名 fixture；不得改写依赖包名。
- slug 可含连字符，最多 63 个 ASCII 字符；临时测试数据库前缀使用下划线形式并截取最多 25 个字符，确保带 GUID 的数据库名不超过 PostgreSQL 的 63 字节上限。
- 初始化后的 SLNX、csproj、C# 源文件与项目引用一致；后端构建与测试通过。
- 前端枚举通过契约程序集和 `ContractJson` 生成；同步检查发现缺失/过期文件时非零退出，且不改写生成文件；重复生成不重写未变化的文件。
- 从空数据库启动时完成初始迁移，健康端点和 Development OpenAPI 可访问，Production 不创建开发账号。
- CI 运行两端构建/测试、前端 lint/格式/契约检查及重命名回归检查；后端 CI 提供独立 PostgreSQL/Redis 并运行集成测试。
