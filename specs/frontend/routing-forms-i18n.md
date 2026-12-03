# 路由、表单与国际化

## 一、路由：React Router

**使用规范**：

- 使用 `createBrowserRouter`，通过浏览器 History API 管理 URL。
- 路由集中在 `src/frontend/src/router.ts` 中，以 `RouteObject[]` 数组配置；嵌套路由使用 `children`。
- 路由实例在 React 组件外创建，入口 `main.tsx` 通过 `react-router/dom` 的 `RouterProvider` 接入。

**验收标准**：

- 访问或刷新 `/` 时，正常渲染现有 `App` 页面，页面交互可用。
- 新增页面路由通过修改路由数组完成，前端类型检查、生产构建和 lint 通过。

## 二、表单验证策略

**验证时机**：

- 实时验证（onChange）：格式类（邮箱、URL、数字）
- 失焦验证（onBlur）：业务规则类（用户名重复、名称冲突）
- 提交时验证（onSubmit）：完整性验证（必填项、关联字段）

**错误提示**：

- 表单级错误：顶部警告框（如 "请修正以下错误"）
- 字段级错误：输入框下方红色文本
- 友好提示：不只说 "格式错误"，要说 "邮箱格式不正确，示例：user@example.com"

**推荐库**：

- React Hook Form（轻量、性能好）
- Zod（类型安全的验证 schema）

## 三、国际化（i18n）策略

**当前阶段**：

- 仅支持中文（简体中文）
- 所有文案直接硬编码

**未来扩展（预留）**：

- 使用 i18next 或 react-intl
- 文案抽取到独立的 locale 文件
- 路由支持语言前缀（`/zh-CN/`, `/en/`）
- 日期时间使用 `Intl.DateTimeFormat` 格式化
