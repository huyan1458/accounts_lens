// Generated from public C# enums using ContractJson. Do not edit.

export const CredentialChange = {
  Added: 'added',
  Removed: 'removed',
  Replaced: 'replaced',
} as const

export type CredentialChange = (typeof CredentialChange)[keyof typeof CredentialChange]

export const CredentialKind = {
  LoginName: 'loginName',
  Password: 'password',
  SshKeyPair: 'sshKeyPair',
  Totp: 'totp',
} as const

export type CredentialKind = (typeof CredentialKind)[keyof typeof CredentialKind]

export const LoginMethod = {
  Passkey: 'passkey',
  Password: 'password',
} as const

export type LoginMethod = (typeof LoginMethod)[keyof typeof LoginMethod]

export const TotpAlgorithm = {
  Sha1: 'sha1',
  Sha256: 'sha256',
  Sha512: 'sha512',
} as const

export type TotpAlgorithm = (typeof TotpAlgorithm)[keyof typeof TotpAlgorithm]

export const UserRole = {
  PlatformAdmin: 'platformAdmin',
  SystemMaintenance: 'systemMaintenance',
} as const

export type UserRole = (typeof UserRole)[keyof typeof UserRole]

export const VaultAccountKind = {
  SshKey: 'sshKey',
  Website: 'website',
} as const

export type VaultAccountKind = (typeof VaultAccountKind)[keyof typeof VaultAccountKind]
