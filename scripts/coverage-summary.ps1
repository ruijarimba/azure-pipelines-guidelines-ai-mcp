<#
.SYNOPSIS
Summarizes production coverage from Coverlet JSON reports.
.DESCRIPTION
Merges line hits by repository-relative source path and line number. Merges branch hits
by module, source, type, method, and Coverlet branch identity. Use reports from the same
build and run settings; this script rejects conflicting branch identities for a method.
Pass a fresh results directory containing one coverage.json per test project. The host
launch checks run in separate processes and are not included unless instrumented separately.
.EXAMPLE
pwsh .\scripts\coverage-summary.ps1 -ResultsDirectory .artifacts\coverage
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$ResultsDirectory
)

$ErrorActionPreference = 'Stop'
$root = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$reports = @(Get-ChildItem -LiteralPath $ResultsDirectory -Filter 'coverage.json' -Recurse -File)
if ($reports.Count -eq 0) {
    throw "No Coverlet JSON reports found in '$ResultsDirectory'."
}

$lines = [System.Collections.Generic.Dictionary[string, bool]]::new([StringComparer]::Ordinal)
$branches = [System.Collections.Generic.Dictionary[string, bool]]::new([StringComparer]::Ordinal)
$methodBranches = [System.Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)

foreach ($report in $reports) {
    $modules = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json -AsHashtable
    foreach ($module in $modules.Keys) {
        foreach ($document in $modules[$module].Keys) {
            $source = [System.IO.Path]::GetFullPath($document, $root)
            $relative = [System.IO.Path]::GetRelativePath($root, $source).Replace('\', '/')
            if ([OperatingSystem]::IsWindows()) {
                $relative = $relative.ToLowerInvariant()
            }
            if (-not ($relative.StartsWith('src/', [StringComparison]::Ordinal) -or
                    $relative.StartsWith('tools/', [StringComparison]::Ordinal))) {
                continue
            }

            foreach ($type in $modules[$module][$document].Keys) {
                foreach ($method in $modules[$module][$document][$type].Keys) {
                    $coverage = $modules[$module][$document][$type][$method]
                    foreach ($line in $coverage.Lines.Keys) {
                        $key = "$relative`0$line"
                        if (-not $lines.ContainsKey($key)) { $lines[$key] = $false }
                        if ($coverage.Lines[$line] -gt 0) { $lines[$key] = $true }
                    }

                    $methodKey = "$module`0$relative`0$type`0$method"
                    $identities = @($coverage.Branches | ForEach-Object {
                        "$($_.Line),$($_.Offset),$($_.EndOffset),$($_.Path),$($_.Ordinal)"
                    } | Sort-Object)
                    $fingerprint = $identities -join ';'
                    if ($methodBranches.ContainsKey($methodKey) -and $methodBranches[$methodKey] -ne $fingerprint) {
                        throw "Conflicting branch identities for '$method' in '$relative'. Use reports from the same build."
                    }
                    $methodBranches[$methodKey] = $fingerprint
                    foreach ($branch in $coverage.Branches) {
                        $key = "$methodKey`0$($branch.Line),$($branch.Offset),$($branch.EndOffset),$($branch.Path),$($branch.Ordinal)"
                        if (-not $branches.ContainsKey($key)) { $branches[$key] = $false }
                        if ($branch.Hits -gt 0) { $branches[$key] = $true }
                    }
                }
            }
        }
    }
}

if ($lines.Count -eq 0) {
    throw 'The reports contain no production source lines under src or tools.'
}

$coveredLines = @($lines.Values | Where-Object { $_ }).Count
$coveredBranches = @($branches.Values | Where-Object { $_ }).Count
Write-Output "Reports: $($reports.Count)"
Write-Output ('Lines: {0}/{1} ({2:N2}%)' -f $coveredLines, $lines.Count, (100.0 * $coveredLines / $lines.Count))
if ($branches.Count -gt 0) {
    Write-Output ('Branches: {0}/{1} ({2:N2}%)' -f $coveredBranches, $branches.Count, (100.0 * $coveredBranches / $branches.Count))
} else {
    Write-Output 'Branches: no branch data'
}
