# T11: the 0.3.0 statistics run and the after numbers

Status: the run is recorded in `docs/data/statistics.json` (run 0.3.0, collected 2026-12-04, attribution `evidence`). Two of
the spec's targets are not met (scenarios 2 and 3). The reproduction (`--verify`) passes for 29 of 30 repositories and fails
for iot (section 6). Labels: **measured** is a number from a command in this note; **recorded** is a number in a file of this
repository; **not measured** is a claim these runs do not cover.

Commits (branch `docs/t11-after-numbers`, base `03dd46c`, author Endrelur):

- `cb9bfdc` collector fix: the oracle gets `--projects <universe>`; the cache key includes the oracle input. Red first (section 2).
- The result commit holds the data file, the renderer output and `docs/performance.md`. `tasks.md` names its SHA.

## 1. Why the collector was changed

The first 0.2.0 re-run (2026-12-04 09:44, with the release's collector at `03dd46c`) stopped with exit 2:
`refused: the oracle's closures of sdk do not cover the solution's projects`. The oracle at `ed507a4` (accuracy-gaps, scenario 67)
evaluates every entry of a solution whatever its extension. sdk lists 13 `.shproj` entries; they fail on Linux (MSB4278, a Visual
Studio import), so the oracle's closure keys were not the collector's universe (project extensions only), and the equality check
refused the run. The same happens for roslyn (44 `.shproj`), aspnetcore (`.sfxproj`, `.wixproj`), arcade (`.shproj`), winforms
(`.ilproj`, `.msbuildproj`, `.shproj`) and bitwarden-server (`.sqlproj`). Solution folders are not evaluated.

The fix (`cb9bfdc`): `measure_repository` passes the oracle `--projects <universe>` (scenario 38 allows it), so non-project entries
are never evaluated. The equality check is unchanged. The oracle cache key has a new field, `oracleInput`, so an entry made with
`--solution` is never reused for `--projects`, and two universes never share an entry. A diagnostic (not data) showed that for sdk
Debug the closures of the 193 universe projects are identical under `--solution` and `--projects`.

Tests, red first. `python3 scripts/tests/test_collect_statistics.py CollectorTests` failed with 2 failures
(`test_the_oracle_is_given_only_the_universe_projects_and_never_a_non_project_entry`,
`test_the_oracle_receives_exactly_the_documented_arguments`); `CacheTests` failed with 1 failure and 1 error (the key test and the
cache-entry field set). After the fix: CollectorTests 28 OK, CacheTests 5 OK, SandboxTests 6 OK.
`bash scripts/tests/run.sh`: exit 0, `162 passed, 0 failed, 0 skipped`. `shellcheck scripts/*.sh scripts/tests/*.sh`: exit 0.
The fake oracle now reports a non-project entry given `--solution` as an incomplete closure with exit 1, as the real oracle does.

## 2. Method, commands and wall times

Machine: AMD Ryzen 7 2700X, 8 cores, 16 threads, 30.3 GiB, Linux 7.0. The `machine.dotnetSdk` of every run is `11.0.100`: the
collector ran from a scratch folder outside the repository (the repository's `global.json` pins SDK 10.0.100 and makes
`dotnet --version` report 10.0.403 inside it). Binaries: `slnfgen-0.2.0` sha256 `2bafbb71…` (the stored baseline's value);
`slnfgen-0.3.0` sha256 `4d6699d3…`, `--version` prints `0.3.0`. Oracle: `scripts/msbuild_closure.py` at `ed507a4` or later, sha256
`608d3a6d…`; MSBuild reported 18.12.2 or 18.9.15 depending on the repository's SDK.

Setup: `git log -1` = `03dd46c`, status clean; `python3` 3.14.9; `dotnet --version` 11.0.100 outside the repository.

| Step | What | Exit | Wall time |
| :--- | :--- | ---: | :--- |
| 0 | first 0.2.0 re-run, collector at `03dd46c` | 2 (refused) | 09:42:47 to 09:44:18 |
| 1 | `test_collect_statistics.py CollectorTests`, `CacheTests`, before the fix | 1 (failures) | — |
| 2 | `bash scripts/tests/run.sh` after the fix | 0 (162 passed) | 2 min 0.7 s |
| 3 | `shellcheck scripts/*.sh scripts/tests/*.sh` | 0 | — |
| 4 | 0.2.0 re-run, accuracy and timing, scratch file `rerun-0.2.0.json` (oracle computed: 60 runs) | 0 | 09:51:32 to 09:56:22 (oracle 4 min 40 s) |
| 5 | 0.2.0 timed run, scratch file `rerun-0.2.0-timed.json` (oracle cached) | 0 | 09:59:40 to 10:00:16 |
| 6 | 0.3.0 run appended to `docs/data/statistics.json` (oracle cached) | 0 | 10:00:46 to 10:01:26 |
| 7 | 30 × `--verify --repo <name>` for 0.3.0 | 0 for 29, 1 for iot | 10:05:49 to 10:24:12 |
| 8 | `scripts/render-statistics.py` | 0 | — |
| 9 | `scripts/render-statistics.py --check` | 0 (up to date) | — |
| 10 | 0.2.0 and 0.3.0 CLI on the 30 sample configurations, scratch (section 7.1) | 0 (umbraco 0.2.0: 4) | about 4 min |

Commands. Common options: `--fixtures <wt>/fixtures.json --checkouts <corpus>/fixtures --cache-dir <corpus>/oracle-cache
--collected-on 2026-12-04`, run as `python3 -u <absolute path>/scripts/collect-statistics.py` from a scratch folder.

- Step 4: `--cli <corpus>/bin/slnfgen-0.2.0 --tool-commit 4a8f10fdf1924b7aefa9c4e17e7ee85a810b5167 --tool-build release-download --timing --data <scratch>/rerun-0.2.0.json`
- Step 5: as step 4 with `--data <scratch>/rerun-0.2.0-timed.json`
- Step 6: `--cli <corpus>/bin/slnfgen-0.3.0 --tool-commit 03dd46cdfec6381635daa65f0aff177d5b93cd87 --tool-build release-download --timing --data <wt>/docs/data/statistics.json`
- Step 7: `--verify --repo <name> --cli <corpus>/bin/slnfgen-0.3.0 --data <wt>/docs/data/statistics.json`

Timing and the uptime rule. The rule (load average below 2.0 before and after each timed block) was checked with `uptime` and
with a sampler (5-second samples of `/proc/loadavg` and the top processes, in scratch). The first run of step 4 did not satisfy
it: its timing started with a 1-minute load of 11.4, right after its own oracle work. A 0.3.0 run appended at that moment was
reverted with `git checkout -- docs/data/statistics.json` before the accepted run (step 6). The accepted timing runs are steps 5
and 6: each process started with a 1-minute load of 0.54 (step 5) and 0.52 (step 6), and ended with 0.74 and 0.96; the sampler shows one
`slnfgen` process at a time in those windows. The step 4 file is used for accuracy only; its accuracy equals step 5's (checked). Step 7
does not satisfy the rule for four timed repositories (section 6).

## 3. Comparability of the before run

The committed 0.2.0 run (collector `58a99be`, oracle `b05141a2`) and the scratch 0.2.0 re-run (collector `cb9bfdc`, oracle `608d3a6d`,
same configurations) were compared repository by repository: ground truth, valid samples, and every count and every sample row.

- 29 of 30 repositories are identical in every count and every sample row.
- iot differs: ground truth 43 (committed) and 44 (re-run); valid samples 9 and 10. One sample (start `eng/common/internal/Tools.csproj`)
  is incomplete in the committed run and complete in the re-run; `evaluatedShare` is 0.997 and 1.0.
- The cause is the NuGet package cache, not the oracle script (inferred from the runs below). With a fresh `DOTNET_CLI_HOME` and
  `NUGET_PACKAGES` (the collector's child environment), the iot Debug oracle took 44.9 s and 46.1 s, reported `evaluatedAlone` 348
  and `MSB4236: The SDK 'Microsoft.DotNet.Arcade.Sdk' specified could not be found`, and left `Tools.csproj` incomplete. The same
  oracle with `NUGET_PACKAGES` pointing at the warm cache completed in 5.0 s. The committed iot Debug run took 45.9 s (the same
  cold signature), so its NuGet cache was probably cold; the re-run took 5.0 s. The old oracle script (`b05141a2`, from `6bcfa25`)
  and the new one both give a complete `Tools.csproj` with a warm cache.
- So the committed 0.2.0 run is comparable as "before" for 29 repositories. For iot the "before" numbers in this note come from the
  scratch re-run, and the previous-run bars of the iot rows in the charts come from a run with a cold NuGet cache. The data file was
  not edited.

Scratch files (not in the repository): `rerun-0.2.0.json`, `rerun-0.2.0-timed.json`, the step 10 outputs and the iot diagnostics.

## 4. Before and after: accuracy

Before = 0.2.0 (committed run; iot from the scratch re-run, section 3). After = 0.3.0. Each cell is `before → after`. Sample rule: 10
starts per repository (all projects when there are fewer), as the spec says. Columns: error extras are in-universe extras that are
not platform extras; "unexplained extras" exist only in the 0.3.0 run.

| Repository | Valid samples | Ground truth | Found | Missed | Error extra | Platform extra | Complete filters | Explained L1 | Explained L2 | Unexplained misses | Unexplained extras |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| sdk | 10 → 10 | 59 → 59 | 54 → 56 | 5 → 3 | 0 → 0 | 0 → 0 | 7 → 9 | 0 → 0 | 0 → 0 | 5 → 3 | – → 0 |
| roslyn | 10 → 10 | 89 → 89 | 88 → 89 | 1 → 0 | 0 → 0 | 0 → 0 | 9 → 10 | 0 → 0 | 0 → 0 | 1 → 0 | – → 0 |
| aspnetcore | 9 → 9 | 181 → 181 | 176 → 176 | 5 → 5 | 0 → 0 | 0 → 0 | 5 → 5 | 2 → 2 | 0 → 3 | 3 → 0 | – → 0 |
| iot | 10 → 10 | 44 → 44 | 44 → 44 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| garnet | 10 → 10 | 126 → 126 | 126 → 126 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| jellyfin | 10 → 10 | 90 → 90 | 80 → 90 | 10 → 0 | 0 → 0 | 0 → 0 | 0 → 10 | 0 → 0 | 10 → 0 | 0 → 0 | – → 0 |
| skiasharp | 10 → 10 | 29 → 29 | 24 → 29 | 5 → 0 | 0 → 10 | 0 → 0 | 6 → 6 | 0 → 0 | 5 → 0 | 0 → 0 | – → 1 |
| aspire | 10 → 10 | 67 → 67 | 45 → 45 | 22 → 22 | 3 → 3 | 0 → 0 | 5 → 5 | 10 → 21 | 9 → 1 | 3 → 0 | – → 3 |
| orleans | 10 → 10 | 199 → 199 | 44 → 199 | 155 → 0 | 0 → 0 | 0 → 0 | 0 → 10 | 0 → 0 | 125 → 0 | 30 → 0 | – → 0 |
| extensions | 10 → 10 | 73 → 73 | 70 → 73 | 3 → 0 | 0 → 0 | 0 → 0 | 7 → 10 | 3 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| arcade | 10 → 10 | 32 → 32 | 30 → 30 | 2 → 2 | 0 → 0 | 0 → 0 | 9 → 9 | 0 → 0 | 0 → 2 | 2 → 0 | – → 0 |
| reactive | 9 → 9 | 32 → 32 | 30 → 32 | 2 → 0 | 0 → 0 | 0 → 0 | 8 → 9 | 0 → 0 | 2 → 0 | 0 → 0 | – → 0 |
| orchardcore | 10 → 10 | 179 → 179 | 179 → 179 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| powershell | 10 → 10 | 34 → 34 | 34 → 34 | 0 → 0 | 0 → 8 | 8 → 0 | 10 → 2 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| avalonia | 10 → 10 | 176 → 176 | 176 → 176 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| nunit | 10 → 10 | 37 → 37 | 37 → 37 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| dapper | 10 → 10 | 20 → 20 | 18 → 20 | 2 → 0 | 0 → 0 | 0 → 0 | 8 → 10 | 0 → 0 | 2 → 0 | 0 → 0 | – → 0 |
| umbraco | 10 → 10 | 105 → 105 | 105 → 105 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| machinelearning | 10 → 10 | 166 → 166 | 166 → 166 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| winforms | 10 → 10 | 49 → 49 | 49 → 49 | 0 → 0 | 6 → 6 | 0 → 0 | 4 → 4 | 0 → 0 | 0 → 0 | 0 → 0 | – → 6 |
| semantic-kernel | 10 → 10 | 84 → 84 | 84 → 84 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| azure-functions-host | 10 → 10 | 37 → 37 | 37 → 37 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| efcore | 10 → 10 | 77 → 77 | 77 → 77 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| fsharp | 10 → 10 | 28 → 28 | 28 → 28 | 0 → 0 | 0 → 4 | 0 → 0 | 10 → 9 | 0 → 0 | 0 → 0 | 0 → 0 | – → 1 |
| nuget-client | 10 → 10 | 175 → 175 | 173 → 175 | 2 → 0 | 0 → 0 | 0 → 0 | 9 → 10 | 0 → 0 | 2 → 0 | 0 → 0 | – → 0 |
| msbuild | 10 → 10 | 66 → 66 | 66 → 66 | 0 → 0 | 0 → 8 | 0 → 0 | 10 → 6 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| bitwarden-server | 10 → 10 | 135 → 135 | 135 → 135 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| osu | 10 → 10 | 36 → 36 | 36 → 36 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| newtonsoft-json | 4 → 4 | 8 → 8 | 8 → 8 | 0 → 0 | 0 → 0 | 0 → 0 | 4 → 4 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |
| xunit | 10 → 10 | 52 → 52 | 52 → 52 | 0 → 0 | 0 → 0 | 0 → 0 | 10 → 10 | 0 → 0 | 0 → 0 | 0 → 0 | – → 0 |

Totals over the 30 repositories (sums of the per-sample counts):

| Measure | 0.2.0 (before) | 0.3.0 (after) |
| :--- | ---: | ---: |
| Valid samples | 292 | 292 |
| Ground truth | 2485 | 2485 |
| Found, pooled recall | 2271 (91.39%) | 2453 (98.71%) |
| Missed | 214 | 32 |
| Error extras | 9 | 39 |
| Platform extras | 8 | 0 |
| Scope extras (outside the universe, not errors) | 7 | 7 |
| Complete filters (share of valid samples) | 241 (82.5%) | 258 (88.4%) |
| Explained, level 1 | 15 | 23 |
| Explained, level 2 | 155 | 6 |
| Unexplained misses | 44 | 3 |
| Unexplained extras (field of 0.3.0) | not in the 0.2.0 run | 11 |

The stored 0.2.0 run alone (iot as stored: ground truth 2484, valid 291, found 2270, complete 240) gives a pooled recall of 91.38%;
this is the value the earlier README and `docs/benchmarks.md` quoted (91.4%).

The rise of error extras from 9 to 39 is 30 more. Eight of the 39 are the powershell extras that the 0.2.0 run counted as platform
extras: the platform rule is a text heuristic on GEN006 messages (`platform_extra` in the collector), and in 0.3.0 the same operating-system
constructs are reported as GEN010 `operatingSystemEdge` evidence, so these 8 are error extras explained by that evidence. Of the 39,
28 are explained by evidence (section 8) and 11 are not.

Findings per code, sum over the 30 repositories (`findingCounts`):

| Code | 0.2.0 | 0.3.0 |
| :--- | ---: | ---: |
| GEN001 | 554 | 135 |
| GEN002 | 3 | 4 |
| GEN003 | 3 | 0 |
| GEN006 | 230 | 147 |
| GEN007 | 21 | 19 |
| GEN008 | 0 | 3 |
| GEN009 | 0 | 35 |
| GEN010 | 0 | 41 |
| SEL003 | 9 | 0 |

## 5. Before and after: timing

Timed repositories: sdk, roslyn, aspnetcore, iot, garnet. Each row is the median of 7 recorded runs after 2 warm-ups, one filter with
every project of the solution, a fresh process per run (the timing configuration, not the four-filter command of
`docs/performance.md`). The same-day 0.2.0 run is step 5 (2026-12-04, release binary `slnfgen-0.2.0`); the stored baseline is the
2026-12-03 run. Times in milliseconds.

| Repository | Mode | 0.2.0 2026-12-03 (stored) | 0.2.0 2026-12-04 (same day) | 0.3.0 2026-12-04 | 0.3.0 vs same-day 0.2.0 | 0.3.0 vs 2026-12-03 |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: |
| sdk | single | 198.5 | 198.0 | 218.5 | +10.3% | +10.1% |
| sdk | parallelAuto | 171.6 | 170.5 | 186.4 | +9.3% | +8.7% |
| sdk | parallel4 | 176.1 | 183.5 | 193.1 | +5.2% | +9.6% |
| roslyn | single | 245.3 | 244.8 | 268.0 | +9.5% | +9.3% |
| roslyn | parallelAuto | 188.8 | 192.9 | 212.7 | +10.3% | +12.7% |
| roslyn | parallel4 | 206.9 | 207.7 | 220.9 | +6.3% | +6.8% |
| aspnetcore | single | 334.8 | 332.0 | 417.4 | +25.7% | +24.7% |
| aspnetcore | parallelAuto | 237.1 | 231.0 | 275.7 | +19.4% | +16.3% |
| aspnetcore | parallel4 | 250.0 | 249.7 | 277.6 | +11.2% | +11.1% |
| iot | single | 223.3 | 224.5 | 236.9 | +5.5% | +6.1% |
| iot | parallelAuto | 189.2 | 184.2 | 196.8 | +6.9% | +4.0% |
| iot | parallel4 | 195.8 | 193.4 | 204.2 | +5.6% | +4.3% |
| garnet | single | 155.4 | 155.5 | 154.9 | -0.4% | -0.3% |
| garnet | parallelAuto | 146.6 | 144.3 | 150.8 | +4.5% | +2.8% |
| garnet | parallel4 | 154.2 | 149.4 | 150.8 | +0.9% | -2.2% |

The ReadyToRun figures (scenario 76) are in `docs/performance.md`, section "End to end, ReadyToRun release binaries". The 0.2.0
medians of the two days differ by -3.1% to +4.2% across the fifteen rows, which is the day-to-day noise of this machine.

## 6. Verification (`--verify`)

`--verify` was run once per repository (30 processes). Each run uses a fresh cache, so the oracle runs again for each.

- 29 repositories: `verify: every check passed` (accuracy counts and, for the timed repositories, the timing within 25%).
- iot: exit 1, `verify: 17 check(s) failed`. The fresh cache has no NuGet packages, so iot's `Tools.csproj` closure is incomplete
  (the cold signature of section 3); the sample is invalid and the counts differ from the stored run (valid 9 against 10). The stored
  run used a warm cache. Scenario 6 (verify reproduces the tables) is therefore not met for iot. The design gap: verify deletes its
  cache, and the NuGet packages that the repository's `msbuild-sdks` need are not in it. Fixing it needs a decision (for example, a
  NuGet folder for verify outside the fresh cache).
- Timing inside verify: the timing block runs after the oracle of the same process, so the uptime rule cannot hold for it. The
  1-minute load after the oracle phase was 3.99 (sdk), 7.89 (roslyn), 9.34 (aspnetcore) and 6.45 (iot). The checks passed: sdk
  -0.7%, -0.1%, +1.2%; roslyn +0.6%, -0.4%, -0.7%; aspnetcore +0.2%, +4.8%, +1.9%; iot -0.8%, +1.3%, +2.7% (single, parallelAuto,
  parallel4). garnet's oracle is small: its load was 0.58 before and 0.65 after; its checks are +1.3%, +4.7%, +0.1%. The timing
  evidence of this note is steps 5 and 6, which satisfy the rule.

## 7. The scenarios (the T11 list of accuracy-gaps)

Verdicts: **met**, **not met**, **not measurable here**, or **measured elsewhere**. "Sample" means the 10 sampled starts per
repository, not every project as a start.

| Scenario | Target (short) | Verdict | Numbers |
| :--- | :--- | :--- | :--- |
| 2 | every missed pair has a finding: `unexplainedMisses` 0 in every repository | **not met** | 3 unexplained misses, all in sdk (`test/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff.Tests`); 0.2.0 had 44 |
| 3 | `unexplainedExtras` 0 in every repository | **not met** | 11: winforms 6, aspire 3, skiasharp 1, fsharp 1 |
| 4 | recall never decreases: no lost project per start | **met** on the samples | 0 lost projects in all 292 valid samples (set level, section 7.1). Projects gained over 0.2.0 in the same samples: orleans 155, skiasharp 15, jellyfin 10, msbuild 8, fsharp 4, extensions 3, sdk 2, dapper 2, reactive 2, nuget-client 2, roslyn 1; 22 of them are outside the truth (skiasharp 10, msbuild 8, fsharp 4) |
| 6 | the tables are in this note and in `docs/benchmarks.md`; `--verify` reproduces them | **not met** as written | the tables are here and in `docs/benchmarks.md`; verify reproduces 29 of 30 repositories; iot fails (section 6) |
| 14 | skiasharp (25 missed in probe B), dapper (2), reactive (2): no missed pair | **met** on the samples | skiasharp 5 → 0, dapper 2 → 0, reactive 2 → 0 (the probe B all-starts numbers were not re-measured) |
| 20 | jellyfin (40 missed in probe B): no missed pair and no extra | **met** on the samples | jellyfin missed 10 → 0, extras 0 |
| 30 | orleans, every project as a start: 0 missed, 0 extra | **met** on the samples; all starts **not measured** | samples: missed 155 → 0, extras 0; `allstarts.py` not run |
| 38 | orchardcore: no extra (14 in probe B); the 18 "not in the supported grammar" constructs gone | **met** for the extras; the construct count **not reproduced** | extras 0 on the samples. The 0.2.0 run has one grammar finding (5 constructs, GEN006) and no other; 0.3.0 has none |
| 65 | Arcade-caused misses of aspire, extensions and arcade: option on measured; option off explained by GEN009 or GEN007 | **not measurable here** for the option on; option off **met** on the samples | the pins do not set `msbuildSdks`. Option off: aspire 22 missed, 0 unexplained (L1 21, L2 1); extensions 3 → 0; arcade 2 missed, 0 unexplained (L2 2, GEN007). The collector's levels do not include GEN009, so "GEN009 or GEN007" is not checked by the collector |
| 75 | sdk, roslyn, aspnetcore allocation at most 1.20 times 0.2.0; wall time at most 0.2.0 plus 25 ms | **measured elsewhere**: **not met** for the evidence-on aspnetcore build | `docs/performance.md`, "Targets not met" (2026-12-03, not re-run here): evidence on, aspnetcore 68.13 MB against 55.03 MB = 1.24 times (target 1.20); the lean build is 1.16. The sdk and roslyn allocation figures are not in that note: not measurable here |
| 76 | ReadyToRun end-to-end timing against 0.2.0 built the same way, recorded | **met** (recorded, not asserted) | single-mode medians, same day: sdk +10.3%, roslyn +9.5%, aspnetcore +25.7%, iot +5.5%, garnet -0.4%; `docs/performance.md` |
| 92 | winforms, every start, SDK option off: 2 pairs found, 11 Arcade pairs missed and explained | **not measurable here** | sampled starts: winforms missed 0, error extras 6 (unexplained 6, section 8). The 11 pairs are not among the sampled misses; `allstarts.py` not run |
| 93 | winforms, SDK option on, pinned Arcade in the package folder: no missed pair | **not measurable here** | the corpus pins do not set the option |
| 94 | extensions with `RepoRoot` set: the 120 misses of 0.2.0 are found | **not measurable here** | the corpus pin has no `RepoRoot`. Without it extensions has 0 missed on the samples (0.2.0: 3) |
| 95 | extensions without `RepoRoot`, option off: every remaining miss explained | **met** on the samples | extensions missed 3 → 0, unexplained 0 |

Scenarios 2 and 3 are the headline targets (target zero). They are not met; the unexplained cases are in section 8.

### 7.1 Set-level check of scenario 4

The data file holds counts. For each repository, the configuration of its run folder (the sample configuration of the collector)
was run with the 0.2.0 binary and with the 0.3.0 binary, the filters were read from `out/*.slnf`, and for every valid sample the sets
were compared with the union of the Debug and Release closures of the start (from the oracle cache of the 0.3.0 run). The set-level
result, lost (in the 0.2.0 filter and in the truth, not in the 0.3.0 filter): 0 for all 30 repositories and 292 valid samples
(extensions was re-run for its tenth start, whose start is a path and not a file stem). Umbraco's 0.2.0 run exits 4 (three IIS Express
URL entries, GEN003) and its 0.3.0 run exits 0 (GEN008), as accuracy-gaps scenario 49 says.

## 8. Unexplained misses and extras of 0.3.0

Each entry gives the count, the repository's project, and the finding wording printed by the 0.3.0 CLI for the sample's configuration.

**sdk, 3 unexplained misses (one start).** Start `test/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff.Tests/Microsoft.DotNet.ApiDiff.Tests.csproj`.
Missed: `src/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff/Microsoft.DotNet.ApiDiff.csproj`, `src/Compatibility/GenAPI/Microsoft.DotNet.GenAPI/Microsoft.DotNet.GenAPI.csproj`,
`src/Compatibility/Microsoft.DotNet.ApiSymbolExtensions/Microsoft.DotNet.ApiSymbolExtensions.csproj`. The project has
`<ProjectReference Include="$(RepoRoot)src\Compatibility\...">`; the pin sets no property, and a file named `testAsset.props` defines
`RepoRoot` in this checkout. The 0.3.0 wording: `Project 'test/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff.Tests/Microsoft.DotNet.ApiDiff.Tests.csproj' references 'test/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff.Tests/src/Compatibility/ApiDiff/Microsoft.DotNet.ApiDiff/Microsoft.DotNet.ApiDiff.csproj', which is not in the solution.` (GEN001). No GEN007 names `RepoRoot`. The sdk run has 27 unreadable-import findings; they are run-level evidence and do not explain a miss at level 1 or 2.

**winforms, 6 unexplained extras.** One project, `src/Accessibility/ver/Accessibility-version.csproj`, in six starts. The run's findings for these starts: `Imported file 'Analyzer.props' could not be accessed: No such file or directory. The references in that file are unknown, so a filter may lack a dependency.` (the same wording for `FacadeAssemblies.props`, `ApiCompatibility/PublicApiAnalyzer.props`, `Analyzer.targets`, `packageContent.targets` and `versioning.targets`), GEN007 `9 properties are not defined, so they count as empty: ...`, and GEN009 `SDK 'Microsoft.DotNet.Arcade.Sdk' 12.0.0-beta.26578.109 is not read: the msbuildSdks option is off; ...`. The unreadable imports are run-level evidence only, so the extra stays unexplained.

**aspire, 3 unexplained extras (3 in total over the samples; two starts shown in the CLI output).** Extra `src/Aspire.Hosting.Integration.Analyzers/Aspire.Hosting.Integration.Analyzers.csproj`. The GEN006 finding for `src/Directory.Build.targets`: `296 constructs could not be decided, the first at line 29: the condition on the item group could not be decided: 'Aspire.AppHost.Sdk').StartsWith('Aspire.Hosting' is not true or false; its items are kept.` Many of the 44 GEN001 findings of the run name `ConfigurationSchemaGenerator.csproj` references (`... references '<project>/src/Tools/ConfigurationSchemaGenerator/...', which is not in the solution.`). The run has five unreadable-import findings.

**skiasharp, 1 unexplained extra.** One start (`source/SkiaSharp.Views.Maui/SkiaSharp.Views.Maui.Controls/SkiaSharp.Views.Maui.Controls.csproj`): extra `source/SkiaSharp.Views/SkiaSharp.Views.WinUI/SkiaSharp.Views.WinUI.csproj`. The GEN010 findings name it: `Reference 'SkiaSharp.Views/SkiaSharp.Views.WinUI/SkiaSharp.Views.WinUI.csproj' in 'SkiaSharp.Views.Maui/SkiaSharp.Views.Maui.Core/SkiaSharp.Views.Maui.Core.csproj' is kept: it exists only under windows, and the other operating systems do not add it.` and the same for `SkiaSharp.Views.Uno/SkiaSharp.Views.Uno.WinUI/...`. Whether each edge's source is in the filter, which the rule requires, was not checked here.

**fsharp, 1 unexplained extra.** One start (`tests/fsharp/FSharpSuite.Tests.fsproj`) has four extras: `src/FSharp.Compiler.Interactive.Settings/FSharp.Compiler.Interactive.Settings.fsproj`, `src/fsc/fscAnyCpuProject/fscAnyCpu.fsproj`, `src/fsi/fsiAnyCpuProject/fsiAnyCpu.fsproj` and `vsintegration/shims/shims.csproj`. Three are explained by GEN010 (`Reference '...' in 'tests/fsharp/FSharpSuite.Tests.fsproj' is kept: it exists only under windows, and the other operating systems do not add it.`). The unexplained one was not identified here.

**Explained extras (not counted as unexplained).** 28 of the 39 error extras are explained by GEN010 operating-system edges: skiasharp 9, msbuild 8, powershell 8, fsharp 3. The union over `windows`, `linux` and `osx` keeps references that MSBuild on Linux does not add. They are the largest number of extra pairs, and they are explained, not silent.

## 9. Honest limits

- One machine (Ryzen 7 2700X, Linux) and one SDK recorded (11.0.100). The repositories' own SDK pins are not all installed: six repositories run with `global.json` reduced to `msbuild-sdks` (sdk, aspnetcore, arcade and three more), three have no `global.json`, and the rest use their pins as written.
- Ten starts per repository, by the spec's rule, not every project. The "every start" scenarios (30, 92) are not measured here.
- Ground truth is MSBuild on Linux, Debug and Release only. Agreement with MSBuild on Linux is not proof of correctness on Windows.
- The oracle is sensitive to the NuGet cache (section 3): a cold cache can make a truth closure incomplete, and the sample becomes invalid. The collector does not detect this cause, and verify inherits it.
- The four verify timing checks (section 6) were taken after the verify's oracle work and do not satisfy the uptime rule. The timing of the data file does.
- The data file holds counts per sample, not sets. The set-level check of scenario 4 is in this note only (section 7.1).
- The stored 0.2.0 run was collected with `58a99be`; the scratch 0.2.0 re-run and the 0.3.0 run both used `cb9bfdc`. The accuracy comparison (section 3) is between the stored run and the re-run; the timing comparison is between the re-run and the 0.3.0 run on the same day, with the stored run shown for reference.

## 10. What the next accuracy work should target (ranked by count)

1. sdk, 3 unexplained misses: `$(RepoRoot)` in a `ProjectReference` of `Microsoft.DotNet.ApiDiff.Tests`. The oracle's closure contains the three projects and slnfgen's filter does not; no GEN007 names the property. Check why slnfgen does not read `RepoRoot` (the `testAsset.props` import path was not traced).
2. winforms, 6 unexplained extras (`src/Accessibility/ver/Accessibility-version.csproj`, six starts): the import that brings it cannot be read (Arcade). Decide whether an unreadable import can explain an extra, or read the Arcade package (the `msbuildSdks` option).
3. aspire, 3 unexplained extras (`Aspire.Hosting.Integration.Analyzers.csproj`).
4. skiasharp 1 and fsharp 1: check each GEN010 edge's source against the filter; one case each.

The count to reduce for precision is the 28 explained OS-union extras, which the unexplained count does not show.

## 11. Files

- `docs/data/statistics.json`: one new run (0.3.0), appended by the collector. The 0.2.0 run is untouched.
- `docs/img/*.svg`, and the marker blocks of `docs/benchmarks.md` and `README.md`: regenerated by `render-statistics.py`; `--check` exits 0.
- `docs/performance.md`: the section "End to end, ReadyToRun release binaries (measured 2026-12-04)".
- `scripts/collect-statistics.py`, `scripts/tests/test_collect_statistics.py`, `scripts/tests/fixtures/fake/fake-oracle.py` and `scripts/tests/fixtures/collect/golden-oracle-arguments.json`: the fix (`cb9bfdc`).
- Scratch only (not committed): the 0.2.0 re-run files, the set-level outputs, the verify and sampler logs.
