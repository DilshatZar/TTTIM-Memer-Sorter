param([switch]$PackageOnly)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -version '[18.0,19.0)' -property installationPath
if (!$vs) { throw 'Visual Studio 2026 required' }
$compiler = "$vs\MSBuild\Current\Bin\Roslyn"
if (!$PackageOnly) {
    & "$vs\MSBuild\Current\Bin\MSBuild.exe" TTTIM.MemberSorter.csproj /nologo /v:minimal /p:Configuration=Release "/p:VSInstallDir=$vs/"
    if ($LASTEXITCODE) { throw 'MSBuild failed' }
    return
}
$fx = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
New-Item -ItemType Directory -Force bin | Out-Null
$publicDir = "$vs\Common7\IDE\PublicAssemblies"
$common = @('/nologo','/langversion:latest','/optimize+',"/r:$fx\Facades\netstandard.dll",
  "/r:$publicDir\System.Text.Json.dll",
  "/r:$compiler\Microsoft.CodeAnalysis.dll","/r:$compiler\Microsoft.CodeAnalysis.CSharp.dll",
  "/r:$compiler\System.Collections.Immutable.dll","/r:$compiler\System.Memory.dll",
  'MemberSorter.cs','Scope.cs','SettingsDraft.cs','SettingsControl.cs','BatchFile.cs','BatchDialog.cs',
  '/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
& "$compiler\csc.exe" @common /out:bin\Tests.exe Tests.cs
if ($LASTEXITCODE) { throw 'Test compilation failed' }
foreach ($lib in 'Microsoft.CodeAnalysis','Microsoft.CodeAnalysis.CSharp','System.Collections.Immutable','System.Memory','System.Runtime.CompilerServices.Unsafe','System.Reflection.Metadata','System.Buffers','System.Numerics.Vectors','System.Threading.Tasks.Extensions','System.Text.Encoding.CodePages') {
    Copy-Item "$compiler\$lib.dll" bin -Force
}
foreach ($lib in 'System.Text.Json','System.Text.Encodings.Web','Microsoft.Bcl.AsyncInterfaces','System.IO.Pipelines') {
    Copy-Item "$publicDir\$lib.dll" bin -Force
}
Copy-Item "$compiler\csc.exe.config" bin\Tests.exe.config -Force
& .\bin\Tests.exe
if ($LASTEXITCODE) { throw 'Tests failed' }

Add-Type -AssemblyName WindowsBase,PresentationCore
[xml]$manifest=Get-Content extension.vsixmanifest -Raw
$icon = $manifest.PackageManifest.Metadata.Icon
if ($icon -ne 'MemberSorter.png') { throw 'Unexpected VSIX icon path' }
$target = Join-Path $PSScriptRoot 'bin\TTTIM.MemberSorter.vsix'
$package = [System.IO.Packaging.Package]::Open($target, [IO.FileMode]::Create)
try {
    foreach ($file in 'extension.vsixmanifest','bin\TTTIM.MemberSorter.dll','TTTIM.MemberSorter.pkgdef',$icon) {
        $uri = [Uri]::new('/' + [IO.Path]::GetFileName($file), [UriKind]::Relative)
        $mime = switch ([IO.Path]::GetExtension($file)) {
            '.vsixmanifest' { 'text/xml' }
            '.png' { 'image/png' }
            default { 'application/octet-stream' }
        }
        $part = $package.CreatePart($uri, $mime, [System.IO.Packaging.CompressionOption]::Maximum)
        $stream = $part.GetStream()
        try {
            $bytes = [IO.File]::ReadAllBytes((Resolve-Path $file).Path)
            $stream.Write($bytes, 0, $bytes.Length)
        } finally { $stream.Dispose() }
    }
} finally { $package.Close() }
# Validate with the same reader used by the VS 2026 installer.
$d="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\resources\app\ServiceHub\Services\Microsoft.VisualStudio.Setup.Service\VsixInstaller"
$a=[Reflection.Assembly]::LoadFrom("$d\Microsoft.VisualStudio.ExtensionEngine.dll")
$t=$a.GetType('Microsoft.VisualStudio.ExtensionManager.InstallableExtensionImpl')
$ctor=$t.GetConstructor([type[]]@([string],[Globalization.CultureInfo]))
$extension=$ctor.Invoke(@($target.ToString(),[Globalization.CultureInfo]::CurrentUICulture))
if ($extension.Header.Icon -ne $icon) { throw "VSIX Installer icon mismatch: $($extension.Header.Icon)" }
$package = [System.IO.Packaging.Package]::Open($target, [IO.FileMode]::Open, [IO.FileAccess]::Read)
try {
    $part = $package.GetPart([Uri]::new("/$icon", [UriKind]::Relative))
    if ($part.ContentType -ne 'image/png') { throw 'Invalid icon MIME type' }
    $stream = $part.GetStream()
    try {
        $decoder = [Windows.Media.Imaging.PngBitmapDecoder]::new($stream,
            [Windows.Media.Imaging.BitmapCreateOptions]::None, [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
        $frame = $decoder.Frames[0]
        if ($frame.PixelWidth -ne 128 -or $frame.PixelHeight -ne 128) { throw 'Invalid icon size' }
        Write-Output "VSIX icon OK: $icon (128x128)"
    } finally { $stream.Dispose() }
} finally { $package.Close() }
if ($extension.Header.Name -ne $manifest.PackageManifest.Metadata.DisplayName -or
    $extension.Header.Version.ToString() -ne $manifest.PackageManifest.Metadata.Identity.Version) {
    throw 'VSIX metadata mismatch'
}
Write-Output "VSIX Installer OK: $($extension.Header.Name) $($extension.Header.Version)"
Write-Output $target



