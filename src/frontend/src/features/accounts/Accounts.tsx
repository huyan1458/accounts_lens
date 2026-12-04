import { useState } from 'react'
import {
  Alert,
  App,
  Button,
  Drawer,
  Dropdown,
  Empty,
  Input,
  Pagination,
  Segmented,
  Select,
  Skeleton,
  Table,
  Tooltip,
} from 'antd'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { iconUrl } from '@/components/icon-url'
import { Brand, Icon } from '@/components/Brand'
import { QueryError } from '@/components/QueryError'
import type { User } from '@/lib/api/auth'
import { listAccounts, type Account } from '@/lib/api/accounts'
import { logos, platformName, presets } from '@/features/accounts/platforms'
import { AccountForm } from '@/features/accounts/AccountForm'
import { useStars } from '@/features/accounts/useStars'
import { AccountDetail } from '@/features/accounts/AccountDetail'

function Logo({ platform }: { platform: string }) {
  const logo = logos.get(platform)
  return logo ? (
    <img className={'logo ' + platformName(platform)} src={iconUrl(logo)} alt="" />
  ) : (
    <span className="logo fallback" aria-hidden>
      {platform[0]?.toUpperCase()}
    </span>
  )
}
function Status({ on }: { on: boolean }) {
  return (
    <span className={'status ' + (on ? 'on' : '')}>
      <Icon name={on ? 'shield-check' : 'shield-off'} />
      {on ? '已启用双重验证' : '未启用双重验证'}
    </span>
  )
}

export function Accounts({
  user,
  exit,
  leaving,
}: {
  user: User
  exit: () => void
  leaving: boolean
}) {
  const client = useQueryClient()
  const { message } = App.useApp()
  const listKey = ['accounts', user.id]
  const list = useQuery({
    queryKey: listKey,
    queryFn: ({ signal }) => listAccounts(signal),
    meta: { errorPresentation: 'local' },
  })
  const rows = list.data ?? []
  const outdated = rows.some((row) => typeof row.isStarred !== 'boolean')
  const { toggle, migration } = useStars(user.id, outdated ? undefined : list.data)
  const [editing, setEditing] = useState<Account | null>(null)
  const [historyOpen, setHistoryOpen] = useState(false)
  function openDetail(id: string, history = false) {
    setHistoryOpen(history)
    setDetail(id)
  }
  const counts = new Map<string, number>(presets.map((p) => [p, 0]))
  let starred = 0
  for (const row of rows) {
    counts.set(row.provider, (counts.get(row.provider) ?? 0) + 1)
    if (row.isStarred) starred++
  }
  const providers = [...counts.keys()]
  const [page, setPage] = useState(1)
  const [scope, setScope] = useState('全部账号')
  const [query, setQuery] = useState('')
  const [view, setView] = useState('卡片')
  const [sort, setSort] = useState('recent')
  const [menu, setMenu] = useState(false)
  const [detail, setDetail] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const term = query.trim().toLowerCase()
  const visible = rows.filter(
    (a) =>
      (scope === '全部账号' || (scope === '星标账号' ? a.isStarred : a.provider === scope)) &&
      [a.displayName, a.provider, a.maskedLoginName].some((v) => v.toLowerCase().includes(term)),
  )
  if (sort === 'name') visible.sort((a, b) => a.displayName.localeCompare(b.displayName, 'zh-CN'))
  const pageSize = 18
  const current = Math.max(1, Math.min(page, Math.ceil(visible.length / pageSize)))
  const shown = visible.slice((current - 1) * pageSize, current * pageSize)
  const choose = (s: string) => {
    setPage(1)
    setScope(s)
    setQuery('')
    setMenu(false)
  }
  const nav = (s: string, icon: React.ReactNode) => (
    <button key={s} aria-pressed={scope === s} onClick={() => choose(s)}>
      {icon}
      <span className="truncate">{platformName(s)}</span>
      <small>{counts.get(s) ?? (s === '全部账号' ? rows.length : starred)}</small>
    </button>
  )
  const side = (
    <>
      <Brand />
      <nav>
        {nav('全部账号', <Icon name="grid-2x2" />)}
        {nav('星标账号', <Icon name="star" />)}
        <h3>账号类型</h3>
        {providers.map((p) => nav(p, <Logo platform={p} />))}
      </nav>
      <footer>
        <b>{user.displayName.slice(0, 1).toUpperCase()}</b>
        <span className="truncate" title={user.email}>
          {user.displayName}
        </span>
        <Tooltip title="退出登录">
          <Button
            type="text"
            aria-label="退出登录"
            icon={<Icon name="log-out" />}
            loading={leaving}
            onClick={exit}
          />
        </Tooltip>
      </footer>
    </>
  )
  const star = (a: Account) => (
    <Button
      type="text"
      aria-label={a.displayName + ' 星标'}
      aria-pressed={a.isStarred}
      className={a.isStarred ? 'gold' : 'muted'}
      icon={a.isStarred ? <span className="filled">★</span> : <Icon name="star" />}
      disabled={outdated || toggle.isPending || migration.isPending}
      loading={toggle.isPending && toggle.variables.id === a.id}
      onClick={() => toggle.mutate(a)}
    />
  )
  const title = (a: Account) => (
    <button className="identity" onClick={() => openDetail(a.id)}>
      <Logo platform={a.provider} />
      <span>
        <strong>{a.displayName}</strong>
        <small>{platformName(a.provider)}</small>
      </span>
    </button>
  )
  const more = (a: Account) => (
    <Dropdown
      trigger={['click']}
      menu={{
        items: [
          { key: 'detail', label: '查看详情', onClick: () => openDetail(a.id) },
          { key: 'edit', label: '编辑账号', onClick: () => setEditing(a) },
          { key: 'history', label: '历史版本', onClick: () => openDetail(a.id, true) },
        ],
      }}
    >
      <Button
        type="text"
        aria-label={a.displayName + ' 更多操作'}
        icon={<Icon name="ellipsis" />}
      />
    </Dropdown>
  )
  return (
    <div className="shell">
      <aside>{side}</aside>
      <Drawer
        placement="left"
        size={260}
        open={menu}
        onClose={() => setMenu(false)}
        styles={{ body: { padding: 0, display: 'flex', flexDirection: 'column' } }}
      >
        {side}
      </Drawer>
      <main className="content">
        <header>
          <Button
            className="mobile"
            aria-label="打开筛选"
            icon={<Icon name="menu" />}
            onClick={() => setMenu(true)}
          />
          <h1 className="truncate">{platformName(scope)}</h1>
          <span className="count">{visible.length}</span>
          <Button type="primary" icon={<Icon name="plus" />} onClick={() => setAdding(true)}>
            添加账号
          </Button>
        </header>
        <div className="tools">
          <Input
            aria-label="搜索账号"
            allowClear
            prefix={<Icon name="search" />}
            placeholder="搜索账号名称、平台或脱敏登录名"
            value={query}
            onChange={(e) => {
              setQuery(e.target.value)
              setPage(1)
            }}
          />
          <Select
            aria-label="排序"
            prefix={<Icon name="arrow-down-wide-narrow" />}
            value={sort}
            onChange={(v) => {
              setSort(v)
              setPage(1)
            }}
            options={[
              { value: 'recent', label: '最近更新' },
              { value: 'name', label: '名称排序' },
            ]}
          />
          <Segmented
            aria-label="显示方式"
            value={view}
            onChange={(v) => setView(String(v))}
            options={['卡片', '表格'].map((v, i) => ({
              value: v,
              label: (
                <span title={v} aria-label={v}>
                  <Icon name={i ? 'table-2' : 'grid-2x2'} />
                  <span className="sr">{v}</span>
                </span>
              ),
            }))}
          />
        </div>
        {outdated && (
          <Alert
            type="warning"
            showIcon
            title="后端尚未更新。请重启新版后端并应用数据库迁移后使用星标和版本管理。"
          />
        )}
        {migration.isError && (
          <Alert
            type="warning"
            title="旧星标未全部同步"
            action={<Button onClick={() => migration.mutate()}>重试</Button>}
          />
        )}
        {list.isError && (
          <QueryError
            error={list.error}
            retrying={list.isFetching}
            onRetry={() => void list.refetch()}
          />
        )}
        {list.isPending ? (
          <Skeleton active />
        ) : !list.data ? null : !rows.length ? (
          <Empty description="还没有账号">
            <Button onClick={() => setAdding(true)}>添加第一个账号</Button>
          </Empty>
        ) : !visible.length ? (
          <Empty description="没有匹配的账号">
            <Button onClick={() => choose('全部账号')}>查看全部账号</Button>
          </Empty>
        ) : view === '卡片' ? (
          <section className="cards">
            {shown.map((a) => (
              <article key={a.id}>
                <div>
                  {title(a)}
                  {star(a)}
                </div>
                <p>
                  <Icon name="user" />
                  {a.maskedLoginName}
                </p>
                <div>
                  <Status on={a.hasTotp} />
                  {more(a)}
                </div>
              </article>
            ))}
          </section>
        ) : (
          <Table
            rowKey="id"
            dataSource={shown}
            pagination={false}
            scroll={{ x: 760 }}
            columns={[
              { title: '账号', render: (_, a) => title(a) },
              { title: '登录名', dataIndex: 'maskedLoginName' },
              { title: '双重验证', render: (_, a) => <Status on={a.hasTotp} /> },
              {
                title: '更新日期',
                render: (_, a) => new Date(a.updatedAt).toLocaleDateString('sv-SE'),
              },
              {
                title: '操作',
                render: (_, a) => (
                  <>
                    {star(a)}
                    {more(a)}
                  </>
                ),
              },
            ]}
          />
        )}
        <Pagination
          hideOnSinglePage
          showSizeChanger={false}
          current={current}
          pageSize={pageSize}
          total={visible.length}
          onChange={setPage}
        />
      </main>

      {detail && (
        <AccountDetail
          id={detail}
          historyOpen={historyOpen}
          edit={(a) => {
            setDetail(null)
            setEditing(a)
          }}
          close={() => setDetail(null)}
        />
      )}
      {editing && (
        <AccountForm
          providers={providers}
          account={editing}
          close={() => setEditing(null)}
          saved={() => {
            setEditing(null)
            void message.success('账号已更新')
            void client.invalidateQueries({ queryKey: ['account', editing.id] })
            void client.invalidateQueries({ queryKey: listKey })
          }}
        />
      )}
      {adding && (
        <AccountForm
          providers={providers}
          initial={counts.has(scope) ? scope : undefined}
          close={() => setAdding(false)}
          saved={() => {
            setAdding(false)
            choose('全部账号')
            setSort('recent')
            void message.success('账号已添加')
            void client.invalidateQueries({ queryKey: listKey })
          }}
        />
      )}
    </div>
  )
}
