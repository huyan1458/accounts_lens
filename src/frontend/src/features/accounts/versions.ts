import type { CredentialChange, CredentialKind } from '@/generated/enums.generated'
export const kindLabel: Record<CredentialKind, string> = {
  loginName: '登录名',
  password: '密码',
  totp: '双重验证',
  sshKeyPair: 'SSH 密钥对',
}
export const changeLabel: Record<CredentialChange, string> = {
  added: '新增',
  replaced: '替换',
  removed: '移除',
}
