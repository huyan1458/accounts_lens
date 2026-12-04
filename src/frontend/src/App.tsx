import { Suspense, useEffect, useState } from 'react'
import { Skeleton } from 'antd'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Outlet } from 'react-router'
import { AppProviders } from '@/providers/AppProviders'
import { QueryError } from '@/components/QueryError'
import { resetSessionExpiration } from '@/lib/query/client'
import { restore, logout, type User } from '@/lib/api/auth'
import { Login } from '@/features/auth/Login'
import type { AccountsSession } from '@/features/accounts/Accounts'

import '@/App.css'

function Session({
  user,
  change,
}: {
  user: User | null | undefined
  change: (user: User | null) => void
}) {
  const client = useQueryClient()
  const identity = useQuery({
    queryKey: ['identity'],
    queryFn: ({ signal }) => restore(signal),
    enabled: user === undefined,
    staleTime: Infinity,
    meta: { errorPresentation: 'local' },
  })
  useEffect(() => {
    if (user === undefined && identity.data !== undefined) {
      resetSessionExpiration(client)
      change(identity.data)
    }
  }, [client, user, identity.data, change])
  const leave = useMutation({
    mutationFn: logout,
    onSuccess: () => {
      client.clear()
      change(null)
    },
  })
  if (user === undefined)
    return (
      <main className="content">
        {identity.isError ? (
          <QueryError
            error={identity.error}
            onRetry={() => void identity.refetch()}
            retrying={identity.isFetching}
          />
        ) : (
          <Skeleton active />
        )}
      </main>
    )
  if (!user)
    return (
      <Login
        enter={(next) => {
          resetSessionExpiration(client)
          change(next)
        }}
      />
    )
  return (
    <Suspense
      fallback={
        <main className="content">
          <Skeleton active />
        </main>
      }
    >
      <Outlet
        key={user.id}
        context={
          { user, exit: () => leave.mutate(), leaving: leave.isPending } satisfies AccountsSession
        }
      />
    </Suspense>
  )
}
export default function App() {
  const [user, setUser] = useState<User | null>()
  return (
    <AppProviders onSessionExpired={() => setUser(null)}>
      <Session user={user} change={setUser} />
    </AppProviders>
  )
}
