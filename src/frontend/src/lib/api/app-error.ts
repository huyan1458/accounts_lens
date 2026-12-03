export type ErrorKind = 'business' | 'http' | 'network' | 'timeout' | 'protocol'
export type RequestAuth = 'required' | 'public'

export interface ErrorInfo {
  status?: number
  // The backend Contracts enum is not available yet; do not duplicate its members here.
  code?: string
  traceId?: string
  details?: unknown
  auth?: RequestAuth
  cause?: unknown
}

export class AppError extends Error {
  readonly kind: ErrorKind
  readonly status?: number
  readonly code?: string
  readonly traceId?: string
  readonly details?: unknown
  readonly auth: RequestAuth

  constructor(kind: ErrorKind, message: string, info: ErrorInfo = {}) {
    super(message, { cause: info.cause })
    this.name = 'AppError'
    this.kind = kind
    this.status = info.status
    this.code = info.code
    this.traceId = info.traceId
    this.details = info.details
    this.auth = info.auth ?? 'required'
  }
}

export function isAbortError(error: unknown): boolean {
  return error instanceof Error && error.name === 'AbortError'
}

export function getErrorMessage(error: unknown): string {
  return error instanceof AppError ? error.message : '操作失败，请稍后重试'
}

export function getHttpErrorMessage(status: number): string {
  switch (status) {
    case 400:
      return '请求参数不正确，请检查后重试'
    case 401:
      return '请登录后再继续操作'
    case 403:
      return '你没有权限执行此操作'
    case 404:
      return '请求的资源不存在'
    case 408:
      return '请求超时，请稍后重试'
    case 409:
      return '数据已发生变化，请刷新后重试'
    case 429:
      return '操作过于频繁，请稍后重试'
    default:
      return status >= 500 ? '服务暂时不可用，请稍后重试' : '请求失败，请稍后重试'
  }
}
