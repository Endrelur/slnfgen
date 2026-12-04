# Notes for T11 (release preparation)

Labels: **measured** is a number from a run recorded in this repository or in a review; **fact** is a property of the code or
the spec; **not done** is a follow-up that 0.3.0 does not contain. The spec text is not edited here.

## Winforms, option off

- **measured**: 13 misses in the winforms repository with the option off. 11 come through the Arcade NetCurrent family. The other
  2 are to `Accessibility.ilproj` and its version project, which the fixed oracle now sees (notes-t8.md, and the review).
- **fact**: the spec's number for this case is 11 (spec scenario 92). The difference of 2 is recorded here and is not resolved.

## Evidence-on guard numbers

Source: the tables in docs/performance.md (Debug guard, medians of three rounds of five runs, measured 2026-12-03).

- **measured**: aspnetcore one worker: 63.55 MB before (commit 5fec983), 63.78 MB lean, 68.13 MB with the evidence on.
- **measured**: aspnetcore four workers: 63.99 MB, 64.27 MB, 68.46 MB.
- **measured**: the stored 0.2.0 baseline for aspnetcore is 55.03 MB (fixtures.json). Evidence on is 1.24 times it, against a target
  of 1.20: **not met**. The lean build is 1.16 times it and meets the target.
- **measured**: the wall figures are compared with 5fec983 on the same day, not with the stored baseline.

## Not done in 0.3.0

- **not done**: the quadratic worst cases of the security review (F8 and F10).
- **not done**: a per-run evaluation budget. The limits are per project, per import and per pattern.
- **not done**: the CA1506 headroom. EvaluationRun, EvaluationWalk, ItemPass and PropertyPass are at the limit of 40; extract the
  import-following and the counters out of EvaluationRun before they grow.
- **not done**: the Include and Remove handling is duplicated in ItemPass and NamedListPass.
- **not done**: a guard test for the statement-sharing protocol. A per-statement output that is not in the two compared lists
  (SameTail, SameNames) is shared silently.
- **not done**: the evidence model is mirrored four times (Domain record, Application builder, the JSON shape in the Cli, and the
  collector's reader). Each new field touches all four.

## Deferred after the second security review

- **not done**: memory per concurrent hostile project (R2-F2). A project with a 607 KB Directory.Build.props of 20,000 chained
  steps holds about 0.65 GB while it is evaluated, so `--parallel 0` on a machine with many cores can run out of memory on hostile
  input (measured by the review on cafe4a7: 10 such projects with `--parallel 8` 5.2 GB; 50 with `--parallel 0` on 16 cores
  OutOfMemoryException, exit 70). A budget on the stored property text per evaluation, or a worker count bounded by memory, is the fix.
- **not done**: the F8/F10 quadratic worst cases. Numbers of the review on cafe4a7 (this round does not change these paths): one
  condition with 100,000 reads 31.8 s; an 8.4 MB Directory.Build.props under 100 projects 52 s and 1.27 GB; the 20,000-step chain
  about 1.1 s per project (600 projects about 11 minutes). Proposed: a global `--timeout <seconds>` built on the existing Ctrl+C
  cancellation (`CancelAfter` on the source in Program.cs; the token checked per evaluation and per walk entry; its own exit code and
  the JSON error document), or, better for `--check`, a deterministic per-run work budget (statements evaluated, entries listed,
  exclude-key characters, stored property characters) whose exhaustion fails the run with one error.
- **not done**: `GEN007` `details` is not capped: 100,000 undefined names give 4.7 MB of JSON.
- **not done**: Ctrl+C prints nothing in JSON mode, and is honoured between projects only.
- **not done**: the count of outside matches is an oracle: patterns such as `.ssh/i*`, `.ssh/id_r*` each report "matches 1 files
  outside", so an attacker pattern can learn the names of files outside the solution letter by letter.
- **not done**: Windows UNC and SMB paths (`\\host\share\x`) in a solution entry, an import or a wildcard root would be opened on
  Windows, which sends the user's credentials to that host during `generate --check` on an untrusted change. Not testable on Linux;
  refuse UNC roots or document it.
- **not done**: three literal limits of 64 remain in product code where a named constant belongs.
- **not done**: about 127 lines in the tests and CodeMetricsConfig.txt line 7 still carry task or scenario tags.
