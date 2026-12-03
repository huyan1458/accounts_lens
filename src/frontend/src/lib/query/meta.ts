import '@tanstack/react-query'

export interface ErrorMeta extends Record<string, unknown> {
  /** Global feedback by default. Local and silent keep the error state but suppress toasts. */
  errorPresentation?: 'global' | 'local' | 'silent'
}

declare module '@tanstack/react-query' {
  interface Register {
    queryMeta: ErrorMeta
    mutationMeta: ErrorMeta
  }
}
