import { Alert, Button } from 'antd'
import { getErrorMessage } from '@/lib/api/app-error'

interface QueryErrorProps {
  error: unknown
  onRetry?: () => void
  retrying?: boolean
}

/** Use with meta.errorPresentation = 'local' when no usable data is available. */
export function QueryError({ error, onRetry, retrying = false }: QueryErrorProps) {
  return (
    <Alert
      type="error"
      showIcon
      title={getErrorMessage(error)}
      action={
        onRetry ? (
          <Button onClick={onRetry} loading={retrying}>
            重试
          </Button>
        ) : undefined
      }
    />
  )
}
