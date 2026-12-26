# Changelog

## 1.0.0

First official release. Earlier numbers, up to 1.4.2, were development versions and are listed below. Their backups, profiles and settings keep working.

The version number is lower than in the development versions, so they do not offer this release as an update. Download Setup once and install it over the existing app.

- Connect a backup drive to update the copies waiting for it. Savepunkt asks by default, or backs up automatically for drives you choose in Dashboard → Backup drives.
- Follow a backup drive to a new letter and update the affected profiles without losing their confirmations.
- Live Backup, exit rules and schedules refuse a different drive that uses a remembered letter. Back up now on Dashboard copies only to destinations that need it.
- Schedule all or selected profiles, also while Savepunkt is closed, through a Windows task that needs no administrator approval. Unchanged profiles are skipped and missed times can be caught up.
- Edit the schedule in its own window from Dashboard or Backup options. Schedules from development versions keep working until you save a new one.
- Closing Savepunkt during an automatic drive backup waits until it is finished.
- Setup replaces an installed development version, also when that one has a higher version number.
- Setup moves the Windows task with the installation and removes it on uninstall.
- Dashboard opens with a protection status for every saved profile, with one suggested action per warning. Existing tools are still below it.
- Quick guide shows the four steps to a first backup and which are done. It opens on the first start without profiles and stays available in the sidebar.
- Question marks explain profiles, destinations, schedules, backup drives and protection status.
- Warn before saving a profile with nothing selected, and show it on Dashboard and in My profiles.
- A quick check compares names, sizes and times. Verify all files reads the latest copy of each profile and flags damaged ones.
- Backups made with earlier versions are recognized. Drives are matched by volume identity, so another drive on the same letter is not mistaken for the backup drive.
- Starting Savepunkt again shows the running window instead of opening a second copy. Installed and portable copies can still run side by side.
- Save the latest result per profile and destination, with the drive's volume identity. Backup folders and existing settings are unchanged.
- Packaging also creates an unpacked portable folder and stops if that folder contains other files.
- Write SHA256SUMS.txt with LF line endings so sha256sum can check it directly. No app changes.

## Development versions

Built before the official 1.0.0. The version numbers were restarted afterwards.

## 1.4.2

- Grouped Settings by topic and highlighted Backup options with the current copy method, exclusion count, schedule and destination.
- Use a separate embedded installer instead of reopening the running Setup file. Request Windows elevation explicitly when moving a per-user installation to Program Files. Keep the existing installation if the second installer cannot start.
- Distinguish cancellation from Windows launch errors and Setup exit codes. Enable diagnostic logging for the second installer.

## 1.4.1

- Moved Windows startup, hidden startup, minimize-to-tray and close-to-tray controls to the top of Settings. Changes are saved immediately.
- Explained when portable mode or an active sign-in backup controls the startup options. Existing preferences and backup schedules are preserved.

## 1.4.0

- Move an existing installation from manual Setup, including a switch between per-user and shared installation. Verify the package and destination before cleanup. Preserve unrelated files and update matching sign-in paths.
- Offer all-user installation in Program Files by default or current-user installation in local AppData. Preserve the installation mode and folder on upgrade.
- Added Live Backup, configurable quiet periods and warnings about missing, empty or significantly smaller saves.
- Added named snapshots, per-profile cleanup with confirmation, multiple destinations and local cloud sync folder support.
- Added a game launcher with verified pre-launch backups, exit rules and local Steam cover matching.
- Added Backup Explorer for selective restore and optional password-protected 7z export via installed 7-Zip.
- Added separate sign-in startup, hidden startup and close-to-tray controls. Portable mode skips Windows registration.
- Put Donate on the main sidebar and grouped secondary game actions under More tools. Existing backup indexes remain readable.

## 1.3.5

- Choose Update now from the startup notice, Settings or Dashboard to download, verify and install the next stable release.
- Check SHA-256 and the Windows file version before launch. Restart automatically after updating.
- Keep portable data and standalone settings in place, with a fallback copy of the previous executable.
- Choose Remind me later to defer until the next launch.

Users on 1.3.4 or earlier need to download this release manually once.

## 1.3.4

- Fixed mouse wheel scrolling over expanded files in Backup Sources.
- Added a live total for selected files and folders, counting overlapping paths once.
- Added a startup notice for newer stable GitHub releases with View release and Later actions.
- Added manual update checks and a persistent startup preference to Settings. Dashboard checks remain available.

## 1.3.3

- Detect the default GTA VI VODKA save folder as one source in Cracked Games and both automatic scans. Skip old launcher backup folders.

## 1.3.2

- Restored the Cracked Games sidebar shortcut while keeping it in Find games.

## 1.3.1

- Grouped six search tools under Find games and simplified the Backup toolbar.
- Integrated local database matches in Quick scan and Deep scan, with duplicate paths removed.

## 1.3.0

- Added Game Library with custom covers, profile backups, health checks and a save timeline.
- Added Safe Restore with verified safety copies before replacement.
- Added a read-only duplicate and same-name variant finder and persistent per-profile exit rules.
- Added profile editing, favorites, duplication, JSON import and export, deletion and source removal.

## 1.2.1

- Added a per-user Windows installer with Start menu integration and optional desktop shortcut.
- Split the codebase into feature modules and embedded XAML layouts and palettes.
- Added a Visual Studio project, isolated test build and repeatable distribution scripts.
- Kept the standalone EXE, portable mode and existing backup format.

## 1.2.0

- Added multiple file selection and mixed file and folder drops. Individual files are included in saved profiles, previews and schedules.
- Fixed selecting a folder already listed in Backup.

## 1.1.0

- Added Dashboard and a multi-resolution Windows app icon.
- Added optional NTFS hard-link reuse, file and folder exclusions, and verified ZIP export.
- Added SHA-256 rechecks, backup index comparison and user-confirmed retention cleanup.
- Added daily, weekly and sign-in scheduling, optional tray mode and GitHub release checks.
- Added local installation discovery for Steam, Epic, GOG and Xbox.
- Retained the 1.0 backup format and both Nordic Blue themes.

## 1.0.2

- Softened the light theme background and destination panel. Retained the glass layers.
- Added Nordic Blue controls and coordinated dark mode gradients.
