# Third-party notices

## Interception v1.0.1

[Interception](https://github.com/oblitum/Interception/tree/v1.0.1) is by Francisco Lopes da Silva (Oblita). See the [upstream licensing terms](https://github.com/oblitum/Interception#license) and [release](https://github.com/oblitum/Interception/releases/tag/v1.0.1). The upstream project specifies LGPL for non-commercial use of its library and separate commercial terms. Contact the original publisher for commercial licensing.

The [C source](native/interception.c) and [header](native/interception.h) are modified versions of the upstream library. This adaptation limits the library to keyboard slots, removes input injection, clears discarded input, and checks the filter setter directly. The app loads the library as a separate DLL. To rebuild or replace it with a compatible modified version, follow the build instructions and replace AcerFilter.dll after stopping automatic switching and restoring the laptop keyboard.

- [GNU Lesser General Public License version 3](licenses/LGPL-3.0.txt)
- [GNU General Public License version 3](licenses/GPL-3.0.txt)

The repository and release installer exclude the proprietary driver and upstream installer binaries. During installation the app downloads the original release archive over HTTPS, reads its embedded keyboard driver as data, checks SHA-256 and verifies the Windows publisher signature. The driver is installed unchanged. The release does not include driver source code.

## Other code

The third-party terms above apply to their respective components. No separate license is granted here for the original application code.
