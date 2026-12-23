# Builds Folderspell.exe with the C# compiler that is already part of Windows. Nothing to install.
#   .\build.ps1          build
#   .\build.ps1 -Test    build and run every test
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$md = "$env:WINDIR\System32\WinMetadata"
$refs = @('System.Runtime', 'System.Threading.Tasks', 'System.IO', 'System.Runtime.InteropServices.WindowsRuntime', 'System.Runtime.WindowsRuntime' | ForEach-Object { "/r:$fw\$_.dll" }) +
        @('Foundation', 'Storage', 'Media', 'Graphics', 'Data', 'Globalization', 'UI', 'AI' | ForEach-Object { "/r:$md\Windows.$_.winmd" })
function Build($kind, $out, $files, $more) {
    & "$fw\csc.exe" /nologo /optimize+ /warnaserror+ "/target:$kind" "/out:$out" $refs $more $files
    if ($LASTEXITCODE) { throw "Could not build $out" }
}
$model = '/resource:src\u2netp.onnx,u2netp.onnx'
New-Item -ItemType Directory -Force bin | Out-Null
if ($Test) {
    Build exe bin\names.exe @('src\Spells.cs', 'tests\Names.cs')
    & bin\names.exe tests\names.tsv; if ($LASTEXITCODE) { exit 1 }
    Build exe bin\jobs.exe (@(Get-ChildItem src\*.cs -Exclude Program.cs | ForEach-Object FullName) + 'tests\Jobs.cs') $model
    & bin\jobs.exe; if ($LASTEXITCODE) { exit 1 }
}
Build winexe bin\Folderspell.exe @(Get-ChildItem src\*.cs | ForEach-Object FullName) @($model, '/win32icon:src\app.ico')
"Built bin\Folderspell.exe ($([math]::Round((Get-Item bin\Folderspell.exe).Length / 1KB)) KB)"
