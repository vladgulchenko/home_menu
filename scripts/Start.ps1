$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Get-HomeMenuDotnet {
    $installed = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($installed -and (& $installed.Source --list-sdks) -match '^8\.0\.' -and
        (& $installed.Source --list-runtimes) -match '^Microsoft\.WindowsDesktop\.App 8\.0\.') {
        return $installed.Source
    }

    # Изолированная копия SDK для текущего пользователя. Системный PATH не меняется.
    $version = '8.0.428'
    $root = Join-Path $env:LOCALAPPDATA 'HomeMenuCourse'
    $sdk = Join-Path $root "sdk-$version"
    $exe = Join-Path $sdk 'dotnet.exe'
    if (Test-Path -LiteralPath $exe) { return $exe }

    Write-Host 'Первый запуск. Загружаю .NET 8 с сайта Microsoft. Это может занять несколько минут.'
    $url = "https://builds.dotnet.microsoft.com/dotnet/Sdk/$version/dotnet-sdk-$version-win-x64.zip"
    $sha512 = 'cce1dc5cfb2c5b73ddd9d3658f6009deb85be3a58dbec44a6dfe3910bb32b044ad2fc6bb28c77aded70c73270a204d207fe790dcb82ffca6c7b42c1335b51c21'
    $temp = Join-Path $root ([guid]::NewGuid().ToString('N'))
    $zip = Join-Path $temp 'sdk.zip'
    $unpacked = Join-Path $temp 'sdk'
    try {
        [IO.Directory]::CreateDirectory($temp) | Out-Null
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
        $hasher = [Security.Cryptography.SHA512]::Create()
        $file = [IO.File]::OpenRead($zip)
        try {
            $digest = [BitConverter]::ToString($hasher.ComputeHash($file)).Replace('-', '')
        } finally {
            $file.Dispose()
            $hasher.Dispose()
        }
        if ($digest -ne $sha512) {
            throw 'Не совпала контрольная сумма архива .NET. Повторите запуск.'
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $unpacked)
        [IO.Directory]::Move($unpacked, $sdk)
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
    }
    return $exe
}

$dotnet = Get-HomeMenuDotnet
$project = 'src\HomeMenu.Wpf\HomeMenu.Wpf.csproj'
$bin = 'src\HomeMenu.Wpf\bin\Release\net8.0-windows'
$env:DOTNET_ROOT = Split-Path -Parent $dotnet
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$app = Join-Path $bin 'HomeMenu.Wpf.exe'
$stamp = Join-Path $bin 'startup.inputs'
# Повторный запуск без сети. Изменение исходников или состава проекта требует новой сборки.
$inputs = Get-ChildItem -LiteralPath 'src' -Recurse -File | Where-Object { $_.FullName.Substring($PWD.Path.Length) -notmatch '\\(bin|obj)\\' }
$inputs += Get-Item -LiteralPath 'Directory.Build.props'
$state = ($inputs | Sort-Object FullName | ForEach-Object {
    "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)"
}) -join "`n"
if (!(Test-Path -LiteralPath $app) -or !(Test-Path -LiteralPath $stamp) -or
    [IO.File]::ReadAllText((Resolve-Path -LiteralPath $stamp).Path) -ne $state) {
    if (Test-Path -LiteralPath $stamp) { Remove-Item -LiteralPath $stamp }
    Write-Host 'Сборка HomeMenu...'
    & $dotnet build $project -c Release -p:RestoreLockedMode=true --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать приложение.' }
    [IO.File]::WriteAllText((Join-Path $PWD $stamp), $state)
}
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
Start-Process -FilePath (Resolve-Path -LiteralPath $app).Path
