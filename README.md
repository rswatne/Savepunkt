# Savepunkt 1.0.2

Savepunkt is a portable Windows app for backing up game saves, application settings and personal projects. Preview your selection, copy it to a separate drive and verify the files with SHA-256.

[**Windows EXE**](dist/Savepunkt-1.0.2.exe) · [**Portable ZIP**](dist/Savepunkt-1.0.2-portable.zip) · [SHA-256 checksums](dist/SHA256SUMS.txt) · [Save Detector preview](docs/Save-Detector.png)

[![Donate with PayPal](docs/donate.svg)](https://www.paypal.com/donate/?business=3VU6UEE3E5K6Q&no_recurring=0&item_name=development&currency_code=NOK)

![Savepunkt with example folders](docs/Savepunkt-1.0.2-light.png)

![Nordic Blue in dark mode](docs/Savepunkt-1.0.2-dark.png)

## Changes in 1.0.2

Light mode uses softer blue and lavender gradients. Nordic Blue accents adapt to both light and dark mode. The backup format is unchanged. See the [changelog](CHANGELOG.md).

## Changes in 1.0.1

Settings includes a Support Savepunkt card. Donate with PayPal opens an external page in your default browser. The button stays disabled when no valid donation URL is configured at build time. The donation page uses NOK.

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

The script produces Savepunkt-1.0.2.exe in the repository root. Prebuilt downloads are in dist.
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

## Portable mode

Extract the entire portable ZIP to a writable folder. Keep Data and its Savepunkt.portable marker beside the executable. The title bar shows Portable when enabled. A fresh portable package has no personal profiles or history.

To bring existing settings, copy the regular executable to a new writable folder on the USB drive. Run it on your original PC. Open Settings > Portable mode > Turn on, confirm and reopen the app. The original local files remain. If Data already contains settings, those are used instead of importing local data.

Turn off switches to the local store on the next launch. It does not delete portable profiles or merge them into the local store. Always close Savepunkt before unplugging the drive.

Portable settings and history contain unencrypted paths. They do not include backup content. Check source paths and select the correct destination before backup if the username or drive letters change. Use Windows migration to restore existing backups.
