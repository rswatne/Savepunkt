# Savepunkt 1.0.0

Savepunkt is a portable Windows app for backing up game saves, application settings and personal projects. Preview your selection, copy it to a separate drive and verify the files with SHA-256.

[Windows downloads](https://github.com/rswatne/Savepunkt/releases) · [Save Detector preview](docs/Save-Detector.png)

[![Donate with PayPal](docs/donate.svg)](https://www.paypal.com/donate/?business=3VU6UEE3E5K6Q&no_recurring=0&item_name=development&currency_code=NOK)

![Savepunkt with example folders](docs/Savepunkt-1.0.0-light.png)

![Nordic Blue in dark mode](docs/Savepunkt-1.0.0-dark.png)

## Quick guide

Savepunkt opens a four-step guide the first time it starts without saved profiles. Choose what to back up, choose a destination, save a profile and make the first backup. Finished steps are ticked. Open it again with **Quick guide** in the sidebar. Hover over or click a question mark to read what a setting does.

![Quick guide](docs/Quick-guide-light.png)

A **profile** remembers what to back up and where. Protection status, schedules, Live Backup and notices about connected drives work for saved profiles. **Back up** on the Backup page copies the ticked sources once.

## Protection and game tools

Create a named profile under **My profiles** and make a first backup. Open **Game library** and choose a profile.

- **Protection** lets you enable Live Backup and choose extra local or mapped destinations, including OneDrive, Dropbox or Google Drive sync folders. Copies run in sequence. The provider's desktop client handles cloud uploads. Savepunkt verifies local copies only. Ordinary folders, paths and application inventories are unencrypted. Review what you send to shared folders.
- Live Backup samples selected file sizes and modification times every five seconds while the main window is idle, including in the tray. It establishes a baseline first, then waits 5–3600 seconds after changes. It cannot detect edits preserving both size and timestamp. A failed copy needs manual review or a new change. Dialogs pause monitoring. Use small profiles for frequent checks.
- Automatic profile backups pause if files from the last matching copy disappear or shrink by at least 50%. Check the warning and use manual backup if the change was intentional. This heuristic cannot detect every kind of corruption. Global schedules and the main Backup page use their own selection and single destination.
- **Snapshot** adds a name to a new backup. **Timeline & restore → Explore** lets you navigate folders, search and restore selected files. For an older or secondary copy use **Dashboard → Open backup → Backup Explorer**.
- **More tools → Smart Cleanup** lists older ordinary backups made by that profile in each configured destination. Review and confirm before removal. Retention defaults to ten. Named snapshots and older untagged copies are excluded from profile cleanup. Deleting from a sync folder may also delete the cloud copy.
- **More tools → Set exit rule** enables **Launch**. Confirm the executable path each time. Savepunkt backs up before starting the program and watches for exit. Keep it running. Portable mode requires session confirmation for automatic rules and extra destinations.
- **Match Steam covers** fills missing artwork by matching profile names to installed Steam titles and cached images. You can still choose artwork manually under **More tools**.
- **Dashboard → Open backup → Export encrypted 7z** requires 7-Zip installed under Program Files. Use a unique password of at least 12 printable ASCII characters without spaces. The archive is tested before publishing the output file. Extract it with 7-Zip to an empty folder before restoring. Keep the password separately. The original backup stays unencrypted.

## GTA VI · VODKA

Choose **Cracked Games → GTA VI · VODKA** or use Quick scan or Deep scan. Savepunkt checks the default folder `%APPDATA%\app.skuza.vodka\data\7952987A\saves` as a single source, including nested profiles and extensionless files. Sibling saves-backup folders are skipped. For a custom location, add the exact save folder manually. Close the game before copying and use a short destination path.

## Find games

**Cracked Games** is also available directly below **Find games** in the sidebar. Use **Find games** for Quick scan, Deep scan, Installed games, Scan game folder, Cracked Games and Save Detector. Quick and Deep scan include the local game database and merge matching paths. Scan game folder stays within the chosen folder. Use Add folder or Add files on the main screen for direct selection.

![Find games](docs/Find-games-light.png)

## Game library

Select the files and folders for a game, choose a destination and save a named profile in **My profiles**. Open **Game library** to see each profile, including older profiles. The **Cover** button links local artwork. Favorites appear first. **Back up** uses the saved selection and destination independently of the current main list.

![Game library with sample profiles](docs/Library-1.0.0-dark.png)

**Backup Health** reads the sources and latest matching backup when the library opens or refreshes. Protected means the selected paths and their SHA-256 digests match the stored files and index. Other states flag changes, missing backups, damage or inaccessible sources. This check can take time on large collections.

**Timeline & restore** finds matching paths inside Savepunkt folders at the profile's current destination. It uses the current selection and exclusions. Profiles sharing paths can show the same backups. Changing destinations or moving files can hide previous matches. Use Restore files to open an older folder directly. Use the timeline to compare an earlier index to the latest one, extract elsewhere or restore to the listed original paths.

**Safe restore** keeps existing files by default. Back up and replace asks for a separate safety location. Savepunkt checks all incoming files first, creates a verified independent Before-restore folder for conflicts, then replaces each file individually. Choose a safety folder outside your sources. Close the game first. Replacement requires a filesystem supporting atomic file replacement. If interrupted, completed replacements remain. Open the safety folder in Restore files to recover previous contents. Windows migration still skips conflicts.

**Duplicates** groups identical SHA-256 contents and same-name variants by date. Nothing is deleted. Use the top button to scan your active Backup selection, or the button on one card to scan that profile.

**Set exit rule** watches the exact executable path without launching it automatically. Keep Savepunkt open. Accessible processes are sampled every three seconds, so very short runs can be missed. After the last matching process exits the saved profile runs once, waiting for open dialogs to close. The rule persists locally. Confirm portable rules again each session. Editing the saved selection or changing exclusions or Smart Backup may require setting the rule again. This is separate from the one-time Save Detector option.

**My profiles** supports rename, duplicate, favorite, update, delete and JSON import/export. To edit, load the profile and adjust your list, then use Update from current list. Right-click a source for Remove from list. Deleting a profile removes its exit rule, leaving source files and backups intact. Exported profiles contain unencrypted paths. Import only trusted JSON. No exit rules are imported.

## Personal files and folders

On Backup, choose **Add folder** for a whole folder or **Add files** for individual files. Hold Ctrl or Shift for multiple files. You can also drop files and folders together from Explorer. Each file gets its own row. Show expands folders for finer selection. Selecting a whole folder includes its contents, including previously unchecked children. Use Preview to check exclusions and overlapping sources. Files are stored once per path. Profiles remember individual file paths. Save Detector watches folders only.

## Dashboard and backup tools

Open **Dashboard** in the sidebar for free space, recent activity, the active profile, schedule and backup tools. **Settings → Backups → Backup options** opens the same preferences. Backups are still ordinary folders with Savepunkt.tsv indexes.

![Savepunkt Dashboard](docs/dashboard-dark.png)

### Check, compare and compress

Choose **Dashboard → Open backup** or open the tools for a backup in **History**. Verification reads each indexed file and checks SHA-256. It cannot identify files missing from the original index or authenticate a modified index. Compare treats the first folder as the older backup and shows added, removed and changed paths using the two indexes. Verify each backup separately to check the actual data.

**Export verified ZIP** copies indexed files and backup metadata into a new, unencrypted archive and reads the compressed payload back to check it. Choose a new filename outside the backup. Extract to an empty folder before using Restore files or Windows migration. The original folder remains in place.

### Smart Backup and exclusions

Full copies are the default. On NTFS, Smart Backup checks the latest indexed folder at the selected destination. It reuses matching paths with identical sizes, timestamps and verified contents through hard links. Unsupported drives or failed links fall back to copying. The free space check conservatively reserves space for a full copy. Report.txt records the reuse count.

**Never edit files inside linked backups.** An in-place edit or disk failure may affect several snapshots. Removing a link leaves other links intact. Keep another independent copy on a separate device.

Rules in Backup options apply across profiles. Separate names or patterns with semicolons, for example `*.tmp;Cache;Logs\*.log`. Matching ignores case and checks file and directory components. A star matches within a component and a question mark matches one character. The folder list shows original sizes. Preview shows the filtered selection.

### Scheduling and tray

Open **Dashboard → Edit schedule** or **Settings → Backup options → Edit schedule**. Daily and weekly schedules use local 24-hour time.

- **All saved profiles** and **Selected profiles** back up each profile to its own destinations. Profiles that are already protected are skipped, and one failed profile does not stop the others. Automatic copies still pause when files are missing or much smaller.
- **Run when Savepunkt is closed** adds a task for your account in Windows Task Scheduler. No administrator approval is needed. It runs with normal rights while you are signed in, shows a tray icon and closes when done. If Savepunkt is already open, the open copy does the work. Some work PCs block scheduled tasks. In that case turn this option off and keep Savepunkt open.
- **Catch up after a missed time** runs the backup later if the PC was off or asleep.
- Drives that are away are skipped and get their copy later. See Backup drives.
- **Current selection on the Backup page** works as in earlier versions. Savepunkt must stay open, and changing the selection, filters or destination requires saving the schedule again.

Schedules from development versions continue unchanged until you save a new one. There is one attempt per planned time. The last result is shown on Dashboard. Save the schedule again after moving a standalone EXE. Setup updates the task when it moves an installation and removes it on uninstall, but only for the account running Setup. Other accounts must save or turn off their own schedule. Portable mode never adds a Windows task.

At sign-in registers the current EXE for this Windows user after confirmation. Keep it in place and set scheduling to Off before moving the EXE. No Windows service is installed. At the top of **Settings**, use **Startup and system tray** to start Savepunkt at Windows sign-in, start hidden, minimize to the tray or hide on X. Changes are saved immediately. The sign-in schedule also enables startup. Double-click the tray icon to restore the window. Right-click and choose Exit to quit. Disable both startup and sign-in backup before moving the EXE. Portable mode disables sign-in registration and requires re-enabling schedules each session.

### Storage and games

Storage management protects the newest N backup folders across all profiles at the selected destination. Older folders require individual selection and confirmation. Windows handles recycling and may offer permanent deletion. Check paths and verify a good independent copy first. ZIP files are excluded. No automatic deletion runs in the background.

Installed games checks Steam manifests, Epic manifest files, GOG game metadata and XboxGames content folders. Scan another library for custom locations. Select titles and choose Find saves. Title matching and Steam userdata searches are best effort. Review suggested folders before selecting them.

### Protection status

**Dashboard** checks each saved profile when it opens.

- **Protected** means every destination holds a copy that matches the current source names, sizes and times. An unplugged drive still counts if nothing changed since its last recorded copy.
- **Needs attention** covers changed files, missing sources, failed backups and drives that must be connected. Each warning has one suggested action.
- **Not protected** means no matching backup was found.

The quick check does not read file contents, so it cannot find silent damage. Use **Verify all files** to read the latest copy of each profile on connected drives and check SHA-256. The drive count shows separate volumes. Two folders on the same volume count as one, but two partitions on one physical disk count as two. The current selection on the Backup page is not included unless it is saved as a profile.

### Backup drives

Keep Savepunkt running, for example in the tray. When a drive with your backups is connected, Savepunkt checks which profiles need a new copy there.

- By default it asks first. If the window is hidden, a notification appears and the question waits until you open Savepunkt. Only copies on that drive are updated.
- **Always back up to this drive automatically** skips the question. Change it per drive in **Dashboard → Backup drives**, where you can also turn the question off. Portable mode always asks.
- A scheduled backup that finds a drive missing copies to the other destinations and remembers what is waiting. Waiting copies are offered when the drive returns or the next time you open Savepunkt.
- Only saved profiles are checked. Select sources on the Backup page before saving a profile. Savepunkt warns if nothing is selected.
- Closing Savepunkt during an automatic drive backup waits until the backup is finished.
- If the drive gets a new letter, Savepunkt offers to update the destination in the affected profiles. With automatic backup on, it updates them without asking.
- Automatic copies, including Live Backup and exit rules, refuse a different drive that uses a remembered letter. Use **Back up** in Game library once to accept a replacement drive.

Drives are recognized by their file system serial number, which changes when a drive is formatted. Two connected clones with the same number are not offered. Wait for the backup to finish and use Windows' Safely Remove Hardware before unplugging. A copy interrupted by unplugging stays waiting, and its incomplete folder can be deleted.

### Running copies and saved results

Savepunkt runs once per settings folder. Starting it again shows the open window. A portable copy with its own Data folder can run beside the installed app. Development versions up to 1.4.2 do not take part in this check, so close them first.

Backups made from a named profile save their latest result for each destination in a results-profil file beside the profile. It contains unencrypted paths, the drive label and the volume identity. Deleting the profile in My profiles removes the file.

### Updates

Open **Settings → Updates** or **Dashboard → Check for updates** for a manual check. Savepunkt checks the latest public GitHub release once at startup by default. An existing preference is preserved, including in portable mode. If you previously disabled startup checks, turn them on in Settings.

Choose **Update now** to download a newer stable release and restart Savepunkt, or **Remind me later** to dismiss the notice until the next launch. Settings and Dashboard also offer **View release**. Startup checks are silent when offline or already up to date.

Savepunkt checks the downloaded file against SHA256SUMS.txt from the same GitHub release and checks its Windows version before launch. This detects corruption and relies on the release publisher for authenticity. Installed copies use Setup. Portable and standalone copies need a writable app folder and replace only the executable, preserving its filename and keeping the old version as a .previous file. You can remove that file after a successful restart. Close other instances before updating. Development versions up to 1.4.2 have higher numbers than 1.0.0, so they do not offer it. Download and run Setup once.

## Changes in development version 1.0.2

Light mode uses softer blue and lavender gradients. Nordic Blue accents adapt to both light and dark mode. The backup format is unchanged. See the [changelog](CHANGELOG.md).

## Changes in development version 1.0.1

Settings includes a Support Savepunkt card. Donate with PayPal opens an external page in your default browser. The button stays disabled when no valid donation URL is configured at build time. The donation page uses NOK.

## Getting started

1. Launch the app on Windows with .NET Framework 4.8.
2. Choose **Find games → Quick scan**, **Applications** or **Personal folders**.
3. Expand folders with **Show**, select files and choose a backup destination.
4. Use **Preview** to review the exact files, available space and possible running applications.
5. Start the backup, check the report and test a restore before reinstalling Windows.

## Setup and standalone editions

On first installation, Setup offers two choices.

- **Install for all users (recommended)** installs in `Program Files\Savepunkt` and requires administrator approval.
- **Install for me only** uses `%LOCALAPPDATA%\Programs\Savepunkt` for the current Windows account.

Start menu and optional desktop shortcuts follow the installation choice. Settings and profiles remain separate for each Windows account under `%LOCALAPPDATA%\Savepunkt`. Updates reuse the existing installation mode and folder. All-user updates may request Windows administrator approval. To move an existing installation, exit Savepunkt from the tray, then launch Setup manually from the same Windows account. Choose the first option to keep the current location or browse for a different folder. The second option opens Setup for the other installation mode, even at the same version. Approve the Windows administrator prompt when moving to Program Files. Open Savepunkt from the Start menu after the move. If Setup reports a failure, note the Windows error or Setup exit code. Switching from all users to one user removes the shared installation for everyone. Do not switch modes if other accounts still depend on it. Uninstall through Windows Settings. User profiles, history and backups stay in place. The standalone EXE uses the same local data. If you move from standalone to installed and use sign-in scheduling, save that schedule again to register the installed path.

### Moving an installation

Setup checks the package before moving and checks the new executable, license and uninstall registration before removing known program files from the previous folder. Other files stay in place. Choose a fresh destination. Portable folders and standalone executables are not migrated. If the move fails or cleanup reports a problem, check both folders and Windows Settings before removing anything manually. Existing shortcuts created by Setup and the current account's matching sign-in command are handled during migration. Other accounts and custom shortcuts may need manual updates. If Windows asks for a different administrator account, verify the original account's sign-in command afterwards.

For USB use, extract the complete portable ZIP. It contains the same EXE, the license and an empty Data/Savepunkt.portable marker. Keep that folder separate from the installed copy. All editions require Windows 10 or 11 and .NET Framework 4.8.

## Building from source

Open Savepunkt.csproj in Visual Studio 2022 with the .NET desktop workload, or use a modern .NET SDK on Windows with the .NET Framework 4.8 developer pack or NuGet reference assemblies. Run the commands below from PowerShell in the repository root.

~~~powershell
.\build.ps1                  # Incremental build to bin/Release/net48/Savepunkt.exe
.\test.ps1                   # Regression suite on a local NTFS drive
.\test.ps1 -Visual           # Also compare both demo images against the references in docs
.\package.ps1 -PortableOnly  # Rebuild only the portable ZIP
.\package.ps1                # Full distribution, requires Inno Setup 6
.\release.ps1                # Verify local distribution hashes without publishing
~~~

The full package appears in artifacts/<version> with the installer, standalone EXE, portable ZIP, unpacked portable folder, source archive and SHA256SUMS.txt. Packaging stops if the unpacked folder contains other files, such as portable settings. Supply -Compiler to package.ps1 for a custom ISCC.exe location. The installer and app are unsigned. The packaging script includes only project sources and resources. It never imports an existing portable Data folder.

Use release.ps1 -Publish only after explicit approval and a reviewed push to main. It requires authenticated GitHub CLI, creates a release at the matching commit and verifies downloaded assets. See PROJECT.md for the module map.

The embedded game database is an extract of https://github.com/mtkennerly/ludusavi-manifest. See LICENSE.

The Cracked Games category identifies possible save locations by folder names. It cannot determine licensing status. Only back up files you have the right to copy. Check the file list in Preview. The filename filter excludes common executable and archive types but cannot classify every file. Standard folder selection outside this category does not apply this filter.

Backups are unencrypted. Close games and apps first. Keep the whole backup folder. Use Windows migration for mapped destinations or Restore files for manual extraction. Existing files are preserved by default. Application file filters are snapshots. Reopen Applications to refresh them. The CAD and alternate save location filters refresh before backup.

Profiles and history are stored under %LOCALAPPDATA%\Savepunkt. Windows dialogs, existing reports and user-defined names may use their original language.

Use Dark mode above Settings in the sidebar. The app starts in light mode and saves the selected appearance locally.

The selection total counts each selected file path once after exclusions, including selections hidden by search. Each row shows the full source size after profile filters. Scroll over expanded files to browse them. At either edge, scrolling continues through Backup Sources. Click SIZE to refresh. An asterisk means incomplete size and N/A means unavailable. Preview shows the selected files only.

## Save Detector

Use Watch folder or Use selected folders to monitor multiple folders recursively. The live list keeps the latest 500 paths. Filters hide common noise, and game suggestions use folder names and the local game database. Review any detected files before adding their folders to the backup list.

Optional writer matching checks recent Windows Security event 4663 write records if they already exist and are accessible. No audit policy changes are made. Writer names are possible matches based on path and time. A selected process is only the trigger for exit detection.

For a one-time backup on exit, select backup sources and destination first, open Save Detector, add a monitored folder, select a running game window, enable backup on exit and confirm. Leave the detector open. The selected backup sources are copied, even if no changes were detected. Stop or close the detector before exit to disarm. Automatic backup does not run as a background service.

## Portable mode

Extract the entire portable ZIP to a writable folder. Keep Data and its Savepunkt.portable marker beside the executable. The title bar shows Portable when enabled. A fresh portable package has no personal profiles or history.

To bring existing settings, copy the regular executable to a new writable folder on the USB drive. Run it on your original PC. Open Settings > Portable mode > Turn on, confirm and reopen the app. The original local files remain. If Data already contains settings, those are used instead of importing local data.

Turn off switches to the local store on the next launch. It does not delete portable profiles or merge them into the local store. Always close Savepunkt before unplugging the drive.

Portable settings and history contain unencrypted paths. They do not include backup content. Check source paths and select the correct destination before backup if the username or drive letters change. Use Windows migration to restore existing backups.
