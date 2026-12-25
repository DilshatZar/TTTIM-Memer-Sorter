param(
    [ValidateSet('Status','Before','After')][string]$Mode = 'Status',
    [string]$File,
    [ValidateSet('Debug','Staging','Release')][string]$Configuration = 'Debug'
)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'Reference\Before'
$items = @(Get-ChildItem -LiteralPath $root -File -Recurse -Force)
$count = 0
$failed = 0
$summary = @{}
foreach ($item in $items) {
    $name = $item.FullName.Substring($root.Length + 1)
    $relative = $name.Substring(0,$name.Length - 4)
    if ($File -and $relative -ne $File.Replace('/','\')) { continue }
    $count++
    $actual = Join-Path $PSScriptRoot $relative
    $before = [IO.File]::ReadAllText($item.FullName)
    $expected = Join-Path $PSScriptRoot "Reference\After\$name"
    $variant = Join-Path $PSScriptRoot "Reference\$Configuration\$name"
    if (Test-Path -LiteralPath $variant -PathType Leaf) { $expected = $variant }
    $after = [IO.File]::ReadAllText($expected)
    $value = if (Test-Path -LiteralPath $actual -PathType Leaf) { [IO.File]::ReadAllText($actual) } else { $null }
    $state = if ($null -eq $value) { 'MISSING' }
        elseif ($value -ceq $before -and $before -ceq $after) { 'FIXED' }
        elseif ($value -ceq $before) { 'BEFORE' }
        elseif ($value -ceq $after) { 'AFTER' }
        else { 'OTHER' }
    $summary[$state]++
    $bad = $state -in 'OTHER','MISSING' -or ($Mode -eq 'Before' -and $state -eq 'AFTER') -or
        ($Mode -eq 'After' -and $state -eq 'BEFORE')
    if ($bad) { $failed++ }
    if ($bad -or $File -or ($Mode -eq 'Status' -and $state -ne 'FIXED')) {
        '{0,-8} {1}' -f $state,$relative
    }
}
if (!$count) { throw 'No reference found. Use a relative path such as Basic\01_Counter.cs' }
$summary.GetEnumerator() | Sort-Object Name | ForEach-Object { '{0}: {1}' -f $_.Key,$_.Value }
Write-Output "Checked: $count   Mismatches: $failed"
if ($failed) { exit 1 }
