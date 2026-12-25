$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot ('Extra-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$sample = "public class Sample`r`n{`r`n    public void Reset() => X = 0;`r`n    public int X;`r`n}`r`n"
$utf = New-Object Text.UTF8Encoding($false)
foreach ($sub in 'Enabled','Enabled\bin','Enabled\obj','NoConfig') {
    $dir = [IO.Directory]::CreateDirectory((Join-Path $folder $sub))
    [IO.File]::WriteAllText((Join-Path $dir.FullName 'Sample.cs'),$sample,$utf)
}
$enabled = Join-Path $folder 'Enabled'
[IO.File]::WriteAllText((Join-Path $enabled '.tttim-sort'),'on',$utf)
[IO.File]::WriteAllText((Join-Path $enabled 'Long.cs'),$sample + '//' + ('x' * 1000010),$utf)
Write-Output $folder
