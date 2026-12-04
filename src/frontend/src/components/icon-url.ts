const icons = import.meta.glob<string>('/src/features/accounts/icons/*.svg', {
  eager: true,
  query: '?inline',
  import: 'default',
})
export function iconUrl(name: string) {
  return icons['/src/features/accounts/icons/' + name + '.svg']
}
