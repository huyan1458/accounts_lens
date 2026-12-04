# 路由、表单与国际化

## 路由

- 使用 React Router 的 `createBrowserRouter` 和浏览器 History API。在组件外创建路由实例，由 `main.tsx` 使用 `react-router/dom` 的 `RouterProvider` 接入。
- 在 `src/frontend/src/router.ts` 的 `RouteObject[]` 中添加页面，嵌套使用 `children`。受保护路由遵循[前端认证](auth.md)。
- 验收时直接访问和刷新 `/` 均能渲染 `App` 并正常交互。未知地址与页面异常按[页面验收](ui-and-design.md#页面验收)检查恢复操作。

## 表单

推荐 React Hook Form 与 Zod。提交请求遵循[状态与数据](state-and-data.md)。

| 时机 | 校验内容 |
| --- | --- |
| 输入变化 | 邮箱、URL、数字等格式 |
| 失焦 | 名称冲突等业务规则 |
| 提交 | 必填项、关联字段等完整性要求 |

表单级错误在顶部警告框展示。字段错误在输入框下方用红色文本说明具体问题和修正方式，必要时给出示例。

## 国际化

当前仅支持简体中文，文案直接写在源码中。未来扩展时可选 i18next 或 react-intl，抽取独立语言文件，支持语言路由前缀并使用 `Intl.DateTimeFormat` 格式化时间。
