param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*(?:[ -][A-Za-z0-9]+)*\z', Options = [System.Text.RegularExpressions.RegexOptions]::None)]
    [string]$Name,

    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-z][a-z0-9-]*\z', Options = [System.Text.RegularExpressions.RegexOptions]::None)]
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
$textExtensions = @('.cs', '.csproj', '.slnx', '.json', '.md', '.ts', '.tsx', '.css', '.html', '.js', '.mjs', '.xml', '.yml', '.yaml', '.ps1')

$modules = 'Application', 'Contracts', 'ContractGenerator', 'Application.Tests'
$backend = 'src/backend'
$app = "$backend/Project.Application"
$moves = [ordered]@{
    "$app/Persistence/ProjectDbContext.cs" = "${pascalName}DbContext.cs"
    "$app/Migrations/ProjectDbContextModelSnapshot.cs" = "${pascalName}DbContextModelSnapshot.cs"
    "$backend/Project.slnx" = "$pascalName.slnx"
}
foreach ($module in $modules) {
    $dir = "$backend/Project.$module"
    $moves["$dir/Project.$module.csproj"] = "$pascalName.$module.csproj"
    $moves[$dir] = "$pascalName.$module"
}

$entryPoints = @(
    "$app/Program.cs", "$backend/Project.ContractGenerator/Program.cs",
    'src/frontend/index.html', 'src/frontend/src/main.tsx', 'src/frontend/scripts/contracts.mjs'
)
foreach ($path in $entryPoints) {
    $file = Join-Path $root $path
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or [string]::IsNullOrWhiteSpace([IO.File]::ReadAllText($file))) {
        throw "Missing or empty entry point: $path"
    }
}

# Rename children before their parents. Check every original path before writing.
foreach ($path in $moves.Keys) {
    $source = Join-Path $root $path
    $target = Join-Path (Split-Path $source) $moves[$path]
    if (!(Test-Path -LiteralPath $source)) { throw "Missing template path: $path" }
    if ($source -cne $target -and (Test-Path -LiteralPath $target)) { throw "Rename collision: $path" }
}

function Get-TargetPath([string]$path) {
    $parts = $path.Split('/')
    $prefix = ''
    for ($i = 0; $i -lt $parts.Length; $i++) {
        $prefix += $parts[$i]
        if ($moves.Contains($prefix)) { $parts[$i] = $moves[$prefix] }
        $prefix += '/'
    }
    return $parts -join '/'
}

function Assert-Projects($files, [string]$identity) {
    $solution = "$backend/$identity.slnx"
    $members = ([xml]$files[$solution]).SelectNodes('//Project/@Path').Value -replace '\\', '/'
    foreach ($module in $modules) {
        if ($members -cnotcontains "$identity.$module/$identity.$module.csproj") {
            throw "Missing solution member: $module"
        }
    }
    foreach ($path in $files.Keys) {
        if ($path -notmatch '\.(slnx|csproj)$') { continue }
        $xml = [xml]$files[$path]
        foreach ($ref in $xml.SelectNodes('//Project/@Path | //ProjectReference/@Include')) {
            $absolute = Join-Path (Split-Path (Join-Path $root $path)) ($ref.Value.Replace('\', '/'))
            $relative = [IO.Path]::GetRelativePath($root, $absolute).Replace('\', '/')
            if (!$files.ContainsKey($relative)) { throw "Unresolved project reference in $path" }
        }
    }
}

function Rename-ProjectIdentity([string]$text) {
    return [regex]::Replace($text, $identityPattern, {
        param($match)
        $symbol = $match.Value
        # A package may share a prefix with a local namespace. Keep its external
        # children, while renaming the actual local declarations and imports.
        if (!$localSymbols.Contains($symbol)) {
            foreach ($package in $external) {
                if ($symbol -ceq $package -or $symbol.StartsWith("$package.", [StringComparison]::Ordinal)) {
                    return $symbol
                }
            }
        }
        return $pascalName + $symbol.Substring('Project'.Length)
    })
}

function Update-ProjectReferences([string]$content) {
    $xml = [System.Xml.XmlDocument]::new()
    $xml.PreserveWhitespace = $true
    $xml.LoadXml($content)
    # Only project identities change. PackageReference and other MSBuild metadata stay intact.
    $changed = $false
    foreach ($node in $xml.SelectNodes('//Project/@Path | //ProjectReference/@Include | //RootNamespace/text() | //AssemblyName/text()')) {
        $value = [regex]::Replace($node.Value, '(?<![\w.])Project(?=\.(?:Application|Contracts|ContractGenerator)\b)', $pascalName)
        if ($value -cne $node.Value) {
            $node.Value = $value
            $changed = $true
        }
    }
    if ($changed) { return $xml.OuterXml }
    return $content
}

$files = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$packages = @()
$localSymbols = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File -Force) {
    $path = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\', '/')
    if ($path -match '(^|/)(node_modules|bin|obj|dist|logs|coverage|\.git)/|^scripts/tests/' -or
        $file.FullName -eq $scriptPath -or $file.Name -in @('.gitignore', 'pnpm-lock.yaml', 'package-lock.json', 'npm-shrinkwrap.json', 'bun.lockb') -or
        $file.Name -match '\.lock\.json$' -or
        ($file.Extension -notin $textExtensions -and $file.Name -ne '.env.example')) { continue }
    $files[$path] = [IO.File]::ReadAllText($file.FullName)
    if ($file.Extension -eq '.cs') {
        foreach ($ns in [regex]::Matches($files[$path], '(?m)^\s*namespace\s+([\w.]+)')) {
            $namespace = $ns.Groups[1].Value
            [void]$localSymbols.Add($namespace)
            foreach ($type in [regex]::Matches($files[$path], '\b(?:class|interface|enum|struct|record(?:\s+(?:class|struct))?)\s+(\w+)')) {
                [void]$localSymbols.Add("$namespace." + $type.Groups[1].Value)
            }
        }
    }
    if ($file.Extension -eq '.csproj') {
        $packages += ([xml]$files[$path]).SelectNodes('//PackageReference/@Include | //PackageReference/@Update').Value
    }
}
Assert-Projects $files 'Project'
$identityPattern = '(?<![\w.])Project\.(?:slnx|Application|Contracts|ContractGenerator)\b(?:\.\w+)*'
$external = @($packages | Where-Object { $_ -cmatch '^Project\.' })

$planned = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($path in $files.Keys) {
    $content = $files[$path]
    $extension = [IO.Path]::GetExtension($path)
    if ($extension -in '.csproj', '.slnx') {
        $updated = Update-ProjectReferences $content
    }
    elseif ($path -eq 'src/frontend/package.json') {
        $package = ConvertFrom-Json -InputObject $content -AsHashtable
        if ($package.name -cne 'project-web') { throw 'Unexpected frontend package identity' }
        $package.name = "$Slug-web"
        $updated = (ConvertTo-Json $package -Depth 100) + "`n"
    }
    elseif ($path -match '(^|/)package\.json$') { $updated = $content }
    elseif ($extension -in '.ts', '.tsx', '.js', '.mjs', '.css', '.html') {
        # Leave module specifiers alone, even when they resemble storage keys.
        $updated = $content.Replace('Project Template', $Name)
        $updated = $updated.Replace('src/backend/Project.ContractGenerator', "src/backend/$pascalName.ContractGenerator")
    }
    else {
        $updated = Rename-ProjectIdentity $content
        $updated = $updated.Replace('ProjectDbContext', "${pascalName}DbContext").Replace('ProjectSession', "${pascalName}Session")
        $updated = $updated.Replace('Project Template', $Name).Replace('Project API', "$Name API")
        $updated = $updated.Replace('PROJECT_TEST_POSTGRES', "${testPrefix}_TEST_POSTGRES")
        $updated = $updated.Replace('PROJECT_TEST_REDIS', "${testPrefix}_TEST_REDIS")
        # Replace known application identifiers; generic "project" words and dependency names stay intact.
        foreach ($suffix in @('.session', '.sid', ':', '-.jsonl', '-yyyyMMddHH.jsonl', '-logs-', '-startup-')) {
            $updated = $updated.Replace("project$suffix", "$Slug$suffix")
        }
        $updated = $updated.Replace('project_test_', ($testDatabasePrefix + '_test_'))
        $updated = $updated.Replace('^project-', "^$Slug-")
        $updated = [regex]::Replace($updated, 'Database=project(?=[;"\s]|$)', "Database=$Slug")
        $updated = [regex]::Replace($updated, 'POSTGRES_DB=project(?=\r?\n|$)', "POSTGRES_DB=$Slug")
        $updated = $updated.Replace('${POSTGRES_DB:-project}', ('${POSTGRES_DB:-' + $Slug + '}'))
        $updated = $updated.Replace('`project`', ('`' + $Slug + '`'))
    }
    $planned.Add((Get-TargetPath $path), $updated)
}

function Assert-Identity($files) {
    Assert-Projects $files $pascalName
    foreach ($path in $files.Keys) {
        if ($path -notmatch '^src/backend/.*\.(cs|json)$') { continue }
        $text = $files[$path]
        if (($pascalName -cne 'Project' -and $text -cmatch '(?m)^\s*namespace\s+Project\.(Application|Contracts|ContractGenerator)\b') -or
            ($testPrefix -cne 'PROJECT' -and $text -cmatch '\bPROJECT_TEST_(POSTGRES|REDIS)\b') -or
            ($Slug -cne 'project' -and $text -cmatch '"(?:logs/)?project(?:\.session|:|-\.jsonl)"')) {
            throw "Residual template identity in $path"
        }
    }
    $required = @{
        'src/frontend/package.json' = "$Slug-web"
        '.env.example' = "POSTGRES_DB=$Slug"
        "$app/Program.cs" = "$pascalName.Application"
        "$app/Persistence/ProjectDbContext.cs" = "${pascalName}DbContext"
        "$app/appsettings.json" = "$Slug.session"
        "$app/Options/RedisOptions.cs" = "${Slug}:"
        "$app.Tests/Support/TestDatabase.cs" = "${testPrefix}_TEST_POSTGRES"
        "$app.Tests/Support/ApplicationProcess.cs" = "${testPrefix}_TEST_REDIS"
    }
    foreach ($path in $required.Keys) {
        $value = $files[(Get-TargetPath $path)]
        if (!$value -or !$value.Contains($required[$path])) { throw "Missing or invalid identity in $path" }
    }
}

Assert-Identity $planned
foreach ($path in $files.Keys) {
    $updated = $planned[(Get-TargetPath $path)]
    if ($updated -cne $files[$path]) { [IO.File]::WriteAllText((Join-Path $root $path), $updated) }
}
foreach ($path in $moves.Keys) {
    $source = Join-Path $root $path
    if ((Split-Path $source -Leaf) -cne $moves[$path]) {
        Rename-Item -LiteralPath $source -NewName $moves[$path]
    }
}

$actual = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($path in $planned.Keys) {
    $actual[$path] = [IO.File]::ReadAllText((Join-Path $root $path))
    if ($actual[$path] -cne $planned[$path]) { throw "Unexpected output: $path" }
}
Assert-Identity $actual

Write-Host "Template renamed to $Name ($Slug)."
Write-Host "Set local User Secrets and run: dotnet restore src/backend/$pascalName.slnx"
