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
  InvalidTotpCode: 'INVALID_TOTP_CODE',
  LoginTotpUnavailable: 'LOGIN_TOTP_UNAVAILABLE',
  PermissionDenied: 'PERMISSION_DENIED',
  RateLimitExceeded: 'RATE_LIMIT_EXCEEDED',
  ReferenceConflict: 'REFERENCE_CONFLICT',
  SessionNotFound: 'SESSION_NOT_FOUND',
  SessionRevocationIncomplete: 'SESSION_REVOCATION_INCOMPLETE',
  TotpFlowInvalid: 'TOTP_FLOW_INVALID',
  VaultAccountNotFound: 'VAULT_ACCOUNT_NOT_FOUND',
  VaultCredentialInUse: 'VAULT_CREDENTIAL_IN_USE',
  VaultCredentialNotFound: 'VAULT_CREDENTIAL_NOT_FOUND',
  VaultLocked: 'VAULT_LOCKED',
  VaultUnavailable: 'VAULT_UNAVAILABLE',
  VaultUnlockFailed: 'VAULT_UNLOCK_FAILED',
} as const

export type ErrorCode = (typeof ErrorCode)[keyof typeof ErrorCode]
