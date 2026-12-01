# MDRed - Microdrive editor for ZX Spectrum and QL

MDRed opens, edits and saves Microdrive cartridge images:

- **Spectrum `.mdr`** images, for the Interface 1 emulators and vDrive / Fuse.
- **QL `.mdv`** images, for the Sinclair QL emulator QEmulator.

You can list files, add files from your PC, export files to your PC, edit a file's text, rename and delete files, format a cartridge, and save it. The format of a cartridge never changes: an MDR stays MDR and an MDV stays MDV. The two are different formats, so MDRed never converts one into the other.

![MDRed with a Spectrum cartridge](docs/images/main-spectrum.png)

## Features

- **File list** with name, size, number of blocks and status.
- **Block map**: the 254 blocks as a grid. White = free, green = used and checksums OK, red = used with a bad checksum, blue = the blocks of the selected file. Click a block to select its file.
- **File contents** as text or hex.
- **Add files** from your PC (one or many, or drag and drop onto the window).
- **Export** a file to your PC.
- **Edit file contents** in a text editor (Save changes / Cancel).
- **Rename** a file, and **rename** the cartridge.
- **Delete** a file (with confirmation).
- **Format cartridge** (erases everything, with two confirmations; the file on disk changes only when you save).
- **New**, **Open** and **Save As**, for MDR or MDV.
- **Unsaved changes** are checked before you open, create or close.

## QL (MDV) cartridges

QL cartridges keep their full QL file names (up to 36 characters) and each file's QL header, so names and dates survive when you save. Files you add get the QL name of the Windows file, with `.` changed to `_` as the QL tools do.

![MDRed with a QL cartridge](docs/images/main-ql.png)

On the QL, the files are read the same way: `DIR mdv1_` lists them and `COPY mdv1_HELLO_C TO con_` shows one.

## Spectrum (MDR) cartridges

Spectrum file names are at most 10 characters, as on Interface 1. A Spectrum cartridge is saved only as `.mdr`.

## Editing file contents

Select a file and press **Edit File Contents**. The text is shown with the ZX Spectrum line ends; control codes appear as small symbols and are saved back unchanged.

![Edit file contents](docs/images/edit-file.png)

## Examples

**Put files from your PC onto a QL cartridge**

1. `File > Open` and choose your `.mdv` file (or `File > New`, then choose *QL MDV*).
2. `Content > Add File...` (or Ctrl+A) and choose one or more files.
3. `File > Save` (Ctrl+S).

**Take a file off a Spectrum cartridge**

1. `File > Open` and choose the `.mdr` file.
2. Select the file and press `Content > Export File...` (Ctrl+E).

**Rename a file**

Select it and press F2 (or `Content > Rename File...`). A QL file can have up to 36 characters, a Spectrum file up to 10.

**Start a new Spectrum cartridge**

`File > New` and choose *Spectrum MDR*. Then `Cartridge > Rename Cartridge...` to name it. `File > Save As` writes an `.mdr` file.

## Keyboard shortcuts

| Action | Keys |
|---|---|
| New | Ctrl+N |
| Open | Ctrl+O |
| Save | Ctrl+S |
| Add file | Ctrl+A |
| Export file | Ctrl+E |
| Edit file contents | Ctrl+Enter |
| Rename file | F2 |
| Delete file | Delete |
| Help | F1 |

## Install and run

Download `MDRed-<version>.exe` from the [Releases](../../releases) page and run it. It is one file and needs nothing else installed (it contains the .NET runtime, so it is about 70 MB).

You can also open a cartridge from Explorer: drag an `.mdr` or `.mdv` file onto `MDRed-<version>.exe`.

## Build from source

Requirements: Windows and the .NET 8 SDK.

```powershell
.\build.ps1            # development build in build\MDRed\MDREd.exe
.\build.ps1 -Package   # single-file release in dist\MDRed-<version>.exe
```

The project is in `src\` (open `src\MDREd.sln` in Visual Studio to run it under the debugger).

## Notes

- The file checks report bad checksums in red on the block map, and the status bar shows how many blocks are bad. MDRed does not repair them; a file with bad blocks is shown as it is in the image.
- MDRed was tested with Fuse (Spectrum, Interface 1) and QEmulator (QL). The QL MDV format follows the protocol of the MicroDriveTools code.
