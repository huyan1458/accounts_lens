import { spawnSync } from 'node:child_process'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../../..')
const generator = resolve(repositoryRoot, 'src/backend/AccountsLens.ContractGenerator')
const generatedDirectory = resolve(repositoryRoot, 'src/frontend/src/generated')
const result = spawnSync(
  'dotnet',
  ['run', '--project', generator, '--', generatedDirectory, ...process.argv.slice(2)],
  { cwd: repositoryRoot, stdio: 'inherit' },
)

if (result.error) {
  console.error('Contract generation requires the .NET 10 SDK.', result.error.message)
}
process.exitCode = result.status ?? 1
