# 日志与敏感数据

## 审计与安全事件受控值

- 生产代码通过 `IEventService.AuditAsync`、`SecurityAsync` 写入事件。禁止绕过该服务创建或写入 `AuditLogEntity`、`SecurityEventEntity`，调用方不得硬编码受控值。
- `EventService` 仅登记变更，由外层用例统一保存和提交。验收时验证事务回滚后事件也不落库，登录凭据错误等需要留痕的用例在返回前保存失败事件。
- 写入时将 `AuditAction`、`SecurityEventType`、`EventResult` 转为 SCREAMING_SNAKE_CASE，保留缩写（如 `OAuthAuthorized` → `OAUTH_AUTHORIZED`）。`AuditResourceType` 使用 PascalCase。
- 角色保留字符串（含 `Unknown`），`details` 保留自由格式。验收时检查持久化值及对外输出仍为兼容字符串，例如登录失败的类型为 `LOGIN_FAILED`、结果为 `DENIED`。仅调整内部枚举无需迁移，改变存储或公开值须单独更新契约和迁移方案。
- 成功登录事件可保存登录方式和脱敏来源网段，供[个人主页](../features/profile.md)查询。完整 IP 地址不写入该事件。

## 日志内容与敏感数据

存在对应上下文时必须记录 TraceId、用户等业务 ID、操作、资源类型与 ID、去除敏感参数的异常堆栈。以下限制同样适用于异常和结构化属性。

| 数据 | 允许记录 |
| --- | --- |
| 会话标识、Token、密码、密钥、API 或 Webhook Secret | 禁止记录，包括前缀和其他原值片段 |
| 环境变量 | 仅名称 |
| 数据库连接 | 仅 Host 和 Database |
| 个人信息 | 禁止记录原文，邮箱和手机号须脱敏，如 `u***@example.com`、`138****5678` |

## 运行日志输出

- 使用 Serilog 统一接收应用和 ASP.NET Core 的 `ILogger` 日志。日志级别、输出目标、格式和文件滚动策略统一配置在 `appsettings.json` 的 `Serilog` 节点，环境文件可覆盖对应配置。
- 控制台输出可读文本，包含时间、级别、日志来源、请求 TraceId 和消息；异常堆栈允许多行显示。
- 启动信息统一使用 `AccountsLens.Application.Startup` 日志来源：Serilog 初始化完成后立即记录应用名、运行环境和内容根目录；数据库初始化前后记录开始及完成状态。HTTP 启动成功后记录启动完成和全部实际监听地址（动态端口须记录最终端口），开始关闭时记录关闭状态。默认将框架 `Microsoft.Hosting.Lifetime` 信息日志设为 Warning，避免重复输出；应用启动信息仍由 Serilog 配置控制级别和输出目标。
- 文件输出采用 UTF-8 JSONL，每行一个完整 JSON 事件，异常中的换行需转义。默认路径为进程工作目录下的 `logs/accounts-lens-.jsonl`，按本机时间每小时滚动，文件名为 `accounts-lens-yyyyMMddHH.jsonl`；默认保留最近 168 个文件，不设置单文件大小上限。
- 使用 Compact JSON 格式保留结构化属性；请求日志的 TraceId、SpanId 分别保存为 `@tr`、`@sp`，请求以外的日志无活动追踪时可省略这两个字段。
- HTTP 请求完成日志记录方法、路径、状态码和耗时，不额外采集查询参数、正文、Cookie 或认证头。日志调用仍须遵循「日志内容与敏感数据」一节的约束。
- 请求校验失败、已分类的数据冲突不记录包含输入值的异常对象。客户端取消不记录为未处理的服务器异常；尚未开始的响应以 499 留在请求完成日志中。响应规则见[统一响应](api-design.md#统一响应)。
- Development 启用常规 EF SQL 命令日志，其他环境仅保留警告和失败诊断；所有环境禁止 EF/Npgsql 参数值日志。
- Serilog 初始化完成后，应用启动或运行失败时记录 Fatal 日志并以非零状态退出；正常退出和异常退出都刷新并关闭日志输出。

### 验收

- 控制台消息为文本，文件每一行均能独立解析为 JSON，文件名包含十位日期小时后缀。
- 请求完成日志含状态码和耗时，并能通过 TraceId 关联请求内的其他日志。
- 数据库连接失败时，HTTP 不开始监听，控制台和 JSONL 均保留异常诊断，进程非零退出。
- 即使数据库初始化失败，仍可在日志中看到应用名和运行环境；失败时不得记录数据库初始化完成或 HTTP 启动成功。
- Development、Staging 和 Production 的控制台及 JSONL 均能记录对应运行环境；启动成功时记录的监听地址可访问应用，不能以未绑定的配置地址或端口 0 代替实际地址。
- 文件路径和日志级别可通过环境配置覆盖，生成日志不纳入 Git。
