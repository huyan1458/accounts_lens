import { createBrowserRouter, type RouteObject } from 'react-router'
import App from '@/App.tsx'
import { RouteError } from '@/components/RouteError'

export const routes: RouteObject[] = [
  {
    path: '/',
    Component: App,
    ErrorBoundary: RouteError,
  },
]

export const router = createBrowserRouter(routes)
