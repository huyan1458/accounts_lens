param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*(?:[ -][A-Za-z0-9]+)*$')]
    [string]$Name,

    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-z][a-z0-9-]*$')]
    [ValidateLength(1, 63)]
    [string]$Slug
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $root 'src/backend/Project.slnx'))) {
    throw 'Run setup-template once on a clean template copy before installing dependencies.'
}
$pascalName = (($Name -split '[^A-Za-z0-9]+' | Where-Object { $_ }) | ForEach-Object {
        $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1)
    }) -join ''
$scriptPath = $MyInvocation.MyCommand.Path
$testPrefix = [regex]::Replace($pascalName, '([a-z0-9])([A-Z])', '$1_$2').ToUpperInvariant()
$testDatabasePrefix = $Slug.Replace('-', '_')
$testDatabasePrefix = $testDatabasePrefix.Substring(0, [Math]::Min(25, $testDatabasePrefix.Length))
$textExtensions = @('.cs', '.csproj', '.slnx', '.json', '.md', '.ts', '.tsx', '.css', '.html', '.js', '.mjs', '.xml', '.yml', '.yaml', '.ps1', '.gitignore')

Get-ChildItem -Path $root -Recurse -File -Force | Where-Object {
    ($textExtensions -contains $_.Extension.ToLowerInvariant() -or $_.Name -eq '.env.example') -and
    $_.Name -notin @('pnpm-lock.yaml', '.gitignore') -and
    $_.FullName -notmatch '[\\/](node_modules|bin|obj|dist|logs|\.git)[\\/]|[\\/]scripts[\\/]tests[\\/]' -and
    $_.FullName -ne $scriptPath
} | ForEach-Object {
    $content = [System.IO.File]::ReadAllText($_.FullName)
    $updated = $content.Replace('Project.', "$pascalName.")
    $updated = $updated.Replace('ProjectDbContext', "${pascalName}DbContext").Replace('ProjectSession', "${pascalName}Session")
    $updated = $updated.Replace('Project Template', $Name).Replace('Project API', "$Name API")
    $updated = $updated.Replace('PROJECT_TEST_POSTGRES', "${testPrefix}_TEST_POSTGRES")
    $updated = $updated.Replace('PROJECT_TEST_REDIS', "${testPrefix}_TEST_REDIS")
    # Replace known application identifiers; generic "project" words and dependency names stay intact.
    foreach ($suffix in @('.session', '.sid', ':', '-.jsonl', '-yyyyMMddHH.jsonl', '-logs-', '-startup-', '-web')) {
        $updated = $updated.Replace("project$suffix", "$Slug$suffix")
    }
    $updated = $updated.Replace('project_test_', ($testDatabasePrefix + '_test_'))
    $updated = $updated.Replace('^project-', "^$Slug-")
    $updated = [regex]::Replace($updated, 'Database=project(?=[;"\s]|$)', "Database=$Slug")
    $updated = [regex]::Replace($updated, 'POSTGRES_DB=project(?=\r?\n|$)', "POSTGRES_DB=$Slug")
    $updated = $updated.Replace('${POSTGRES_DB:-project}', ('${POSTGRES_DB:-' + $Slug + '}'))
    $updated = $updated.Replace('`project`', ('`' + $Slug + '`'))
    if ($updated -ne $content) {
        [System.IO.File]::WriteAllText($_.FullName, $updated, (New-Object System.Text.UTF8Encoding($false)))
    }
}

$renames = @(
    @{ From = 'src/backend/Project.slnx'; To = "src/backend/$pascalName.slnx" },
    @{ From = 'src/backend/Project.Application'; To = "src/backend/$pascalName.Application" },
    @{ From = 'src/backend/Project.Contracts'; To = "src/backend/$pascalName.Contracts" },
    @{ From = 'src/backend/Project.ContractGenerator'; To = "src/backend/$pascalName.ContractGenerator" },
    @{ From = 'src/backend/Project.Application.Tests'; To = "src/backend/$pascalName.Application.Tests" },
    @{ From = "src/backend/$pascalName.Application/Project.Application.csproj"; To = "src/backend/$pascalName.Application/$pascalName.Application.csproj" },
    @{ From = "src/backend/$pascalName.Contracts/Project.Contracts.csproj"; To = "src/backend/$pascalName.Contracts/$pascalName.Contracts.csproj" },
    @{ From = "src/backend/$pascalName.ContractGenerator/Project.ContractGenerator.csproj"; To = "src/backend/$pascalName.ContractGenerator/$pascalName.ContractGenerator.csproj" },
    @{ From = "src/backend/$pascalName.Application.Tests/Project.Application.Tests.csproj"; To = "src/backend/$pascalName.Application.Tests/$pascalName.Application.Tests.csproj" },
    @{ From = "src/backend/$pascalName.Application/Persistence/ProjectDbContext.cs"; To = "src/backend/$pascalName.Application/Persistence/${pascalName}DbContext.cs" },
    @{ From = "src/backend/$pascalName.Application/Migrations/ProjectDbContextModelSnapshot.cs"; To = "src/backend/$pascalName.Application/Migrations/${pascalName}DbContextModelSnapshot.cs" }
)

foreach ($rename in $renames) {
    $from = [System.IO.Path]::GetFullPath((Join-Path $root $rename.From))
    $to = [System.IO.Path]::GetFullPath((Join-Path $root $rename.To))
    $rootPrefix = [System.IO.Path]::GetFullPath($root) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $from.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase) -or
        -not $to.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'Rename paths must stay inside the template directory.'
    }
    if ($from -ne $to -and (Test-Path -LiteralPath $from)) {
        Move-Item -LiteralPath $from -Destination $to
    }
}

Write-Host "Template renamed to $Name ($Slug)."
Write-Host "Set local User Secrets and run: dotnet restore src/backend/$pascalName.slnx"
