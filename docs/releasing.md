# Releasing

This page is for the maintainer who cuts a release. A release is a GitHub Release of `Endrelur/slnfgen` with three archives, a checksum file and a build provenance attestation for each archive. Nothing is published to NuGet.

The workflow is `.github/workflows/release.yml`. Its scripts are in `scripts/`. The tests of the scripts run in CI (`bash scripts/tests/run.sh`).

## Cut a release

1. Pick the version, for example `0.2.0`, or `0.2.0-rc.1` for a pre-release.
2. On a branch, set `<Version>` in `Directory.Build.props` to that version. Add a `## [0.2.0]` section to `CHANGELOG.md`. The notes of the release are that section, so it must not be empty.
3. Open a pull request. A pull request that changes `Directory.Build.props` or another release file runs the release workflow in dry-run mode. Wait for it to pass. Merge to `main`. Before you tag, run `bash scripts/check-installers.sh` on the merged commit. It fails when `scripts/install.sh` or `scripts/install.ps1` is missing, and a release without them is a bug.
4. On `main`, at the merged commit, create the tag and push it:

   ```bash
   git checkout main && git pull
   git tag -a v0.2.0 -m "slnfgen 0.2.0"
   git push origin v0.2.0
   ```

5. Watch the run in the Actions tab. When it passes, the release is there with its assets.

The tag must be `v` followed by the version in `Directory.Build.props`, and the tagged commit must be reachable from `main`. The workflow refuses anything else before it builds.

## What the workflow does

For a tag push, the jobs run in this order:

| Job | What it does |
|---|---|
| `plan` | Checks that the tag matches `<Version>`, and that the tagged commit is on `main`. It sets the version and whether this is a pre-release. It also checks that `scripts/install.sh` and `scripts/install.ps1` are in the repository. |
| `gate` | Runs the same checks as CI on the tagged commit: build with warnings as errors, script tests, unit tests, format, central package management, and the dotnet/sdk integration tests. |
| `build` | Runs once for each of `linux-x64`, `win-x64` and `osx-arm64`. It publishes one executable and packages it. |
| `checksums` | Writes `SHA256SUMS` for the three archives. |
| `smoke` | Runs on `ubuntu-latest`, `windows-latest` and `macos-latest`. Each job extracts its own archive and runs `scripts/smoke-test.sh`. |
| `release` | Runs only after all of the above pass. It checks the installers again, refuses to continue if a release for the tag exists, attests the archives, and creates the release with the archives, `SHA256SUMS` and the two installers. |

A pull request or a manual run (`workflow_dispatch`) does the same work up to `smoke`, with the version from `Directory.Build.props`. It never runs `release`. Use the manual run from the Actions tab to check a branch.

The release holds the three archives, `SHA256SUMS` and the two install scripts. The names are in [Release file names](#release-file-names).

The release notes are the `CHANGELOG.md` section of the version. A tag with a suffix, such as `-rc.1`, is created as a pre-release.

The build targets are self-contained single files. Trimming and ahead-of-time compilation are off, because Spectre.Console.Cli uses reflection. The publish settings live in one place, `scripts/publish-release.sh`, which the workflow and a local build both run.

The `macos-latest` label is an arm64 runner. The runner-images README on `main` (checked on 2026-12-01) lists `macos-latest` under "macOS 26 Arm64", and the Intel images have their own labels. The `osx-arm64` archive is built on Linux, and its smoke job runs on an arm64 Mac.

## Release file names

This section defines the names of the release files. The install scripts, the update command and the tests all read these names, so change them here and in the code together.

| File | Name |
|---|---|
| Linux archive | `slnfgen-<version>-linux-x64.tar.gz` |
| macOS archive | `slnfgen-<version>-osx-arm64.tar.gz` |
| Windows archive | `slnfgen-<version>-win-x64.zip` |
| Checksums | `SHA256SUMS` |
| Installers | `install.sh` and `install.ps1` |

- `<version>` is `X.Y.Z` or `X.Y.Z-suffix`, the same text as `<Version>` in `Directory.Build.props`.
- Each archive holds `slnfgen` (or `slnfgen.exe`), `LICENSE` and `README.md`, each once, at the root. Nothing else is in it.
- `SHA256SUMS` lists the archives in `sha256sum` format: a SHA-256 digest in lower-case hex, two spaces, and the file name. It lists one version only.
- The release files are at `<base>/latest/download/<file>` for the latest stable release, and at `<base>/download/v<version>/<file>` for a given version. `<base>` is `https://github.com/Endrelur/slnfgen/releases`, or the `SLNFGEN_RELEASE_BASE_URL` of a mirror.

Where the rules are implemented:

- `src/SlnfGen.Domain/Releases/ReleaseArchives.cs` and `ReleasePlatform.cs`: the update command.
- `scripts/install.sh` and `scripts/install.ps1`: the install scripts, which parse the same names.
- `scripts/package-release.sh` and `scripts/write-checksums.sh`: write the names.
- `scripts/tests/test-install-sh.sh` builds the archives with `package-release.sh` and installs them with `install.sh`, so a change in one place only makes these tests fail. `scripts/tests/test-install-ps1.ps1` and the `install-e2e` job of CI check the Windows side in the same way.

## Verify a release

Download the archive and `SHA256SUMS` from the release page, then:

```bash
sha256sum --check --ignore-missing SHA256SUMS
```

On Windows, use `Get-FileHash -Algorithm SHA256` and compare with the line in `SHA256SUMS`.

To check the build provenance attestation of an archive, with the GitHub CLI:

```bash
gh attestation verify slnfgen-0.2.0-linux-x64.tar.gz --repo Endrelur/slnfgen
```

A passing check exits 0. Compare the source commit that the attestation names with the tagged commit before you trust the archive.

## Check the installers and the update path

`scripts/tests/e2e-update.sh` publishes the executable for the platform it runs on as 0.1.0 and 0.2.0, packages both, and serves the release tree on `127.0.0.1`. It installs 0.1.0 with the platform installer, `install.sh` on Linux and macOS, and `install.ps1` under Windows PowerShell 5.1 and PowerShell 7 on Windows. Then it runs `slnfgen update` through the real HTTP feed. It covers `--check`, the update, up to date, a downgrade, a checksum mismatch that leaves the file unchanged, a missing version, and a copy started through `dotnet`. On Windows it also holds the executable open and records whether the update fails cleanly or succeeds.

The `install-e2e` job of CI runs it on Linux, macOS and Windows. It takes a few minutes, so `scripts/tests/run.sh` does not run it. Run it by hand before a release that changes the update command, the install scripts or the archive layout. It needs the dotnet SDK, Python 3, GNU tar and gzip, and `sha256sum` or `shasum`. Windows also needs `zip`, `powershell` and `pwsh`. macOS needs GNU tar and GNU touch, which `brew install gnu-tar coreutils` provides when their `gnubin` folders are first on PATH.

## When a smoke job fails

Nothing is published when a smoke job fails. The `release` job does not run.

1. Open the failed job and read the step that failed. `smoke-test.sh` prints the check that failed, for example that `--version` printed a different text, or that `generate --check` reported drift.
2. If the code is wrong, fix it on a branch, merge it to `main`, and release again. If the tag is still unused, see "Re-run a workflow" below.
3. If the problem is in the runner (for example, a download that timed out), re-run the failed jobs from the run page. Nothing has been published, so this is safe.

## Re-run a workflow

Use **Re-run failed jobs** or **Re-run all jobs** on the run page. This runs the same commit with the same tag.

The `release` job checks for an existing release first. It stops with an error and changes nothing if one exists, and it never replaces assets. A re-run after a successful release therefore fails at that check. This is intended.

If a run created the release and then failed while it uploaded the assets, the release exists with missing files. Delete that release, keep the tag, and re-run:

```bash
gh release delete v0.2.0 --repo Endrelur/slnfgen --yes
```

## Delete a bad release

Deleting a release does not delete its tag. To remove a bad release completely:

```bash
gh release delete v0.2.0 --repo Endrelur/slnfgen --yes
git push --delete origin v0.2.0
git tag -d v0.2.0
```

Deleting a tag does not revoke an attestation that was already created. If the release is wrong, do not reuse the same version for a different build. Release a new version instead, for example `0.2.1`.

## Measured sizes and start-up

Measured on 2026-12-01 on the development machine (Linux x64, .NET 10 SDK). Start-up is the median of 10 fresh processes that run `--version`, after one warm-up run. The archives are the output of `scripts/package-release.sh` for the linux-x64 build.

| Build | Executable | `--version` start-up |
|---|---|---|
| Framework-dependent apphost (publish folder 2.9 MB, needs the .NET 10 runtime) | 0.1 MB | 144 ms (range 140 to 149 ms) |
| Self-contained single file, chosen | 75.9 MB | 168 ms (range 162 to 170 ms) |
| + `EnableCompressionInSingleFile=true` | 40.4 MB | 231 ms (range 226 to 239 ms) |
| + `DebugType=none` | 75.9 MB | 160 ms (range 158 to 167 ms) |
| + compression + `DebugType=none` | 40.4 MB | 235 ms (range 226 to 243 ms) |

The choice:

- Compression saves 47% of the executable, which is over the 40% threshold. It adds about 63 ms to start-up over the plain single file, which is over the 30 ms limit. It does not help the download either: the gzipped compressed single file is 33.1 MB, against 32.9 MB for the plain file.
- `DebugType=none` does not change the shipped file. The `.pdb` files are written next to the executable, not inside it, and only the executable is packaged. Its start-up difference is within the noise.
- So the plain self-contained single file is used, and nothing else is set.

The archives, from the same build:

| Archive | Size |
|---|---|
| `slnfgen-0.1.0-linux-x64.tar.gz` | 32.9 MB |
| `slnfgen-0.1.0-osx-arm64.tar.gz` | 31.2 MB |
| `slnfgen-0.1.0-win-x64.zip` | 32.9 MB |

The `win-x64` and `osx-arm64` executables were published on Linux and were not run. Their sizes are 75.9 MB and 82.4 MB.
