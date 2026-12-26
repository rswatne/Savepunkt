# Savepunkt code map

Savepunkt.csproj is the Visual Studio entry point and version source. The net48 SDK project embeds loose XAML, game and application data, and license text in one Windows executable. C# files share a partial Savepunkt class. State and UI references are still shared across modules.

| Task | Open first |
| --- | --- |
| Launch, runtime resources, event wiring | App.cs, MainWindow.xaml.cs |
| Layout and glass styles | MainWindow.xaml, App.xaml, Views/*.xaml |
| Colors and Windows chrome | Themes/Light.xaml, Dark.xaml, Theme.cs |
| Selection, custom files, profiles | Features/CustomSources.cs, SourceTree.cs, SourceList.cs, Profiles.cs |
| Discovery | Features/FindGames.cs, GameDatabase.cs, GameLibrary.cs, SaveDetector.cs, Applications.cs |
| Preview and progress | Core/Plan.cs, Features/Preview.cs |
| Copy and restore | Core/BackupEngine.cs, RestoreEngine.cs, Paths.cs, SmartBackup.cs |
| ZIP, comparison and cleanup | Core/ZipExport.cs, Verification.cs, Features/Retention.cs |
| Portable settings and schedules | Core/Storage.cs, Options.cs, Scheduler.cs, Features/Preferences.cs |
| Single running copy, drive identity, results per profile and drive | Core/SingleInstance.cs, Volumes.cs, BackupResults.cs, Tests/FoundationTests.cs |
| Profile schedules, hidden run, Windows task | Core/ProfileSchedule.cs, WindowsTask.cs, Features/ScheduleEditor.cs, Tests/ScheduleTests.cs |
| Backup drives, waiting copies, connection prompt | Core/BackupDrives.cs, Features/DrivePrompt.cs, Tests/DriveTests.cs |
| Quick guide, first start, help marks | Features/QuickGuide.cs, Tests/GuideTests.cs |
| Protection status and quick check | Core/ProtectionStatus.cs, Features/Dashboard.cs, Tests/StatusTests.cs |
| Dashboard, tray, releases | Features/Dashboard.cs, Desktop.cs, Updates.cs |
| Tests | Tests/Runner.cs, LegacyTests.cs, FeatureTests.cs, CustomSourceTests.cs |
| Game library, health, timeline and duplicates | Features/Library.cs, Core/GameSnapshots.cs |
| Profile editing and automatic rules | Features/ProfileEditor.cs, ExitRules.cs, LiveBackup.cs, Protection.cs, Core/ProfileBackup.cs |
| Game actions, encrypted exports and Explorer | Features/GameActions.cs, ArchiveTools.cs |
| Restore conflicts and safety copies | Core/SafeRestore.cs, Tests/LibraryTests.cs |
| Installer and artifacts | Installer/Savepunkt.iss, Migration.iss, MoveWizard.iss, Tests/Migration.ps1, package.ps1, release.ps1 |

App.xaml holds a shared resource dictionary inserted into the main window before parsing. Dynamic resources use the same keys in both themes. Keep resource basenames unique. Some dialogs are built in C# using Views/Dialogs.cs.

Savepunkt.tsv records base64 SHA-256 and a drive-relative path. Keep compatible reads, link checks and preservation of existing files. Test with synthetic sources and separate restore targets.

The build, test, package and release commands are documented in README.md. A normal build needs no installer compiler. For small changes use the incremental build. Avoid reading generated binaries, db and unrelated modules.
