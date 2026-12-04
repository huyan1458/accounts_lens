import { useEffect, useRef } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { updateAccount, type Account } from '@/lib/api/accounts'

function legacyIds(key: string): string[] {
  try {
    const ids: unknown = JSON.parse(localStorage.getItem(key) ?? '[]')
    return Array.isArray(ids) ? ids.filter((id) => typeof id === 'string') : []
  } catch {
    return []
  }
}

export function useStars(userId: string, rows: Account[] | undefined) {
  const client = useQueryClient()
  const storageKey = 'accounts-lens.stars.' + userId
  const started = useRef(false)
  const refresh = () => client.invalidateQueries({ queryKey: ['accounts', userId] })
  const save = async (a: Account, isStarred: boolean) => {
    await updateAccount(a.id, { expectedRevision: a.revision, isStarred }, crypto.randomUUID())
    await client.invalidateQueries({ queryKey: ['account', a.id] })
  }
  const toggle = useMutation({
    mutationFn: (a: Account) => save(a, !a.isStarred),
    onSettled: refresh,
  })
  const migration = useMutation({
    meta: { errorPresentation: 'local' },
    mutationFn: async () => {
      const pending = new Set(legacyIds(storageKey))
      if (!pending.size) return
      for (const row of rows ?? []) {
        if (!pending.has(row.id)) continue
        if (!row.isStarred) await save(row, true)
        pending.delete(row.id)
        localStorage.setItem(storageKey, JSON.stringify([...pending]))
      }
      localStorage.removeItem(storageKey)
    },
    onSettled: refresh,
  })
  const migrate = migration.mutate
  useEffect(() => {
    if (!rows || started.current) return
    started.current = true
    if (legacyIds(storageKey).length) migrate()
  }, [rows, storageKey, migrate])
  return { toggle, migration }
}
