param(
    [Parameter(Mandatory)][string]$Lease,
    [string]$Inputs = (Join-Path $PSScriptRoot 'comandos.csv'),
    [string]$Zone,
    [switch]$OnlyTrace
)
$ErrorActionPreference = 'Stop'
$folder = (Resolve-Path -LiteralPath $Lease).Path
if ($folder -notlike 'C:\sweet-temp\?*') { throw 'Informe a reserva própria do MCP storage.' }
$work = Join-Path $folder ('fng-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$env:TEMP = $env:TMP = $folder
$env:DOTNET_PROCESSOR_COUNT = '2'
$game = Split-Path -Parent $PSScriptRoot
$launch = Join-Path (Split-Path -Parent $game) 'Invoke-QuietTask.ps1'
function Invoke-TrainingStep([string]$stage,[string[]]$parameters) {
    $result = @{Code=-1}
    & $launch {
        $ErrorActionPreference = 'Continue'
        & dotnet @parameters 1> "$work\$stage.out" 2> "$work\$stage.err"
        $result.Code = $LASTEXITCODE
    }
    Get-Content "$work\$stage.err"
    Get-Content "$work\$stage.out" -Tail 24
    if ($result.Code -ne 0) { throw "$stage exit=$($result.Code)" }
}
$build = @('build', "$PSScriptRoot\Partida.csproj", '-c', 'Release', '--artifacts-path', "$work\artifacts",
    '--disable-build-servers','-m:1','-p:UseSharedCompilation=false','-p:NuGetAudit=false',
    "-p:RestoreSources=$env:USERPROFILE\.nuget\packages",
    '-p:HelengineSceneCook=true','-p:HelengineCharacterPhysics=true','-p:HelengineFloat3=true',
    '-p:HelengineRealStorageBits=32','-p:HelengineRealArithmeticBits=32')
Invoke-TrainingStep 'build' $build
$assembly = "$work\artifacts\bin\Partida\release\Cod4Partida.dll"
if ($Zone) {
    foreach($pair in @(@('objects','--prepare'),@('yard','--prepare-yard'),@('course','--prepare-course'),@('bridge','--prepare-bridge'))) {
        $target = "$game\private\fng-$($pair[0])"
        if (!(Test-Path -LiteralPath $target)) {
            Invoke-TrainingStep $pair[0] @($assembly,$pair[1],$Zone,$target,$game)
        }
    }
}
$play = @($assembly,$game,"$work\shaders",$Inputs,"$work\trace.csv")
if (!$OnlyTrace) { $play += "$work\partida.mp4" }
Invoke-TrainingStep 'partida' $play
Get-FileHash "$work\trace.csv"
Write-Output $work
