import { apiRequest } from '@/lib/api/request'
import { AppError } from '@/lib/api/app-error'
import type { LoginMethod, UserRole } from '@/generated/enums.generated'

export interface User {
  id: string
  email: string
  displayName: string
  role: UserRole
}

export interface Profile extends User {
  createdAt: string
  recentLogins: { occurredAt: string; method?: LoginMethod; sourceNetwork?: string }[]
}

export interface ActiveSession {
  id: string
  createdAt: string
  expiresAt: string
  isCurrent: boolean
  method?: LoginMethod
  sourceNetwork?: string
  device?: string
  browser?: string
  lastActiveAt?: string
}

export function getProfile(signal: AbortSignal) {
  return apiRequest<Profile>('/api/v1/auth/profile', { signal, cache: 'no-store' })
}

export function listSessions(signal: AbortSignal) {
  return apiRequest<ActiveSession[]>('/api/v1/auth/sessions', { signal, cache: 'no-store' })
}

export function revokeSession(id: string) {
  return apiRequest('/api/v1/auth/sessions/revoke', {
    method: 'POST',
    json: { id },
    response: 'void',
  })
}

export function revokeOtherSessions() {
  return apiRequest('/api/v1/auth/sessions/revoke-others', { method: 'POST', response: 'void' })
}

export async function restore(signal: AbortSignal) {
  try {
    return await apiRequest<User>('/api/v1/auth/me', { signal, auth: 'public', cache: 'no-store' })
  } catch (error) {
    if (error instanceof AppError && error.status === 401) return null
    throw error
  }
}
export function login(json: { email: string; password: string }) {
  return apiRequest<User>('/api/v1/auth/login', { method: 'POST', auth: 'public', json })
}
export function logout() {
  return apiRequest('/api/v1/auth/logout', { method: 'POST', response: 'void' })
}
