# Install slnfgen

One command installs the latest stable release of slnfgen. The script downloads the release from GitHub, checks the archive against its SHA-256 digest, and puts the program in a folder you own. It needs no administrator rights.

Supported systems: Linux on x86_64 with glibc, macOS on Apple silicon (arm64), and Windows on x64. See [What is supported](#what-is-supported).

## Install

Linux and macOS:

```bash
curl -fsSL https://github.com/Endrelur/slnfgen/releases/latest/download/install.sh | sh
```

Windows, in Windows PowerShell 5.1 or PowerShell 7:

```powershell
& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))
```

To pass a version or a folder, put the parameters after the closing parenthesis:

```powershell
& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1))) -Version 0.1.0 -Dir C:\Tools\slnfgen
```

The one-liner is not piped into `iex`. The script starts with a parameter block, and `iex` runs that block as plain statements, so the parameters are not bound, and release 0.1.0 failed in that form with an attribute error. `[scriptblock]::Create` makes a script block from the same text, which binds the parameters as a script file does, and the execution policy does not apply to it.

Then check it:

```bash
slnfgen --version
```

The one-line form runs the script as it is downloaded. If you want to read the script first, use the next section. If the one-liner is blocked, for example by a company proxy that blocks `irm`, use the download form: it saves the file and runs it with `-File`.

## Download, read, then run

Linux and macOS:

```bash
curl -fsSL -o install.sh https://github.com/Endrelur/slnfgen/releases/latest/download/install.sh
less install.sh
sh install.sh
```

Windows. This is the form to use when the one-liner is blocked. Windows PowerShell 5.1 may use an older TLS version by default, and GitHub needs TLS 1.2, so the first line matters there:

```powershell
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Invoke-WebRequest -UseBasicParsing -Uri https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1 -OutFile install.ps1
notepad install.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

The release attaches `install.sh` and `install.ps1`. They are the files in `scripts/` of the repository at the release tag.

## Pin a version

Use `--version` on Linux and macOS, and `-Version` on Windows. A pre-release is installed only this way.

```bash
sh install.sh --version 0.1.0
sh install.sh --version 0.2.0-rc.1
```

```powershell
& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1))) -Version 0.1.0
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -Version 0.1.0
```

## Where it installs

| System | Default folder | Change it with |
|---|---|---|
| Linux and macOS | `$HOME/.local/bin` (the file is `slnfgen`) | `--dir <folder>` |
| Windows | `%LOCALAPPDATA%\slnfgen\bin` (the file is `slnfgen.exe`) | `-Dir <folder>` |

The folder is created when it does not exist. Running the script again replaces the file, so the same command also upgrades.

## Put the folder on PATH

The script does not change your PATH. When the folder is not on PATH, it prints the line to add.

On Linux and macOS, add this to your shell profile (for example `~/.profile`, `~/.bashrc` or `~/.zshrc`), then open a new terminal:

```bash
export PATH="$HOME/.local/bin:$PATH"
```

On Windows, the script prints a command that adds the folder to your user PATH. Run it in PowerShell, then open a new terminal.

## Upgrade

Any of these works:

- `slnfgen update` installs the latest stable release in place. It reads the release files over HTTPS and checks the digest first. See [the update command](commands.md#update).
- `slnfgen update --check` only reports whether a newer release exists. It exits with 1 when one does.
- Run the install script again. It installs the latest release over the existing file.

`slnfgen update` works only for a copy installed as the single-file release binary, which is what the install scripts put in place. A copy started with `dotnet slnfgen.dll` cannot update itself.

## Uninstall

Linux and macOS:

```bash
rm -f "$HOME/.local/bin/slnfgen"
```

Windows, in PowerShell:

```powershell
Remove-Item -LiteralPath "$env:LOCALAPPDATA\slnfgen" -Recurse -Force
```

If you added the folder to PATH, remove that entry too. Nothing else on the system was changed.

## Check the download

The install script checks each archive against the `SHA256SUMS` file of the same release, and it stops before it runs anything when they differ. You can check the same things yourself.

Compare the digest of an archive with its line in `SHA256SUMS`:

```bash
sha256sum slnfgen-0.2.0-linux-x64.tar.gz      # on macOS: shasum -a 256 slnfgen-0.2.0-osx-arm64.tar.gz
grep slnfgen-0.2.0-linux-x64.tar.gz SHA256SUMS
```

On Windows, `Get-FileHash -Algorithm SHA256 slnfgen-0.2.0-win-x64.zip` gives the digest to compare.

Each archive also has a build provenance attestation. With the GitHub CLI:

```bash
gh attestation verify slnfgen-0.2.0-linux-x64.tar.gz --repo Endrelur/slnfgen
```

The install script does not check the attestation. A passing check exits with 0.

## Proxies

The Linux and macOS script uses `curl`, which reads `HTTPS_PROXY` (and `https_proxy`). The Windows script uses the system proxy settings of .NET, as set in Internet Options. Set the variable before you run the script:

```bash
HTTPS_PROXY=http://proxy.example:3128 sh install.sh
```

## Mirrors

`SLNFGEN_RELEASE_BASE_URL` replaces the GitHub release base for a mirror. The mirror must have the same layout as GitHub:

- `<base>/latest/download/SHA256SUMS` and `<base>/latest/download/<archive>` for the latest release, and
- `<base>/download/v<version>/SHA256SUMS` and `<base>/download/v<version>/<archive>` for a given version.

The base must start with `https://`. The only exceptions are `http://127.0.0.1` and `http://localhost`, which exist for tests. It may not contain a user name, a query or a fragment (`@`, `?`, `#`). Any other value stops the script with exit code 2 and a message that names the variable.

## What is supported

- **Linux:** x86_64 with glibc. Alpine and other musl systems are not supported in 0.1.0. The script stops with a message on them.
- **macOS:** Apple silicon (arm64). Intel Macs are not supported in 0.1.0.
- **Windows:** x64, through `install.ps1`, in Windows PowerShell 5.1 or PowerShell 7. Windows on arm64 is not supported.
- **macOS signing:** the macOS binaries are not signed or notarized. A file that a browser downloads gets a Gatekeeper warning. The install script and `slnfgen update` fetch the file themselves, and it is not marked as downloaded by a browser.
- **Package managers:** there is no winget, Homebrew, Scoop or apt package in 0.1.0. The release is on GitHub only, and nothing is published to NuGet.

## Build from source

Contributors can build the tool from a clone. It needs the .NET 10 SDK from `global.json`:

```bash
dotnet build src/SlnfGen.slnx -warnaserror
dotnet run --project src/SlnfGen.Cli -- --version
```

To get a single-file binary that is built the way the release builds it, run `scripts/publish-release.sh linux-x64 <out-dir>` (or `osx-arm64` or `win-x64`). A binary built from source runs through the dotnet host when it is started with `dotnet`, so `slnfgen update` will not update that copy. Install a release binary when you want updates.

## Troubleshooting

| What you see | Cause | What to do |
|---|---|---|
| `slnfgen: command not found` | The install folder is not on PATH. | Add the folder with the line the script printed, then open a new terminal. |
| `slnfgen has no build for <os> <arch>` | The system is not one of the supported ones. | See [What is supported](#what-is-supported). |
| `slnfgen has no build for musl Linux (Alpine)` | The system uses musl. | Use a glibc Linux, or build from source. |
| `does not match its SHA-256 digest` | The download was damaged or changed. Nothing was installed. | Run the script again. If it repeats, report it, because the release may be damaged. |
| `lists no archive for linux-x64` (or `win-x64`, `osx-arm64`) | The release has no archive for your system. | Check the release page, or install an older version with `--version`. |
| `could not download ... (HTTP 404)` | The version does not exist. | Check the version name on the release page. |
| `could not be reached` or a timeout | The network or the proxy failed. | Check the connection and `HTTPS_PROXY`, then run again. |
| `is running` (Windows) | `slnfgen.exe` is running from the install folder. | Run `slnfgen update`, or close the program that uses it, then run the script again. |
| `could not replace ... It may be in use` (Windows) | Another program has the file open. | Close it, then run the script again. The old file is kept. |
| `The attribute cannot be added because variable Version with value  would no longer be valid` (Windows) | Release 0.1.0's `install.ps1` was run through `iex` after a pipe, which cannot bind its parameter block. | Use the one-liner in the Install section, or the download form. The fix is in the release after 0.1.0. |
| `Version '...' does not match X.Y.Z or X.Y.Z-suffix` (Windows) | `-Version` is not an exact version such as `0.1.0` or `0.2.0-rc.1`. Nothing was installed. | Give the version in that form. |
| `slnfgen update` says `This copy was started with 'dotnet slnfgen.dll'` | The copy was built from source, not installed by the script. | Install the release binary with the script. |
| Exit code 2 from `install.sh` | A bad option or a bad `SLNFGEN_RELEASE_BASE_URL`. | Run `sh install.sh --help`, and check the variable. |

The install scripts exit with 0 on success and 1 on any failure in `install.ps1`. In `install.sh`, 1 is a failure of the download, the check or the installation, and 2 is a bad option or value.

Run as a session script (`Get-Content install.ps1 -Raw | Invoke-Expression`), `install.ps1` removes its own variables and functions when it ends, so a session is left as it was. A variable that you already had named `Version` or `Dir` is replaced at the start and cannot be restored. The scriptblock form has its own scope and does not touch the session.
