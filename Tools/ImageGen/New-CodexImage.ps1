<#
.SYNOPSIS
  Generates one image with Codex CLI's built-in image tool, signed in with the owner's ChatGPT plan (no API key,
  no separate billing), and saves it to -Out.

.DESCRIPTION
  Codex runs read-only and is told not to run commands: on Windows its sandbox cannot copy files anyway. Codex keeps
  every generated image under ~/.codex/generated_images; this script picks up the newest one made during the call,
  checks it is a real PNG and copies it to -Out. Images count against the ChatGPT plan's usage limits.

  Exit codes: 0 ok, 2 image tool unavailable or limit reached, 3 no image produced, 4 Codex missing or not signed in.

.EXAMPLE
  ./New-CodexImage.ps1 -Prompt "A seamless parchment texture, warm cream, no text" -Out SourceAssets/Generated/Images/UI/T_Parchment.png
#>
param(
    [Parameter(Mandatory)] [string] $Prompt,
    [Parameter(Mandatory)] [string] $Out,
    [string[]] $Reference = @(),     # optional image(s) to attach (style or edit reference)
    [int] $TimeoutSec = 600
)

$ErrorActionPreference = 'Stop'
if (-not (Get-Command codex.cmd -ErrorAction SilentlyContinue)) { Write-Output "FAIL codex.cmd not found (npm install -g @openai/codex)"; exit 4 }

$genRoot = Join-Path $env:USERPROFILE '.codex\generated_images'
$work = Join-Path ([IO.Path]::GetTempPath()) ("codex_img_" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
$started = Get-Date

$full = @"
Use your built-in image generation tool to create exactly ONE image. Do not run any shell commands, do not write,
save or copy any file, and do not use any API key or download: only generate the image.
If the built-in image generation tool is not available, or a usage limit stops you, reply exactly
IMAGE_TOOL_UNAVAILABLE followed by the reason, and stop.

The image:
$Prompt
"@

$codexArgs = @('exec', '-C', $work, '--skip-git-repo-check', '--sandbox', 'read-only', '--ephemeral', '--color', 'never', '-o', (Join-Path $work 'last.txt'))
foreach ($r in $Reference) { $codexArgs += @('-i', (Resolve-Path $r).Path) }
$codexArgs += '-'

$job = Start-Job -ScriptBlock { param($a, $p) $p | & codex.cmd @a 2>&1 | Out-String } -ArgumentList (, $codexArgs), $full
if (-not (Wait-Job $job -Timeout $TimeoutSec)) { Stop-Job $job; Write-Output "FAIL timed out after $TimeoutSec s"; exit 3 }
$log = Receive-Job $job; Remove-Job $job
$last = if (Test-Path (Join-Path $work 'last.txt')) { Get-Content -Raw (Join-Path $work 'last.txt') } else { '' }
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue

if ($last -match 'IMAGE_TOOL_UNAVAILABLE' -or $log -match 'Not logged in') {
    Write-Output ("FAIL image tool unavailable: " + ($last.Trim() -replace '\s+', ' '))
    if ($log -match 'Not logged in') { exit 4 } else { exit 2 }
}

# Codex keeps each session's images in a folder named after the session id, which it prints ("session id: ...").
# Take the image from this call's own folder, so calls running in parallel never pick up each other's images.
$img = $null
if ($log -match 'session id:\s*([0-9a-fA-F-]{36})') {
    $own = Join-Path $genRoot $Matches[1]
    if (Test-Path $own) {
        $img = Get-ChildItem -File $own -Include *.png, *.jpg, *.jpeg, *.webp -Recurse -ErrorAction SilentlyContinue |
               Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
}
if (-not $img) {
    # no session id in the log: the newest image since the call started (safe only when calls run one at a time)
    $img = Get-ChildItem -Recurse -File $genRoot -Include *.png, *.jpg, *.jpeg, *.webp -ErrorAction SilentlyContinue |
           Where-Object { $_.LastWriteTime -ge $started } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
}
if (-not $img) { Write-Output ("FAIL no image produced. Codex said: " + ($last.Trim() -replace '\s+', ' ')); exit 3 }

$outFull = [IO.Path]::GetFullPath($Out)
New-Item -ItemType Directory -Force (Split-Path $outFull -Parent) | Out-Null
Copy-Item $img.FullName $outFull -Force

Add-Type -AssemblyName System.Drawing
try { $bmp = [System.Drawing.Image]::FromFile($outFull); $size = "$($bmp.Width)x$($bmp.Height)"; $bmp.Dispose() }
catch { Write-Output "FAIL the file is not a readable image: $outFull"; exit 3 }
Write-Output "ok $outFull $size"
exit 0
