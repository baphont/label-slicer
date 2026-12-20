param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$fw=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wm=Join-Path $env:WINDIR 'System32/WinMetadata'
$refs=@('/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Core.dll','/r:System.IO.Compression.dll',"/r:$fw/System.Runtime.dll","/r:$fw/System.Runtime.WindowsRuntime.dll","/r:$fw/System.Runtime.InteropServices.WindowsRuntime.dll","/r:$wm/Windows.Foundation.winmd","/r:$wm/Windows.Data.winmd","/r:$wm/Windows.Storage.winmd","/r:$wm/Windows.Graphics.winmd","/r:$wm/Windows.UI.winmd");
$extra=@("/r:$fw/WPF/WindowsBase.dll","/r:$fw/WPF/ReachFramework.dll","/r:$fw/WPF/System.Printing.dll","/r:System.Xml.dll");

# QR decoding is embedded. Only a clean developer build needs the package.
$cache=New-Item -ItemType Directory -Force -Path 'out/nuget'
$package='zxing.net.0.16.11.nupkg'
$archive=Join-Path $cache.FullName $package
if(!(Test-Path -LiteralPath $archive)){
  Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/zxing.net/0.16.11/$package" -OutFile $archive
}
if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne '7D39234D668E558B3D374D18116ED57021D7C0DF482801F1E1DB4F1DB9314EC3'){
  throw 'ZXing.Net package mismatch. Check out/nuget before rebuilding.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
try {
  [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('lib/net45/zxing.dll'),(Join-Path $cache.FullName 'zxing.dll'),$true)
} finally {$zip.Dispose()}
$refs+='/r:out\nuget\zxing.dll'
$files=@('src\FamilyLabel.cs','src\BrandFont.cs','src\Ui.cs','src\Main.cs','src\Artwork.cs','src\PrintSpeed.cs','src\Identity.cs','src\Layout.cs','src\Stock.cs','src\Tea.cs','src\WindowFrame.cs')
New-Item -ItemType Directory -Path 'out' -Force | Out-Null
Add-Type -AssemblyName System.Drawing
$brand=Join-Path $PSScriptRoot 'assets/app.png'
$iconFlag=@()
if(Test-Path -LiteralPath $brand) {
$img=[Drawing.Image]::FromFile($brand)
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'out/tag.ico')))
try {
  $sizes=@(16,24,32,48,64,128,256)
  $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
  $offset=6+16*$sizes.Count
  $layers=[Collections.Generic.List[byte[]]]::new()
  foreach($size in $sizes){
    $bmp=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $m=[IO.MemoryStream]::new()
    try {
      $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
      $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
      $g.DrawImage($img,[Drawing.Rectangle]::new(0,0,$size,$size))
      $bmp.Save($m,[Drawing.Imaging.ImageFormat]::Png)
      $layers.Add($m.ToArray())
      $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0)
      $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$m.Length);$writer.Write([int]$offset)
      $offset+=$m.Length
    } finally {$m.Dispose();$g.Dispose();$bmp.Dispose()}
  }
  foreach($layer in $layers){$writer.Write([byte[]]$layer)}
} finally {$writer.Dispose();$img.Dispose()}
$iconFlag=@('/win32icon:out\tag.ico')
}

$flags=@('/resource:out\nuget\zxing.dll,zxing.dll','/resource:ZXing-LICENSE.txt,ZXing-LICENSE.txt','/resource:fonts\WAAKUFold-SemiBold.ttf,WAAKUFold-SemiBold.ttf','/resource:fonts\OFL.txt,OFL.txt','/resource:assets\light.png,light.png','/resource:assets\dark.png,dark.png','/nologo','/codepage:65001','/utf8output','/platform:x64','/optimize+') + $iconFlag
& "$fw/csc.exe" @flags /target:winexe /out:out\JCW-Label.exe @refs @extra @files
if ($LASTEXITCODE) {throw "App build failed"}
if ($Test) {
    & "$fw/csc.exe" @flags /target:exe /main:Tests /out:out\Tests.exe @refs @extra @files 'tests\Tests.cs' 'tests\FamilyTests.cs'
    if($LASTEXITCODE){throw "Test build failed"}
    & './out/Tests.exe'
    if($LASTEXITCODE){throw "Tests failed"}
}
$hash=(Get-FileHash 'out/JCW-Label.exe' -Algorithm SHA256).Hash
Set-Content -LiteralPath 'out/SHA256SUMS.txt' -Value "$hash  JCW-Label.exe" -Encoding ASCII
Write-Output "JCW-Label.exe SHA-256 $hash"
} finally {Pop-Location}
