# 构建工具与契约生成

## 一、前后端枚举契约生成

关联阅读：[后端 API 设计](../backend/api-design.md)「错误码体系」和「枚举 JSON 契约」。

- `src/backend/AccountsLens.Contracts` 中的公开 C# 枚举是前端对应联合类型的唯一来源；后端维持枚举，前端使用 TypeScript 字符串联合类型。
- 在 `src/frontend` 执行 `pnpm contracts:generate`，生成 `src/frontend/src/generated/error-codes.generated.ts` 和 `src/frontend/src/generated/enums.generated.ts` 两个文件。
- 生成器自动发现全部公开契约枚举，包括前端尚未使用的枚举；`ErrorCode` 生成运行时常量与类型，其余枚举生成到 `enums.generated.ts`。
- 枚举值必须使用与后端 API 相同的 `ContractJson` 序列化配置，保留显式 `JsonStringEnumMemberName` 和 camelCase 缩写；例如 `PendingDeletion` → `pendingDeletion`。
- 生成与同步检查通过 `.NET` 工具反射契约程序集，并直接使用 `ContractJson`；这两个命令需要 .NET 10 SDK。纯前端构建仍只读取已提交的生成文件。
- 前端 DTO、业务类型与测试辅助类型通过生成类型引用后端枚举，不再手写完整的重复联合类型。已有契约模块可重新导出生成类型以保留导入路径；标签、颜色、筛选项和前端专有状态由前端维护。
- 生成文件必须提交到仓库，使用稳定排序、LF 换行及无 BOM UTF-8；前端构建读取生成文件，不要求启动后端或安装 .NET。
- `pnpm contracts:check` 和 CI 只读同步检查同时验证两个文件；任一文件缺失或过期返回非零退出码、提示重新生成，并且不能改写文件。

**验收标准**：

- 新增、删除或修改后端契约枚举后，生成器自动更新对应联合类型；未重新生成时 `contracts:check` 失败。
- `enums.generated.ts` 穷举全部公开契约枚举及成员，生成值与 API JSON 逐字一致；重新生成时内容未变的文件不重写。
- 移除前端手写枚举联合类型后，原有导入路径、两端 TypeScript 检查和生产构建通过；不存在后端枚举对应的重复完整联合类型定义。

## 二、构建工具：Vite 8+

**选择理由**：

- 极快的冷启动（< 1s）
- 热模块替换（HMR）闪电般快速
- 按需编译，开发体验极佳
- 生产构建使用 Rollup，性能优异

**配置要点**：

- 路径别名 `@` 指向 `src/frontend/src/`，Vite、Vitest 与 TypeScript 配置保持一致
- 源码导入规则见 [前端概述](overview.md)「源码约定」
- 代理配置（开发环境）
- 构建优化（代码分割、手动分包）

**验收标准**：

- 新增工具链配置（如测试、契约生成脚本）涉及模块解析时同步维护 `@` 别名，Vite、Vitest 与 TypeScript 解析同一模块路径。
- 既有相对路径导入迁移为别名后，`pnpm typecheck`、`pnpm lint`、`pnpm test` 和 `pnpm build` 通过，页面与路由行为不变。

## 三、代码格式化：Prettier

**使用规范**：

- 在 `src/frontend` 运行 `pnpm format` 格式化前端源码和配置文件
- 格式配置遵循 [前端概述](overview.md)「源码约定」
- 生成代码、依赖锁文件、构建产物和测试产物不由 Prettier 管理

## 四、性能优化

### 4.1 代码分割

**优化策略**：

- 路由级懒加载（React.lazy + Suspense）
- 按需加载组件
- 减少首屏加载时间

### 4.2 静态资源优化

**优化手段**：

- 图片懒加载（loading="lazy"）
- 静态资源 CDN 加速
- 资源压缩（Vite 自动处理）
