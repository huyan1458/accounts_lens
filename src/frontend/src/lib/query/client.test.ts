import { MutationObserver, QueryObserver } from '@tanstack/react-query'
import type { QueryClient } from '@tanstack/react-query'
import { afterEach, describe, expect, it } from 'vitest'
import { AppError } from '@/lib/api/app-error'
import { createQueryClient, resetSessionExpiration } from '@/lib/query/client'

const clients: QueryClient[] = []

function setup() {
  const messages: string[] = []
  let expired = 0
  const client = createQueryClient({
    notifyError: (message) => messages.push(message),
    onSessionExpired: () => {
      expired++
    },
  })
  client.setDefaultOptions({
    ...client.getDefaultOptions(),
    queries: { ...client.getDefaultOptions().queries, retryDelay: 0 },
  })
  clients.push(client)
  return { client, messages, getExpired: () => expired }
}

function deferred<T>() {
  let resolve!: (value: T) => void
  let reject!: (error: unknown) => void
  const promise = new Promise<T>((res, rej) => {
    resolve = res
    reject = rej
  })
  return { promise, resolve, reject }
}

afterEach(() => clients.splice(0).forEach((client) => client.clear()))

describe('query error policies', () => {
  it('limits transient read failures to two retries and notifies only after exhaustion', async () => {
    const { client, messages } = setup()
    let attempts = 0
    await client
      .fetchQuery({
        queryKey: ['network'],
        queryFn: async () => {
          attempts++
          throw new AppError('network', '网络连接失败')
        },
      })
      .catch(() => {})
    expect(attempts).toBe(3)
    expect(messages).toEqual(['网络连接失败'])
  })

  it.each([
    new AppError('business', '名称重复', { status: 409 }),
    new AppError('business', '权限不足', { status: 403 }),
    new AppError('http', '操作频繁', { status: 429 }),
    new AppError('http', '内部错误', { status: 500 }),
    new AppError('protocol', '响应错误'),
    new Error('programming error'),
  ])('does not retry deterministic failures: $kind $status', async (error) => {
    const { client } = setup()
    let attempts = 0
    await client
      .fetchQuery({
        queryKey: ['failure'],
        queryFn: async () => {
          attempts++
          throw error
        },
      })
      .catch(() => {})
    expect(attempts).toBe(1)
  })

  it.each([
    new AppError('timeout', '超时'),
    new AppError('http', '超时', { status: 408 }),
    new AppError('http', '网关异常', { status: 502 }),
    new AppError('http', '暂时不可用', { status: 503 }),
    new AppError('http', '网关超时', { status: 504 }),
  ])('recovers from a transient failure: $kind $status', async (error) => {
    const { client, messages } = setup()
    let attempts = 0
    const result = await client.fetchQuery({
      queryKey: ['recover'],
      queryFn: async () => {
        if (++attempts === 1) throw error
        return { id: 1 }
      },
    })
    expect(result).toEqual({ id: 1 })
    expect(attempts).toBe(2)
    expect(messages).toEqual([])
  })

  it.each(['local', 'silent'] as const)(
    'allows %s queries to own feedback',
    async (presentation) => {
      const { client, messages } = setup()
      await client
        .fetchQuery({
          queryKey: ['local'],
          meta: { errorPresentation: presentation },
          queryFn: async () => {
            throw new AppError('business', '名称重复')
          },
        })
        .catch(() => {})
      expect(messages).toEqual([])
      expect(client.getQueryState(['local'])?.error).toMatchObject({ kind: 'business' })
    },
  )

  it('notifies once when multiple observers share a failed request', async () => {
    const { client, messages } = setup()
    const request = deferred<never>()
    const options = { queryKey: ['shared'], queryFn: () => request.promise }
    const first = new QueryObserver(client, options)
    const second = new QueryObserver(client, options)
    const unsubscribeFirst = first.subscribe(() => {})
    const unsubscribeSecond = second.subscribe(() => {})
    const pending = client.fetchQuery(options).catch(() => {})
    request.reject(new AppError('business', '资源被占用'))
    await pending
    expect(messages).toEqual(['资源被占用'])
    unsubscribeFirst()
    unsubscribeSecond()
  })

  it('preserves cached data after a failed background refresh', async () => {
    const { client, messages } = setup()
    client.setQueryData(['list'], [{ id: 1 }])
    await client
      .fetchQuery({
        queryKey: ['list'],
        queryFn: async () => {
          throw new AppError('http', '服务异常', { status: 500 })
        },
      })
      .catch(() => {})
    expect(client.getQueryData(['list'])).toEqual([{ id: 1 }])
    expect(messages).toHaveLength(1)
  })

  it('cancels reads silently through the query signal', async () => {
    const { client, messages } = setup()
    const pending = client
      .fetchQuery({
        queryKey: ['cancel'],
        queryFn: ({ signal }) =>
          new Promise<never>((_resolve, reject) => {
            signal.addEventListener('abort', () =>
              reject(new DOMException('cancelled', 'AbortError')),
            )
          }),
      })
      .catch(() => {})
    await client.cancelQueries({ queryKey: ['cancel'] })
    await pending
    expect(messages).toEqual([])
  })
})

describe('mutation error policies', () => {
  it('does not repeat a failed write even for network errors', async () => {
    const { client, messages } = setup()
    let attempts = 0
    const mutation = new MutationObserver(client, {
      mutationFn: async () => {
        attempts++
        throw new AppError('network', '网络异常')
      },
    })
    await mutation.mutate().catch(() => {})
    expect(attempts).toBe(1)
    expect(messages).toEqual(['网络异常'])
  })

  it('lets a local mutation handle the business code without a second global message', async () => {
    const { client, messages } = setup()
    let handledCode: string | undefined
    const mutation = new MutationObserver(client, {
      meta: { errorPresentation: 'local' },
      mutationFn: async () => {
        throw new AppError('business', '名称重复', { code: 'USER_CONFLICT' })
      },
      onError: (error) => {
        if (error instanceof AppError) handledCode = error.code
      },
    })
    await mutation.mutate().catch(() => {})
    expect(handledCode).toBe('USER_CONFLICT')
    expect(messages).toEqual([])
  })

  it('does not notify when a write is explicitly aborted', async () => {
    const { client, messages } = setup()
    const mutation = new MutationObserver(client, {
      mutationFn: async () => {
        throw new DOMException('cancelled', 'AbortError')
      },
    })
    await mutation.mutate().catch(() => {})
    expect(messages).toEqual([])
  })
})

describe('session expiration', () => {
  it('clears both caches and invokes the callback for a protected 401 even with local presentation', async () => {
    const { client, getExpired, messages } = setup()
    client.setQueryData(['cached'], { id: 1 })
    await new MutationObserver(client, { mutationFn: async () => 1 }).mutate()
    await client
      .fetchQuery({
        queryKey: ['protected'],
        meta: { errorPresentation: 'local' },
        queryFn: async () => {
          throw new AppError('http', 'unauthorized', { status: 401 })
        },
      })
      .catch(() => {})
    expect(client.getQueryCache().getAll()).toHaveLength(0)
    expect(client.getMutationCache().getAll()).toHaveLength(0)
    expect(getExpired()).toBe(1)
    expect(messages).toEqual(['登录状态已失效，请重新登录'])
  })

  it.each([
    new AppError('business', '登录失败', { status: 401, auth: 'public' }),
    new AppError('business', '没有权限', { status: 403 }),
    new AppError('network', '网络异常'),
  ])('retains the active session for $auth $kind $status', async (error) => {
    const { client, getExpired } = setup()
    client.setQueryData(['cached'], { id: 1 })
    await new MutationObserver(client, {
      mutationFn: async () => {
        throw error
      },
    })
      .mutate()
      .catch(() => {})
    expect(client.getQueryData(['cached'])).toEqual({ id: 1 })
    expect(getExpired()).toBe(0)
  })

  it('ignores stale concurrent mutations after clearing the expired session', async () => {
    const { client, getExpired, messages } = setup()
    const first = deferred<never>()
    const second = deferred<never>()
    const firstMutation = new MutationObserver(client, { mutationFn: () => first.promise })
    const secondMutation = new MutationObserver(client, { mutationFn: () => second.promise })
    const firstResult = firstMutation.mutate().catch(() => {})
    const secondResult = secondMutation.mutate().catch(() => {})
    first.reject(new AppError('http', 'unauthorized', { status: 401 }))
    await firstResult
    client.setQueryData(['new-session'], { id: 2 })
    second.reject(new AppError('http', 'unauthorized', { status: 401 }))
    await secondResult
    expect(getExpired()).toBe(1)
    expect(messages).toHaveLength(1)
    expect(client.getQueryData(['new-session'])).toEqual({ id: 2 })
  })

  it('handles expiration again after another session starts', async () => {
    const { client, getExpired } = setup()
    for (const key of ['session-1', 'session-2']) {
      if (key === 'session-2') resetSessionExpiration(client)
      await client
        .fetchQuery({
          queryKey: [key],
          queryFn: async () => {
            throw new AppError('http', 'unauthorized', { status: 401 })
          },
        })
        .catch(() => {})
    }
    expect(getExpired()).toBe(2)
  })
})
