[CmdletBinding()]
param(
  [Parameter(Mandatory)][string]$ReleaseTag,
  [Parameter(Mandatory)][ValidateSet('stable','beta')][string]$ReleaseChannel,
  [Parameter(Mandatory)][string]$PackagesJson,
  [string]$PreviousCatalogPath = 'catalog/module-catalog.json',
  [Parameter(Mandatory)][string]$Repository,
  [Parameter(Mandatory)][string]$OutputPath,
  [switch]$RequirePackageManifest,
  [AllowEmptyCollection()][string[]]$ReleasedModuleIds,
  [switch]$CatalogOnly
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'StarPie.Modules.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'StarPie.Catalog.psm1') -Force

$root = Get-RepositoryRoot
$registry = Get-ModuleRegistry
$enabled = @(Get-EnabledModules -Registry $registry)
if ($CatalogOnly -and $PSBoundParameters.ContainsKey('ReleasedModuleIds')) { throw 'Catalog-only releases cannot select new module packages.' }
$scopedRelease = $CatalogOnly -or $PSBoundParameters.ContainsKey('ReleasedModuleIds')
$selected = if ($scopedRelease) { Get-CatalogReleaseSelection -ModuleIds $ReleasedModuleIds -EnabledModules $enabled -CatalogOnly:$CatalogOnly }
if ($scopedRelease -and -not $PSBoundParameters.ContainsKey('PreviousCatalogPath')) { throw 'Selected releases require an explicit history path (empty only when no history exists).' }
if ($PreviousCatalogPath -and $PSBoundParameters.ContainsKey('PreviousCatalogPath') -and -not (Test-Path -LiteralPath $PreviousCatalogPath -PathType Leaf)) { throw "Previous catalog not found: $PreviousCatalogPath" }

$packagesRaw = if (Test-Path -LiteralPath $PackagesJson) { Get-Content -LiteralPath $PackagesJson -Raw } else { $PackagesJson }
$packages = @($packagesRaw | ConvertFrom-Json -Depth 100)
if ($packages.Count -eq 1 -and $null -ne $packages[0].packages) {
    $packages = @($packages[0].packages)
}

$previousCatalog = $null
$previousModules = @{}
if ($PreviousCatalogPath -and (Test-Path -LiteralPath $PreviousCatalogPath)) {
    $previousCatalog = Read-JsonFile -Path $PreviousCatalogPath
    if ($previousCatalog.schemaVersion -notin @(1,2)) { throw "Unsupported previous catalog schema: $($previousCatalog.schemaVersion)" }
    foreach ($item in @($previousCatalog.modules)) {
        if (Test-RetiredHostAction $item.id) { continue }
        if ($previousModules.ContainsKey($item.id)) { throw "Duplicate previous module: $($item.id)" }
        $previousModules[$item.id] = $item
    }
}
if ($CatalogOnly -and ($previousCatalog.schemaVersion -ne 2 -or $previousCatalog.releaseChannel -cne $ReleaseChannel -or $previousModules.Count -eq 0)) {
    throw 'Catalog-only releases require a nonempty v2 base in the release channel.'
}

function Read-PackagePluginManifest {
    param([Parameter(Mandatory)][string]$PackagePath)
    if (-not (Test-Path -LiteralPath $PackagePath)) { throw "Package not found while generating catalog: $PackagePath" }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
    try {
        $entry = $archive.GetEntry('plugin.json')
        if ($null -eq $entry) { throw "Package is missing plugin.json: $PackagePath" }
        $reader = [System.IO.StreamReader]::new($entry.Open())
        try { return ($reader.ReadToEnd() | ConvertFrom-Json -Depth 100) }
        finally { $reader.Dispose() }
    }
    finally { $archive.Dispose() }
}

function Get-ManifestMetadata {
    param([Parameter(Mandatory)]$Module)
    $pluginPath = Join-Path $root ($Module.project -replace '/', [System.IO.Path]::DirectorySeparatorChar)
    $pluginJsonPath = Join-Path (Split-Path -Parent $pluginPath) 'plugin.json'
    if (Test-Path -LiteralPath $pluginJsonPath) { return (Read-JsonFile -Path $pluginJsonPath) }
    return [pscustomobject]@{ description = $Module.description; author = $Module.author; homepage = $Module.homepage; license = $Module.license; icon = $Module.icon; tags = @($Module.tags); features = @($Module.features); targetFramework = $Module.targetFramework }
}

$newPackages = @{}
foreach ($package in $packages) {
    if (Test-RetiredHostAction $package.id) { throw "Retired module: $($package.id)" }
    if ($newPackages.ContainsKey($package.id) -or ($scopedRelease -and -not $selected.Contains($package.id))) { throw "Duplicate or unrequested package: $($package.id)" }
    $newPackages[$package.id] = $package
}
if ($scopedRelease) {
    foreach ($id in $selected) { if (-not $newPackages.ContainsKey($id)) { throw "Selected package is missing: $id" } }
}

$catalogModules = @()
$catalogSources = @($enabled)
if ($scopedRelease) {
    # A single-module release must not implicitly withdraw disabled or removed source modules.
    foreach ($id in $previousModules.Keys) { if ($enabled.id -cnotcontains $id) { $catalogSources += [pscustomobject]@{ id = $id } } }
}
foreach ($module in $catalogSources) {
    if ($scopedRelease -and -not $selected.Contains($module.id) -and -not $previousModules.ContainsKey($module.id)) { continue }
    $entry = $null
    if ($newPackages.ContainsKey($module.id)) {
        $package = $newPackages[$module.id]
        if ($package.version -ne $module.version) {
            throw "Package version '$($package.version)' for module '$($module.id)' does not match registry version '$($module.version)'."
        }

        $packagePath = [string]$package.packagePath
        if (-not (Test-Path -LiteralPath $packagePath)) {
            $packagePath = Join-Path $root ('artifacts\packages\' + $package.assetName)
        }
        if ((Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash -ine $package.sha256 -or
            (Get-Item -LiteralPath $packagePath).Length -ne [long]$package.size) { throw "Package integrity metadata mismatch: $($module.id)" }
        $manifest = Read-PackagePluginManifest -PackagePath $packagePath
        if ($RequirePackageManifest -and (-not $manifest)) { throw "Unable to read plugin.json for module '$($module.id)'." }
        if ($manifest.id -and $manifest.id -ne $module.pluginId) { throw "Package plugin.json id mismatch for '$($module.id)': $($manifest.id)." }
        if ($manifest.version -and $manifest.version -ne $module.version) { throw "Package plugin.json version mismatch for '$($module.id)': $($manifest.version)." }
        $entry = [ordered]@{
            id = $module.id
            name = if ($manifest.name) { $manifest.name } else { $module.name }
            description = if ($manifest.description) { $manifest.description } else { $module.description }
            author = if ($manifest.author) { $manifest.author } else { $module.author }
            homepage = if ($manifest.homepage) { $manifest.homepage } else { $module.homepage }
            license = if ($manifest.license) { $manifest.license } else { $module.license }
            icon = $manifest.icon
            tags = @($manifest.tags)
            features = @(if ($manifest.features) { @($manifest.features) } else { @($module.features) })
            version = $module.version
            releaseTag = $ReleaseTag
            assetName = $package.assetName
            packageUrl = "https://github.com/$Repository/releases/download/$ReleaseTag/$($package.assetName)"
            sha256 = $package.sha256
            size = [int64]$package.size
            apiVersion = if ($manifest.apiVersion) { $manifest.apiVersion } else { $package.apiVersion }
            runtime = if ($manifest.runtime) { ([string]$manifest.runtime).Trim().ToLowerInvariant() } else { 'assembly' }
            targetFramework = $manifest.targetFramework
            minHostVersion = if ($manifest.minHostVersion) { $manifest.minHostVersion } else { $package.minHostVersion }
            maxHostVersion = $manifest.maxHostVersion
            capabilities = @(if ($manifest.capabilities) { @($manifest.capabilities) } else { @($package.capabilities) })
            signature = $package.signature
        }
    }
    $history = @()
    if ($previousModules.ContainsKey($module.id)) {
        foreach ($old in @(Get-CatalogVersions $previousModules[$module.id])) {
            $copy = [ordered]@{}
            foreach ($property in $old.PSObject.Properties) { if ($property.Name -notin @('id','typeClaims')) { $copy[$property.Name] = $property.Value } }
            if (-not $copy['targetFramework']) {
                # v1 元数据缺失时，从原 SHA-256 对应的历史包补齐，绝不从当前源清单猜测旧版本。
                if ($old.sha256 -notmatch '^[a-fA-F0-9]{64}$' -or [long]$old.size -le 0 -or [long]$old.size -gt 100MB) { throw 'Invalid historical integrity metadata.' }
                $historicalPath = Join-Path $root ('artifacts\catalog-history\' + $old.sha256 + '.spkg')
                if (-not (Test-Path -LiteralPath $historicalPath)) {
                    $uri = [uri]$old.packageUrl
                    if ($uri.Scheme -ne 'https' -or $uri.Host -ne 'github.com' -or -not $uri.AbsolutePath.StartsWith('/Star-Pie/StarPie-Official-Plugins/releases/download/')) { throw 'Historical asset origin is invalid.' }
                    New-Item -ItemType Directory -Path (Split-Path -Parent $historicalPath) -Force | Out-Null
                    Invoke-WebRequest -Uri $uri -OutFile $historicalPath
                }
                if ((Get-FileHash -LiteralPath $historicalPath -Algorithm SHA256).Hash -ine $old.sha256) { throw 'Historical package SHA-256 mismatch.' }
                $oldManifest = Read-PackagePluginManifest -PackagePath $historicalPath
                if ($oldManifest.id -ne $module.id -or $oldManifest.version -ne $old.version) { throw 'Historical package identity mismatch.' }
                foreach ($property in @('name','description','author','homepage','license','icon','tags','features','apiVersion','targetFramework','minHostVersion','maxHostVersion','capabilities')) {
                    if ($null -ne $oldManifest.PSObject.Properties[$property]) { $copy[$property] = $oldManifest.$property }
                }
            }
            $history += [pscustomobject]$copy
        }
    }
    if ($null -ne $entry) {
        $newVersion = [ordered]@{}
        foreach ($property in $entry.Keys) { if ($property -ne 'id') { $newVersion[$property] = $entry[$property] } }
        $entry = [pscustomobject]$newVersion
    }
    $versions = @(Merge-CatalogVersions -Id $module.id -Previous $history -NewRelease $entry)
    if ((-not $scopedRelease -or $selected.Contains($module.id)) -and -not ($versions | Where-Object version -CEQ $module.version)) {
        throw "Module '$($module.id)' requires version '$($module.version)', but no matching immutable package was supplied or retained."
    }
    $catalogModules += [pscustomobject]@{ id = $module.id; versions = $versions }
}

$now = [DateTimeOffset]::UtcNow
$catalog = [ordered]@{
    schemaVersion = 2
    catalogVersion = $now.ToString('yyyy.MM.dd.HHmmss')
    releaseTag = $ReleaseTag
    releaseChannel = $ReleaseChannel
    sdkApiVersion = $registry.sdkApiVersion
    minimumHostVersion = $registry.minimumHostVersion
    generatedAt = $now.ToString('o')
    modules = $catalogModules
}

if ($scopedRelease) { Assert-CatalogHistoryPreserved -Catalog ([pscustomobject]$catalog) -PreviousCatalog $previousCatalog -Selected $selected -EnabledModules $enabled }
Write-JsonFile -Value $catalog -Path $OutputPath
$catalog | ConvertTo-Json -Depth 100
