param([switch]$Check,[string]$PreviewEncoder,[switch]$Icons,[switch]$WindowSmoke)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $sources = @('Desktop.cs','Motion.cs','Drawing.cs','Five.cs','Kinematics.cs','WindowMap.cs','Roaming.cs','Studio.cs','Decor.cs','Furnishings.cs')
    $sources += 'MinecraftArt.cs','Interiors.cs','UiMap.cs','Roll.cs','Construction.cs','Sofa.cs','Windmill.cs','CalculatorPlay.cs','Icons.cs'
    $sources += 'Sparring.cs','Life.cs','House.cs','Stairs.cs','Pastimes.cs','Animals.cs','AnimalRenderer.cs'
    $wpf = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\WPF'
    $flags = @('/nologo','/codepage:65001','/optimize+','/win32manifest:app.manifest','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.IO.Compression.dll')
    foreach ($assembly in @('UIAutomationClient.dll','UIAutomationTypes.dll','WindowsBase.dll')) {
        $flags += ('/reference:' + (Join-Path $wpf $assembly))
    }
    if ($Icons -or !(Test-Path -LiteralPath 'FiveColors.ico')) {
        & $compiler @flags /out:tests\IconDesign.exe @sources tools\IconDesign.cs
        if ($LASTEXITCODE -ne 0) { throw 'Icon designer build failed' }
        & .\tests\IconDesign.exe
        if ($LASTEXITCODE -ne 0) { throw 'Icon export failed' }
    }
    $flags += @('/win32icon:FiveColors.ico','/resource:FiveColors.ico,LittleCoal.FiveColors.ico')
    if ($WindowSmoke) {
        & $compiler @flags /out:tests\WindowSmoke.exe @sources tests\WindowSmoke.cs
        if ($LASTEXITCODE -ne 0) { throw 'Window smoke build failed' }
        & .\tests\WindowSmoke.exe
        if ($LASTEXITCODE -ne 0) { throw 'Window smoke test failed' }
    }
    if ($Check) {
        & $compiler @flags /out:tests\Check.exe @sources tests\Check.cs tests\MotionChecks.cs tests\WindowChecks.cs tests\StudioChecks.cs tests\InsideChecks.cs tests\UiChecks.cs tests\ClimbChecks.cs tests\CreativeChecks.cs tests\SparChecks.cs tests\LifeChecks.cs
        if ($LASTEXITCODE -ne 0) { throw 'Check build failed' }
        if ($PreviewEncoder) { & .\tests\Check.exe $PreviewEncoder }
        else { & .\tests\Check.exe }
        if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
    } elseif (!$WindowSmoke) {
        & $compiler @flags /target:winexe /out:StickFigure.exe @sources Program.cs
        if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    }
} finally {
    Pop-Location
}
