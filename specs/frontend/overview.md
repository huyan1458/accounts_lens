# 前端概述

使用 React 19+、TypeScript 和 pnpm。优先采用函数组件与 Hooks，按实际需要使用 `memo`、`useMemo` 和 `useCallback`。保持方案简单，优先采用成熟、稳定的工具。

专题规定对应能力的实现方式。模板已包含的能力见[模板范围](../template.md)，任务选读见[索引](../README.md)。

## 源码约定

- 应用源码启用 TypeScript 严格空值检查（`strictNullChecks`）。
- TypeScript、TSX 和 CSS 使用两空格缩进。TypeScript 使用单引号、无分号、尾随逗号和 100 字符行宽。
- React 组件使用 PascalCase，文件名与组件名一致，如 `App.tsx`。局部变量和普通函数使用 camelCase。
- `src/frontend/src/` 内的项目模块、同目录文件、静态资源和 CSS 统一通过 `@/` 导入。验收时检查无 `./` 或 `../` 相对导入，命名和格式符合上述约定。
- 别名配置与格式化范围见[构建与契约](build-and-contracts.md)。
