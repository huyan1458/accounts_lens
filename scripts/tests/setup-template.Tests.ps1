$ErrorActionPreference = 'Stop'
$templateRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('template-rename-' + [Guid]::NewGuid().ToString('N'))
$utf8 = [System.Text.UTF8Encoding]::new($false)

try {
    $app = Join-Path $fixtureRoot 'src/backend/Project.Application'
    [System.IO.Directory]::CreateDirectory($app) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $fixtureRoot 'scripts')) | Out-Null
    Copy-Item -LiteralPath (Join-Path $templateRoot 'scripts/setup-template.ps1') -Destination (Join-Path $fixtureRoot 'scripts/setup-template.ps1')
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/backend/Project.slnx'), '<Solution><Project Path="Project.Application/Project.Application.csproj" /></Solution>', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $app 'Project.Application.csproj'), '<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><UserSecretsId>$(MSBuildProjectName)</UserSecretsId></PropertyGroup></Project>', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $app 'Program.cs'), 'using Project.Application; namespace Project.Application; // project.session project_test_ project: project-.jsonl', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'README.md'), 'Project Template; dotnet run --project src/backend/Project.Application; PROJECT_TEST_POSTGRES; PROJECT_TEST_REDIS', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot '.env.example'), "POSTGRES_DB=project`n", $utf8)
    [System.IO.Directory]::CreateDirectory((Join-Path $fixtureRoot 'src/frontend/node_modules/fixture')) | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/node_modules/fixture/package.json'), '{"name":"Project.dependency"}', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/pnpm-lock.yaml'), "'@typescript-eslint/project-service@1.0.0': {}`n", $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/package.json'), '{"name":"project-web","dependencies":{"@typescript-eslint/project-service":"1.0.0"}}', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot '.gitignore'), "project.lock.json`nproject.fragment.lock.json`n", $utf8)

    & (Join-Path $fixtureRoot 'scripts/setup-template.ps1') -Name 'Inventory Portal' -Slug 'inventory-portal'

    [xml]$projectXml = Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/InventoryPortal.Application.csproj')
    if ($projectXml.DocumentElement.Name -ne 'Project' -or $projectXml.Project.PropertyGroup.UserSecretsId -ne '$(MSBuildProjectName)') {
        throw 'Renaming must preserve MSBuild XML elements and property names.'
    }
    [xml]$solutionXml = Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.slnx')
    if ($solutionXml.Solution.Project.Path -ne 'InventoryPortal.Application/InventoryPortal.Application.csproj') {
        throw 'Renaming must preserve the SLNX Project element and update its path.'
    }
    $readme = Get-Content -Raw (Join-Path $fixtureRoot 'README.md')
    if ($readme -notmatch '--project src/backend/InventoryPortal.Application' -or $readme -notmatch 'INVENTORY_PORTAL_TEST_POSTGRES' -or $readme -notmatch 'INVENTORY_PORTAL_TEST_REDIS') {
        throw 'Renaming must preserve CLI option names and update project-specific test variables.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot '.env.example')).Trim() -ne 'POSTGRES_DB=inventory-portal') {
        throw 'Renaming must include the dependency environment example.'
    }
    $program = Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/Program.cs')
    if ($program -notmatch 'inventory-portal.session inventory_portal_test_ inventory-portal: inventory-portal-.jsonl') {
        throw 'Renaming must update storage identifiers and keep test database names valid SQL identifiers.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/node_modules/fixture/package.json')) -ne '{"name":"Project.dependency"}') {
        throw 'Renaming must skip installed dependencies.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/pnpm-lock.yaml')) -notmatch '@typescript-eslint/project-service@1.0.0') {
        throw 'Renaming must preserve lockfile package identities.'
    }
    $frontendPackage = Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/package.json') | ConvertFrom-Json
    if ($frontendPackage.name -ne 'inventory-portal-web' -or $frontendPackage.dependencies.'@typescript-eslint/project-service' -ne '1.0.0') {
        throw 'Renaming must update the app package name without altering its dependencies.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot '.gitignore')).Trim() -ne "project.lock.json`nproject.fragment.lock.json") {
        throw 'Renaming must preserve standard Git ignore patterns.'
    }
    $longFixtureRoot = Join-Path $fixtureRoot 'long-slug-case'
    $longApp = Join-Path $longFixtureRoot 'src/backend/Project.Application'
    [System.IO.Directory]::CreateDirectory($longApp) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $longFixtureRoot 'scripts')) | Out-Null
    Copy-Item -LiteralPath (Join-Path $templateRoot 'scripts/setup-template.ps1') -Destination (Join-Path $longFixtureRoot 'scripts/setup-template.ps1')
    [System.IO.File]::WriteAllText((Join-Path $longFixtureRoot 'src/backend/Project.slnx'), '<Solution />', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $longApp 'Program.cs'), 'project_test_0123456789abcdef0123456789abcdef', $utf8)
    & (Join-Path $longFixtureRoot 'scripts/setup-template.ps1') -Name 'Long Product' -Slug 'inventory-portal-for-regression-testing'
    $databaseName = [System.IO.File]::ReadAllText((Join-Path $longFixtureRoot 'src/backend/LongProduct.Application/Program.cs'))
    if ($databaseName.Length -gt 63 -or $databaseName -notmatch '^[a-z][a-z0-9_]*_test_[a-f0-9]{32}$') {
        throw 'Long slugs must still produce valid PostgreSQL test database names within 63 bytes.'
    }
    $tooLongRejected = $false
    try {
        & (Join-Path $longFixtureRoot 'scripts/setup-template.ps1') -Name 'Invalid Length' -Slug ('x' * 64)
    }
    catch {
        $tooLongRejected = $_.FullyQualifiedErrorId -like 'ParameterArgumentValidationError*'
    }
    if (-not $tooLongRejected) {
        throw 'Application database slugs longer than 63 bytes must be rejected during parameter validation.'
    }
    Write-Host 'Template rename regression checks passed.'
}
finally {
    if ([System.IO.Directory]::Exists($fixtureRoot)) {
        [System.IO.Directory]::Delete($fixtureRoot, $true)
    }
}
