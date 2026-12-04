import { useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import { QueryClientProvider } from '@tanstack/react-query'
import { App as AntdApp, ConfigProvider } from 'antd'
import zhCN from 'antd/locale/zh_CN'
import { createQueryClient } from '@/lib/query/client'
import type { QueryErrorHandlers } from '@/lib/query/client'

interface AppProvidersProps {
  children: ReactNode
  onSessionExpired?: QueryErrorHandlers['onSessionExpired']
}

function QueryProvider({ children, onSessionExpired }: AppProvidersProps) {
  const { message } = AntdApp.useApp()
  const [runtime] = useState(() => {
    const handlers: QueryErrorHandlers = {
      notifyError: (content) => {
        void message.error(content)
      },
      onSessionExpired,
    }
    return {
      client: createQueryClient(handlers),
      setSessionHandler: (handler: AppProvidersProps['onSessionExpired']) => {
        handlers.onSessionExpired = handler
      },
    }
  })
  useEffect(() => {
    runtime.setSessionHandler(onSessionExpired)
  }, [runtime, onSessionExpired])

  return <QueryClientProvider client={runtime.client}>{children}</QueryClientProvider>
}

export function AppProviders({ children, onSessionExpired }: AppProvidersProps) {
  return (
    <ConfigProvider
      locale={zhCN}
      button={{ autoInsertSpace: false }}
      theme={{
        token: {
          colorPrimary: '#6554e8',
          borderRadius: 9,
          controlHeight: 38,
          fontFamily: 'inherit',
          colorText: '#222536',
          colorBorder: '#dfe1e9',
        },
        components: {
          Button: { primaryShadow: 'none' },
          Segmented: { itemSelectedColor: '#614dde' },
        },
      }}
    >
      <AntdApp component={false}>
        <QueryProvider onSessionExpired={onSessionExpired}>{children}</QueryProvider>
      </AntdApp>
    </ConfigProvider>
  )
}
