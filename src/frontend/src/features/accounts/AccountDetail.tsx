import { useState } from 'react'
import {
  Alert,
  App,
  Button,
  Descriptions,
  Empty,
  Modal,
  Pagination,
  Skeleton,
  Space,
  Tag,
  Tabs,
} from 'antd'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { QueryError } from '@/components/QueryError'
import { Divider } from '@/components/Terminal'
import { getAccount, history, type Account, type Version } from '@/lib/api/accounts'
import { platformName } from '@/features/accounts/platforms'
import { CredentialDialog, type CredentialAction } from '@/features/accounts/CredentialDialog'
import { kindLabel, changeLabel } from '@/features/accounts/versions'
import { CredentialKind, VaultAccountKind } from '@/generated/enums.generated'

export function AccountDetail({
  id,
  historyOpen,
  edit,
  close,
}: {
  id: string
  historyOpen: boolean
  edit: (a: Account) => void
  close: () => void
}) {
  const [current, setCurrent] = useState(!historyOpen)
  const [page, setPage] = useState(1)
  const [action, setAction] = useState<CredentialAction | null>(null)
  const client = useQueryClient()
  const { message } = App.useApp()
  const query = useQuery({
    queryKey: ['account', id],
    queryFn: ({ signal }) => getAccount(id, signal),
    meta: { errorPresentation: 'local' },
  })
  const versions = useQuery({
    queryKey: ['account', id, 'versions', current, page],
    queryFn: ({ signal }) => history(id, page, current, signal),
    meta: { errorPresentation: 'local' },
  })
  const a = query.data
  const isSsh = a?.kind === VaultAccountKind.SshKey
  const outdated = versions.data?.items.some((v) => typeof v.isCurrent !== 'boolean')
  const data = outdated ? undefined : versions.data
  function purged() {
    setAction(null)
    if (data?.items.length === 1 && page > 1) setPage(page - 1)
    void client.invalidateQueries({ queryKey: ['account', id, 'versions'] })
    void message.success('已清除该历史版本')
  }
  function row(v: Version) {
    const label = kindLabel[v.kind] + ' · 第 ' + v.revision + ' 版'
    const pair = v.kind === CredentialKind.SshKeyPair
    return (
      <div className="version" key={v.id}>
        <div>
          <strong>{label}</strong> {v.isCurrent && <Tag>当前</Tag>}
          <small>
            {changeLabel[v.change]} · {new Date(v.changedAt).toLocaleString('zh-CN')}
          </small>
        </div>
        <div>
          {pair && (
            <Button
              type="link"
              aria-label={'查看公钥 · 第 ' + v.revision + ' 版'}
              onClick={() => setAction({ type: 'public', version: v })}
            >
              查看公钥
            </Button>
          )}
          {v.change !== 'removed' && (
            <Button
              type="link"
              aria-label={pair ? '查看私钥 · 第 ' + v.revision + ' 版' : '查看' + label}
              onClick={() => setAction({ type: 'show', version: v })}
            >
              {pair ? '查看私钥' : '查看明文'}
            </Button>
          )}
          {!v.isCurrent && (
            <Button
              type="link"
              danger
              aria-label={'清除' + label}
              onClick={() => setAction({ type: 'purge', version: v })}
            >
              清除
            </Button>
          )}
        </div>
      </div>
    )
  }
  return (
    <Modal
      open
      title={isSsh ? 'SSH 密钥详情' : '账号详情'}
      width={620}
      footer={null}
      onCancel={close}
    >
      {query.isError && <QueryError error={query.error} onRetry={() => void query.refetch()} />}
      {query.isPending && <Skeleton active />}
      {a && (
        <>
          <Descriptions
            column={1}
            size="small"
            items={[
              { label: '显示名称', children: a.displayName },
              ...(isSsh
                ? [
                    {
                      label: 'SHA256 指纹',
                      children: (
                        <code style={{ overflowWrap: 'anywhere' }}>{a.sshFingerprint}</code>
                      ),
                    },
                  ]
                : [
                    { label: '账号类型', children: a.provider && platformName(a.provider) },
                    { label: '登录名', children: a.maskedLoginName },
                    { label: '密码', children: a.hasPassword ? '已设置' : '未设置' },
                    {
                      label: '双重验证',
                      children: a.hasTotp ? (
                        <Space>
                          已启用
                          <Button
                            type="link"
                            size="small"
                            onClick={() => setAction({ type: 'code' })}
                          >
                            查看验证码
                          </Button>
                        </Space>
                      ) : (
                        '未启用'
                      ),
                    },
                  ]),
              {
                label: '备注',
                children: (
                  <span style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
                    {a.note ?? '未填写'}
                  </span>
                ),
              },
              { label: '创建时间', children: new Date(a.createdAt).toLocaleString('zh-CN') },
              { label: '更新时间', children: new Date(a.updatedAt).toLocaleString('zh-CN') },
            ]}
          />
          <Button className="edit-account" onClick={() => edit(a)}>
            {isSsh ? '编辑 SSH 密钥' : '编辑账号'}
          </Button>
        </>
      )}
      <Divider>凭据版本</Divider>
      <Tabs
        activeKey={current ? 'current' : 'history'}
        onChange={(key) => {
          setCurrent(key === 'current')
          setPage(1)
        }}
        items={[
          { key: 'current', label: '当前凭据' },
          { key: 'history', label: '历史版本' },
        ]}
      />
      {versions.isError && (
        <QueryError error={versions.error} onRetry={() => void versions.refetch()} />
      )}
      {outdated && <Alert type="warning" title="请更新后端后查看凭据版本。" />}
      {versions.isPending && <Skeleton active />}
      {data && (
        <>
          {data.items.length ? (
            data.items.map(row)
          ) : (
            <Empty description="此页没有版本">
              <Button onClick={() => setPage(1)}>返回第一页</Button>
            </Empty>
          )}
          <Pagination
            hideOnSinglePage
            showSizeChanger={false}
            current={page}
            pageSize={data.pageSize}
            total={data.totalCount}
            onChange={setPage}
          />
        </>
      )}
      {action && (
        <CredentialDialog id={id} action={action} close={() => setAction(null)} purged={purged} />
      )}
    </Modal>
  )
}
