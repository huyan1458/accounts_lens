import { Layout, Space, Tag, Typography } from 'antd'
import '@/App.css'

const { Content, Header } = Layout

function App() {
  return (
    <Layout className="app-shell">
      <Header className="app-header">
        <Typography.Text className="app-brand">Accounts Lens</Typography.Text>
      </Header>
      <Content className="app-content">
        <div className="welcome-card">
          <Typography.Title>项目已初始化</Typography.Title>
          <Space wrap>
            <Tag>.NET 10</Tag>
            <Tag>React 19</Tag>
            <Tag>PostgreSQL</Tag>
            <Tag>Redis</Tag>
          </Space>
        </div>
      </Content>
    </Layout>
  )
}

export default App
