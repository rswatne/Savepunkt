$c="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$c\csc.exe" /nologo /win32icon:Savepunkt.ico /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:Microsoft.VisualBasic.dll /r:System.Xml.dll /r:System.Web.Extensions.dll /resource:applications.json,applications /target:winexe /out:Savepunkt-1.2.0.exe /r:"$c\WPF\PresentationFramework.dll" /r:"$c\WPF\PresentationCore.dll" /r:"$c\WPF\WindowsBase.dll" /r:System.Xaml.dll /resource:db,db /resource:LICENSE,license Savepunkt-1.2.0.cs BackupTools.cs FeatureTests.cs CustomSources.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
