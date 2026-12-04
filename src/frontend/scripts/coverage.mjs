import { readFileSync } from 'node:fs'
import { relative, sep } from 'node:path'

const report = JSON.parse(readFileSync('coverage/coverage-summary.json', 'utf8'))
const groups = {
  logic: { target: 80, covered: 0, total: 0 },
  hooks: { target: 70, covered: 0, total: 0 },
}
for (const [file, entry] of Object.entries(report)) {
  if (file === 'total') continue
  const path = relative('src', file).split(sep).join('/')
  const group = /(^|\/)(hooks\/|use[A-Z][^/]*\.tsx?$)/.test(path)
    ? groups.hooks
    : /(^|\/)(lib|utils|services|stores|domain|api)\//.test(path)
      ? groups.logic
      : undefined
  if (!group) continue
  group.covered += entry.lines.covered
  group.total += entry.lines.total
}
for (const [name, { target, covered, total }] of Object.entries(groups)) {
  if (!total) {
    console.log(name, 'N/A (no executable lines)')
    continue
  }
  const percent = (100 * covered) / total
  console.log(name, covered + '/' + total, percent.toFixed(2) + '%', 'target >= ' + target + '%')
  if (percent < target) process.exitCode = 1
}
