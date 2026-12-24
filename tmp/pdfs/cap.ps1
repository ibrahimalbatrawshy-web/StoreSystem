# Run with pwsh -STA after building Release. No App.Run, database or real user session.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$release=(Resolve-Path "$PSScriptRoot/../../desktop/StoreManagement.Desktop/bin/Release/net10.0-windows").Path
$shared=Get-ChildItem "$env:ProgramFiles/dotnet/shared/Microsoft.AspNetCore.App/10.*" -Directory | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
foreach($lib in 'Microsoft.Extensions.DependencyInjection.Abstractions','Microsoft.Extensions.Options','Microsoft.AspNetCore.Cryptography.Internal','Microsoft.AspNetCore.Cryptography.KeyDerivation','Microsoft.Extensions.Identity.Core'){
    [void][Reflection.Assembly]::LoadFrom("$($shared.FullName)/$lib.dll")
}
foreach($lib in 'StoreManagement.Domain','Microsoft.EntityFrameworkCore','StoreManagement.Persistence','StoreManagement.Desktop'){
    $assembly=[Reflection.Assembly]::LoadFrom("$release/$lib.dll")
}
$app=[StoreManagement.Desktop.App]::new()
$app.InitializeComponent()
function Export-GuidePanel($win,$w,$h,$name){
$panel=$win.Content
$panel.Measure([Windows.Size]::new($w,$h))
$panel.Arrange([Windows.Rect]::new(0,0,$w,$h))
$panel.UpdateLayout()
$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(($w*2),($h*2),192,192,[Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($panel)
$e=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$st=[IO.File]::Create("$PSScriptRoot/$name.png")
try{$e.Save($st)}finally{$st.Dispose()}
}
Export-GuidePanel ($assembly.CreateInstance("StoreManagement.Desktop.DeviceCheckWindow")) 850 270 'device'
Export-GuidePanel ([StoreManagement.Desktop.OfferWindow]::new($null,[StoreManagement.Persistence.Application.DTOs.UnitOffer]::new(1,20,[StoreManagement.Domain.Catalog.SellingPlan]::new(15,3,10,$null),'2900000000018',[string[]]@(),[byte[]]@()),'قهوة')) 680 495 'offer'
