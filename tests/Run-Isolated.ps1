# Verifies CS modules only; this does not verify real base-class integration.
$ErrorActionPreference = 'Stop'
$sourceRoot = Split-Path -Parent $PSScriptRoot
$harnessPath = Join-Path ([IO.Path]::GetTempPath()) ('Chengcheng-Sprint1-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $harnessPath | Out-Null
$sourceFiles = @(
    'Devices/Actuator.cs',
    'Sensors/TempSensor.cs',
    'Sensors/HumiditySensor.cs',
    'Sensors/LoopingReadings.cs',
    'Framework/idevice.cs',
    'Framework/Isensor.cs',
    'Framework/Iactuator.cs',
    'tests/ColdStorage.Tests/Sprint1Tests.cs',
    'tests/ColdStorage.Tests/PlaybackTests.cs'
)
$compileItems = foreach ($sourceFile in $sourceFiles) {
    '<Compile Include="' + [Security.SecurityElement]::Escape((Join-Path $sourceRoot $sourceFile)) + '" />'
}
$projectText = Get-Content (Join-Path $PSScriptRoot 'ColdStorage.Tests/ColdStorage.Tests.csproj') -Raw
$reference = '<ProjectReference Include="../../ColdStorage.csproj" />'
if (-not $projectText.Contains($reference)) {
    throw 'Test project reference changed; review the isolated harness before running.'
}
$projectText = $projectText.Replace($reference, ($compileItems -join [Environment]::NewLine))
[IO.File]::WriteAllText((Join-Path $harnessPath 'Isolated.Tests.csproj'), $projectText)
[IO.File]::WriteAllText((Join-Path $harnessPath 'TestOnlyBases.cs'), @'
// TEST ONLY: no actual Device/Sensor behavior or integration is verified.
public class Device { }
public class Sensor { }
'@)
Write-Output "Isolated harness (retained for inspection): $harnessPath"
dotnet test (Join-Path $harnessPath 'Isolated.Tests.csproj') --nologo --logger 'trx;LogFileName=isolated.trx'
exit $LASTEXITCODE
