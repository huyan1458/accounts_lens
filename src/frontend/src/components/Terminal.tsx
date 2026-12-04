import type { ReactNode } from 'react'

/**
 * Decorative terminal furniture. Every piece is aria-hidden: the surrounding
 * text, not the symbol, always carries the meaning.
 */

/** `$` style prompt that marks the command context of the text next to it. */
export function Prompt({ children = '$' }: { children?: ReactNode }) {
  return (
    <span aria-hidden className="prompt">
      {children}
    </span>
  )
}

/** Block cursor. Blinks lightly, never when the visitor asks for reduced motion. */
export function Cursor({ still = false }: { still?: boolean }) {
  return <span aria-hidden className={still ? 'cursor still' : 'cursor'} />
}

/** ────── ┤label├ ────── : characters instead of drawn rules. */
export function Divider({ children }: { children?: ReactNode }) {
  return (
    <div className="divider">
      <span aria-hidden className="divider-lead">
        ────── ┤
      </span>
      {children !== undefined && <span className="divider-label">{children}</span>}
      <span aria-hidden className="divider-fill">
        ├ {'─'.repeat(96)}
      </span>
    </div>
  )
}

const WIDTH = 40
const rule = '+' + '-'.repeat(WIDTH - 2) + '+'
const row = (text: string) => '|' + (' ' + text).padEnd(WIDTH - 2) + '|'
const banner = [rule, row('ACCOUNTS LENS  //  credential vault'), rule].join('\n')

/** Static session transcript used as the sign-in artwork. */
export function TerminalArt() {
  return (
    <div className="term" aria-hidden>
      <div className="term-bar">
        <span>accounts-lens</span>
        <span className="term-dim">zsh · 80×24</span>
      </div>
      <pre className="term-banner">{banner}</pre>
      <ul className="term-log">
        <li>
          <Prompt />
          vault unlock
          <span className="term-ok">[ok]</span>
        </li>
        <li>
          <Prompt />
          accounts list --totp
          <span className="term-ok">[ok]</span>
        </li>
        <li>
          <Prompt />
          stars sync
          <span className="term-ok">[ok]</span>
        </li>
        <li>
          <Prompt />
          ready
          <Cursor />
        </li>
      </ul>
    </div>
  )
}
