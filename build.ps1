# Builds bin\OC-deck.exe from src\*.cs with the original fonts/images embedded.
$w = $PSScriptRoot
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"
$res = Get-ChildItem "$w\res" -File | Where-Object { $_.Name -ne 'app.ico' } | ForEach-Object { "/resource:`"$($_.FullName)`",$($_.Name)" }
New-Item -ItemType Directory -Force "$w\bin" | Out-Null
$cscArgs = @('/nologo', '/target:winexe', '/optimize+', "/out:$w\bin\OC-deck.exe", "/win32icon:$w\res\app.ico",
    "/r:$wpf\PresentationFramework.dll", "/r:$wpf\PresentationCore.dll", "/r:$wpf\WindowsBase.dll", "/r:$wpf\UIAutomationClient.dll", "/r:$wpf\UIAutomationTypes.dll",
    '/r:System.Xaml.dll', '/r:System.Management.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:System.Net.Http.dll', '/r:Microsoft.CSharp.dll') +
    $res + (Get-ChildItem "$w\src\*.cs" | ForEach-Object FullName)
& "$fw\csc.exe" @cscArgs
exit $LASTEXITCODE
