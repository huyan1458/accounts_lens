// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { mockLayout } from '@/features/browser-test'
import { routes } from '@/router'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('offers a way home from an unknown address', async () => {
  mockLayout()
  vi.stubGlobal('fetch', async () =>
    Response.json(
      { succeed: false, code: 'AUTHENTICATION_REQUIRED', message: '未登录' },
      { status: 401 },
    ),
  )
  const router = createMemoryRouter(routes, { initialEntries: ['/missing'] })
  render(<RouterProvider router={router} />)
  expect(screen.getByRole('alert').textContent).toContain('找不到该页面')
  fireEvent.click(screen.getByRole('link', { name: '返回首页' }))
  await screen.findByRole('heading', { name: '欢迎回来' })
  expect(router.state.location.pathname).toBe('/')
})

it('offers recovery without displaying the render exception', () => {
  vi.spyOn(console, 'error').mockImplementation(() => {})
  const router = createMemoryRouter([
    {
      ...routes[0],
      Component: () => {
        throw new Error('internal detail')
      },
    },
  ])
  render(<RouterProvider router={router} />)
  expect(screen.getByRole('alert').textContent).toContain('页面加载失败')
  expect(document.body.textContent).not.toContain('internal detail')
  screen.getByRole('button', { name: '重新加载' })
})
