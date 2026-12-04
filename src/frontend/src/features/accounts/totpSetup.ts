import { TotpAlgorithm } from '@/generated/enums.generated'
import type { WebsiteFields } from '@/lib/api/accounts'

export type Setup = NonNullable<WebsiteFields['totp']>

export function manualSetup(secret: string): Setup {
  return {
    secret: secret.replace(/\s/g, ''),
    algorithm: TotpAlgorithm.Sha1,
    digits: 6,
    periodSeconds: 30,
  }
}

export function validSecret(secret: string) {
  if (secret.length > 256 || !/^[A-Za-z2-7]{26,}=*$/.test(secret)) return false
  const raw = secret.replace(/=+$/, '')
  if (raw.length !== secret.length && secret.length % 8 !== 0) return false
  // A complete Base32 encoding has fewer than five unused bits, all zero.
  const unused = (raw.length * 5) % 8
  const last = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(raw.slice(-1).toUpperCase())
  return unused < 5 && last % (1 << unused) === 0 && secret.length - raw.length < 8
}

export function parseSetup(text: string): Setup | null {
  if (!URL.canParse(text)) return null
  const url = new URL(text)
  if (url.protocol !== 'otpauth:' || url.host.toLowerCase() !== 'totp') return null
  const params = url.searchParams
  if (['secret', 'algorithm', 'digits', 'period'].some((key) => params.getAll(key).length > 1))
    return null
  const setup = manualSetup(params.get('secret') ?? '')
  const algorithm = (params.get('algorithm') ?? setup.algorithm)
    .toLowerCase()
    .replace(/^sha-/, 'sha')
  const supported = Object.values(TotpAlgorithm).find((value) => value === algorithm)
  const digits = params.get('digits') ?? String(setup.digits)
  const period = params.get('period') ?? String(setup.periodSeconds)
  if (
    !validSecret(setup.secret) ||
    !supported ||
    !/^(6|8)$/.test(digits) ||
    !/^\d+$/.test(period) ||
    Number(period) < 15 ||
    Number(period) > 120
  )
    return null
  return {
    secret: setup.secret,
    algorithm: supported,
    digits: Number(digits),
    periodSeconds: Number(period),
  }
}

export async function readSetup(file: File) {
  const { default: decode } = await import('jsqr')
  const bitmap = await createImageBitmap(file)
  try {
    const canvas = document.createElement('canvas')
    const scale = Math.min(1, 2048 / Math.max(bitmap.width, bitmap.height))
    const width = (canvas.width = Math.round(bitmap.width * scale))
    const height = (canvas.height = Math.round(bitmap.height * scale))
    const ctx = canvas.getContext('2d')
    if (!ctx) return null
    ctx.fillStyle = '#fff'
    ctx.fillRect(0, 0, width, height)
    ctx.drawImage(bitmap, 0, 0, width, height)
    const qr = decode(ctx.getImageData(0, 0, width, height).data, width, height)
    return qr && parseSetup(qr.data)
  } finally {
    bitmap.close()
  }
}
