import { iconUrl } from '@/components/icon-url'
export function Icon({ name }: { name: string }) {
  return <span aria-hidden className="icon" style={{ maskImage: 'url("' + iconUrl(name) + '")' }} />
}
export function Brand() {
  return (
    <div className="brand">
      <b>
        <Icon name="layers" />
      </b>
      Accounts Lens
    </div>
  )
}
