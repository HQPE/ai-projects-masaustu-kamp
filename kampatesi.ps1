<#
    Kamp Ateşi: sen çalıştıkça büyüyen piksel ateş, odak sayacı (ai-projects-masaustu-kamp)
    Kurulum gerektirmez. Başlatmak için KampAtesi.vbs dosyasına çift tıkla; kapatmak için sağ alttaki simgeden "Çıkış".
#>
param([switch]$Yukle)   # -Yukle: yalnızca derler, pencereyi açmaz (denemeler için)
$ErrorActionPreference = 'Stop'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
try {
    $src = [IO.File]::ReadAllText((Join-Path $Here 'KampAtesi.cs'), [Text.Encoding]::UTF8)
    Add-Type -TypeDefinition $src -Language CSharp -ReferencedAssemblies System.Windows.Forms, System.Drawing, System.Core -IgnoreWarnings
    $app = [KampAtesiApp.App]
    if ($Yukle) { return $app }
    [void]$app.GetMethod('Run').Invoke($null, @($MyInvocation.MyCommand.Path))
} catch {
    if ($Yukle) { throw }
    Add-Content -LiteralPath (Join-Path $Here 'kampatesi-hata.log') -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + ($_ | Out-String)) -Encoding UTF8
}