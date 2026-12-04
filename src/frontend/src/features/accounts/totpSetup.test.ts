import { expect, it } from 'vitest'
import { manualSetup, parseSetup, validSecret } from '@/features/accounts/totpSetup'

const secret = 'A'.repeat(32)
const uri = 'otpauth://totp/example?secret=' + secret

it('uses standard defaults and respects supported QR settings', () => {
  expect(parseSetup(uri)).toEqual(manualSetup(secret))
  expect(parseSetup(uri + '&algorithm=SHA256&digits=8&period=60')).toEqual({
    secret,
    algorithm: 'sha256',
    digits: 8,
    periodSeconds: 60,
  })
})

it.each([
  'https://example.test',
  uri.replace('totp/', 'hotp/'),
  uri + '&secret=A',
  uri + '&algorithm=md5',
  uri + '&digits=7',
  uri + '&period=0',
  uri + '&period=121',
  uri.replace(secret, '123456'),
])('rejects unsupported or ambiguous QR content %#', (text) => {
  expect(parseSetup(text)).toBeNull()
})

it('checks the minimum decoded length, padding and unused bits', () => {
  expect(validSecret('a'.repeat(26) + '======')).toBe(true)
  for (const invalid of [
    'A'.repeat(25),
    'A'.repeat(26) + '=',
    'A'.repeat(25) + 'B',
    'A'.repeat(27),
    'A'.repeat(257),
  ])
    expect(validSecret(invalid)).toBe(false)
})
