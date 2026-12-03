# 认证方案

## 一、浏览器 Cookie Session

浏览器端仅使用 Cookie Session，规则见 `../backend/api-design.md`「认证与会话」：

- 登录成功后由后端设置 HttpOnly、Secure、SameSite Cookie，响应只返回当前身份信息。
- 启动后通过 Cookie 请求 `/api/v1/auth/me` 恢复内存身份。
- 登出调用后端登出接口使服务端会话失效，并清除内存身份与本地缓存。
- Cookie 原文不进入 JavaScript 可读存储、API 响应、URL 或日志。

## 二、会话失效

- 已登录页面的受保护请求返回 401 时，清除内存身份与 Query/Mutation 缓存并返回登录页；普通 403、公开登录失败和网络错误沿用各自错误展示，不据此清除身份。

## 三、安全防护

**XSS 防护**：

- 所有用户输入经过 HTML 转义（React 默认行为）
- 禁止使用 `dangerouslySetInnerHTML`，除非内容经过 DOMPurify 清洗
- CSP（Content Security Policy）头限制脚本来源

**CSRF 防护**：

- Cookie Session 的状态变更请求由后端校验可信 Origin 或等效 CSRF 防护，Cookie 使用 HttpOnly、Secure 和 SameSite 属性
- 敏感操作（删除重要资源、修改密码）需要二次确认
- 自定义请求头或 JSON 请求体不能替代后端的 CSRF 校验
