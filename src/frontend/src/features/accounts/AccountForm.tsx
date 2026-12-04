import { useId, useRef, useState } from 'react'
import {
  Alert,
  Radio,
  AutoComplete,
  Button,
  Drawer,
  Form,
  Input,
  InputNumber,
  Modal,
  Select,
  Space,
  Switch,
} from 'antd'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { TotpAlgorithm, VaultAccountKind } from '@/generated/enums.generated'
import { QueryError } from '@/components/QueryError'
import { Prompt } from '@/components/Terminal'
import { AppError } from '@/lib/api/app-error'
import { ErrorCode } from '@/generated/error-codes.generated'
import {
  updateAccount,
  type Account,
  type AccountChanges,
  createAccount,
  type SshKeyPair,
  type WebsiteFields,
} from '@/lib/api/accounts'
import { platformName } from '@/features/accounts/platforms'

type Mode = 'keep' | 'replace' | 'remove'
type FormValues = Partial<WebsiteFields> & {
  displayName: string
  note?: string
  sshKey?: SshKeyPair
}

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
  initialKind = VaultAccountKind.Website,
  open = true,
  close,
  afterClose,
  saved,
}: {
  account?: Account
  providers: string[]
  initial?: string
  initialKind?: VaultAccountKind
  open?: boolean
  close: () => void
  afterClose?: () => void
  saved: () => void
}) {
  const [form] = Form.useForm<FormValues>()
  const formId = useId()
  const client = useQueryClient()
  const [kind, setKind] = useState(account?.kind ?? initialKind)
  const [replaceSsh, setReplaceSsh] = useState(false)
  const [passwordMode, setPasswordMode] = useState<Mode>('keep')
  const [otpMode, setOtpMode] = useState<Mode>('keep')
  const [confirm, setConfirm] = useState(false)
  const [unchanged, setUnchanged] = useState(false)
  const otp = otpMode === 'replace'
  const isSsh = kind === VaultAccountKind.SshKey
  function changes(account: Account, values: FormValues): AccountChanges {
    const patch: AccountChanges = { expectedRevision: account.revision }
    if (values.displayName.trim() !== account.displayName) patch.displayName = values.displayName
    const note = values.note ?? ''
    if (note !== (account.note ?? '')) patch.note = note
    if (isSsh) {
      if (replaceSsh) patch.sshKey = values.sshKey
      return patch
    }
    if (values.provider !== account.provider) patch.provider = values.provider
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
      const requestKey = (key.current ??= crypto.randomUUID())
      const note = values.note || undefined
      if (isSsh)
        return createAccount(
          { kind, displayName: values.displayName, note, sshKey: values.sshKey! },
          requestKey,
        )
      return createAccount(
        {
          displayName: values.displayName,
          note,
          provider: values.provider!,
          loginName: values.loginName!,
          password: values.password || undefined,
          totp: otp ? values.totp : undefined,
        },
        requestKey,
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
  function finish(values: FormValues) {
    if (submit.isPending || !open) return
    if (account) {
      const patch = changes(account, values)
      if (Object.keys(patch).length === 1) {
        setUnchanged(true)
        return
      }
      if (patch.loginName || patch.password || patch.totp || patch.sshKey) {
        setConfirm(true)
        return
      }
    }
    submit.mutate()
  }
  const saveButton = (
    <Button
      type="primary"
      htmlType="submit"
      form={formId}
      loading={submit.isPending}
      disabled={!open}
    >
      <Prompt />
      {isSsh ? '保存 SSH 密钥' : '保存账号'}
    </Button>
  )
  const Panel = account ? Modal : Drawer
  const panelProps = account
    ? { onCancel: close, mask: { closable: !submit.isPending } }
    : {
        onClose: close,
        afterOpenChange: (visible: boolean) => {
          if (!visible && !open) afterClose?.()
        },
        mask: { closable: false },
        placement: 'right' as const,
        rootClassName: 'add-account-drawer',
        size: 'var(--add-account-drawer-width)',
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
      <Panel
        {...panelProps}
        open={open}
        title={
          isSsh ? (account ? '编辑 SSH 密钥' : '添加 SSH 密钥') : account ? '编辑账号' : '添加账号'
        }
        footer={
          account ? null : (
            <Space>
              <Button onClick={close} disabled={submit.isPending || !open}>
                取消
              </Button>
              {saveButton}
            </Space>
          )
        }
        closable={!submit.isPending}
        keyboard={!submit.isPending && open}
      >
        <Form
          id={formId}
          form={form}
          layout="vertical"
          disabled={submit.isPending || !open}
          scrollToFirstError={!account && { focus: true }}
          initialValues={{
            provider: account?.provider ?? initial,
            displayName: account?.displayName,
            note: account?.note,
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
          {!account && (
            <Form.Item label="条目类型">
              <Radio.Group
                aria-label="条目类型"
                value={kind}
                options={[
                  { value: VaultAccountKind.Website, label: '网站账号' },
                  { value: VaultAccountKind.SshKey, label: 'SSH 密钥' },
                ]}
                onChange={(event) => {
                  changed()
                  setOtpMode('keep')
                  setKind(event.target.value)
                }}
              />
            </Form.Item>
          )}
          {!isSsh && (
            <Form.Item
              label="账号类型"
              name="provider"
              preserve={false}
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
          )}
          <Form.Item
            label="显示名称"
            name="displayName"
            rules={[{ required: true, whitespace: true, message: '请输入显示名称' }]}
          >
            <Input maxLength={120} placeholder={isSsh ? '例如工作笔记本' : '例如个人邮箱'} />
          </Form.Item>
          {isSsh ? (
            <>
              {account && (
                <Form.Item label="SSH 公私钥">
                  <Radio.Group
                    value={replaceSsh}
                    options={[
                      { value: false, label: '保持不变' },
                      { value: true, label: '替换公私钥' },
                    ]}
                    onChange={(event) => {
                      changed()
                      setReplaceSsh(event.target.value)
                    }}
                  />
                </Form.Item>
              )}
              {(!account || replaceSsh) && (
                <>
                  <Form.Item
                    label="SSH 公钥"
                    name={['sshKey', 'publicKey']}
                    preserve={false}
                    rules={[{ required: true, whitespace: true, message: '请粘贴 SSH 公钥' }]}
                  >
                    <Input.TextArea
                      rows={2}
                      maxLength={8192}
                      spellCheck={false}
                      autoComplete="off"
                    />
                  </Form.Item>
                  <Form.Item
                    label="SSH 私钥"
                    name={['sshKey', 'privateKey']}
                    preserve={false}
                    rules={[{ required: true, whitespace: true, message: '请粘贴完整的 SSH 私钥' }]}
                  >
                    <Input.TextArea
                      rows={5}
                      maxLength={32768}
                      spellCheck={false}
                      autoComplete="off"
                    />
                  </Form.Item>
                </>
              )}
            </>
          ) : (
            <>
              <Form.Item
                label={account ? '新登录名' : '登录名'}
                name="loginName"
                preserve={false}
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
                    <Form.Item
                      label="位数"
                      name={['totp', 'digits']}
                      preserve={false}
                      initialValue={6}
                    >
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
            </>
          )}
          <Form.Item label="备注（选填）" name="note">
            <Input.TextArea rows={3} maxLength={1000} />
          </Form.Item>
          {account && saveButton}
        </Form>
      </Panel>
    </>
  )
}
