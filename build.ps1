$ErrorActionPreference = 'Stop'
$roots = @('Microsoft.NET\Framework64\v4.0.30319', 'Microsoft.NET\Framework\v4.0.30319')
$compiler = $roots | ForEach-Object { Join-Path $env:WINDIR (Join-Path $_ 'csc.exe') } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) { throw 'The .NET Framework 4.x C# compiler is required.' }

Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist'))
    $arguments = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
        '/out:dist\Meilin-Desktop-Pet.exe', '/win32icon:assets\berry.ico', '/win32manifest:src\berry.manifest',
        '/resource:assets\idle.gif,idle.gif', '/resource:assets\hello.gif,hello.gif',
        '/resource:assets\sleep.gif,sleep.gif', '/resource:assets\love.gif,love.gif',
        '/resource:assets\dance.gif,dance.gif', '/resource:assets\lift.gif,lift.gif',
        '/resource:assets\walk.gif,walk.gif', '/resource:assets\berry.ico,berry.ico',
        '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll',
        'src\BerryPet.cs', 'src\PetAudio.cs')
    $audioFiles = Get-ChildItem -LiteralPath 'assets\audio' -Filter '*.wav' -File
    foreach ($file in $audioFiles) {
        $arguments += '/resource:assets\audio\' + $file.Name + ',audio.' + $file.Name
    }
    & $compiler @arguments
    if ($LASTEXITCODE -ne 0) { throw "C# compilation exited with $LASTEXITCODE." }
    Get-Item -LiteralPath 'dist\Meilin-Desktop-Pet.exe' | Select-Object FullName, Length
} finally {
    Pop-Location
}
