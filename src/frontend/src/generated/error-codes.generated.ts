// Generated from public C# enums using ContractJson. Do not edit.

export const ErrorCode = {
  AuthenticationRequired: 'AUTHENTICATION_REQUIRED',
  ConcurrencyConflict: 'CONCURRENCY_CONFLICT',
  DataConflict: 'DATA_CONFLICT',
  IdempotencyKeyInProgress: 'IDEMPOTENCY_KEY_IN_PROGRESS',
  IdempotencyKeyReused: 'IDEMPOTENCY_KEY_REUSED',
  InternalError: 'INTERNAL_ERROR',
  InvalidCredentials: 'INVALID_CREDENTIALS',
  InvalidOrigin: 'INVALID_ORIGIN',
  InvalidRequest: 'INVALID_REQUEST',
  PermissionDenied: 'PERMISSION_DENIED',
  RateLimitExceeded: 'RATE_LIMIT_EXCEEDED',
  ReferenceConflict: 'REFERENCE_CONFLICT',
} as const

export type ErrorCode = (typeof ErrorCode)[keyof typeof ErrorCode]
