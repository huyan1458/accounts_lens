$ErrorActionPreference = 'Stop'
$templateRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('template-rename-' + [Guid]::NewGuid().ToString('N'))
$fixtureRoot = Join-Path $tempRoot 'dist/template'
$utf8 = [System.Text.UTF8Encoding]::new($false)

try {
    function Write-Fixture([string]$path, [string]$text) {
        $file = Join-Path $fixtureRoot $path
        [IO.Directory]::CreateDirectory((Split-Path $file)) | Out-Null
        [IO.File]::WriteAllText($file, $text, $utf8)
    }

    $app = Join-Path $fixtureRoot 'src/backend/Project.Application'
    [System.IO.Directory]::CreateDirectory($app) | Out-Null
    [System.IO.Directory]::CreateDirectory((Join-Path $fixtureRoot 'scripts')) | Out-Null
    Copy-Item -LiteralPath (Join-Path $templateRoot 'scripts/setup-template.ps1') -Destination (Join-Path $fixtureRoot 'scripts/setup-template.ps1')
    $members = foreach ($module in 'Application', 'Contracts', 'ContractGenerator', 'Application.Tests') {
        $path = "Project.$module/Project.$module.csproj"
        Write-Fixture "src/backend/$path" '<Project />'
        "<Project Path='$path' />"
    }
    Write-Fixture 'src/backend/Project.slnx' "<Solution>$members</Solution>"
    Write-Fixture 'src/backend/Project.ContractGenerator/Program.cs' 'using Project.Contracts;'
    Write-Fixture 'src/frontend/index.html' '<title>Project Template</title>'
    Write-Fixture 'src/frontend/src/main.tsx' 'import App from "@/App"'
    Write-Fixture 'src/frontend/scripts/contracts.mjs' "const path = 'src/backend/Project.ContractGenerator'"
    Write-Fixture 'src/backend/Project.Application/Lock.cs' 'namespace Project.Application; public class Lock {}'
    Write-Fixture 'src/backend/Project.Application/Persistence/ProjectDbContext.cs' 'class ProjectDbContext {}'
    Write-Fixture 'src/backend/Project.Application/Migrations/ProjectDbContextModelSnapshot.cs' 'class ProjectDbContextModelSnapshot {}'
    Write-Fixture 'src/backend/Project.Application/appsettings.json' '{"CookieName":"project.session"}'
    Write-Fixture 'src/backend/Project.Application/Options/RedisOptions.cs' '// project:'
    Write-Fixture 'src/backend/Project.Application.Tests/Support/TestDatabase.cs' '// PROJECT_TEST_POSTGRES'
    Write-Fixture 'src/backend/Project.Application.Tests/Support/ApplicationProcess.cs' '// PROJECT_TEST_REDIS'
    Write-Fixture 'src/backend/packages.lock.json' '{"Project.Application.Extensions":"project.session"}'
    Write-Fixture 'src/frontend/package-lock.json' '{"name":"project-web","value":"project.session"}'
    Write-Fixture 'src/backend/Project.Application/Local.cs' 'namespace Project.Application.Extensions; public class Local {}'
    Write-Fixture 'src/backend/Project.Application/LocalImport.cs' 'using Project.Application.Extensions;'
    Write-Fixture 'src/backend/Project.Application/Client.cs' 'using Project.Application.Extensions.Client;'
    Write-Fixture 'src/backend/Project.Application/DatabaseName.cs' 'project_test_0123456789abcdef0123456789abcdef'
    $project = @'
<Project Sdk="Microsoft.NET.Sdk.Web">
    <PropertyGroup><UserSecretsId>$(MSBuildProjectName)</UserSecretsId></PropertyGroup>
    <ItemGroup>
        <PackageReference Include="Project.Example" Version="1.0.0" />
        <PackageReference Include="Project.Application.Extensions" Version="2.0.0" />
        <ProjectReference Include="../Project.Contracts/Project.Contracts.csproj" />
    </ItemGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $app 'Project.Application.csproj'), $project, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $app 'Program.cs'), 'using Project.Example; using Project.Application; namespace Project.Application; // project.session project_test_ project: project-.jsonl', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'README.md'), 'Project Template; dotnet run --project src/backend/Project.Application; PROJECT_TEST_POSTGRES; PROJECT_TEST_REDIS', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot '.env.example'), "POSTGRES_DB=project`n", $utf8)
    [System.IO.Directory]::CreateDirectory((Join-Path $fixtureRoot 'src/frontend/node_modules/fixture')) | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/node_modules/fixture/package.json'), '{"name":"Project.dependency"}', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/pnpm-lock.yaml'), "'@typescript-eslint/project-service@1.0.0': {}`n", $utf8)
    $modulePath = Join-Path $fixtureRoot 'src/frontend/app.ts'
    $imports = "import 'project.session'; import '@vendor/project-web'"
    [System.IO.File]::WriteAllText($modulePath, $imports, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/frontend/package.json'), '{"name":"project-web","dependencies":{"@typescript-eslint/project-service":"1.0.0","@vendor/project-web":"2.0.0","project.session":"3.0.0"}}', $utf8)
    [System.IO.File]::WriteAllText((Join-Path $fixtureRoot '.gitignore'), "project.lock.json`nproject.fragment.lock.json`n", $utf8)

    $solutionPath = Join-Path $fixtureRoot 'src/backend/Project.slnx'
    $originalSolution = [System.IO.File]::ReadAllText($solutionPath)
    foreach ($invalid in @(
        @{ Name = '1Inventory'; Slug = 'inventory' }
        @{ Name = 'Inventory  Portal'; Slug = 'inventory' }
        @{ Name = 'Inventory'; Slug = 'Inventory' }
        @{ Name = 'Inventory'; Slug = '1inventory' }
        @{ Name = 'Inventory'; Slug = 'inventory_portal' }
        @{ Name = 'Inventory'; Slug = ('x' * 64) }
    )) {
        try {
            & (Join-Path $fixtureRoot 'scripts/setup-template.ps1') @invalid
            throw 'Invalid template parameters were accepted.'
        }
        catch {
            if ($_.FullyQualifiedErrorId -notlike 'ParameterArgumentValidationError*') { throw }
        }
        if ([System.IO.File]::ReadAllText($solutionPath) -cne $originalSolution) {
            throw 'Invalid parameters must be rejected before renaming files.'
        }
    }

    function Assert-Rejected([string]$reason) {
        $before = @{}
        Get-ChildItem $fixtureRoot -Recurse -File -Force | ForEach-Object {
            $before[$_.FullName] = [IO.File]::ReadAllText($_.FullName)
        }
        try {
            & (Join-Path $fixtureRoot 'scripts/setup-template.ps1') -Name 'Inventory Portal' -Slug 'inventory-portal'
            throw 'Invalid fixture was accepted.'
        }
        catch { if ($_.Exception.Message -notlike "$reason*") { throw } }
        foreach ($file in $before.Keys) {
            if ([IO.File]::ReadAllText($file) -cne $before[$file]) { throw "Preflight mutated $file" }
        }
    }

    foreach ($path in 'src/backend/Project.Application/Program.cs', 'src/backend/Project.ContractGenerator/Program.cs',
        'src/frontend/src/main.tsx', 'src/frontend/index.html', 'src/frontend/scripts/contracts.mjs') {
        $entry = Join-Path $fixtureRoot $path
        [IO.File]::Move($entry, "$entry.bak")
        Assert-Rejected 'Missing or empty entry point'
        [IO.File]::Move("$entry.bak", $entry)
    }
    $missing = Join-Path $app 'Project.Application.csproj'
    [IO.File]::Move($missing, "$missing.bak")
    Assert-Rejected 'Missing template path'
    [IO.File]::Move("$missing.bak", $missing)
    Write-Fixture 'src/backend/InventoryPortal.slnx' 'existing'
    Assert-Rejected 'Rename collision'
    [IO.File]::Delete((Join-Path $fixtureRoot 'src/backend/InventoryPortal.slnx'))
    [IO.File]::WriteAllText($missing, $project.Replace('../Project.Contracts/', '../Missing/'))
    Assert-Rejected 'Unresolved project reference'
    [IO.File]::WriteAllText($missing, $project)
    $longFixtureRoot = Join-Path $tempRoot 'long-slug-case'
    Copy-Item -LiteralPath $fixtureRoot -Destination $longFixtureRoot -Recurse

    & (Join-Path $fixtureRoot 'scripts/setup-template.ps1') -Name 'Inventory Portal' -Slug 'inventory-portal'

    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/Lock.cs')) -cnotmatch
        'namespace InventoryPortal.Application;') { throw 'Lock.cs is source code and must be renamed.' }
    [xml]$projectXml = Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/InventoryPortal.Application.csproj')
    if ($projectXml.DocumentElement.Name -ne 'Project' -or $projectXml.Project.PropertyGroup.UserSecretsId -ne '$(MSBuildProjectName)') {
        throw 'Renaming must preserve MSBuild XML elements and property names.'
    }
    $packages = $projectXml.Project.ItemGroup.PackageReference
    if ($packages.Count -ne 2 -or $packages[0].Include -cne 'Project.Example' -or
        $packages[1].Include -cne 'Project.Application.Extensions') {
        throw 'Renaming must preserve NuGet package names, including names overlapping the app namespace.'
    }
    if ($projectXml.Project.ItemGroup.ProjectReference.Include -cne '../InventoryPortal.Contracts/InventoryPortal.Contracts.csproj') {
        throw 'Local project references must follow the renamed projects.'
    }
    [xml]$solutionXml = Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.slnx')
    if ($solutionXml.Solution.Project[0].Path -ne 'InventoryPortal.Application/InventoryPortal.Application.csproj') {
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
    if (-not $program.Contains('using Project.Example; using InventoryPortal.Application; namespace InventoryPortal.Application;')) {
        throw 'Only template namespaces should be renamed.'
    }
    if ($program -notmatch 'inventory-portal.session inventory_portal_test_ inventory-portal: inventory-portal-.jsonl') {
        throw 'Renaming must update storage identifiers and keep test database names valid SQL identifiers.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/node_modules/fixture/package.json')) -ne '{"name":"Project.dependency"}') {
        throw 'Renaming must skip installed dependencies.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/pnpm-lock.yaml')) -notmatch '@typescript-eslint/project-service@1.0.0') {
        throw 'Renaming must preserve lockfile package identities.'
    }
    if ([System.IO.File]::ReadAllText($modulePath) -cne $imports) {
        throw 'Renaming must preserve frontend package imports.'
    }
    $frontendPackage = Get-Content -Raw (Join-Path $fixtureRoot 'src/frontend/package.json') | ConvertFrom-Json
    if ($frontendPackage.name -ne 'inventory-portal-web' -or $frontendPackage.dependencies.'@typescript-eslint/project-service' -ne '1.0.0' -or
        $frontendPackage.dependencies.'@vendor/project-web' -ne '2.0.0' -or $frontendPackage.dependencies.'project.session' -ne '3.0.0') {
        throw 'Renaming must update the app package name without altering its dependencies.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot '.gitignore')).Trim() -ne "project.lock.json`nproject.fragment.lock.json") {
        throw 'Renaming must preserve standard Git ignore patterns.'
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/LocalImport.cs')) -cne
        'using InventoryPortal.Application.Extensions;') { throw 'Local namespace was skipped.' }
    foreach ($path in 'src/backend/packages.lock.json', 'src/frontend/package-lock.json') {
        if ([IO.File]::ReadAllText((Join-Path $fixtureRoot $path)) -cne
            [IO.File]::ReadAllText((Join-Path $longFixtureRoot $path))) { throw "Changed lockfile: $path" }
    }
    if ((Get-Content -Raw (Join-Path $fixtureRoot 'src/backend/InventoryPortal.Application/Client.cs')) -cne
        'using Project.Application.Extensions.Client;') { throw 'External namespace changed.' }
    & (Join-Path $longFixtureRoot 'scripts/setup-template.ps1') -Name 'Long Product' -Slug 'inventory-portal-for-regression-testing'
    $databaseName = [System.IO.File]::ReadAllText((Join-Path $longFixtureRoot 'src/backend/LongProduct.Application/DatabaseName.cs'))
    if ($databaseName.Length -gt 63 -or $databaseName -notmatch '^[a-z][a-z0-9_]*_test_[a-f0-9]{32}$') {
        throw 'Long slugs must still produce valid PostgreSQL test database names within 63 bytes.'
    }
    Write-Host 'Template rename regression checks passed.'
}
finally {
    if ([System.IO.Directory]::Exists($tempRoot)) {
        [System.IO.Directory]::Delete($tempRoot, $true)
    }
}
