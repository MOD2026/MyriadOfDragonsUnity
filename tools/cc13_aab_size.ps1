[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$AabPath
)

$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $AabPath).Path
$file = Get-Item -LiteralPath $resolved
Write-Output ("AAB path: {0}" -f $file.FullName)
Write-Output ("AAB bytes: {0}" -f $file.Length)

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($resolved)
try {
    $groups = @{}
    foreach ($entry in $zip.Entries) {
        $parts = $entry.FullName -split '/'
        $top = if ($parts.Count -gt 1) { $parts[0] } else { '(root)' }
        if (-not $groups.ContainsKey($top)) { $groups[$top] = [int64]0 }
        $groups[$top] += [int64]$entry.CompressedLength
    }
    Write-Output 'Top-level compressed bytes:'
    $groups.GetEnumerator() |
        Sort-Object Value -Descending |
        ForEach-Object { "{0}`t{1}" -f $_.Key, $_.Value }
}
finally {
    $zip.Dispose()
}
