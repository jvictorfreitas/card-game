$ErrorActionPreference = 'Stop'
foreach ($cmd in @('git','dotnet','ollama','nvidia-smi')) {
  if (Get-Command $cmd -ErrorAction SilentlyContinue) { Write-Host "OK: $cmd" } else { Write-Warning "Ausente: $cmd" }
}
if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks }
if (Get-Command ollama -ErrorAction SilentlyContinue) { ollama list }
if (Get-Command nvidia-smi -ErrorAction SilentlyContinue) { nvidia-smi }
