import { apiRequest } from '@/lib/api/request'
import { AppError } from '@/lib/api/app-error'
import type { UserRole } from '@/generated/enums.generated'

export interface User {
  id: string
  email: string
  displayName: string
  role: UserRole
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
