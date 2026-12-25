# Acer Keyboard Switch

Automatically turn off the built-in keyboard on an **Acer Predator Helios 300 PH315-53** when an **ASUS KW100** Bluetooth keyboard connects. Turn the built-in keyboard back on when the ASUS disconnects. Use **Ctrl + Alt + K** on the ASUS to override the automatic switch.

[Download the Windows installer](https://github.com/saiprasadprusty2004/acer-keyboard-switch/releases/latest/download/AcerKeyboardSwitch-Setup.exe) · [Release notes and SHA-256](https://github.com/saiprasadprusty2004/acer-keyboard-switch/releases/latest) · [Recovery](#recovery-and-removal)

## Before you install

| Requirement | What to check |
| --- | --- |
| Laptop | Acer Predator PH315-53 with one working `ACPI\MSFT0001` PS/2 keyboard using `i8042prt` |
| External keyboard | ASUS KW100, paired over Bluetooth and able to type in Windows |
| Windows | Windows 11 x64, .NET Framework 4.8, Windows PowerShell 5.1 and Windows Script Host |
| Setup | Internet access to GitHub, administrator approval, a working touchpad or mouse and one restart |

The switching behavior was tested on this hardware combination. The installer checks the model and resolves the local device instance. Other laptops and external keyboards are outside this release's scope.

> [!WARNING]
> Setup installs a kernel driver for the built-in keyboard. The driver affects all users of the laptop. The app, shortcuts and sign-in setting belong to the installing user. Windows security or anti-cheat tools such as Riot Vanguard may reject a driver or prevent a game from starting. Leave security protections enabled. If a conflict occurs, remove the filter. Review [Interception usage terms](THIRD-PARTY.md) before installing. This package is intended for non-commercial use.

## Install

1. Pair the KW100 in **Settings → Bluetooth & devices**. Type a few characters in Notepad using the ASUS. Keep it awake throughout setup.
2. Download **AcerKeyboardSwitch-Setup.exe** and **SHA256SUMS.txt** from the [latest release](https://github.com/saiprasadprusty2004/acer-keyboard-switch/releases/latest). In PowerShell in the download folder, run the following command and compare the hash with the release checksum.

   ```powershell
   Get-FileHash -Algorithm SHA256 .\AcerKeyboardSwitch-Setup.exe
   ```

3. Open the installer normally from your Windows account. The installer and app are unsigned, so Windows may display **Unknown publisher**. Proceed only if you trust the source and the checksum matches.
4. Read the prompt and select **OK**. Setup downloads [Interception v1.0.1](https://github.com/oblitum/Interception/releases/tag/v1.0.1) from the author. It checks the archive, embedded installer and keyboard driver hashes, then verifies the driver's publisher signature. It never runs the upstream installer or installs a mouse filter.
5. Approve the administrator prompt for the driver step. Wait for the success message, save your work and choose **Start → Power → Restart**. Setup never restarts Windows automatically.
6. Sign in with the ASUS connected. Automatic switching starts with your Windows account. No development tools or open terminal are needed.

**Already using a working copy?** Keep it installed. This release only supports clean installations. It stops if it finds a previous installation, conflicting files or an existing device filter.

## Try it

Open Notepad. Test one keyboard at a time.

| Action | Expected result |
| --- | --- |
| Connect or wake the ASUS | Within about a second of detection, only the ASUS types. |
| Press **Ctrl + Alt + K** on the ASUS | The built-in keyboard types again. |
| Press the same keys again | The built-in keyboard stops typing. |
| Switch off the ASUS | The laptop keyboard works about two seconds after Windows reports disconnection. Bluetooth sleep detection can take longer. |
| Reconnect the ASUS | Automatic switching resumes. |

Release the shortcut keys and wait about a second between presses. A manual override lasts until the next connection or session change. The app releases the filter on lock or suspend and checks again on unlock or resume.

### Controls

- **Laptop Keyboard Toggle** on the desktop does the same thing as Ctrl + Alt + K.
- **Enable Laptop Keyboard** in Start restores the built-in keyboard. Clicking the information icon in the notification area also restores it.
- **Automatic Keyboard Switching** in Start turns the sign-in monitor on or off. Manual switching stays available.

## Recovery and removal

If you cannot type, use the touchpad to open **Enable Laptop Keyboard** in Start. At the sign-in screen, choose **Accessibility → On-Screen Keyboard**. A connected USB keyboard is another fallback.

1. Open **Uninstall Acer Keyboard Switch** from Start. Confirm removal and approve the Windows administrator prompt.
2. Restart Windows to finish unloading the driver.
3. The uninstaller leaves its running executable behind. After restart you may remove the remaining installer in `%LOCALAPPDATA%\Programs\Laptop Keyboard Toggle`.

Do not manually delete `keyboard.sys` while Windows still references it. If removal reports an error, keep the installer, record the exact code and [open an issue](https://github.com/saiprasadprusty2004/acer-keyboard-switch/issues). Omit serial numbers, usernames, Bluetooth addresses and full device instance IDs.

## Troubleshooting

| Symptom | What to do |
| --- | --- |
| ASUS not detected | Check its Bluetooth channel and tap Shift on the ASUS. The manual shortcut waits up to 15 seconds for a connection. |
| Both keyboards work after sign-in | Open **Automatic Keyboard Switching** in Start and check whether it is enabled. Check **Settings → Apps → Startup** as well. |
| Shortcut does nothing | Try the desktop shortcut. Check for another app using Ctrl + Alt + K. |
| Setup code 11, 12 or 16 | Check the model, keyboard status and previous filter software. Keep existing drivers intact. |
| Setup code 13, 14 or a signature error | Check the Bluetooth connection and release checksum. Stop if Windows cannot validate the driver. |
| Setup code 15 or 20000–29999 | Windows could not load or expose the driver. Keep security settings enabled. Record the exact error and OS build. |
| Removal code 81–85 | The installation may have changed. Removal stops if it cannot verify ownership of the filter or driver. |

## Build and verify

Use Windows x64 with 32-bit MinGW GCC and the .NET Framework 4.x compiler. The build uses Windows PowerShell or PowerShell 7. From the repository root run

```powershell
.\build.ps1
```

To use a specific compiler and a previously downloaded, unmodified upstream archive for the build check, run

```powershell
.\build.ps1 -Compiler C:\MinGW\bin\gcc.exe -OfflineArchive C:\Downloads\Interception.zip
```

The build runs the hardware-matching and connection-state tests, compiles the x86 control library and apps, then builds the x64 installer. Its **--verify** check extracts the app, validates shortcut targets in a temporary directory and checks the driver package. It does not install drivers, change startup settings or switch keyboards. Find the installer and checksum in `dist\`. Local builds may have different hashes because the compilers add timestamps.

### How it works

- [Hardware.cs](src/Hardware.cs) limits installation to the supported Acer model. [Setup.cs](src/Setup.cs) registers a device-specific upper filter after validating the driver on this PC.
- [Automatic.cs](src/Automatic.cs) checks for a stable KW100 connection. It uses the current user's `AcerKeyboardAutoSwitch` Run entry to start at sign-in.
- [KeyboardSwitch.cs](src/KeyboardSwitch.cs) verifies the built-in keyboard before applying the filter. The [native library](native/interception.c) discards blocked events and clears the temporary buffer. The app does not store keystroke history.
- [SwitchLauncher.cs](src/SwitchLauncher.cs) exits after each shortcut press so Windows can launch it again to signal recovery.
- [Installer.cs](src/Installer.cs) prepares the app and shortcuts. [DriverPackage.cs](src/DriverPackage.cs) obtains and validates the separately distributed driver.

See [third-party notices and license texts](THIRD-PARTY.md).
