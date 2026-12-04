import { useEffect, useEffectEvent, useRef, useState } from 'react'
import { App, Button, Spin } from 'antd'

export function TotpCode({
  code,
  expiresAt,
  refresh,
}: {
  code: string
  expiresAt: number
  refresh: () => void
}) {
  const { message } = App.useApp()
  const display = useRef<HTMLPreElement>(null)
  const [seconds, setSeconds] = useState(() => Math.ceil((expiresAt - Date.now()) / 1000))
  const renew = useEffectEvent(refresh)

  useEffect(() => {
    let timer: number
    function tick() {
      const remaining = expiresAt - Date.now()
      if (remaining <= 0) {
        renew()
        return
      }
      setSeconds(Math.ceil(remaining / 1000))
      timer = window.setTimeout(tick, remaining % 1000 || 1000)
    }
    timer = window.setTimeout(tick, 0)
    return () => window.clearTimeout(timer)
  }, [expiresAt])

  async function copy() {
    if (Date.now() >= expiresAt) return

    if (navigator.clipboard?.writeText) {
      try {
        await navigator.clipboard.writeText(code)
        void message.success('已复制验证码')
        return
      } catch {
        // Clipboard access may be unavailable on a local HTTP origin.
      }
    }

    const selection = window.getSelection()
    if (Date.now() >= expiresAt || !display.current || !selection) return
    const range = document.createRange()
    range.selectNodeContents(display.current)
    selection.removeAllRanges()
    selection.addRange(range)
    if (document.execCommand?.('copy')) {
      selection.removeAllRanges()
      void message.success('已复制验证码')
    } else {
      void message.warning('已选中验证码，请手动复制')
    }
  }

  if (seconds <= 0) return <Spin aria-label="正在刷新验证码" />
  return (
    <div>
      <pre className="credential-value totp-code" ref={display}>
        {code}
      </pre>
      <p>剩余 {seconds} 秒</p>
      <Button type="primary" onClick={() => void copy()}>
        复制验证码
      </Button>
    </div>
  )
}
