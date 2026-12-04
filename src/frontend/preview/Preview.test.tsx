// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { Preview } from './Preview'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})
it('keeps the platform and search when switching views and can reset empty results', async () => {
  vi.stubGlobal(
    'ResizeObserver',
    class {
      observe = vi.fn()
      unobserve = vi.fn()
      disconnect = vi.fn()
    },
  )
  vi.stubGlobal('matchMedia', () => ({
    matches: false,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }))
  render(<Preview />)
  fireEvent.click(screen.getByRole('button', { name: '登录' }))
  const nav = await screen.findByRole('navigation')
  fireEvent.click(within(nav).getByRole('button', { name: /Google/ }))
  expect(screen.getAllByRole('article')).toHaveLength(2)
  const search = screen.getByLabelText('搜索账号')
  fireEvent.change(search, { target: { value: '工作' } })
  fireEvent.click(screen.getByRole('radio', { name: '表格' }))
  expect(within(screen.getByRole('table')).getByText('工作邮箱')).toBeTruthy()
  expect(screen.queryByText('工作账号')).toBeNull()
  expect(screen.queryByText('个人邮箱')).toBeNull()
  fireEvent.change(search, { target: { value: 'no-match' } })
  fireEvent.click(screen.getByRole('button', { name: '查看全部账号' }))
  expect(screen.getByText('个人邮箱')).toBeTruthy()
})
