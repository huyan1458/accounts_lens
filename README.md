# Accounts Lens

Accounts Lens 基于 [dotnet-react-template](https://github.com/iamlovedit/dotnet-react-template/tree/ab09d3bb20d03ee0e543ce06bf61959258471668) 初始化。后端采用 .NET 10 Minimal API、PostgreSQL 和 Redis，前端采用 React 19 和 TypeScript。项目提供 Cookie Session 认证、登录限流、[数据库事务封装](docs/transactions.md)、健康检查、结构化日志和幂等请求。后端业务代码按职责组织在 `AccountsLens.Application` 的 `Endpoints/`、`Services/`、`Persistence/` 等目录中。

## 依赖

- .NET SDK 10.0.401 或兼容的 .NET 10 SDK
- Node.js 24+
- pnpm 11+
- Docker Desktop（用于本地 PostgreSQL 和 Redis）

## 快速开始

```sh
cp .env.example .env
# 启动依赖前，先在 .env 中设置本地 PostgreSQL 和 Redis 密码。
docker compose up -d postgres redis
dotnet user-secrets set --project src/backend/AccountsLens.Application "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=accounts-lens;Username=postgres;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set --project src/backend/AccountsLens.Application "ConnectionStrings:Redis" "localhost:6379,password=<REDIS_PASSWORD>"
dotnet run --project src/backend/AccountsLens.Application --launch-profile http
```

另开一个终端启动前端：

```sh
cd src/frontend
pnpm install --frozen-lockfile
pnpm dev
```

后端默认监听 `http://localhost:5142`，前端默认监听 `http://localhost:5173`。健康检查为 `/health/live`、`/health/ready`，Development 环境的 API 文档为 `/openapi/v1.json` 和 `/swagger`。完整配置说明见 [docs/configuration.md](docs/configuration.md)。

## 常用命令

```sh
dotnet restore src/backend/AccountsLens.slnx
dotnet build src/backend/AccountsLens.slnx
dotnet test src/backend/AccountsLens.slnx

cd src/frontend
pnpm contracts:check
pnpm format:check
pnpm typecheck
pnpm lint
pnpm test
pnpm build
```

启动时，后端会对配置的数据库执行待处理的迁移。账号凭据库 API 及验收条件见 [账号凭据库规格](specs/features/vault.md)。

## 目录

- `src/backend/AccountsLens.Application`：API、认证、应用服务、持久化和基础设施
- `src/backend/AccountsLens.Contracts`：后端与前端共享的公开契约
- `src/backend/AccountsLens.ContractGenerator`：直接复用后端序列化配置的枚举生成工具
- `src/backend/AccountsLens.Application.Tests`：后端单元、宿主和基础设施测试
- `src/frontend/src/lib`：请求、错误和服务端状态基础设施
- `src/frontend/src/generated`：从 C# 契约枚举生成的 TypeScript 类型
- `specs`：行为规范和验收标准

不要把真实密码写入跟踪文件或日志。账号凭据明文由经二次验证的查看接口返回。部署环境通过环境变量或密钥管理系统提供完整连接字符串。

登录接口默认按客户端 IP 每分钟限制 5 次请求；可通过 `RateLimit:LoginPermitLimit` 和 `RateLimit:LoginWindowSeconds` 调整。超过限制返回 429。部署在反向代理后时，需要让应用正确获得真实客户端 IP，否则代理后的所有客户端会共享同一限额。

前端当前提供基础欢迎页、路由、请求和缓存设施；后端认证端点已实现，前端登录页、身份恢复和受保护路由由具体项目按需接入。Zustand、React Hook Form/Zod、深色主题和 Playwright 是规范中的目标能力，当前尚未安装或实现。

生成和检查契约需要 .NET 10 SDK。运行后端集成测试时，将 `ACCOUNTS_LENS_TEST_POSTGRES` 和 `ACCOUNTS_LENS_TEST_REDIS` 指向独立的测试实例。未设置 `ACCOUNTS_LENS_TEST_POSTGRES` 时，测试会跳过 PostgreSQL 集成用例。
