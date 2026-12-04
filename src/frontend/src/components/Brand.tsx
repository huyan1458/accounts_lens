import { iconUrl } from '@/components/icon-url'
import { Cursor, Prompt } from '@/components/Terminal'

export function Icon({ name }: { name: string }) {
  return <span aria-hidden className="icon" style={{ maskImage: 'url("' + iconUrl(name) + '")' }} />
}
export function Brand() {
  return (
    <div className="brand">
      <b>
        <Icon name="layers" />
      </b>
      <span className="brand-name">
        <Prompt />
        accounts-lens
        <Cursor still />
      </span>
    </div>
  )
}
