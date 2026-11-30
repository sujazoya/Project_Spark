
param(
    [string]$ProjectRoot = (Get-Location).Path,
    [string]$PackageRoot = 'D:\Project_Spark_Master_Project\Creation'
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $ProjectRoot).Path
$packageRootPath = (Resolve-Path -LiteralPath $PackageRoot).Path
$reports = Join-Path $game 'Reports/Grand_Omega_V19/Evidence'
$live = Join-Path $game 'Assets/ProjectSpark/SparkV5/Pro/Integration'
$packages = @(Get-ChildItem -LiteralPath $packageRootPath -Directory) +
    @(Get-ChildItem -LiteralPath (Join-Path $packageRootPath 'old') -Directory)
$rows = foreach ($package in $packages) {
    if ($package.Name -notmatch '^Spark_(TITAN|NEXUS|Super_Ability)') { continue }
    $manifest = Get-ChildItem -LiteralPath $package.FullName -Recurse -File |
        Where-Object { $_.Name -in 'manifest.json','source_manifest.json' } | Select-Object -First 1
    if (!$manifest) { continue }
    $parsed = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($manifest.FullName))
    $manifestRoot = $manifest.Directory.FullName
    $manifestEntries = @($parsed.PSObject.Properties | Where-Object {
        "$($_.Value)" -match '^[A-Fa-f0-9]{64}$' -and $_.Name -match '\.'
    })
    $issues = @()
    foreach ($entry in $manifestEntries) {
        $candidate = [IO.Path]::GetFullPath((Join-Path $manifestRoot $entry.Name))
        if (!$candidate.StartsWith($manifestRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            $issues += "Unsafe manifest entry $($entry.Name)"
            continue
        }
        if (!(Test-Path -LiteralPath $candidate -PathType Leaf) -or (Get-FileHash -LiteralPath $candidate).Hash -ne $entry.Value) {
            $issues += "Missing or changed $($entry.Name)"
        }
    }
    $patchNotes = foreach ($patch in @(Get-ChildItem -LiteralPath $manifestRoot -File -Filter '*patches.json')) {
        $raw = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($patch.FullName))
        $items = if ($null -ne $raw.patches) { @($raw.patches) } else { @($raw) }
        foreach ($item in $items) {
            if ($null -eq $item.file -or $null -eq $item.before -or $null -eq $item.after) { continue }
            $file = ([string]$item.file).Replace('\', '/')
            $candidate = [IO.Path]::GetFullPath((Join-Path $live $file))
            if (!$candidate.StartsWith($live.Replace('/', '\') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $candidate)) {
                'Unresolved path ' + $file
                continue
            }
            $source = [IO.File]::ReadAllText($candidate).Replace("`r`n","`n")
            if ($source.Contains([string]$item.after)) { 'Exact installed anchor' }
            elseif ($source.Contains([string]$item.before)) { 'Earlier anchor present' }
            else { 'Superseded or merged anchor' }
        }
    }
    $sourceFiles = @(Get-ChildItem -LiteralPath $manifestRoot -Recurse -File -Filter '*.cs')
    $sourceModes = foreach ($source in $sourceFiles) {
        $parent = if ($source.Directory.Name -in 'Nexus','Editor') { $source.Directory.Name + '/' } else { '' }
        $destination = Join-Path $live ($parent + $source.Name)
        if (!(Test-Path -LiteralPath $destination)) { 'Archived source ' + $source.Name }
        elseif ((Get-FileHash -LiteralPath $source.FullName).Hash -eq (Get-FileHash -LiteralPath $destination).Hash) { 'Exact ' + $source.Name }
        else { 'Reconciled ' + $source.Name }
    }
    [pscustomobject]@{
        Package = $package.Name
        Directory = $manifestRoot
        Manifest = $manifest.Name
        ManifestSHA256 = (Get-FileHash -LiteralPath $manifest.FullName).Hash
        HashedEntries = $manifestEntries.Count
        Integrity = if ($issues.Count) { $issues -join ' / ' } elseif ($manifestEntries.Count) { 'Match' } else { 'Version-specific metadata' }
        CSharpFiles = $sourceFiles.Count
        CurrentSources = $sourceModes -join ' / '
        PatchInspection = @($patchNotes | Group-Object | ForEach-Object { "$($_.Name):$($_.Count)" }) -join ' / '
        Installer = (Get-ChildItem -LiteralPath $manifestRoot -File -Filter '*Install*.ps1' | Select-Object -First 1).Name
        ManualPatches = @(Get-ChildItem -LiteralPath $manifestRoot -Recurse -File -Filter '*.patch').Count
        ValidationArtifact = (Get-ChildItem -LiteralPath $manifestRoot -File -Filter 'VALIDATION*' | Select-Object -First 1).Name
    }
}
$rows | Export-Csv -LiteralPath (Join-Path $reports 'Package_Inventory.csv') -NoTypeInformation -Encoding UTF8
"Windows PowerShell $($PSVersionTable.PSVersion), audited $(@($rows).Count) package manifests. Read-only."
$rows | Group-Object Integrity | Format-Table Count,Name

