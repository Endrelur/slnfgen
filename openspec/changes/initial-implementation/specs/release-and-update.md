# Spec: release and update

Distribution is through GitHub Releases only. Nothing is published to nuget.org in this change. A user installs `slnfgen` with one command and upgrades it with `slnfgen update`.

## Release pipeline

- The workflow `.github/workflows/release.yml` runs when a tag `v<major>.<minor>.<patch>` (an optional `-<suffix>` marks a pre-release) is pushed on a commit that is reachable from `main`. It also runs without publishing (`dry run`) for pull requests that change release files and for manual dispatch.
- Scenario: the tag version differs from `<Version>` in `Directory.Build.props`. The workflow fails before building anything and names both values.
- Scenario: the tag is not reachable from `main`. The workflow fails and publishes nothing.
- The workflow first runs the same gate as CI on the tagged commit: build with warnings as errors, unit tests, the sdk integration test, format check and the CPM check.
- It builds self-contained single-file executables for `linux-x64`, `win-x64` and `osx-arm64`. Trimming is off, because Spectre.Console.Cli uses reflection. The task records archive size and `--version` start-up time for each target.
- Archives are named `slnfgen-<version>-<rid>.tar.gz` (Linux and macOS) or `slnfgen-<version>-<rid>.zip` (Windows). Each holds the executable, `LICENSE` and `README.md`.
- `SHA256SUMS` lists the SHA-256 of every archive, one per line, in the standard `sha256sum` format.
- Each archive gets a build provenance attestation.
- Scenario: before publishing, each archive is downloaded on a runner of its own operating system (ubuntu, windows, macos). It must run `slnfgen --version` and one `generate` on a small sample solution and give the expected result. If any smoke job fails, nothing is published.
- The GitHub Release is created last, with notes taken from the matching section of `CHANGELOG.md`. A tag with a suffix is marked as a pre-release. The release is not editable by the workflow after creation, and re-running the workflow for an existing release fails instead of replacing assets.
- Workflow safety: top-level `permissions` are empty, each job grants only what it needs, actions are pinned by commit SHA, no tag or branch name is placed inside a shell command through `${{ }}`, and one concurrent run per tag without cancellation.
- `docs/releasing.md` explains in plain steps how to cut a release.

## Install scripts

- `install.sh` (POSIX `sh`, Linux and macOS) and `install.ps1` (Windows PowerShell 5.1 and PowerShell 7) live in the repository root `scripts/` folder and are attached to every release.
- Defaults: the latest stable release, installed to `~/.local/bin` (`$env:LOCALAPPDATA\slnfgen\bin` on Windows). Options: `--version`, `--dir` (`-Version`, `-Dir`).
- Scenario: the script downloads the archive and `SHA256SUMS` over HTTPS, checks the hash, and only then extracts. A missing entry or a mismatch stops the script with a non-zero exit and installs nothing. The script never runs the downloaded program before the check passes.
- Scenario: running the script again installs the newer version over the old one, so it also works as an upgrade.
- No `sudo`. The script prints a PATH hint when the folder is not on `PATH`.
- Scenario: an unsupported operating system or architecture gives a clear message and a non-zero exit.
- The base URL is fixed to the GitHub releases of `Endrelur/slnfgen`. The environment variable `SLNFGEN_RELEASE_BASE_URL` may replace it for mirrors, and it must be `https://`, except for `http://127.0.0.1` and `http://localhost`, which exist for tests.
- `docs/install.md` shows the one-line install and also a download, inspect and run variant.

## `slnfgen update`

- `slnfgen update` installs the latest stable release in place. `--version <v>` picks an exact version (a downgrade is allowed when asked for explicitly, and a pre-release is installed only this way). `--check` only reports.
- Scenario: the installed version is the latest. It prints that it is up to date and exits 0.
- Scenario: `--check` and a newer version exists. It prints both versions and exits 1 (like `generate --check` reports drift). Without `--check` it updates.
- Scenario: the update downloads the archive for the current platform and `SHA256SUMS` from the same release, verifies the hash, and only then replaces the executable. A mismatch or a missing entry changes nothing and exits 6.
- Scenario: the replace is atomic where the operating system allows it. On Windows the running executable is renamed aside and the new one moved in, and the old file is removed on a later start or by the next update. If any step fails the original executable stays in place.
- Scenario: the executable is not a self-contained install (it runs through `dotnet slnfgen.dll`, from a source build or as another kind of tool). The command makes no change, says how this copy was run, and exits 6.
- Scenario: the folder is not writable. The message names the folder and points to the install script. Exit 6.
- The command makes network calls only when it is run. There is no background check, no telemetry, and no calls from any other command. It honours `HTTPS_PROXY`, has a 30 second request timeout, a 1 MB limit for the release metadata and a 200 MB limit for an archive.
- The release feed base URL follows the same rules as the install scripts. The command uses only static release files and never the GitHub API: `<base>/latest/download/SHA256SUMS` gives the latest stable version (from the archive names in it), and `<base>/download/v<version>/<file>` gives a given version. `/latest` never points at a pre-release or a draft.
- Exit code 6 means the update failed (feed unreachable, no matching asset, checksum, replace). Exit 130 on cancellation. Usage errors exit 2.
- Output follows `cli-experience.md`: a progress display for the download, plain output when piped, `--format json` for the result, no control characters from remote text.
- The design is result-driven. The Contracts layer declares the release feed and the binary replacer. The Application layer holds the use case and the version rules. The Infrastructure layer holds the GitHub adapter, the archive reader and the file replacer. Tests use fakes for the feed and the replacer. The Windows rename-aside path is tested through the replacer abstraction.
- Before the replace, the command runs the staged program with `--version` (10 seconds, at most 4 KiB of output, no input). The output must equal the release version. A failure exits 6 with "does not run on this machine", and nothing is replaced. The install scripts make the same check.
- Each download has a total time limit: 60 seconds for `SHA256SUMS` and 300 seconds for an archive, whatever the speed of the body. A timeout exits 6.
- The release base URL must not contain `@`, `?`, `#`, whitespace or control characters. The install scripts extract at most 300 MiB for the executable.
- The tool does not verify attestations itself. `docs/install.md` shows how a user can check one with the GitHub CLI.

## Limits (documented)

- macOS binaries are not signed or notarized. A file downloaded with a browser gets a Gatekeeper warning. A file fetched by the install script or by `slnfgen update` does not.
- Linux builds target glibc. musl (Alpine) is not supported in 0.1.0.
- There is no package-manager distribution (winget, Homebrew, Scoop, apt) in 0.1.0.
