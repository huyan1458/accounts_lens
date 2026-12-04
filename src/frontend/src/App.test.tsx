// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { mockLayout } from '@/features/browser-test'
import { routes } from '@/router'

const user = { id: 'owner', displayName: '测试用户', email: 'user@example.test' }
const item = {
  id: 'one',
  isStarred: false,
  provider: 'google',
  displayName: '工作邮箱',
  maskedLoginName: 'a***',
  hasTotp: false,
  updatedAt: '2026-12-01',
}
const ok = (data: unknown) => Response.json({ succeed: true, data })
const denied = () =>
  Response.json(
    { succeed: false, code: 'AUTHENTICATION_REQUIRED', message: '未登录' },
    { status: 401 },
  )
const list = (items: unknown[], hasNextPage = false) => ok({ items, hasNextPage })
const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))
const fill = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
const category = (name: RegExp) =>
  within(screen.getByRole('navigation', { name: '账号分类' })).getByRole('link', { name })

function renderApp(path = '/') {
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  render(<RouterProvider router={router} />)
  return router
}

beforeEach(mockLayout)
afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('restores identity and filters custom platforms across API pages in both views', async () => {
  vi.stubGlobal('fetch', async (path: string) => {
    if (path === '/api/v1/auth/me') return ok(user)
    if (path === '/api/v1/accounts?page=1&pageSize=100') return list([item], true)
    if (path === '/api/v1/accounts?page=2&pageSize=100')
      return list([{ ...item, id: 'two', provider: 'my-cloud', displayName: '工作云' }])
    throw Error('Unexpected request')
  })
  const router = renderApp()
  await screen.findByText('工作云', {}, { timeout: 4000 })
  fireEvent.click(category(/my-cloud/))
  expect(router.state.location.pathname).toBe('/accounts/platform/my-cloud')
  expect(category(/my-cloud/).getAttribute('aria-current')).toBe('page')
  fill('搜索账号', '工作')
  fireEvent.click(screen.getByRole('radio', { name: '表格' }))
  expect(within(screen.getByRole('table')).getByText('工作云')).toBeTruthy()
  expect(screen.queryByText('工作邮箱')).toBeNull()
  fill('搜索账号', 'missing')
  click('查看全部账号')
  expect(router.state.location.pathname).toBe('/')
  expect(screen.getByText('工作邮箱')).toBeTruthy()
})

it('opens a platform deep link after login and restores categories through history', async () => {
  vi.stubGlobal('fetch', async (path: string) => {
    if (path.endsWith('/me')) return denied()
    if (path.endsWith('/login')) return ok(user)
    return list([
      { ...item, isStarred: true },
      { ...item, id: 'two', provider: 'my-cloud', displayName: '工作云' },
    ])
  })
  const router = renderApp('/accounts/platform/my-cloud')
  await screen.findByRole('heading', { name: '欢迎回来' })
  expect(screen.queryByRole('navigation')).toBeNull()
  fill('邮箱', user.email)
  fill('密码', 'test')
  click('登录')

  await screen.findByText('工作云')
  expect(screen.queryByText('工作邮箱')).toBeNull()
  expect(category(/my-cloud/).getAttribute('aria-current')).toBe('page')
  fireEvent.click(screen.getByRole('radio', { name: '表格' }))
  fill('搜索账号', '工作云')

  fireEvent.click(category(/星标账号/))
  expect(router.state.location.pathname).toBe('/accounts/starred')
  expect(category(/星标账号/).getAttribute('aria-current')).toBe('page')
  expect(screen.getByRole('heading', { name: '星标账号' })).toBeTruthy()
  expect(within(screen.getByRole('table')).getByText('工作邮箱')).toBeTruthy()
  expect(screen.queryByText('工作云')).toBeNull()

  await act(() => router.navigate(-1))
  expect(category(/my-cloud/).getAttribute('aria-current')).toBe('page')
  expect(screen.getByRole('heading', { name: 'my-cloud' })).toBeTruthy()
  expect(within(screen.getByRole('table')).getByText('工作云')).toBeTruthy()
  expect(screen.queryByText('工作邮箱')).toBeNull()

  await act(() => router.navigate(1))
  expect(category(/星标账号/).getAttribute('aria-current')).toBe('page')
  expect(within(screen.getByRole('table')).getByText('工作邮箱')).toBeTruthy()
})

it('waits for the login TOTP before restoring the account route', async () => {
  const verify = vi
    .fn<(payload: unknown) => Response>()
    .mockImplementationOnce(() =>
      Response.json(
        { succeed: false, code: 'INVALID_TOTP_CODE', message: '验证码错误或已使用' },
        { status: 403 },
      ),
    )
    .mockImplementationOnce(() => ok(user))
  vi.stubGlobal('fetch', async (path: string, options?: RequestInit) => {
    if (path.endsWith('/me')) return denied()
    if (path.endsWith('/login'))
      return Response.json(
        { succeed: true, data: { challengeId: 'pending-login' } },
        { status: 202 },
      )
    if (path.endsWith('/login/totp')) return verify(JSON.parse(String(options?.body)))
    return list([item])
  })
  renderApp()

  async function begin() {
    await screen.findByRole('heading', { name: '欢迎回来' })
    fill('邮箱', user.email)
    fill('密码', 'test')
    click('登录')
    await screen.findByRole('heading', { name: '两步验证' })
  }

  await begin()
  click('返回密码登录')
  await screen.findByRole('heading', { name: '欢迎回来' })
  expect((screen.getByLabelText('密码') as HTMLInputElement).value).toBe('')
  await begin()
  expect(screen.queryByRole('navigation')).toBeNull()
  fill('动态验证码', '123456')
  click('验证并登录')
  await screen.findByText('验证码错误或已使用')
  expect(screen.queryByRole('navigation')).toBeNull()
  fill('动态验证码', '012345')
  click('验证并登录')
  await screen.findByText('工作邮箱')
  expect(verify).toHaveBeenLastCalledWith({ challengeId: 'pending-login', code: '012345' })
})

it('returns to login on each expired session and allows signing in again', async () => {
  let attempts = 0
  vi.stubGlobal('fetch', async (path: string) => {
    if (path.endsWith('/me')) return denied()
    if (path.endsWith('/login')) return ok(user)
    attempts++
    return denied()
  })
  renderApp()
  for (let i = 1; i <= 2; i++) {
    await screen.findByText('欢迎回来')
    fill('邮箱', user.email)
    fill('密码', 'test')
    click('登录')
    await waitFor(() => expect(attempts).toBe(i))
    await screen.findByText('欢迎回来')
    expect(screen.queryByRole('navigation')).toBeNull()
  }
})

it('reuses the creation key after a failed save, reloads the list and signs out', async () => {
  const keys: string[] = []
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (path.endsWith('/logout')) return ok(null)
    if (path === '/api/v1/accounts') {
      expect(JSON.parse(String(init.body))).toEqual({
        provider: 'google',
        displayName: item.displayName,
        loginName: 'sample@example.test',
      })
      keys.push(new Headers(init.headers).get('Idempotency-Key') ?? '')
      if (keys.length === 1) return new Response('', { status: 503 })
      return ok({ id: item.id, revision: 1 })
    }
    return list(keys.length === 2 ? [item] : [])
  })
  renderApp()
  await screen.findByText('还没有账号')
  click('添加账号')
  fill('账号类型', 'google')
  fill('显示名称', item.displayName)
  fill('登录名', 'sample@example.test')
  click('保存账号')
  await waitFor(() => expect(keys).toHaveLength(1))
  await waitFor(() =>
    expect(screen.getByRole('button', { name: '保存账号' }).hasAttribute('disabled')).toBe(false),
  )
  click('保存账号')
  await screen.findByText(item.displayName)
  expect(keys[0]).toBeTruthy()
  expect(keys[1]).toBe(keys[0])
  click('退出登录')
  await screen.findByText('欢迎回来')
  expect(screen.queryByText(item.displayName)).toBeNull()
})

it('imports only owned legacy stars, retries failed imports and persists unstar through PATCH', async () => {
  const key = 'accounts-lens.stars.owner'
  localStorage.setItem(key, JSON.stringify(['one', 'unrelated']))
  const writes: unknown[] = []
  let starred = false
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (init.method === 'PATCH') {
      expect(path).toBe('/api/v1/accounts/one')
      const body = JSON.parse(String(init.body))
      writes.push(body)
      if (writes.length === 1) return new Response('', { status: 503 })
      starred = body.isStarred
      return ok({ id: 'one', revision: body.expectedRevision + 1 })
    }
    return list([{ ...item, isStarred: starred, revision: starred ? 2 : 1 }])
  })
  renderApp()
  await screen.findByText('旧星标未全部同步')
  expect(localStorage.getItem(key)).toContain('one')
  click('重试')
  const button = screen.getByRole('button', { name: '工作邮箱 星标' })
  await waitFor(() => expect(button.getAttribute('aria-pressed')).toBe('true'))
  expect(localStorage.getItem(key)).toBeNull()
  fireEvent.click(button)
  await waitFor(() => expect(button.getAttribute('aria-pressed')).toBe('false'))
  expect(writes).toEqual([
    { expectedRevision: 1, isStarred: true },
    { expectedRevision: 1, isStarred: true },
    { expectedRevision: 2, isStarred: false },
  ])
})

it('groups table row actions in one menu and toggles the star for that account', async () => {
  let account = { ...item, revision: 1 }
  const writes: unknown[] = []
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (path.endsWith('/status')) return ok({ enabled: false })
    if (init.method === 'PATCH') {
      expect(path).toBe('/api/v1/accounts/one')
      const body = JSON.parse(String(init.body))
      writes.push(body)
      account = { ...account, isStarred: body.isStarred, revision: account.revision + 1 }
      return ok({ id: account.id, revision: account.revision })
    }
    return list([account])
  })
  renderApp()
  await screen.findByText(item.displayName)
  fireEvent.click(screen.getByRole('radio', { name: '表格' }))
  const table = within(screen.getByRole('table'))
  const actionColumn = table
    .getAllByRole('columnheader')
    .indexOf(table.getByRole('columnheader', { name: '操作' }))
  const row = table.getByRole('row', { name: /工作邮箱/ })
  const actions = within(row).getAllByRole('cell')[actionColumn]
  const trigger = within(actions).getByRole('button', { name: '工作邮箱 更多操作' })
  expect(within(actions).getAllByRole('button')).toEqual([trigger])
  expect(trigger.getAttribute('aria-expanded')).toBe('false')

  fireEvent.click(trigger)
  expect(trigger.getAttribute('aria-expanded')).toBe('true')
  for (const name of ['查看详情', '编辑账号', '历史版本']) {
    expect(screen.getByRole('menuitem', { name })).toBeTruthy()
  }
  expect(screen.queryByRole('menuitem', { name: '查看验证码' })).toBeNull()
  fireEvent.keyDown(screen.getByRole('menuitem', { name: '查看详情' }), { key: 'Escape' })
  expect(trigger.getAttribute('aria-expanded')).toBe('false')
  expect(document.activeElement).toBe(trigger)

  fireEvent.click(trigger)
  fireEvent.click(screen.getByRole('menuitem', { name: '添加星标' }))
  expect(trigger.getAttribute('aria-expanded')).toBe('false')

  fireEvent.click(trigger)
  fireEvent.click(await screen.findByRole('menuitem', { name: '取消星标' }))
  fireEvent.click(trigger)
  await screen.findByRole('menuitem', { name: '添加星标' })
  expect(writes).toEqual([
    { expectedRevision: 1, isStarred: true },
    { expectedRevision: 2, isStarred: false },
  ])
})

it('confirms credential removal, omits unchanged values and never retries a stale revision', async () => {
  const account = { ...item, revision: 7, hasPassword: true, createdAt: item.updatedAt }
  const writes: unknown[] = []
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (init.method === 'PATCH') {
      writes.push(JSON.parse(String(init.body)))
      return Response.json(
        { succeed: false, code: 'CONCURRENCY_CONFLICT', message: '冲突' },
        { status: 409 },
      )
    }
    if (path.includes('/history')) return ok({ items: [], totalCount: 0, pageSize: 8 })
    if (path.endsWith('/one')) return ok(account)
    return list([account])
  })
  renderApp()
  fireEvent.click(await screen.findByText(item.displayName))
  fireEvent.click(await screen.findByRole('button', { name: '编辑账号' }))
  fill('显示名称', '修改名称')
  fireEvent.click(screen.getByText('移除'))
  click('保存账号')
  await screen.findByText('确认修改凭据？')
  expect(writes).toEqual([])
  click('确认修改')
  await screen.findByText('放弃草稿并刷新')
  expect(writes).toEqual([
    { expectedRevision: 7, displayName: '修改名称', password: { value: null } },
  ])
})

it('protects the current removal marker, unlocks one old version and confirms purge', async () => {
  const old = {
    id: 'old',
    kind: 'password',
    change: 'added',
    revision: 1,
    isCurrent: false,
    changedAt: item.updatedAt,
  }
  const current = { ...old, id: 'latest', change: 'removed', revision: 2, isCurrent: true }
  let unlocked = false,
    deleted = false,
    reads = 0
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (path.endsWith('/unlock')) {
      unlocked = true
      return ok({})
    }
    if (path.endsWith('/old/reveal')) {
      reads++
      return unlocked
        ? ok({ kind: 'password', value: 'fixture-only' })
        : Response.json(
            { succeed: false, code: 'VAULT_LOCKED', message: '请验证' },
            { status: 403 },
          )
    }
    if (init.method === 'DELETE') {
      expect(path).toBe('/api/v1/accounts/one/history/old')
      deleted = true
      return ok({})
    }
    if (path.includes('/history')) {
      const items = deleted || path.includes('currentOnly=true') ? [current] : [current, old]
      return ok({ items, totalCount: items.length, pageSize: 8 })
    }
    if (path.endsWith('/one')) return ok({ ...item, createdAt: item.updatedAt })
    return list([item])
  })
  renderApp()
  fireEvent.click(await screen.findByText(item.displayName))
  await screen.findByText('密码 · 第 2 版')
  expect(screen.queryByText('查看明文')).toBeNull()
  expect(screen.queryByText('清除')).toBeNull()
  fireEvent.click(screen.getByRole('tab', { name: '历史版本' }))
  await screen.findByText('密码 · 第 1 版')
  expect(reads).toBe(0)
  click('查看密码 · 第 1 版')
  await screen.findByLabelText('本站登录密码')
  fill('本站登录密码', 'test')
  click('验证并查看')
  await screen.findByText('fixture-only')
  expect(reads).toBe(2)
  click('立即隐藏')
  expect(screen.queryByText('fixture-only')).toBeNull()
  click('清除密码 · 第 1 版')
  expect(deleted).toBe(false)
  click('确认清除')
  await waitFor(() => expect(screen.queryByText('密码 · 第 1 版')).toBeNull())
  expect(deleted).toBe(true)
})

it('unlocks a saved TOTP in account details, copies leading zeroes and refreshes on expiry', async () => {
  const account = { ...item, hasTotp: true, createdAt: item.updatedAt }
  let requests = 0
  let unlocked = false
  const writeText = vi.fn<(text: string) => Promise<void>>().mockResolvedValue(undefined)
  vi.stubGlobal('navigator', Object.assign(Object.create(navigator), { clipboard: { writeText } }))
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (path.endsWith('/one')) return ok(account)
    if (path.includes('/history')) return ok({ items: [], totalCount: 0, pageSize: 8 })
    if (path.endsWith('/unlock')) {
      expect(JSON.parse(String(init.body))).toEqual({ password: 'site-password' })
      unlocked = true
      return ok({})
    }
    if (path === '/api/v1/accounts/one/totp/code') {
      expect(init.method).toBe('POST')
      expect(init.body).toBeUndefined()
      expect(init.cache).toBe('no-store')
      requests++
      if (!unlocked) {
        return Response.json(
          { succeed: false, code: 'VAULT_LOCKED', message: '请验证' },
          { status: 403 },
        )
      }
      return ok({
        code: requests === 2 ? '001234' : '00234567',
        expiresAt: new Date(Date.now() + (requests === 2 ? 1500 : 30_000)).toISOString(),
      })
    }
    expect(path).toBe('/api/v1/accounts?page=1&pageSize=100')
    return list([account])
  })

  renderApp()
  fireEvent.click(await screen.findByText(account.displayName))
  await screen.findByRole('button', { name: '查看验证码' })
  expect(requests).toBe(0)
  click('查看验证码')
  await screen.findByLabelText('本站登录密码')
  fill('本站登录密码', 'site-password')
  click('验证并生成')
  await screen.findByText('001234')
  expect(screen.getByText(/剩余 \d+ 秒/)).toBeTruthy()
  click('复制验证码')
  expect(writeText).toHaveBeenCalledWith('001234')

  await screen.findByText('00234567', {}, { timeout: 4000 })
  expect(screen.queryByText('001234')).toBeNull()
  expect(requests).toBe(3)
  vi.spyOn(document, 'hidden', 'get').mockReturnValue(true)
  fireEvent(document, new Event('visibilitychange'))
  expect(screen.queryByText('00234567')).toBeNull()
})

it('offers TOTP only for configured accounts and dismisses it when the session expires', async () => {
  const account = { ...item, id: 'two', displayName: '带验证器', hasTotp: true }
  vi.stubGlobal('fetch', async (path: string) => {
    if (path.endsWith('/me')) return ok(user)
    if (path === '/api/v1/accounts/two/totp/code') return denied()
    return list([item, account])
  })

  renderApp()
  await screen.findByText(item.displayName)
  click('工作邮箱 更多操作')
  await screen.findByRole('menuitem', { name: '查看详情' })
  expect(screen.queryByRole('menuitem', { name: '查看验证码' })).toBeNull()
  fireEvent.click(screen.getByRole('heading', { name: '全部账号' }))
  fireEvent.click(screen.getByRole('radio', { name: '表格' }))
  click('带验证器 更多操作')
  fireEvent.click(await screen.findByRole('menuitem', { name: '查看验证码' }))
  await screen.findByText('欢迎回来')
  expect(screen.queryByRole('dialog', { name: '动态验证码' })).toBeNull()
})

function mockPasskeys(get: ReturnType<typeof vi.fn>, create?: ReturnType<typeof vi.fn>) {
  class Credential {
    static parseRequestOptionsFromJSON = (options: unknown) => options
    static parseCreationOptionsFromJSON = (options: unknown) => options
    static isConditionalMediationAvailable = async () => true
    toJSON() {
      return { type: 'public-key' }
    }
  }
  vi.stubGlobal('PublicKeyCredential', Credential)
  const browser = Object.create(navigator)
  Object.defineProperty(browser, 'credentials', { value: { get, create } })
  vi.stubGlobal('navigator', browser)
  return new Credential()
}

it('cancels pending passkey registration when leaving password management', async () => {
  const create = vi.fn(
    ({ signal }: CredentialCreationOptions) =>
      new Promise((_, reject) =>
        signal?.addEventListener('abort', () => reject(signal.reason), { once: true }),
      ),
  )
  mockPasskeys(vi.fn(), create)
  const fetch = vi.fn(async (path: string) => {
    if (path === '/api/v1/auth/me') return ok(user)
    if (path.startsWith('/api/v1/accounts?')) return list([item])
    if (path === '/api/v1/auth/profile') return ok({ ...user, createdAt: item.updatedAt })
    if (path === '/api/v1/auth/passkeys/status') return ok({ enabled: true })
    if (path === '/api/v1/auth/passkeys')
      return ok([{ id: 'one', name: '笔记本', createdAt: item.updatedAt }])
    if (path === '/api/v1/auth/passkeys/register/options')
      return ok({ flowId: 'register', publicKey: {} })
    throw Error('Unexpected request')
  })
  vi.stubGlobal('fetch', fetch)
  renderApp()

  const trigger = await screen.findByRole('button', { name: /个人主页/ })
  expect(screen.queryByRole('button', { name: '通行密钥' })).toBeNull()
  fireEvent.click(trigger)
  const tabs = await screen.findByRole('tablist')
  const dialog = within(tabs.closest('[role="dialog"]')!)
  const passwordTab = dialog.getByRole('tab', { name: '密码管理' })
  fireEvent.click(passwordTab)
  await dialog.findByText('笔记本')
  fireEvent.click(dialog.getByRole('button', { name: '添加通行密钥' }))
  fill('名称', '新通行密钥')
  fill('本站登录密码', 'test')
  click('确认添加')
  await waitFor(() => expect(create).toHaveBeenCalledTimes(1))

  fireEvent.click(dialog.getByRole('tab', { name: '个人资料' }))
  await waitFor(() => expect(create.mock.calls[0][0].signal?.aborted).toBe(true))
  fireEvent.click(passwordTab)
  fireEvent.click(await dialog.findByRole('button', { name: '添加通行密钥' }))
  expect(dialog.getByLabelText<HTMLInputElement>('本站登录密码').value).toBe('')
  expect(fetch).not.toHaveBeenCalledWith('/api/v1/auth/passkeys/register/finish', expect.anything())
})

it('cancels conditional selection for explicit passkey login and restores the account view', async () => {
  const get = vi.fn()
  const credential = mockPasskeys(get)
  get.mockImplementationOnce(() => new Promise(() => {})).mockResolvedValue(credential)
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return denied()
    if (path.endsWith('/status')) return ok({ enabled: true })
    if (path.endsWith('/login/options')) return ok({ flowId: 'flow', publicKey: {} })
    if (path.endsWith('/login/finish')) {
      expect(JSON.parse(String(init.body))).toEqual({
        flowId: 'flow',
        credential: { type: 'public-key' },
      })
      return ok(user)
    }
    return list([item])
  })
  renderApp()
  await waitFor(() => expect(get).toHaveBeenCalledTimes(1))
  expect(screen.getByLabelText('邮箱').getAttribute('autocomplete')).toBe('username webauthn')
  const pending = get.mock.calls[0][0]
  expect(pending.mediation).toBe('conditional')
  click('使用通行密钥登录')
  await screen.findByText(item.displayName)
  expect(pending.signal.aborted).toBe(true)
  expect(get.mock.calls[1][0].mediation).toBe('optional')
})

it('keeps password login available when the passkey chooser is cancelled', async () => {
  mockPasskeys(vi.fn().mockRejectedValue(new DOMException('cancelled', 'NotAllowedError')))
  vi.stubGlobal('fetch', async (path: string) => {
    if (path.endsWith('/me')) return denied()
    if (path.endsWith('/status')) return ok({ enabled: true })
    if (path.endsWith('/login/options')) return ok({ flowId: 'flow', publicKey: {} })
    if (path.endsWith('/auth/login')) return ok(user)
    return list([item])
  })
  renderApp()
  fireEvent.click(await screen.findByText('使用通行密钥登录'))
  await screen.findByText('未完成通行密钥验证，请重试或使用密码')
  fill('邮箱', user.email)
  fill('密码', 'test')
  click('登录')
  await screen.findByText(item.displayName)
})

it('resumes the pending TOTP request after a separate passkey unlock', async () => {
  const get = vi.fn()
  get.mockResolvedValue(mockPasskeys(get))
  const account = { ...item, hasTotp: true, createdAt: item.updatedAt }
  let unlocked = false
  vi.stubGlobal('fetch', async (path: string, init: RequestInit) => {
    if (path.endsWith('/me')) return ok(user)
    if (path.endsWith('/status')) return ok({ enabled: true })
    if (path.endsWith('/one')) return ok(account)
    if (path.includes('/history')) return ok({ items: [], totalCount: 0, pageSize: 8 })
    if (path.endsWith('/unlock/options')) return ok({ flowId: 'unlock', publicKey: {} })
    if (path.endsWith('/unlock/finish')) {
      expect(JSON.parse(String(init.body))).toEqual({
        flowId: 'unlock',
        credential: { type: 'public-key' },
      })
      unlocked = true
      return ok({ expiresAt: new Date(Date.now() + 300000).toISOString() })
    }
    if (path.endsWith('/totp/code'))
      return unlocked
        ? ok({ code: '001234', expiresAt: new Date(Date.now() + 30000).toISOString() })
        : Response.json(
            { succeed: false, code: 'VAULT_LOCKED', message: '请验证' },
            { status: 403 },
          )
    return list([account])
  })
  renderApp()
  fireEvent.click(await screen.findByText(item.displayName))
  fireEvent.click(await screen.findByRole('button', { name: '查看验证码' }))
  fireEvent.click(await screen.findByRole('button', { name: '使用通行密钥解锁' }))
  await screen.findByText('001234')
  expect(get).toHaveBeenCalledTimes(1)
})
