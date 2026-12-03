# 状态管理与数据获取

## 一、状态管理：Zustand

**选择理由**：

- 轻量级（3KB），API 简洁
- 支持中间件（持久化、日志）
- 无繁琐模板代码
- 性能优异（细粒度更新）

## 二、网络请求：原生 Fetch API 封装

**选择理由**：

- 无需额外依赖
- 浏览器原生支持
- 足够灵活和强大

**为什么不用 Axios**：

- 额外的包体积
- Fetch API 已经足够好用
- 减少依赖，降低维护成本

**封装功能**：

- 统一请求封装（浏览器请求携带 Cookie）
- 统一响应处理（统一错误提示与会话失效处理）
- 支持请求取消（AbortController）
- 支持请求重试和超时控制

## 三、服务端状态管理：TanStack Query (React Query)

**选择理由**：

- 专为服务端状态设计（缓存、同步、重新验证）
- 自动处理加载、错误、重试
- 内置乐观更新和无效化机制
- 减少手写缓存逻辑

**适用场景**：

- API 数据获取和缓存
- 分页、无限滚动
- 实时数据同步
- 乐观更新（如点赞、收藏）

**不适用场景**：

- 纯前端状态（使用 Zustand 或 useState）
- 表单临时状态（使用 useState）

## 四、请求错误处理

- 使用 TanStack Query v5；Fetch 层只负责请求、响应解包与错误标准化，不显示 UI、不自行重试。
- `apiRequest<T>` 请求同源 `/api/` 路径，固定携带 Cookie；检查 HTTP 状态和 `succeed`，成功仅返回 `data`。204 和被全局 null 忽略策略省略的成功 `data` 可返回 `undefined`。
- 统一 `AppError` 分类为 `business`、`http`、`network`、`timeout`、`protocol`，保留可用的 `status`、`code`、`traceId`、`details` 和请求认证上下文；页面通过错误码处理业务分支，不比较文案。
- 合法的业务失败展示后端文案；5xx、网关 HTML、格式异常和未知异常使用前端友好文案，不直接展示原始响应正文或异常堆栈。
- 请求默认总超时 15 秒，覆盖响应正文读取；支持传入 Query 的 `signal`。主动取消保持取消语义，不通知、不重试，结束后清理定时器和取消监听。
- 默认通过 `QueryCache.onError` 和 `MutationCache.onError` 显示一次全局 Ant Design 提示。类型化 `meta.errorPresentation` 支持 `global`（默认）、`local`（页面展示）和 `silent`（无提示）；局部 `onError` 不会自动抑制全局通知。
- Query 仅对网络异常、超时和 HTTP 408/502/503/504 最多重试两次，耗尽后才提示；业务错误、普通 4xx、500、429、协议错误和未知编程错误不自动重试。Mutation 默认不自动重试。
- 首次查询失败可由页面用 `QueryError` 展示错误与重试按钮；后台刷新失败保留已有数据，由页面选择局部提示或全局通知。
- 受保护请求（`auth: 'required'`，默认）返回 401 时，取消现有 Query 并清空 Query/Mutation 缓存、统一提示并调用可注入的 `onSessionExpired`，优先于局部/静默提示配置。公开请求显式使用 `auth: 'public'`；公开登录失败、403 和网络错误不触发会话失效。
- 本阶段不实现登录模块；身份清理与登录跳转由后续认证模块通过 `AppProviders.onSessionExpired` 接入。已移出缓存的旧请求不能重复失效会话或清除新会话缓存。

**验收标准**：

- 业务失败不进入成功缓存，页面可以读取业务错误码、追踪 ID 和错误详情；非 2xx 即使携带成功包也仍是失败。
- 空/HTML/无法读取正文的 HTTP 失败保留状态码；2xx 非法 envelope 产生协议错误。
- 主动取消无提示；请求和正文超时均终止，结束后无残留计时器和监听。
- 同一 Query 被多个组件订阅时，每次最终失败只通知一次；`local`/`silent` 不产生通用错误提示。
- 暂时性读取失败最多执行三次请求；写请求失败只执行一次；后台刷新失败不丢失已缓存数据。
- 受保护 401 清空两种缓存并触发回调；并发旧失败不重复触发，重新登录后的新请求仍能正常处理下一次会话失效。
- 使用 Vitest + React Testing Library 运行 `pnpm test`；`pnpm typecheck`、`pnpm lint` 和 `pnpm build` 通过，原首页及路由保持可用。

## 五、状态管理使用规范

**全局状态（Zustand）**：

- 用户信息（userId、email、role）
- 主题设置（dark/light mode）
- 语言偏好（i18n locale）

**页面级状态（useState/useReducer）**：

- 表单输入值（未提交前）
- 模态框开关状态
- Tab 切换、折叠面板展开状态
- UI 交互临时状态

**服务端状态（TanStack Query）**：

- 所有 API 数据获取和缓存

**禁止存储**：

- Zustand 中不存储会话标识（Cookie 由浏览器管理，JavaScript 不可读；只存储是否已登录标识）
- Zustand 中不存储敏感数据（密码、密钥）
- useState 中不存储大量数据（使用 React Query 缓存）
