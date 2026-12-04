import { Form, Input } from 'antd'

export function TotpCodeField({ autoFocus = false }: { autoFocus?: boolean }) {
  return (
    <Form.Item
      name="code"
      label="动态验证码"
      rules={[{ required: true, pattern: /^[0-9]{6}$/, message: '请输入六位动态验证码' }]}
    >
      <Input autoFocus={autoFocus} autoComplete="one-time-code" inputMode="numeric" maxLength={6} />
    </Form.Item>
  )
}
