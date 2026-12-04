import { spawnSync } from 'node:child_process'
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { expect, it } from 'vitest'

function check(files) {
  const cwd = mkdtempSync(join(tmpdir(), 'coverage-test-'))
  try {
    const report = Object.fromEntries(
      files.map(([file, covered, total]) => [
        join(cwd, 'src', file),
        { lines: { covered, total } },
      ]),
    )
    mkdirSync(join(cwd, 'coverage'))
    writeFileSync(join(cwd, 'coverage/coverage-summary.json'), JSON.stringify(report))
    return spawnSync(
      process.execPath,
      [fileURLToPath(new URL('./coverage.mjs', import.meta.url))],
      {
        cwd,
        encoding: 'utf8',
      },
    )
  } finally {
    rmSync(cwd, { recursive: true, force: true })
  }
}

it.each([
  [80, 70, 0],
  [79, 70, 1],
  [80, 69, 1],
])('checks weighted line totals for logic %i and hooks %i', (logic, hooks, status) => {
  const result = check([
    ['lib/request.ts', logic, 99],
    ['features/orders/utils/format.ts', 0, 1],
    ['lib/useOrders.ts', hooks, 90],
    ['hooks/helpers.ts', 0, 10],
    ['components/Page.tsx', 0, 100],
  ])
  expect(result.stdout).toContain('logic ' + logic + '/100')
  expect(result.stdout).toContain('hooks ' + hooks + '/100')
  expect(result.status).toBe(status)
})

it('reports groups without executable lines as not applicable', () => {
  const result = check([['lib/types.ts', 0, 0]])
  expect(result.status).toBe(0)
  expect(result.stdout).toContain('logic N/A')
  expect(result.stdout).toContain('hooks N/A')
})
