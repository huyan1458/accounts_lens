import { useRef, useState } from 'react'
import {
  Alert,
  Radio,
  AutoComplete,
  Button,
  Form,
  Input,
  InputNumber,
  Modal,
  Select,
  Space,
  Switch,
} from 'antd'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { TotpAlgorithm } from '@/generated/enums.generated'
import { QueryError } from '@/components/QueryError'
import { Prompt } from '@/components/Terminal'
import { AppError } from '@/lib/api/app-error'
import { ErrorCode } from '@/generated/error-codes.generated'
import {
  updateAccount,
  type Account,
  type AccountChanges,
  createAccount,
  type NewAccount,
} from '@/lib/api/accounts'
import { platformName } from '@/features/accounts/platforms'

type Mode = 'keep' | 'replace' | 'remove'
function choices(exists: boolean) {
  return [
    { value: 'keep', label: '保持不变' },
    { value: 'replace', label: exists ? '替换' : '设置' },
    ...(exists ? [{ value: 'remove', label: '移除' }] : []),
  ]
}
export function AccountForm({
  account,
  providers,
  initial,
  close,
  saved,
}: {
  account?: Account
  providers: string[]
  initial?: string
  close: () => void
  saved: () => void
}) {
  const [form] = Form.useForm<NewAccount>()
  const client = useQueryClient()
  const [passwordMode, setPasswordMode] = useState<Mode>('keep')
  const [otpMode, setOtpMode] = useState<Mode>('keep')
  const [confirm, setConfirm] = useState(false)
  const [unchanged, setUnchanged] = useState(false)
  const otp = otpMode === 'replace'
  function changes(account: Account, values: NewAccount): AccountChanges {
    const patch: AccountChanges = { expectedRevision: account.revision }
    if (values.provider !== account.provider) patch.provider = values.provider
    if (values.displayName.trim() !== account.displayName) patch.displayName = values.displayName
    if (values.loginName) patch.loginName = values.loginName
    if (passwordMode !== 'keep')
      patch.password = { value: passwordMode === 'remove' ? null : values.password! }
    if (otpMode !== 'keep') patch.totp = { value: otpMode === 'remove' ? null : values.totp! }
    return patch
  }
  const key = useRef<string | null>(null)
  const submit = useMutation({
    mutationFn: () => {
      const values = form.getFieldsValue()
      if (account)
        return updateAccount(
          account.id,
          changes(account, values),
          (key.current ??= crypto.randomUUID()),
        )
      return createAccount(
        { ...values, password: values.password || undefined, totp: otp ? values.totp : undefined },
        (key.current ??= crypto.randomUUID()),
      )
    },
    gcTime: 0,
    meta: { errorPresentation: 'local' },
    onSuccess: saved,
  })
  const changed = () => {
    setUnchanged(false)
    key.current = null
    submit.reset()
  }
  const conflict =
    submit.error instanceof AppError && submit.error.code === ErrorCode.ConcurrencyConflict
  function finish(values: NewAccount) {
    if (account) {
      const patch = changes(account, values)
      if (Object.keys(patch).length === 1) {
        setUnchanged(true)
        return
      }
      if (patch.loginName || patch.password || patch.totp) {
        setConfirm(true)
        return
      }
    }
    submit.mutate()
  }
  return (
    <>
      <Modal
        open={confirm}
        title="确认修改凭据？"
        okText="确认修改"
        cancelText="取消"
        onCancel={() => setConfirm(false)}
        onOk={() => {
          setConfirm(false)
          submit.mutate()
        }}
      >
        <p>修改将立即生效，旧版本保留在历史记录中。</p>
        {passwordMode === 'remove' && <p>将移除当前密码。</p>}
        {otpMode === 'remove' && <p>将移除当前双重验证配置。</p>}
      </Modal>
      <Modal
        open
        title={account ? '编辑账号' : '添加账号'}
        footer={null}
        onCancel={close}
        closable={!submit.isPending}
        mask={{ closable: !submit.isPending }}
        keyboard={!submit.isPending}
      >
        <Form
          form={form}
          layout="vertical"
          disabled={submit.isPending}
          initialValues={{
            provider: account?.provider ?? initial,
            displayName: account?.displayName,
          }}
          onValuesChange={changed}
          onFinish={finish}
        >
          {conflict ? (
            <Alert
              type="warning"
              title="账号已在其他位置更新，请重新打开编辑。"
              action={
                <Button
                  onClick={() => {
                    void client.invalidateQueries({ queryKey: ['accounts'] })
                    void client.invalidateQueries({ queryKey: ['account', account?.id] })
                    close()
                  }}
                >
                  放弃草稿并刷新
                </Button>
              }
            />
          ) : (
            submit.error && <QueryError error={submit.error} />
          )}
          {unchanged && <Alert type="info" title="尚未修改任何内容" />}
          <Form.Item
            label="账号类型"
            name="provider"
            normalize={(value: string) => value.toLowerCase()}
            rules={[
              {
                required: true,
                pattern: /^[a-z0-9]+(-[a-z0-9]+)*$/,
                max: 48,
                message: '请输入 1 至 48 位小写字母或数字，可用连字符分隔',
              },
            ]}
          >
            <AutoComplete
              placeholder="选择平台或输入自定义代码"
              options={providers.map((value) => ({ value, label: platformName(value) }))}
            />
          </Form.Item>
          <Form.Item
            label="显示名称"
            name="displayName"
            rules={[{ required: true, whitespace: true, message: '请输入显示名称' }]}
          >
            <Input maxLength={120} placeholder="例如个人邮箱" />
          </Form.Item>
          <Form.Item
            label={account ? '新登录名' : '登录名'}
            name="loginName"
            rules={[{ required: !account, whitespace: true, message: '请输入有效的登录名' }]}
          >
            <Input
              maxLength={320}
              autoComplete="off"
              placeholder={account ? '留空保留 ' + account.maskedLoginName : undefined}
            />
          </Form.Item>
          {account && (
            <Form.Item label="账号密码">
              <Radio.Group
                value={passwordMode}
                options={choices(account.hasPassword)}
                onChange={(e) => {
                  changed()
                  setPasswordMode(e.target.value)
                }}
              />
            </Form.Item>
          )}
          {(!account || passwordMode === 'replace') && (
            <Form.Item
              label={account ? '新密码' : '账号密码（选填）'}
              name="password"
              preserve={false}
              rules={[{ required: !!account, message: '请输入新密码' }]}
            >
              <Input.Password maxLength={4096} autoComplete="new-password" />
            </Form.Item>
          )}
          <Form.Item label="配置双重验证">
            {account ? (
              <Radio.Group
                value={otpMode}
                options={choices(account.hasTotp)}
                onChange={(e) => {
                  changed()
                  setOtpMode(e.target.value)
                }}
              />
            ) : (
              <Switch
                aria-label="配置双重验证"
                checked={otp}
                onChange={(v) => {
                  changed()
                  setOtpMode(v ? 'replace' : 'keep')
                }}
              />
            )}
          </Form.Item>
          {otp && (
            <>
              <Form.Item
                label="TOTP 密钥"
                name={['totp', 'secret']}
                preserve={false}
                rules={[
                  {
                    required: true,
                    pattern: /^[A-Za-z2-7]{26,}=*$/,
                    message: '请输入有效的 Base32 密钥，解码后至少 16 字节',
                  },
                ]}
              >
                <Input.Password autoComplete="new-password" maxLength={256} />
              </Form.Item>
              <Space wrap align="start">
                <Form.Item
                  label="算法"
                  name={['totp', 'algorithm']}
                  preserve={false}
                  initialValue={TotpAlgorithm.Sha1}
                >
                  <Select
                    style={{ width: 115 }}
                    options={Object.values(TotpAlgorithm).map((value) => ({
                      value,
                      label: value.toUpperCase().replace('SHA', 'SHA-'),
                    }))}
                  />
                </Form.Item>
                <Form.Item label="位数" name={['totp', 'digits']} preserve={false} initialValue={6}>
                  <Select style={{ width: 80 }} options={[{ value: 6 }, { value: 8 }]} />
                </Form.Item>
                <Form.Item
                  label="周期（秒）"
                  name={['totp', 'periodSeconds']}
                  preserve={false}
                  initialValue={30}
                  rules={[
                    {
                      required: true,
                      type: 'integer',
                      min: 15,
                      max: 120,
                      message: '请输入 15 至 120',
                    },
                  ]}
                >
                  <InputNumber min={15} max={120} />
                </Form.Item>
              </Space>
            </>
          )}
          <Button type="primary" htmlType="submit" loading={submit.isPending}>
            <Prompt />
            保存账号
          </Button>
        </Form>
      </Modal>
    </>
  )
}
