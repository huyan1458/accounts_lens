# 后端基础设施

## 一、数据库基础配置

- 连接字符串键为 `ConnectionStrings:Postgres`。配置文件不保存密码；Development 使用本机 User Secrets，部署环境通过 `ConnectionStrings__Postgres` 提供完整连接信息。
- 配置类统一放在应用项目的 `Options/` 目录，命名空间为 `AccountsLens.Application.Options`。`DatabaseOptions` 绑定 `Database` 节点，统一管理连接超时、SQL 超时、瞬时失败重试次数和最大重试等待；默认分别为 15 秒、30 秒、3 次、5 秒。非法参数阻止启动，重试次数为 0 时不重试。
- 数据库 SQL 按 PostgreSQL 17 的功能范围生成，兼容项目支持的 PostgreSQL 17+。
- 表名、列名、主外键和索引名使用 snake_case；单复数遵循显式实体映射或 DbSet 命名。每个实体通过 `IEntityTypeConfiguration<T>` 配置字段长度、精度、唯一约束、索引、关系和删除行为，DbContext 自动扫描应用程序集。
- 系统生成的时间点优先使用 `DateTimeOffset.UtcNow`。`DateTimeOffset` 直接使用 Npgsql 映射，入库必须为零偏移；外部输入在接口边界调用 `ToUniversalTime()` 标准化，未经处理的非零偏移由驱动拒绝写入。表示时间点的 `DateTime` 写入必须为 UTC；Local 和 Unspecified 值拒绝写入。时间点映射为 `timestamp with time zone`，纯日期 `DateOnly` 映射为 `date`，可空值仍保留 null。
- 所有环境禁止 EF/Npgsql 参数值日志和 PostgreSQL 详细错误数据。仅 Development 启用 EF 详细诊断与常规 SQL 命令日志；生产环境保留失败命令诊断。
- `AddPersistence` 同时注册 Scoped `ITransactionExecutor`；显式多步事务复用上述重试配置，行为与验收标准见 `architecture.md`「显式事务执行器」。调用示例见 `docs/transactions.md`。

## 二、Redis 基础配置

- 连接字符串键为 `ConnectionStrings:Redis`，缺失、格式非法或未包含任何端点时阻止启动。配置文件不保存密码；Development 使用本机 User Secrets，部署环境通过 `ConnectionStrings__Redis` 提供完整连接信息。
- `RedisOptions` 绑定 `Redis` 节点：`KeyPrefix`（默认 `accounts-lens:`，缓存键统一前缀）、`ConnectTimeoutSeconds` 与 `SyncTimeoutSeconds`（默认 5 秒，允许 1–60 秒）；非法参数阻止启动。
- Redis 为必需依赖：启动时在监听 HTTP 前建立连接并验证连通性，连接失败进程以非零状态退出。
- 缓存与分布式锁访问统一通过 `ICacheRepository`（`Persistence/Caching/`），键自动附加 `KeyPrefix`；值使用 camelCase、忽略 null 的 JSON 序列化；分布式锁以唯一令牌获取（SET NX），释放时按令牌校验（Lua compare-and-del），不得绕过封装直接操作 `IConnectionMultiplexer` 业务键。

## 三、开发环境凭据

可提交的模板配置不得包含 PostgreSQL 或 Redis 密码，也不得绑定具体内网地址。Development 使用本机 User Secrets 或被 `.gitignore` 忽略的 `.env` 提供完整连接信息；Staging/Production 及任何承载真实数据的环境必须通过环境变量或密钥管理系统提供凭据，严禁入库。

## 四、健康检查

- 健康检查代码、注册和路由集中放在 `HealthChecks/` 目录。`Options/HealthChecksOptions.cs` 绑定 `HealthChecks:TimeoutSeconds`，默认 5 秒，允许 1–60 秒，非法值阻止 HTTP 启动。
- `/health/live` 只检查 HTTP 响应能力，不访问 PostgreSQL 等外部依赖。`/health/ready` 检查 PostgreSQL 与 Redis 连通性；正常返回 200，异常或超时返回 503。`/health` 与 ready 使用相同检查，兼容当前入口。
- 数据库中断后 live 保持 200，ready 和 `/health` 返回 503；数据库恢复后就绪检查可恢复为 200。响应期限独立于驱动取消清理，超时后的探测自行完成资源释放。
- 健康检查使用框架的纯文本 Healthy/Unhealthy 状态，不返回连接字符串或异常细节，不使用业务响应 envelope。
- Docker/Compose 使用 `/health/ready`，默认每 30 秒检查一次，超时 6 秒，连续失败 3 次判为 unhealthy，启动宽限期 60 秒。数据库使用 `pg_isready`，后端通过 `depends_on: condition: service_healthy` 等待数据库；启动迁移仍在监听 HTTP 前执行。
- Compose 的密码和完整连接字符串由环境或本机 `.env` 提供，PostgreSQL 数据使用持久卷；健康状态与容器退出后的重启策略分别配置。

## 五、启动时数据库初始化

**业务规则**：

- Development、Staging 和 Production 每次启动都在监听 HTTP 端口或执行维护命令前检查待执行的 EF Core migrations。
- 每次启动都使用当前 `ConnectionStrings:Postgres` 调用 `MigrateAsync`；存在待执行 migration 时向前应用，无待执行项时仅完成 EF 模型一致性校验后继续启动。
- EF Core/Npgsql 自带的 migration database lock 负责多实例并发串行化，不额外实现应用层分布式锁。
- migration、数据库连接或待迁移模型校验失败时进程以非零状态退出，不允许旧数据库结构继续提供服务。
- Development 在 migration 完成后默认同步开发 Seeder；可使用 `DevelopmentSeed:RunOnStartup=false` 关闭。Seeder 失败同样阻止启动。
- Staging 和 Production 禁止执行开发 Seeder。

**验收标准**：

- 空数据库普通启动后所有 migrations 均已应用，API 才开始提供服务。
- 已是最新结构的数据库重复启动不产生结构或种子重复数据。
- Production 启动只迁移数据库，不创建开发账号。
- CI 和本地普通启动不依赖预先执行 `dotnet ef database update`。

## 六、可信反向代理

- `ReverseProxyOptions` 绑定 `ReverseProxy` 节点。`Enabled` 默认 false；`ForwardLimit` 默认 1，允许 1–10 跳；`KnownProxies` 为显式 IPv4/IPv6 地址列表，`KnownNetworks` 为 CIDR 网段列表，均默认空。
- 启用转发必须至少配置一个可信 IP 或网段；非法 IP/CIDR、任意地址（`0.0.0.0`/`::`）、`/0` 网段或非法跳数阻止启动。清除框架默认 loopback 信任，不通过空白名单信任所有代理。
- 只接受可信代理的 `X-Forwarded-For` 和 `X-Forwarded-Proto`。从右向左最多处理配置的跳数，遇到不可信中间跳停止。未知代理、禁用转发或无法获取远端地址时忽略转发头。原始 Host 保留，不接受 `X-Forwarded-Host` 或 `X-Forwarded-Prefix`。
- 转发头处理位于请求日志、Origin 校验、路由限流和认证之前。可信代理必须保留原始 Host，正确设置/追加客户端地址与协议；面向公网的入口代理必须清除客户端伪造的转发头。
- 部署只通过 `ReverseProxy` 配置信任边界；不要使用自动信任所有代理的环境开关。`Auth:TrustedOrigins` 仍独立管理前端来源。

**验收标准**：

- 可信 IP、IPv4/IPv6 CIDR 和 IPv4 映射的 IPv6 代理可正确恢复客户端地址及协议，不改写 Host。
- 同一可信代理后的不同客户端独立消耗登录限额；未知代理伪造转发地址不能绕过限额。
- 默认单跳不接受伪造的最左地址，多跳遇到未知中间代理即停止。
- 缺少信任配置或参数非法时启动失败；默认配置直接访问正常，且不接受转发头。

## 七、前后端单镜像部署

- 从仓库根目录构建一个应用镜像，由 ASP.NET Core 在容器的 8080 端口同时提供前端和 API。PostgreSQL、Redis 独立运行，部署凭据在运行时注入。
- 验收时，首页和构建出的静态资源可访问，直接刷新无扩展名的前端路由可加载首页。缺失的静态资源、非 GET/HEAD 请求及 `/api`、`/health`、`/swagger`、`/openapi` 路径及其子路径不回退到首页。没有前端产物时保留独立 API 的行为。
