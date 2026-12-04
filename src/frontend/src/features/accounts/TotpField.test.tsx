// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { Form } from 'antd'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { mockLayout } from '@/features/browser-test'
import { TotpField } from '@/features/accounts/TotpField'
import * as setup from '@/features/accounts/totpSetup'

beforeEach(mockLayout)
afterEach(cleanup)

it('blocks pending imports and ignores a late QR result after manual input', async () => {
  const imported = { ...setup.manualSetup('A'.repeat(32)), digits: 8, periodSeconds: 60 }
  let resolve!: (value: setup.Setup) => void
  const pending = new Promise<setup.Setup>((done) => {
    resolve = done
  })
  vi.spyOn(setup, 'readSetup').mockReturnValueOnce(pending).mockResolvedValueOnce(imported)
  const save = vi.fn()
  render(
    <Form onFinish={save}>
      <TotpField />
      <button>保存</button>
    </Form>,
  )
  const input = screen.getByLabelText('2FA 设置密钥')
  const paste = () =>
    fireEvent.paste(input, {
      clipboardData: { files: [new File([], 'qr.png', { type: 'image/png' })] },
    })
  const submit = () => fireEvent.click(screen.getByText('保存'))
  paste()
  submit()
  await screen.findByText('请等待二维码识别完成')
  expect(save).not.toHaveBeenCalled()
  const manual = 'B'.repeat(32)
  fireEvent.change(input, { target: { value: manual } })
  await act(async () => {
    resolve(imported)
    await pending
  })
  submit()
  await waitFor(() => expect(save).toHaveBeenCalledWith({ totp: setup.manualSetup(manual) }))
  paste()
  await screen.findByText('已识别二维码')
  submit()
  await waitFor(() => expect(save).toHaveBeenLastCalledWith({ totp: imported }))
})

it('replaces the field from a pasted TOTP link and rejects invalid replacements', async () => {
  const save = vi.fn()
  render(
    <Form onFinish={save}>
      <TotpField />
      <button>保存</button>
    </Form>,
  )
  const input = screen.getByLabelText<HTMLInputElement>('2FA 设置密钥')
  const paste = (text: string) =>
    fireEvent.paste(input, {
      clipboardData: { files: [], getData: (type: string) => (type === 'text/plain' ? text : '') },
    })
  const secret = 'A'.repeat(32)
  expect(paste(secret)).toBe(true)
  fireEvent.change(input, { target: { value: 'old' } })
  expect(
    paste(
      '  otpauth://totp/Example%3Atest?issuer=Example&secret=' +
        secret +
        '&algorithm=SHA512&digits=8&period=45\n',
    ),
  ).toBe(false)
  await screen.findByText('已识别设置链接')
  expect(input.value).toBe(secret)
  fireEvent.click(screen.getByText('保存'))
  await waitFor(() =>
    expect(save).toHaveBeenCalledWith({
      totp: { secret, algorithm: 'sha512', digits: 8, periodSeconds: 45 },
    }),
  )
  paste('otpauth://hotp/test?secret=' + secret)
  fireEvent.click(screen.getByText('保存'))
  await screen.findByText(/无法识别此链接/)
  expect(input.value).toBe('')
  expect(save).toHaveBeenCalledTimes(1)
})
