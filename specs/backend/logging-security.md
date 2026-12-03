# 日志与敏感数据

## 一、审计与安全事件受控值

**业务规则**：

- 审计动作、安全事件类型、审计资源类型和事件结果必须分别使用 `AuditAction`、`SecurityEventType`、`AuditResourceType` 和 `EventResult` C# 枚举；生产调用点不得硬编码对应字符串。
- `EventService.Audit` 和 `EventService.Security` 是审计日志与安全事件的统一写入边界。除 `EventService` 外，生产代码不得直接创建或写入 `AuditLogEntity`、`SecurityEventEntity`。
- `AuditAction`、`SecurityEventType` 和 `EventResult` 在写入边界统一转换为 `SCREAMING_SNAKE_CASE`；`AuditResourceType` 统一转换为 PascalCase。
- 转换必须正确保留连续大写缩写，例如 `OAuthAuthorized` 转换为 `OAUTH_AUTHORIZED`、`ApiKeyCreated` 转换为 `API_KEY_CREATED`，不得产生 `O_AUTH_*` 等不兼容值。
- 数据库实体和管理端 `AuditLogSummary`、`SecurityEventSummary` 契约继续使用字符串，已有事件名称、历史记录和客户端响应格式不得因枚举化而改变。
- 新增或调整事件枚举属于内部类型安全变更，不要求数据库 migration；如确需改变持久化字符串或 API 输出，必须作为独立契约变更更新对应 spec 和迁移方案。
- `role` 当前可能来自 `PlatformAdmin`、`SystemMaintenance` 或 `Unknown`，本期保持字符串；自由格式 `details` 同样不纳入事件枚举。

**验收标准**：

- 生产代码中不存在 `events.Audit("...")`、`events.Security("...")` 或其他绕过 `EventService` 的事件实体写入。
- 事件类型持久化为 SCREAMING_SNAKE_CASE（如 `ApiKeyCreated` → `API_KEY_CREATED`），资源类型保持 PascalCase，事件结果持久化为 `SUCCESS`、`DENIED` 等大写形式。
- 管理端审计日志和安全事件 API 继续返回现有字符串格式，不直接暴露枚举数值或 PascalCase 事件名。

## 二、日志内容与敏感数据

**敏感数据禁止记录**：

- 会话标识（Session ID）及各类 Token
- 密码、密钥、API Secret
- 环境变量值（变量名可记录）
- 数据库连接字符串（可记录主机和数据库名）
- Webhook Secret
- 用户个人信息（邮箱、手机号需脱敏）

**必须记录**：

- TraceId（请求全链路追踪）
- 用户 ID 等业务上下文 ID
- 操作类型、资源类型、资源 ID
- 异常堆栈（不含敏感参数）

**脱敏规则**：

- 邮箱：`u***@example.com`
- 手机号：`138****5678`
- 会话标识/Token：只显示前 3 字符（如 `abc***`）
- 连接字符串：只保留 Host 和 Database，移除密码

## 三、运行日志输出

**业务规则**：

- 使用 Serilog 统一接收应用和 ASP.NET Core 的 `ILogger` 日志。日志级别、输出目标、格式和文件滚动策略统一配置在 `appsettings.json` 的 `Serilog` 节点，环境文件可覆盖对应配置。
- 控制台输出可读文本，包含时间、级别、日志来源、请求 TraceId 和消息；异常堆栈允许多行显示。
- 启动信息统一使用 `AccountsLens.Application.Startup` 日志来源：Serilog 初始化完成后立即记录应用名、运行环境和内容根目录；数据库初始化前后记录开始及完成状态。HTTP 启动成功后记录启动完成和全部实际监听地址（动态端口须记录最终端口），开始关闭时记录关闭状态。默认将框架 `Microsoft.Hosting.Lifetime` 信息日志设为 Warning，避免重复输出；应用启动信息仍由 Serilog 配置控制级别和输出目标。
- 文件输出采用 UTF-8 JSONL，每行一个完整 JSON 事件，异常中的换行需转义。默认路径为进程工作目录下的 `logs/accounts-lens-.jsonl`，按本机时间每小时滚动，文件名为 `accounts-lens-yyyyMMddHH.jsonl`；默认保留最近 168 个文件，不设置单文件大小上限。
- 使用 Compact JSON 格式保留结构化属性；请求日志的 TraceId、SpanId 分别保存为 `@tr`、`@sp`，请求以外的日志无活动追踪时可省略这两个字段。
- HTTP 请求完成日志记录方法、路径、状态码和耗时，不额外采集查询参数、正文、Cookie 或认证头。日志调用仍须遵循「日志内容与敏感数据」一节的约束。
- 请求校验失败、已分类的数据冲突不记录包含输入值的异常对象。客户端取消不记录为未处理的服务器异常；尚未开始的响应以 499 留在请求完成日志中。API 错误响应不回显 SQL、约束名或异常文本。
- Development 启用常规 EF SQL 命令日志，其他环境仅保留警告和失败诊断；所有环境继续禁止参数值日志。
- Serilog 初始化完成后，应用启动或运行失败时记录 Fatal 日志并以非零状态退出；正常退出和异常退出都刷新并关闭日志输出。

**验收标准**：

- 控制台消息为文本，文件每一行均能独立解析为 JSON，文件名包含十位日期小时后缀。
- 请求完成日志含状态码和耗时，并能通过 TraceId 关联请求内的其他日志。
- 数据库连接失败时，HTTP 不开始监听，控制台和 JSONL 均保留异常诊断，进程非零退出。
- 即使数据库初始化失败，仍可在日志中看到应用名和运行环境；失败时不得记录数据库初始化完成或 HTTP 启动成功。
- Development、Staging 和 Production 的控制台及 JSONL 均能记录对应运行环境；启动成功时记录的监听地址可访问应用，不能以未绑定的配置地址或端口 0 代替实际地址。
- 文件路径和日志级别可通过环境配置覆盖，生成日志不纳入 Git。
