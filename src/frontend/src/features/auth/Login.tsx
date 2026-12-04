import { Button, Form, Input } from 'antd'
import { useMutation } from '@tanstack/react-query'
import { Brand, Icon } from '@/components/Brand'
import { QueryError } from '@/components/QueryError'
import { login, type User } from '@/lib/api/auth'

export function Login({ enter }: { enter: (user: User) => void }) {
  const [form] = Form.useForm<{ email: string; password: string }>()
  const submit = useMutation({
    mutationFn: () => login(form.getFieldsValue()),
    gcTime: 0,
    meta: { errorPresentation: 'local' },
    onSuccess: enter,
  })
  return (
    <main className="login">
      <Brand />
      <section className="art">
        <div className="stack" aria-hidden>
          <i />
          <i />
          <i>
            <Icon name="lock-keyhole" />
          </i>
        </div>
        <h2>所有账号，一处管理</h2>
        <p>集中整理不同平台的账号、密码与双重验证。</p>
      </section>
      <section className="form">
        <div>
          <h1>欢迎回来</h1>
          <p>登录你的 Accounts Lens</p>

          <Form
            form={form}
            layout="vertical"
            size="large"
            requiredMark={false}
            disabled={submit.isPending}
            onFinish={() => submit.mutate()}
          >
            {submit.error && <QueryError error={submit.error} />}
            <Form.Item
              label="邮箱"
              name="email"
              rules={[{ required: true, type: 'email', message: '请输入有效的邮箱地址' }]}
            >
              <Input
                autoComplete="username"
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
              登录
            </Button>
          </Form>
        </div>
      </section>
    </main>
  )
}
