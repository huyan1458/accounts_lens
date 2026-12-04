import { Button, Result } from 'antd'
import { isRouteErrorResponse, Link, useRouteError } from 'react-router'

export function RouteError() {
  const error = useRouteError()
  const missing = isRouteErrorResponse(error) && error.status === 404
  return (
    <main role="alert">
      <Result
        status={missing ? '404' : 'error'}
        title={missing ? '找不到该页面' : '页面加载失败'}
        subTitle={missing ? '请检查地址，或返回首页。' : '请重新加载页面，或返回首页。'}
        extra={[
          <Link key="home" to="/">
            返回首页
          </Link>,
          !missing && (
            <Button key="reload" type="primary" onClick={() => window.location.reload()}>
              重新加载
            </Button>
          ),
        ]}
      />
    </main>
  )
}
