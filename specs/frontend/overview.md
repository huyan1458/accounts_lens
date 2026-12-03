# 前端概述与技术栈

## 一、设计原则

**核心理念**：不过度设计，优先使用成熟稳定的技术，避免引入不必要的复杂度。

**技术选型标准**：

- 生产就绪，社区活跃
- 性能优先，资源占用低
- 开发效率高，维护成本低
- 现代化设计，用户体验好

## 二、前端框架：React 19+

**选择理由**：

- 生态成熟，社区活跃
- 性能优异（Concurrent Mode、Automatic Batching）
- 开发体验好（Hooks、Fast Refresh）
- 人才储备充足

**编程规范**：

- 使用 Hooks 编程范式
- 优先使用函数组件
- 合理使用性能优化（memo、useMemo、useCallback）
- 避免过度优化（premature optimization）

## 三、源码约定

- TypeScript、TSX 和 CSS 使用两空格缩进；TypeScript 使用单引号、无分号、尾随逗号和 100 字符行宽。
- React 组件使用 PascalCase，组件文件名与组件名一致，如 `App.tsx`；局部变量和普通函数使用 camelCase。
- `src/frontend/src/` 内源码的模块导入统一使用 `@/` 别名路径（如 `@/components/Example.tsx`），包括同目录文件、静态资源和 CSS；禁止使用 `./`、`../` 相对路径导入。
- 别名配置、Prettier 执行方式及排除范围见 [构建工具](build-and-contracts.md)，源码风格以本节为唯一来源。

**验收标准**：

- 新增或修改的源码符合上述缩进、命名和格式约定，组件文件名与组件名一致。
- `src/frontend/src/` 下不存在 `./`、`../` 形式的相对路径导入。

## 四、技术栈总结

| 技术       | 选型                   | 理由                        |
| ---------- | ---------------------- | --------------------------- |
| 框架       | React 19+              | 生态成熟，性能优异          |
| 状态管理   | Zustand                | 轻量、简洁、高性能          |
| 服务端状态 | TanStack Query         | 专为 API 数据设计，减少样板 |
| 网络请求   | Fetch API              | 原生支持，无需额外依赖      |
| UI 组件库  | Ant Design             | 成熟组件体系，现代化体验    |
| 样式方案   | Ant Design + CSS-in-JS | 主题统一，局部布局灵活      |
| 表单验证   | React Hook Form + Zod  | 轻量、类型安全              |
| 构建工具   | Vite 8+                | 极快的开发体验              |
| 测试框架   | Vitest + Playwright    | 与 Vite 无缝集成            |
| 类型检查   | TypeScript             | 类型安全，减少错误          |
| 代码格式化 | Prettier               | 统一代码风格，减少人工维护  |
| 包管理器   | pnpm                   | 极速，磁盘效率高            |
