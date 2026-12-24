# Run with pwsh -STA after building Release. No App.Run, database or real user session.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$release=(Resolve-Path "$PSScriptRoot/../desktop/StoreManagement.Desktop/bin/Release/net10.0-windows").Path
$shared=Get-ChildItem "$env:ProgramFiles/dotnet/shared/Microsoft.AspNetCore.App/10.*" -Directory | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
foreach($lib in 'Microsoft.Extensions.DependencyInjection.Abstractions','Microsoft.Extensions.Options','Microsoft.AspNetCore.Cryptography.Internal','Microsoft.AspNetCore.Cryptography.KeyDerivation','Microsoft.Extensions.Identity.Core'){
    [void][Reflection.Assembly]::LoadFrom("$($shared.FullName)/$lib.dll")
}
foreach($lib in 'StoreManagement.Domain','Microsoft.EntityFrameworkCore','StoreManagement.Persistence','StoreManagement.Desktop'){
    $assembly=[Reflection.Assembly]::LoadFrom("$release/$lib.dll")
}
$app=[StoreManagement.Desktop.App]::new()
$app.InitializeComponent()
try {
    foreach($name in 'PosView','CustomersView','ProductsView','CashView','DashboardView','InventoryView','PurchasingView','SalesHistoryView','SalesAnalyticsView'){
        $view=$assembly.CreateInstance("StoreManagement.Desktop.Views.$name")
        $view.Measure([Windows.Size]::new(1050,700))
        $view.Arrange([Windows.Rect]::new(0,0,1050,700))
        if($name -eq 'PosView'){
            $search=$view.FindName('ProductSearch')
            $search.Text='123456789'
            if(!$view.FindName('CartGrid') -or $search.Text -ne '123456789'){throw 'POS controls failed'}
        }
        Write-Host "$name OK"
    }
    $auth=[StoreManagement.Persistence.Application.Services.AuthorizationService]::new($null)
    $control=[StoreManagement.Persistence.Application.Services.ControlService]::new($null,$auth)
    $staff=[StoreManagement.Persistence.Application.Services.StaffService]::new($null,$auth)
    $login=[StoreManagement.Desktop.LoginWindow]::new($auth)
    $main=[StoreManagement.Desktop.MainWindow]::new($staff,$null,$control)
    foreach ($window in @($main,$login)) {
        $window.Measure([Windows.Size]::new(1280,800))
        $window.Arrange([Windows.Rect]::new(0,0,1280,800))
        $window.Close()
    }
    $assembly.GetType('StoreManagement.Desktop.DeviceCheckWindow').GetMethod('CheckReceipt',[Reflection.BindingFlags]'Static, NonPublic').Invoke($null,$null)
    Write-Host 'Login, main window and test receipt OK'
    $win=[StoreManagement.Desktop.ControlWindow]::new($control,$staff)
    $win.Measure([Windows.Size]::new(860,635))
    $win.Arrange([Windows.Rect]::new(0,0,860,635))
    if($win.FindName('Tabs').Items.Count -lt 2){throw 'Missing settings tabs'}
    $win.Close()
    Write-Host 'Store controls OK'
} finally { $app.Shutdown() }
