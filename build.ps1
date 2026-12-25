param([string]$Compiler = 'gcc.exe', [string]$OfflineArchive)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($OfflineArchive) { $OfflineArchive = (Resolve-Path -LiteralPath $OfflineArchive).Path }
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    function Invoke-CSharpBuild([string[]]$Options) {
        $flags = @($Options | Where-Object { $_.StartsWith('/') })
        $sources = @($Options | Where-Object { !$_.StartsWith('/') })
        & $csc /nologo /optimize+ /warnaserror+ @flags @sources
        if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed.' }
    }
    foreach ($dir in @('build','dist')) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }
    $shared = @('src\KeyboardSwitch.cs','src\Hardware.cs')
    $common = @('/t:winexe','/platform:x86') + $shared
    Invoke-CSharpBuild ($common + @('/out:build\Laptop Keyboard Toggle.exe'))
    Invoke-CSharpBuild ($common + @('/define:AUTOMATIC','/main:Automatic','/out:build\Automatic Keyboard Switching.exe','src\Automatic.cs'))
    Invoke-CSharpBuild @('/t:winexe','/platform:x64','/out:build\Laptop Keyboard Shortcut.exe','src\SwitchLauncher.cs')
    Invoke-CSharpBuild ($shared + @('/t:exe','/main:ConnectionTests','/define:AUTOMATIC','/out:build\Tests.exe','src\Automatic.cs','src\Pairing.cs','tests\ConnectionTests.cs'))
    & .\build\Tests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

    & $Compiler -m32 -shared -DINTERCEPTION_EXPORT -O2 -Wall -static-libgcc -o build\AcerFilter.dll native\interception.c
    if ($LASTEXITCODE -ne 0) { throw 'Use an x86 MinGW compiler.' }
    $bin = [IO.File]::ReadAllBytes((Resolve-Path 'build\AcerFilter.dll').Path)
    if ([BitConverter]::ToUInt16($bin, [BitConverter]::ToInt32($bin,60)+4) -ne 0x14c) { throw 'AcerFilter.dll must be x86.' }
    $inputs = @('build\AcerFilter.dll','build\Laptop Keyboard Toggle.exe','build\Automatic Keyboard Switching.exe',
        'build\Laptop Keyboard Shortcut.exe','README.md','THIRD-PARTY.md','licenses\LGPL-3.0.txt','licenses\GPL-3.0.txt')
    $resources = foreach ($file in $inputs) { "/resource:$file,$(Split-Path $file -Leaf)" }
    $setup = 'dist\LaptopKeyboardSwitch-Setup.exe'
    Invoke-CSharpBuild ($shared + $resources + @('/t:winexe','/platform:x64','/main:Installer','/define:SETUP',
        "/out:$setup",'/r:System.IO.Compression.dll','/r:Microsoft.CSharp.dll','src\Setup.cs','src\Pairing.cs','src\DriverPackage.cs','src\Installer.cs'))
    $arguments = '--verify'
    if ($OfflineArchive) { $arguments += ' "' + (Resolve-Path -LiteralPath $OfflineArchive).Path + '"' }
    $check = Start-Process -FilePath (Resolve-Path $setup).Path -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'build\check.txt' -RedirectStandardError 'build\error.txt'
    Get-Content 'build\check.txt'
    if ($check.ExitCode -ne 0) { throw "Installer verification failed. $(Get-Content 'build\error.txt' -Raw)" }
    $digest = (Get-FileHash -Algorithm SHA256 -LiteralPath $setup).Hash.ToLowerInvariant()
    Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Encoding ascii -Value "$digest  LaptopKeyboardSwitch-Setup.exe"
    Get-Content 'dist\SHA256SUMS.txt'
} finally { Pop-Location }
