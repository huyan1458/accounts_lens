# 后端 API 设计

## 一、业务 API 路由约定

- 所有业务 HTTP 端点必须以 `/api/` 开头，包括认证和管理接口；不得提供不带 `/api` 前缀的业务路由别名。
- Minimal API 业务端点统一在 `app.MapGroup("/api")` 路由组下注册；版本分组位于该组下，例如 `/api/v1/auth/me`。
- 前端开发代理和 Nginx 等反向代理按 `/api/` 前缀转发业务请求，转发时保留完整路径，不移除 `/api` 前缀。
- 健康检查和开发 API 文档不属于业务端点，继续使用 `/health`、`/health/live`、`/health/ready`、`/swagger`、`/swagger/v1/swagger.json` 和 `/openapi/v1.json`。

**路由验收标准**：

- 新增业务端点的最终路由均位于 `/api/` 下，同一业务不得通过无前缀路径访问。
- 业务请求经开发代理或反向代理转发后，路径与后端注册的路由一致。
- 健康检查和开发 API 文档的路径及环境限制遵循对应约定（见 `infrastructure.md`「健康检查」和本文「开发 API 文档」）。

## 二、API 版本管理

- 使用 `Asp.Versioning.Http` 管理 Minimal API 版本，`Asp.Versioning.OpenApi` 集成框架 OpenAPI；Swagger UI 使用同一套按版本生成的文档。
- 版本只从 URL 路径读取，业务路由模板为 `/api/v{version:apiVersion}/...`；初始版本为 1.0，通常通过 `/api/v1/...` 访问，`/api/v1.0/...` 表示同一版本。
- `AddApplicationApiVersioning` 统一注册版本服务；`MapApiVersion(majorVersion, minorVersion = 0)` 在 `/api` 组下创建版本组，并为其端点显式指定版本。不同版本可注册相同资源路径，各自选择对应的处理函数。
- 请求必须显式携带 URL 版本；不支持通过查询参数或请求头选择或覆盖版本，不将缺少版本的请求回落到 v1。缺少版本、未注册版本或无法解析的版本路径返回 404。
- 版本化接口通过 `api-supported-versions` 响应头报告该版本组支持的版本。健康检查保持独立，不参与业务版本选择。
- 开发文档按 `v1`、`v2` 等版本分组，每个文档只包含对应版本的业务端点，文档路径替换为具体版本，不保留 `{version}` 参数；健康检查不出现在业务文档中。
- 当前无业务端点时仍保留空的 v1 开发文档；注册新版本的业务端点后，其文档和 Swagger UI 版本选项自动出现。

**版本验收标准**：

- 同一资源的 v1/v2 请求命中各自处理函数；v1 不因 v2 新增或调整接口而改变。
- 无 `/api` 前缀、缺少版本、未知版本和格式非法的请求均不执行任何业务端点；查询参数或请求头不能改变 URL 版本选择。
- `/openapi/v1.json` 和 `/swagger/v1/swagger.json` 包含相同版本的接口；v2 文档不包含仅属于 v1 的接口，反之亦然。
- Swagger UI 展示所有已注册的业务版本；Development 以外的环境不暴露 Swagger UI、Swagger JSON 或框架 OpenAPI 文档。
- `/health/live`、`/health/ready` 和 `/health` 的现有路径及行为保持独立于业务版本。

## 三、统一响应

**成功响应**：

```json
{
  "succeed": true,
  "data": {},
  "traceId": "..."
}
```

**失败响应**：

```json
{
  "succeed": false,
  "code": "USER_NOT_FOUND",
  "message": "用户不存在",
  "traceId": "...",
  "details": {}
}
```

**状态码策略**：成功响应使用对应 2xx 状态码，失败响应使用语义 HTTP 状态码并保留统一 envelope。常见映射为：参数/格式错误 400，认证失败 401，权限不足 403，资源不存在 404，重复数据或状态冲突 409，上游服务失败 502，未处理异常 500。客户端不得只依赖 `succeed` 判断请求是否失败。

**请求校验与异常映射**：

- FluentValidation 失败返回 400 + `INVALID_REQUEST`；`details.errors` 为字段路径到错误文案数组的映射，例如 `{"errors":{"email":["邮箱格式不正确"],"password":["请输入密码"]}}`。字段路径各段使用 camelCase，保留数组索引，例如 `items[0].email`。文案使用可公开信息，不包含提交的值、密码或 validator 的内部状态。
- Minimal API 的正文缺失、null、JSON 格式/类型错误返回 400 + `INVALID_REQUEST`，不暴露解析异常。其他 `BadHttpRequestException` 保留框架状态码，使用相同错误码及安全文案；业务路由因不支持的媒体类型直接返回的空 415 同样补齐统一 envelope。Development 与 Production 行为一致。
- `ApiException` 保留明确指定的语义状态码、业务错误码和可公开详情。
- EF `DbUpdateException` 中 PostgreSQL 唯一约束违反（23505）映射为 409 + `DATA_CONFLICT`；外键违反（23503）映射为 409 + `REFERENCE_CONFLICT`；`DbUpdateConcurrencyException` 映射为 409 + `CONCURRENCY_CONFLICT`。响应不包含 SQL、约束名、表名、数据库异常或输入值。
- 其他异常保持 500 + `INTERNAL_ERROR`，不得把所有数据库错误或服务端取消都当作业务冲突。
- 客户端已取消的 `OperationCanceledException` 不生成错误正文、不记录未处理异常；响应尚未开始时标记 499 供请求日志诊断。响应已开始的其他异常继续传播，由服务器结束连接，不追加 envelope 或更改状态码。

**验收标准**：

- 非法登录字段一次返回所有字段错误，合法登录和原有凭据错误行为保持正常。
- 畸形正文在各环境返回统一安全 envelope，包含 `traceId`。
- 实际 PostgreSQL 唯一/外键失败与 EF 并发失败返回相应 409 错误码；未分类失败仍返回安全 500。
- 客户端取消与响应已开始的异常不触发二次错误正文写入。

## 四、错误码体系

**实现方式**：使用 C# 枚举，不使用字符串硬编码

**命名转换**：

- 枚举值：PascalCase（`UserNotFound`）
- JSON 输出：SCREAMING_SNAKE_CASE（`USER_NOT_FOUND`）
- 通过 `ContractJson` 中的自定义枚举转换器（NamingPolicy）完成转换，必须保留连续大写缩写（规则见 `logging-security.md`「审计与安全事件受控值」）

**分类**：

- `*NotFound` - 资源不存在
- `Invalid*` - 输入验证失败
- `*InUse` - 资源被引用，无法删除
- `*LimitExceeded` - 配额或限流
- `*Conflict` - 业务规则冲突（如资源已被占用）
- `*InvalidStateTransition` - 状态机非法转换

## 五、JSON 契约

业务接口响应使用 camelCase JSON，并全局忽略值为 `null` 的属性；业务字段仍可为空，但为空时不出现在响应体中。

## 六、枚举 JSON 契约

`AccountsLens.Contracts` 项目中的 `ContractJson` 是 HTTP API 与前端契约生成器共用的枚举序列化配置。普通契约枚举使用 camelCase，`ErrorCode` 使用 SCREAMING_SNAKE_CASE；`JsonStringEnumMemberName` 的显式成员名称必须保留。抽取或调整配置不得改变现有 API 字符串值。

新增、删除或调整公开契约枚举，或调整 `ContractJson` 时，必须同时阅读 [前后端枚举契约生成](../frontend/build-and-contracts.md)；生成文件及同步检查的验收标准以该 spec 为准。

## 七、认证与会话

浏览器端仅使用 Cookie Session。登录成功后由后端创建服务端会话（存储于 Redis）并下发 HttpOnly、Secure、SameSite Cookie；登出使会话失效。所有状态变更请求必须校验可信 Origin（或等效 CSRF 防护）。会话标识不得出现在响应体、URL 或日志中。会话读取和滑动续期作为单次 Redis 原子操作执行，仅延长仍存在的会话。携带已过期或已登出的会话访问受保护接口返回 401。

登录端点 `/api/v1/auth/login` 使用基于客户端 IP 的固定窗口限流，默认每分钟允许 5 次请求，队列长度为 0。超过阈值返回 HTTP 429、`RATE_LIMIT_EXCEEDED` 错误码和 `Retry-After` 响应头；限流拒绝仍使用统一错误 envelope。限流只应用于登录端点，不影响 `/auth/me`、登出或其他业务端点。部署在可信反向代理后时，通过 `infrastructure.md`「可信反向代理」配置地址转发；转发头必须在 Origin 校验、认证与限流前处理，否则所有请求会按代理地址共享限额。

## 八、开发 API 文档

仅在 `Development` 环境启用 Swagger UI，页面地址为 `/swagger`，OpenAPI 文档地址为 `/swagger/{documentName}/swagger.json`，同时保留框架生成的 `/openapi/{documentName}.json`；初始 v1 地址仍为 `/swagger/v1/swagger.json` 和 `/openapi/v1.json`。Staging 和 Production 不得注册 Swagger UI 或任何开发 OpenAPI 文档路由。
