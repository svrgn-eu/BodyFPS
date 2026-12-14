# Export a sanitized public GitHub tree from HEAD and verify all public hygiene rules.
# Provides zero-Python parity with export_public_tree.py + verify_public_hygiene.py for Windows CI runners.
param(
    [Parameter(Mandatory = $false)]
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path,

    [Parameter(Mandatory = $false)]
    [string]$OutDir = "bin/public_tree",

    [Parameter(Mandatory = $false)]
    [switch]$StrictRelease
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoResolved = (Resolve-Path -LiteralPath $RepoRoot).Path
$outResolved = if ([System.IO.Path]::IsPathRooted($OutDir)) {
    [System.IO.Path]::GetFullPath($OutDir)
} else {
    [System.IO.Path]::GetFullPath((Join-Path $repoResolved $OutDir))
}

if ($outResolved.TrimEnd('\', '/') -ieq $repoResolved.TrimEnd('\', '/')) {
    throw "-OutDir cannot be the repository root itself."
}

$excludedExact = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
@(
    "AGENTS.md",
    ".ai-domains",
    ".ai-skills",
    "00 Copy_AI_Knowledge.bat",
    ".gitlab-ci.yml",
    "img/Female Basemesh for sculpting - UPDATED.blend",
    "img/Side View.jpg",
    "img/Back View.jpg",
    "img/Front View.jpg",
    "img/Top View.jpg",
    "img/Hand Detail.jpg",
    "img/human-female-low-poly-base-mesh-3d-model-342d8ebc42.webp",
    "img/thumbnail_9f17e752-6f21-4005-b9fe-e81c5738823f.png.512x512_q85_crop-,.jpg.webp"
) | ForEach-Object { [void]$excludedExact.Add($_) }

$excludedPrefixes = @(".agents/", ".git/", "bin/", "TestResults/")
$excludedDirParts = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
@(".godot", "bin", "obj", "__pycache__") | ForEach-Object { [void]$excludedDirParts.Add($_) }
$excludedSuffixes = @(".blend1", ".blend2", ".pyc", ".tmp")

function Test-ExcludedPath([string]$RelPosix) {
    $norm = $RelPosix.Replace('\', '/')
    while ($norm.StartsWith("./", [System.StringComparison]::Ordinal)) {
        $norm = $norm.Substring(2)
    }
    if ($excludedExact.Contains($norm)) { return $true }
    foreach ($p in $excludedPrefixes) {
        if ($norm.StartsWith($p, [System.StringComparison]::Ordinal)) { return $true }
    }
    foreach ($part in $norm.Split('/')) {
        if ($excludedDirParts.Contains($part)) { return $true }
    }
    $low = $norm.ToLowerInvariant()
    foreach ($s in $excludedSuffixes) {
        if ($low.EndsWith($s, [System.StringComparison]::Ordinal)) { return $true }
    }
    return $false
}

if (Test-Path -LiteralPath $outResolved) {
    Remove-Item -LiteralPath $outResolved -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $outResolved | Out-Null

$psi = [System.Diagnostics.ProcessStartInfo]::new()
$psi.FileName = "git"
$psi.Arguments = "-C `"$repoResolved`" ls-tree -r -z --name-only HEAD"
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.UseShellExecute = $false
$psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8

$proc = [System.Diagnostics.Process]::Start($psi)
$rawOut = $proc.StandardOutput.ReadToEnd()
$rawErr = $proc.StandardError.ReadToEnd()
$proc.WaitForExit()
if ($proc.ExitCode -ne 0) {
    throw "git ls-tree HEAD failed (exit $($proc.ExitCode)): $rawErr"
}

$exportedCount = 0
foreach ($entry in $rawOut.Split([char]0)) {
    if ([string]::IsNullOrEmpty($entry)) { continue }
    $relPosix = $entry.Replace('\', '/')
    if (Test-ExcludedPath $relPosix) { continue }

    $srcFile = Join-Path $repoResolved ($relPosix.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path -LiteralPath $srcFile -PathType Leaf)) {
        throw "Tracked HEAD file missing in checkout: $relPosix"
    }
    $dstFile = Join-Path $outResolved ($relPosix.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    $dstParent = Split-Path -Parent $dstFile
    if (-not (Test-Path -LiteralPath $dstParent)) {
        New-Item -ItemType Directory -Force -Path $dstParent | Out-Null
    }
    Copy-Item -LiteralPath $srcFile -Destination $dstFile -Force
    $exportedCount++
}

Write-Host "[sync_public_tree] Exported $exportedCount sanitized files to $outResolved"

# --- Public Hygiene Verification (parity with verify_public_hygiene.py) ---
$violations = [System.Collections.Generic.List[string]]::new()

foreach ($reqName in @("README.md", "LICENSE", "THIRD_PARTY_NOTICES.md", "CONTRIBUTING.md")) {
    $reqPath = Join-Path $outResolved $reqName
    if (-not (Test-Path -LiteralPath $reqPath -PathType Leaf) -or ((Get-Item -LiteralPath $reqPath).Length -eq 0)) {
        $violations.Add("Missing or empty mandatory root governance file: $reqName")
    }
}

$licPath = Join-Path $outResolved "LICENSE"
if (Test-Path -LiteralPath $licPath) {
    $licTxt = [System.IO.File]::ReadAllText($licPath, [System.Text.Encoding]::UTF8)
    if ($licTxt -notmatch "MIT") {
        $violations.Add("LICENSE does not declare the MIT License.")
    }
}

$notPath = Join-Path $outResolved "THIRD_PARTY_NOTICES.md"
if (Test-Path -LiteralPath $notPath) {
    $notTxt = [System.IO.File]::ReadAllText($notPath, [System.Text.Encoding]::UTF8)
    if (($notTxt -notmatch "CC-BY 3\.0") -or ($notTxt -notmatch "Eliber")) {
        $violations.Add("THIRD_PARTY_NOTICES.md must contain both 'CC-BY 3.0' and 'Eliber'.")
    }
}

$forbiddenExact = @(
    "AGENTS.md",
    ".ai-domains",
    ".ai-skills",
    "00 Copy_AI_Knowledge.bat",
    ".gitlab-ci.yml",
    "export_credentials.cfg",
    ".env",
    "secrets.yaml",
    "res/models/FemaleBaseMesh.20161205.blend",
    "res/models/FemaleBaseMesh.20261206.blend",
    "doc/features/review/Code Review Prompt.txt",
    "img/Female Basemesh for sculpting - UPDATED.blend",
    "img/Side View.jpg",
    "img/Back View.jpg",
    "img/Front View.jpg",
    "img/Top View.jpg",
    "img/Hand Detail.jpg",
    "img/human-female-low-poly-base-mesh-3d-model-342d8ebc42.webp",
    "img/thumbnail_9f17e752-6f21-4005-b9fe-e81c5738823f.png.512x512_q85_crop-,.jpg.webp"
)
foreach ($relForb in $forbiddenExact) {
    $forbCandidate = Join-Path $outResolved ($relForb.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    if (Test-Path -LiteralPath $forbCandidate) {
        $violations.Add("Forbidden file present: $relForb")
    }
}
if (Test-Path -LiteralPath (Join-Path $outResolved ".agents")) {
    $violations.Add("Forbidden directory present: .agents/")
}

$binaryExts = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
@(
    ".blend", ".blend1", ".blend2", ".glb", ".gltf", ".png", ".jpg", ".jpeg", ".webp",
    ".zip", ".gz", ".tar", ".exe", ".dll", ".pck", ".uid", ".bin", ".pdb", ".pyc", ".pyo",
    ".so", ".dylib", ".woff", ".woff2", ".ttf"
) | ForEach-Object { [void]$binaryExts.Add($_) }

# Construct denylist patterns from substrings so this file never self-matches.
$denylist = @(
    @{ Label = "private_fqdn"; Regex = [regex]::new(('\.' + 'fri' + 'tz\.' + 'box'), [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) },
    @{ Label = "rfc1918_192_168"; Regex = [regex]::new(('\b192' + '\.168\.\d{1,3}\.\d{1,3}\b')) },
    @{ Label = "rfc1918_10_subnet"; Regex = [regex]::new(('(?<!MinimumVisualStudioVersion = )\b10' + '\.\d{1,3}\.\d{1,3}\.\d{1,3}\b')) },
    @{ Label = "workstation_vault_path"; Regex = [regex]::new(('D:\\' + 'Da' + 'ta\\' + 'One' + 'Drive'), [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) },
    @{ Label = "baget_secret_token"; Regex = [regex]::new(('BAGET' + '_' + 'API_KEY')) },
    @{ Label = "github_pat_assignment"; Regex = [regex]::new(('GITHUB' + '_PAT' + '=')) }
)

$selfVerifyPy = "helpers/release/verify_public_hygiene.py"
$selfSyncPs1 = "helpers/release/sync_public_tree.ps1"

foreach ($file in Get-ChildItem -LiteralPath $outResolved -Recurse -File -Force) {
    $rel = $file.FullName.Substring($outResolved.TrimEnd('\', '/').Length + 1).Replace('\', '/')
    $ext = $file.Extension
    if ($ext -ieq ".blend1" -or $ext -ieq ".blend2") {
        $violations.Add("Forbidden backup file extension: $rel")
        continue
    }
    if ($rel -eq $selfVerifyPy -or $rel -eq $selfSyncPs1) { continue }
    if ($binaryExts.Contains($ext)) { continue }

    $lines = [System.IO.File]::ReadAllLines($file.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Length; $i++) {
        $ln = $lines[$i]
        foreach ($rule in $denylist) {
            if ($rule.Regex.IsMatch($ln)) {
                $preview = $ln.Trim()
                if ($preview.Length -gt 120) { $preview = $preview.Substring(0, 120) }
                $violations.Add("Regex leak ($($rule.Label)) in ${rel}:$($i + 1): $preview")
            }
        }
    }
}

if ($StrictRelease) {
    $ongoingDir = Join-Path $outResolved "doc\features\ongoing"
    if (Test-Path -LiteralPath $ongoingDir) {
        $ongoingFiles = @(Get-ChildItem -LiteralPath $ongoingDir -Filter "*.md" -File)
        if ($ongoingFiles.Count -gt 0) {
            $violations.Add("doc/features/ongoing/ must be empty.")
        }
    }
    $reviewDir = Join-Path $outResolved "doc\features\review"
    if (Test-Path -LiteralPath $reviewDir) {
        $reviewFiles = @(Get-ChildItem -LiteralPath $reviewDir -File)
        if ($reviewFiles.Count -gt 0) {
            $violations.Add("doc/features/review/ contains unexpected files: $($reviewFiles.Name -join ', ')")
        }
    }
}

if ($violations.Count -gt 0) {
    Write-Error ("[sync_public_tree] Hygiene verification FAILED with $($violations.Count) violation(s):`n  - " + ($violations -join "`n  - "))
    exit 1
}

Write-Host "[sync_public_tree] PASS (root=$outResolved, strict_release=$StrictRelease)"
exit 0
