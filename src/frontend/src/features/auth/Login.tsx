import { useEffect, useEffectEvent, useRef, useState } from 'react'
import { passkeyLogin, usePasskeysEnabled } from '@/lib/api/passkeys'
import { Button, Form, Input } from 'antd'
import { useMutation } from '@tanstack/react-query'
import { Brand, Icon } from '@/components/Brand'
import { Divider, Prompt, TerminalArt } from '@/components/Terminal'
import { QueryError } from '@/components/QueryError'
import { login, type User } from '@/lib/api/auth'

export function Login({ enter }: { enter: (user: User) => void }) {
  const [form] = Form.useForm<{ email: string; password: string }>()
  const enabled = usePasskeysEnabled()
  const active = useRef<AbortController | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const signedIn = useEffectEvent(enter)
  const submit = useMutation({
    mutationFn: () => login(form.getFieldsValue()),
    gcTime: 0,
    meta: { errorPresentation: 'local' },
    onSuccess: enter,
  })
  useEffect(() => () => active.current?.abort(), [])
  useEffect(() => {
    if (!enabled || submit.isPending || !PublicKeyCredential.isConditionalMediationAvailable) return
    let timer: number | undefined
    let controller: AbortController | undefined
    let disposed = false
    async function offer() {
      if (disposed || active.current) return
      const attempt = new AbortController()
      active.current = controller = attempt
      let selected = false
      // Refresh a pending suggestion before its server challenge expires.
      timer = window.setTimeout(() => {
        if (!selected && active.current === attempt) {
          attempt.abort()
          active.current = null
          void offer()
        }
      }, 240000)
      try {
        const user = await passkeyLogin(attempt.signal, true, () => {
          selected = true
          setBusy(true)
        })
        if (!attempt.signal.aborted) signedIn(user)
      } catch (e) {
        if (selected && !attempt.signal.aborted) setError(e)
      } finally {
        if (active.current === attempt) {
          active.current = null
          setBusy(false)
          window.clearTimeout(timer)
        }
      }
    }
    void PublicKeyCredential.isConditionalMediationAvailable()
      .then((ok) => {
        if (ok) return offer()
      })
      .catch(() => undefined)
    return () => {
      disposed = true
      window.clearTimeout(timer)
      controller?.abort()
      if (active.current === controller) active.current = null
    }
  }, [enabled, submit.isPending])
  async function explicit() {
    active.current?.abort()
    const controller = new AbortController()
    active.current = controller
    setBusy(true)
    setError(undefined)
    submit.reset()
    try {
      const user = await passkeyLogin(controller.signal)
      if (!controller.signal.aborted) enter(user)
    } catch (e) {
      if (!controller.signal.aborted) setError(e)
    } finally {
      if (active.current === controller) {
        active.current = null
        setBusy(false)
      }
    }
  }
  return (
    <main className="login">
      <Brand />
      <section className="art">
        <TerminalArt />
        <h2>所有账号，一处管理</h2>
        <p>集中整理不同平台的账号、密码与双重验证。</p>
      </section>
      <section className="form">
        <div>
          <h1>
            <Prompt />
            欢迎回来
          </h1>
          <p>登录你的 Accounts Lens</p>

          <Form
            form={form}
            layout="vertical"
            size="large"
            requiredMark={false}
            disabled={submit.isPending || busy}
            onFinish={() => {
              active.current?.abort()
              active.current = null
              setError(undefined)
              submit.mutate()
            }}
          >
            {enabled && (
              <>
                <Button
                  block
                  loading={busy}
                  icon={<Icon name="lock-keyhole" />}
                  onClick={() => void explicit()}
                >
                  使用通行密钥登录
                </Button>
                <Divider>或使用密码</Divider>
              </>
            )}
            {error != null && <QueryError error={error} />}
            {submit.error && <QueryError error={submit.error} />}
            <Form.Item
              label="邮箱"
              name="email"
              rules={[{ required: true, type: 'email', message: '请输入有效的邮箱地址' }]}
            >
              <Input
                autoComplete={enabled ? 'username webauthn' : 'username'}
                inputMode="email"
                prefix={<Icon name="user" />}
                placeholder="请输入邮箱"
              />
            </Form.Item>
            <Form.Item
              label="密码"
              name="password"
              rules={[{ required: true, message: '请输入密码' }]}
            >
              <Input.Password
                autoComplete="current-password"
                prefix={<Icon name="lock-keyhole" />}
                placeholder="请输入密码"
              />
            </Form.Item>
            <Button block type="primary" htmlType="submit" loading={submit.isPending}>
              <Prompt />
              登录
            </Button>
          </Form>
        </div>
      </section>
    </main>
  )
}
