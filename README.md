# KeyDock

Automatically turn off your laptop keyboard when a saved external keyboard connects. Disconnect the last saved keyboard to restore laptop input. Press **Ctrl + Alt + K** to switch manually.

**[Download the Windows x64 installer](https://github.com/saiprasadprusty2004/keydock/releases/latest/download/LaptopKeyboardSwitch-Setup.exe)** · [Release notes and checksum](https://github.com/saiprasadprusty2004/keydock/releases/latest) · [Uninstall](#uninstall)

**KeyDock 3.0.0 appears as Laptop Keyboard Switch in Windows.** The installer and Start menu shortcuts keep their original names.

Version 3 removes the Acer and ASUS model checks. During setup, press Space once on each keyboard so Windows can identify them. You can save more than one external keyboard. Each new one requires a single enrollment so a mouse, dock or other device with a keyboard interface won't count as a backup just because it connected.

## Before you install

| Requirement | Details |
| --- | --- |
| Operating system | Windows 10 version 1709 or newer or Windows 11, Intel or AMD x64, .NET Framework 4.8 recommended. No ARM64 or 32-bit support. |
| Built-in keyboard | One keyboard that Windows exposes as an ACPI PS/2 keyboard (`i8042prt`) or standard HID keyboard (`kbdhid`), including compatible USB and I²C devices. |
| External keyboard | A separate Windows keyboard device. Wired USB, Bluetooth and wireless USB receivers can qualify. Both keyboards must work during setup. |
| Installation | Internet access, administrator approval for the driver, and one restart. The app runs in your account after sign-in, independently of Codex. |

**Compatibility depends on the laptop and driver stack.** The original switching behavior was tested on an Acer Predator PH315-53 with an ASUS KW100. Other models, including HID laptop keyboards, need hardware testing. A successful detection check confirms that Windows can distinguish both keyboards. It cannot prove the filter will load after restart. Devices with custom drivers, shared interfaces or existing device filters may be incompatible. Use the local Windows desktop for setup.

Setup is unsigned. It downloads [Interception v1.0.1](https://github.com/oblitum/Interception/releases/tag/v1.0.1) and checks the release archive, embedded installer, keyboard driver hash and publisher signature. It requests elevation to install the driver on the first keyboard you identify. This changes the driver stack for that device for **all users**. The app leaves the keyboard class, mouse drivers and second keyboard alone.

Windows security or anti-cheat software may block the driver or prevent a game from starting. Keep security protections enabled. If the driver conflicts with your software, uninstall it. Keep a mouse or touchpad and a working external keyboard available for recovery. See [third-party terms](THIRD-PARTY.md) before use. The bundled library is for non-commercial use under the upstream terms.

## Install

1. Connect the external keyboard. In a text editor, verify that **both** keyboards type.
2. Download [LaptopKeyboardSwitch-Setup.exe](https://github.com/saiprasadprusty2004/keydock/releases/latest/download/LaptopKeyboardSwitch-Setup.exe). Compare `Get-FileHash .\LaptopKeyboardSwitch-Setup.exe` in PowerShell with `SHA256SUMS.txt` from the [same release](https://github.com/saiprasadprusty2004/keydock/releases/latest).
3. Open the installer normally from your account. Click its window, then tap and release **Space on the laptop**. At the second prompt, tap and release **Space on the external keyboard**.
4. Check the order carefully. The **first** keyboard is the one the app will switch off. Cancel and start again if you pressed them in reverse.
5. Confirm setup and approve the Windows administrator prompt. Keep both keyboards connected. Save your work and restart Windows once.
6. Sign in and wait for startup. Try typing in a blank document. With the saved keyboard connected, only it should type. Disconnect it, wait a few seconds and try the laptop keyboard. Reconnect it and try **Ctrl + Alt + K** twice, releasing the keys between presses.

### Try detection without installing

Open PowerShell in the download folder and run

```powershell
.\LaptopKeyboardSwitch-Setup.exe --identify
```

Follow the two Space prompts. This preview shows the device roles and exits without saving settings, downloading a driver or requesting administrator access. Restore laptop input first if another utility is blocking it.

### Upgrading from 2.x

Version 3 needs a clean install. If your existing setup works and you only use the original pair, you can keep it. To upgrade, restore laptop input, use the previous version's uninstaller and restart. Check that both keyboards work. Remove any leftover **uninstaller file and empty app folder** from `%LOCALAPPDATA%\Programs\Laptop Keyboard Toggle` after a successful uninstall, then follow [Install](#install). Setup refuses to overwrite an installed filter.

## Everyday use

| Action | How |
| --- | --- |
| Switch manually | Press **Ctrl + Alt + K** or double-click **Laptop Keyboard Toggle** on the desktop. A saved external keyboard must be connected before laptop input can be blocked. |
| Restore with a mouse | Click the notification area icon while input is blocked or open **Enable Laptop Keyboard** in Start. |
| Save another keyboard | Open **Manage External Keyboards** in Start. Choose **Add keyboard**, then press Space on the new keyboard. Changes take effect without restarting. |
| Forget one keyboard | Select it in **Manage External Keyboards** and choose **Forget selected**. Forgetting the last connected backup restores laptop input after a few seconds. |
| Pause or resume automation | Open **Automatic Keyboard Switching** in Start. Manual switching remains available. |

Manual restoration lasts until the next full disconnect and reconnect or a session reset. Automatic switching checks again after unlock or wake. Moving a USB keyboard to a different port or pairing Bluetooth again may change the Windows device ID. Add it again if necessary.

**Wireless receivers** can stay connected to Windows while the keyboard itself is asleep, switched off or out of battery. Unplug the receiver, click the tray icon or use **Enable Laptop Keyboard** in that case. Bluetooth devices can also take a few seconds to disappear from Windows.

## Uninstall

1. Restore laptop input and open **Uninstall Laptop Keyboard Switch** in Start.
2. Confirm removal, approve the administrator prompt and restart Windows.
3. After successful removal, you can delete the remaining setup executable and empty app folder at `%LOCALAPPDATA%\Programs\Laptop Keyboard Toggle`.

Never delete `keyboard.sys` manually while Windows references it. If the keyboard stops responding, try the external keyboard, the Windows on-screen keyboard under Accessibility, or the mouse recovery controls. If removal fails, keep the setup files and [report the error code](https://github.com/saiprasadprusty2004/keydock/issues). Omit usernames, serial numbers, Bluetooth addresses and full device IDs.

## Troubleshooting

| Symptom | Next step |
| --- | --- |
| Space does nothing | Click the setup window on the local desktop. Release Space fully. Check both keyboards in Device Manager. Virtual input and devices sharing one Windows keyboard may be indistinguishable. |
| Both keyboards still type | Check **Automatic Keyboard Switching** in Start and **Settings → Apps → Startup**. Check that **Manage External Keyboards** shows a connected device. Try the desktop shortcut. |
| Laptop stays off | Click the tray icon, disconnect all saved keyboards including USB receivers, or open **Enable Laptop Keyboard**. |
| Setup codes 11, 12 or 16 | Check for an existing installation, conflicting device filters or an unavailable keyboard. |
| Setup codes 13, 14 or signature failure | Reconnect both keyboards. Check the downloaded checksum. Stop if Windows cannot validate the driver. |
| Setup code 15 or 20000–29999 | Windows could not load or expose the driver. Keep security settings enabled. |
| Removal codes 81–85 | The app could not verify ownership or complete removal. Keep the files and report the exact error. |

## Build and verify

Use Windows x64, the .NET Framework 4.x C# compiler and 32-bit MinGW GCC. From the repository root in PowerShell run

```powershell
.\build.ps1
```

To select a specific compiler and use a previously downloaded, unmodified upstream archive for the build check, run

```powershell
.\build.ps1 -Compiler C:\MinGW\bin\gcc.exe -OfflineArchive C:\Downloads\Interception.zip
```

The build runs device selection, Space handling and connection tests, builds the x86 control library and apps, and packages the x64 installer. The installer's `--verify` check validates the payload, temporary shortcuts and driver package and counts active mapped keyboards. It leaves the driver, startup settings and live keyboard state unchanged. Output is in `dist\`. Compiler timestamps can change local checksums.

## How it works

- [Pairing](src/Pairing.cs) uses foreground [Windows Raw Input](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getrawinputdeviceinfow) to identify the source of a Space release. [Hardware checks](src/Hardware.cs) validate device class, service, connection state and distinct identities. The app stores the selected target in the driver service settings and saved external IDs under `HKCU\Software\LaptopKeyboardSwitch`.
- [Setup](src/Setup.cs) rechecks both devices and registers a device-specific upper filter. [The installer](src/Installer.cs) prepares shortcuts and [checks the driver package](src/DriverPackage.cs).
- [Automatic switching](src/Automatic.cs) runs at sign-in via the `AcerKeyboardAutoSwitch` Run entry. It waits for a stable connection. [Manual switching](src/KeyboardSwitch.cs) requires one matching driver slot. The [shortcut launcher](src/SwitchLauncher.cs) exits after each press so Windows can run it again.
- The [native library](native/interception.c) discards blocked events and clears the temporary buffer. The app does not store keystroke history. Some internal filenames keep their original names for continuity.

See [third-party notices and license texts](THIRD-PARTY.md).
