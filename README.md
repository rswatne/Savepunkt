# Savepunkt 7.4

Savepunkt is a portable Windows app for backing up game saves, application settings and personal projects. Preview your selection, copy it to a separate drive and verify the files with SHA-256.

[Download the Windows executable](dist/Savepunkt-7.4.exe?raw=true) · [Save Detector preview](docs/Save-Detector.png)

![Savepunkt with example folders](docs/Savepunkt-7.4-light.png)

## Getting started

1. Launch the app on Windows with .NET Framework 4.8.
2. Choose **Quick scan**, **Game database**, **Applications** or **Personal folders**.
3. Expand folders with **Show**, select files and choose a backup destination.
4. Use **Preview** to review the exact files, available space and possible running applications.
5. Start the backup, check the report and test a restore before reinstalling Windows.

## Building from source

Run the following command in Windows PowerShell from the repository root.

```powershell
.\build.ps1
```

The script produces Savepunkt-7.4.exe in the repository root. The prebuilt copy is in dist.

## Notes

The embedded game database is an extract of https://github.com/mtkennerly/ludusavi-manifest. See LICENSE.

The Cracked Games category identifies possible save locations by folder names. It cannot determine licensing status. Only back up files you have the right to copy. Check the file list in Preview. The filename filter excludes common executable and archive types but cannot classify every file. Standard folder selection outside this category does not apply this filter.

Backups are unencrypted. Close games and apps first. Keep the whole backup folder. Use Windows migration for mapped destinations or Restore files for manual extraction. Existing files are preserved. Application file filters are snapshots. Reopen Applications to refresh them. The CAD and alternate save location filters refresh before backup.

Profiles and history are stored under %LOCALAPPDATA%\Savepunkt. Windows dialogs, existing reports and user-defined names may use their original language.

Use Dark mode above Settings in the sidebar. The app starts in light mode and saves the selected appearance locally.





Size shows all files in the folder after profile filters. Click SIZE to refresh. An asterisk means incomplete size and N/A means unavailable. Preview shows the selected files only.





## Save Detector

Use Watch folder or Use selected folders to monitor multiple folders recursively. The live list keeps the latest 500 paths. Filters hide common noise, and game suggestions use folder names and the local game database. Review any detected files before adding their folders to the backup list.

Optional writer matching checks recent Windows Security event 4663 write records if they already exist and are accessible. No audit policy changes are made. Writer names are possible matches based on path and time. A selected process is only the trigger for exit detection.

For a one-time backup on exit, select backup sources and destination first, open Save Detector, add a monitored folder, select a running game window, enable backup on exit and confirm. Leave the detector open. The selected backup sources are copied, even if no changes were detected. Stop or close the detector before exit to disarm. Automatic backup does not run as a background service.

## Bundled executable SHA-256

    E98C8DAD378833D635D52C38DAF76B0FD8D4026882FE209A483D41D4F3826914
