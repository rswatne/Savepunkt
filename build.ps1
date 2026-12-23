$c="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$c\csc.exe" /nologo /r:System.Xml.dll /r:System.Web.Extensions.dll /resource:applications.json,applications /target:winexe /out:Savepunkt-1.0.2.exe /r:"$c\WPF\PresentationFramework.dll" /r:"$c\WPF\PresentationCore.dll" /r:"$c\WPF\WindowsBase.dll" /r:System.Xaml.dll /resource:db,db /resource:LICENSE,license Savepunkt-1.0.2.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
